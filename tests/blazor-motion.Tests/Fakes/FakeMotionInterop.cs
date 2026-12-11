using Microsoft.AspNetCore.Components;

namespace BlazorMotion.Tests.Fakes;

/// <summary>One recorded <see cref="IMotionInterop.AnimateAsync"/> call.</summary>
/// <param name="Target">The element passed to the call.</param>
/// <param name="Animation">The animation passed to the call.</param>
public sealed record AnimateCall(ElementReference Target, MotionAnimation Animation);

/// <summary>
/// Test double for <see cref="IMotionInterop"/>. Records every <see cref="AnimateAsync"/> call in <see cref="Animations"/>
/// and returns a <see cref="FakeMotionHandle"/> for each, in <see cref="Handles"/>.
/// </summary>
public sealed class FakeMotionInterop : IMotionInterop
{
    /// <summary>Every animate call in order.</summary>
    public List<AnimateCall> Animations { get; } = [];

    /// <summary>The handle returned for each animate call, in the same order as <see cref="Animations"/>.</summary>
    public List<FakeMotionHandle> Handles { get; } = [];

    /// <inheritdoc />
    public ValueTask<IMotionHandle> AnimateAsync(ElementReference target, MotionAnimation animation, CancellationToken cancellationToken = default)
    {
        Animations.Add(new AnimateCall(target, animation));

        var handle = new FakeMotionHandle();
        Handles.Add(handle);

        return ValueTask.FromResult<IMotionHandle>(handle);
    }

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Not used by the component under test.</exception>
    public ValueTask<IMotionHandle> PlayAsync(MotionTimeline timeline, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Not used by the component under test.</exception>
    public ValueTask CancelAllAsync(ElementReference target, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}

/// <summary>
/// Test double for <see cref="IMotionHandle"/>. <see cref="Complete"/> ends the animation naturally; disposing it before that
/// cancels it, as <c>MotionHandle</c> does, so <see cref="Finished"/> faults with <see cref="OperationCanceledException"/>.
/// </summary>
public sealed class FakeMotionHandle : IMotionHandle
{
    private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>How many times <see cref="DisposeAsync"/> was called.</summary>
    public int DisposeCount { get; private set; }

    /// <summary>When set, <see cref="DisposeAsync"/> fails with this exception.</summary>
    public Exception? DisposeException { get; set; }

    /// <inheritdoc />
    public Task Finished => _finished.Task;

    /// <summary>Ends the animation naturally, so <see cref="Finished"/> completes successfully.</summary>
    public void Complete() => _finished.TrySetResult();

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Not used by the component under test.</exception>
    public ValueTask PauseAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Not used by the component under test.</exception>
    public ValueTask PlayAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Not used by the component under test.</exception>
    public ValueTask CancelAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        DisposeCount++;
        _finished.TrySetException(new OperationCanceledException("Disposed before it finished."));

        return DisposeException is { } exception ? ValueTask.FromException(exception) : ValueTask.CompletedTask;
    }
}
