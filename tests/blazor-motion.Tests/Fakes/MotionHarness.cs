// BL0006: the render tree types are only needed to write the test host's markup, not as a public API.
#pragma warning disable BL0006

using System.Runtime.ExceptionServices;
using BlazorMotion.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlazorMotion.Tests.Fakes;

/// <summary>
/// Renders <see cref="Motion"/> inside a minimal renderer, so its lifecycle (<c>OnAfterRenderAsync</c>, element capture,
/// disposal) runs as it does in an app. The root is a host component that forwards the parameters under test.
/// </summary>
internal sealed class MotionHarness : IAsyncDisposable
{
    private readonly HarnessRenderer _renderer;
    private readonly int _hostId;

    /// <summary>Creates the harness. <paramref name="interop"/> is the service <see cref="Motion"/> injects.</summary>
    public MotionHarness(IMotionInterop interop)
    {
        var services = new ServiceCollection().AddSingleton(interop).BuildServiceProvider();

        _renderer = new HarnessRenderer(services);
        _hostId = _renderer.AssignRoot(new HostComponent());
    }

    /// <summary>Renders, or re-renders, the host with the given parameters, and waits for the render and its after-render work.</summary>
    /// <param name="animate">Forwarded to <see cref="Motion.Animate"/>.</param>
    /// <param name="initial">Forwarded to <see cref="Motion.Initial"/>.</param>
    /// <param name="onComplete">Forwarded to <see cref="Motion.OnComplete"/>.</param>
    /// <param name="revision">Rendered as the unmatched attribute <c>data-revision</c>, to force a re-render without changing any animation.</param>
    public async Task RenderAsync(
        MotionAnimation? animate,
        MotionAnimation? initial = null,
        EventCallback onComplete = default,
        int revision = 0)
    {
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(HostComponent.Animate)] = animate,
            [nameof(HostComponent.Initial)] = initial,
            [nameof(HostComponent.OnComplete)] = onComplete,
            [nameof(HostComponent.Revision)] = revision,
        });

        await _renderer.Dispatcher.InvokeAsync(() => _renderer.RenderRoot(_hostId, parameters));

        if (_renderer.Error is { } error)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    /// <summary>Disposes the renderer, which disposes the <see cref="Motion"/> it rendered.</summary>
    public async ValueTask DisposeAsync()
    {
        await _renderer.DisposeAsync();
    }

    private sealed class HostComponent : ComponentBase
    {
        [Parameter] public MotionAnimation? Animate { get; set; }

        [Parameter] public MotionAnimation? Initial { get; set; }

        [Parameter] public EventCallback OnComplete { get; set; }

        [Parameter] public int Revision { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Motion>(0);
            builder.AddAttribute(1, nameof(Motion.Animate), Animate);
            builder.AddAttribute(2, nameof(Motion.Initial), Initial);
            builder.AddAttribute(3, nameof(Motion.OnComplete), OnComplete);
            builder.AddAttribute(4, "data-revision", Revision);
            builder.CloseComponent();
        }
    }

    private sealed class HarnessRenderer(IServiceProvider services) : Renderer(services, NullLoggerFactory.Instance)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        /// <summary>The first exception the renderer reported, if any.</summary>
        public Exception? Error { get; private set; }

        public int AssignRoot(IComponent component) => AssignRootComponentId(component);

        public Task RenderRoot(int componentId, ParameterView parameters) => RenderRootComponentAsync(componentId, parameters);

        protected override void HandleException(Exception exception) => Error ??= exception;

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
    }
}
