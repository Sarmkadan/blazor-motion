using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace BlazorMotion.Components;

/// <summary>
/// Renders an element and drives it with <see cref="Initial"/> and <see cref="Animate"/> through <see cref="IMotionInterop"/>.
/// Exit states are not supported yet.
/// </summary>
public sealed class Motion : ComponentBase, IAsyncDisposable
{
    private readonly SemaphoreSlim _playLock = new(1, 1);
    private ElementReference _element;
    private MotionAnimation? _playedAnimation;
    private IMotionHandle? _handle;
    private bool _disposed;

    [Inject]
    private IMotionInterop Interop { get; set; } = default!;

    /// <summary>
    /// The element to render. Must not be empty; defaults to <c>div</c>.
    /// </summary>
    [Parameter]
    public string Tag { get; set; } = "div";

    /// <summary>Markup rendered inside the element. <see langword="null"/> renders an empty element.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Played once, before the first non-<see langword="null"/> <see cref="Animate"/>, with zero duration, delay and repeat,
    /// so the element starts in its end state. That state stays applied, so <see cref="Animate"/> starts from it.
    /// Does not raise <see cref="OnComplete"/>.
    /// </summary>
    [Parameter]
    public MotionAnimation? Initial { get; set; }

    /// <summary>
    /// The animation to play. Each new instance cancels the running animation and starts this one.
    /// Setting <see langword="null"/> leaves the running animation alone.
    /// </summary>
    [Parameter]
    public MotionAnimation? Animate { get; set; }

    /// <summary>
    /// Raised when the <see cref="Animate"/> animation finishes without being cancelled.
    /// </summary>
    [Parameter]
    public EventCallback OnComplete { get; set; }

    /// <summary>
    /// Extra attributes, splatted onto the rendered element.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IEnumerable<KeyValuePair<string, object>>? AdditionalAttributes { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Tag))
        {
            throw new ArgumentException("Tag must not be empty.", nameof(Tag));
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, Tag);
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        builder.AddElementReferenceCapture(2, reference => _element = reference);
        builder.AddContent(3, ChildContent);
        builder.CloseElement();
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender) => PlayAnimateAsync();

    /// <summary>
    /// Starts <see cref="Animate"/> unless that instance is already playing. Cancels the previous handle first.
    /// </summary>
    private async Task PlayAnimateAsync()
    {
        if (Animate is null || _disposed)
        {
            return;
        }

        await _playLock.WaitAsync();
        try
        {
            // Read the parameters under the lock: a newer render may have replaced them while this one waited.
            var animation = Animate;
            if (animation is null || _disposed || ReferenceEquals(animation, _playedAnimation))
            {
                return;
            }

            if (_playedAnimation is null && Initial is { } initial)
            {
                var snap = initial.WithTransition(initial.Transition with
                {
                    Duration = TimeSpan.Zero,
                    Delay = TimeSpan.Zero,
                    Repeat = 0,
                });
                await Interop.AnimateAsync(_element, snap);
            }

            if (_handle is { } previous)
            {
                _handle = null;
                await previous.DisposeAsync();
            }

            var handle = await Interop.AnimateAsync(_element, animation);
            _playedAnimation = animation;
            _handle = handle;
            _ = WatchCompletionAsync(handle);
        }
        finally
        {
            _playLock.Release();
        }
    }

    /// <summary>
    /// Raises <see cref="OnComplete"/> when the handle finishes. A cancelled handle is ignored.
    /// </summary>
    private async Task WatchCompletionAsync(IMotionHandle handle)
    {
        try
        {
            await handle.Finished;
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!_disposed)
        {
            await OnComplete.InvokeAsync();
        }
    }

    /// <summary>
    /// Disposes the current handle, which cancels its animation if it is still running.
    /// Waits for an in-flight start to finish first, so no handle is left behind.
    /// Swallows <see cref="JSDisconnectedException"/>: once the circuit is gone, so are the animations.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        _disposed = true;

        await _playLock.WaitAsync();
        try
        {
            if (_handle is { } handle)
            {
                _handle = null;
                await handle.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, so the browser-side animations are gone with it.
        }
        finally
        {
            _playLock.Release();
        }
    }
}
