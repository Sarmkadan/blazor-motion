using BlazorMotion.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace BlazorMotion.Tests;

public class MotionComponentTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    private static MotionAnimation Enter() => new MotionBuilder().From(opacity: 0).To(opacity: 1).Build();

    private static MotionAnimation Exit() => new MotionBuilder().From(opacity: 1).To(opacity: 0).Build();

    [Fact]
    public async Task FirstRender_StartsAnimateOnceWithTheGivenAnimation()
    {
        var interop = new FakeMotionInterop();
        var animation = Enter();
        await using var harness = new MotionHarness(interop);

        await harness.RenderAsync(animation);

        var call = Assert.Single(interop.Animations);
        Assert.Same(animation, call.Animation);
        Assert.False(string.IsNullOrEmpty(call.Target.Id));
    }

    [Fact]
    public async Task UnrelatedRerender_DoesNotStartTheAnimationAgain()
    {
        var interop = new FakeMotionInterop();
        var animation = Enter();
        await using var harness = new MotionHarness(interop);
        await harness.RenderAsync(animation);

        await harness.RenderAsync(animation, revision: 1);
        await harness.RenderAsync(animation, revision: 2);

        Assert.Single(interop.Animations);
        Assert.DoesNotContain(interop.Handles, h => h.DisposeCount > 0);
    }

    [Fact]
    public async Task AnimateChange_DisposesPreviousHandleBeforeStartingTheNextAnimation()
    {
        var interop = new FakeMotionInterop();
        var first = Enter();
        var second = Exit();
        await using var harness = new MotionHarness(interop);
        await harness.RenderAsync(first);

        await harness.RenderAsync(second);

        Assert.Equal(2, interop.Animations.Count);
        Assert.Same(second, interop.Animations[1].Animation);
        Assert.Equal(1, interop.Handles[0].DisposeCount);
        Assert.Equal(0, interop.Handles[1].DisposeCount);
    }

    [Fact]
    public async Task Disposal_DisposesTheCurrentHandle()
    {
        var interop = new FakeMotionInterop();
        var harness = new MotionHarness(interop);
        await harness.RenderAsync(Enter());

        await harness.DisposeAsync();

        Assert.Equal(1, Assert.Single(interop.Handles).DisposeCount);
    }

    [Fact]
    public async Task Disposal_SwallowsJSDisconnectedFromTheHandle()
    {
        var interop = new FakeMotionInterop();
        var harness = new MotionHarness(interop);
        await harness.RenderAsync(Enter());
        Assert.Single(interop.Handles).DisposeException = new JSDisconnectedException("The circuit has disconnected.");

        var exception = await Record.ExceptionAsync(() => harness.DisposeAsync().AsTask());

        Assert.Null(exception);
        Assert.Equal(1, interop.Handles[0].DisposeCount);
    }

    [Fact]
    public async Task OnComplete_RaisedWhenTheAnimationFinishes()
    {
        var interop = new FakeMotionInterop();
        var raised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var harness = new MotionHarness(interop);
        await harness.RenderAsync(Enter(), onComplete: EventCallback.Factory.Create(this, () => raised.TrySetResult()));

        interop.Handles[0].Complete();

        await raised.Task.WaitAsync(_timeout);
    }

    [Fact]
    public async Task OnComplete_NotRaisedForAnAnimationThatWasReplaced()
    {
        var interop = new FakeMotionInterop();
        var raisedCount = 0;
        var raised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var onComplete = EventCallback.Factory.Create(this, () =>
        {
            raisedCount++;
            raised.TrySetResult();
        });
        await using var harness = new MotionHarness(interop);
        await harness.RenderAsync(Enter(), onComplete: onComplete);

        // Replacing the animation cancels the first handle; only the second one finishes.
        await harness.RenderAsync(Exit(), onComplete: onComplete);
        interop.Handles[1].Complete();

        await raised.Task.WaitAsync(_timeout);
        Assert.Equal(1, raisedCount);
    }

    [Fact]
    public async Task Initial_PlaysWithZeroDurationBeforeTheFirstAnimate()
    {
        var interop = new FakeMotionInterop();
        var initial = Exit();
        var animate = Enter();
        await using var harness = new MotionHarness(interop);

        await harness.RenderAsync(animate, initial: initial);

        Assert.Equal(2, interop.Animations.Count);
        var played = interop.Animations[0].Animation;
        Assert.Same(initial.Keyframes, played.Keyframes);
        Assert.Equal(TimeSpan.Zero, played.Transition.Duration);
        Assert.Equal(TimeSpan.Zero, played.Transition.Delay);
        Assert.Equal(0, played.Transition.Repeat);
        Assert.Same(animate, interop.Animations[1].Animation);
    }
}
