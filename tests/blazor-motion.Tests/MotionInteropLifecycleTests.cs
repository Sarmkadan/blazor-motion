using BlazorMotion.Interop;
using BlazorMotion.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

namespace BlazorMotion.Tests;

public class MotionInteropLifecycleTests
{
    private static readonly ElementReference _target = new("blazor-motion-target");

    [Fact]
    public async Task AnimateAsync_AlreadyCancelledToken_ThrowsOperationCanceledAndDoesNotAnimate()
    {
        var js = new FakeJSRuntime();
        var sut = CreateSut(js);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.AnimateAsync(_target, Animation(), cts.Token).AsTask());

        Assert.DoesNotContain(CallsTo(js.Module.Calls), c => c.Identifier == "animate");
    }

    [Fact]
    public async Task AnimateAsync_ImportCancelledMidFlight_LaterCallImportsSuccessfully()
    {
        var js = new FakeJSRuntime();
        var importGate = js.GateNext("import");
        var sut = CreateSut(js);
        using var cts = new CancellationTokenSource();

        var first = sut.AnimateAsync(_target, Animation(), cts.Token).AsTask();
        await importGate.Reached;
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);

        // The semaphore must be released and no module kept, so this call imports again and succeeds.
        var second = sut.AnimateAsync(_target, Animation()).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        var handle = await second;

        Assert.Equal(2, ImportCount(js));
        Assert.Equal(new[] { 7 }, Assert.IsType<MotionHandle>(handle).AnimationIds);
    }

    [Fact]
    public async Task DisposeAsync_ModuleDisposeThrowsJSDisconnected_CompletesWithoutThrowing()
    {
        var js = new FakeJSRuntime();
        js.Module.DisposeException = new JSDisconnectedException("The circuit has disconnected.");
        var sut = CreateSut(js);
        await sut.AnimateAsync(_target, Animation()); // imports the module

        await sut.DisposeAsync();

        Assert.Equal(1, js.Module.DisposeCount);
    }

    [Fact]
    public async Task DisposeAsync_CalledTwice_DisposesModuleOnce()
    {
        var js = new FakeJSRuntime();
        var sut = CreateSut(js);
        await sut.AnimateAsync(_target, Animation()); // imports the module

        await sut.DisposeAsync();
        await sut.DisposeAsync();

        Assert.Equal(1, js.Module.DisposeCount);
    }

    [Fact]
    public async Task DisposeAsync_BeforeAnyCall_MakesNoJSCall()
    {
        var js = new FakeJSRuntime();
        var sut = CreateSut(js);

        await sut.DisposeAsync();

        Assert.Empty(js.Calls);
        Assert.Equal(0, js.Module.DisposeCount);
    }

    [Fact]
    public async Task DisposeAsync_WhileImportInFlight_WaitsForImportAndDisposesImportedModule()
    {
        var js = new FakeJSRuntime();
        var module = new FakeJSObjectReference();
        js.ModuleQueue.Enqueue(module);
        var importGate = js.GateNext("import");
        var sut = CreateSut(js);

        var animate = sut.AnimateAsync(_target, Animation()).AsTask();
        await importGate.Reached;

        var dispose = sut.DisposeAsync().AsTask();

        // The import holds the module lock until released, so dispose cannot complete yet.
        Assert.False(dispose.IsCompleted);
        Assert.Equal(0, module.DisposeCount);

        importGate.Release();
        await dispose;
        await animate;

        Assert.Equal(1, module.DisposeCount);
    }

    [Fact]
    public async Task AnimateAsync_BlockedBehindImportWhenDisposed_ThrowsObjectDisposedWithoutUsingModule()
    {
        var js = new FakeJSRuntime();
        var module = new FakeJSObjectReference();
        js.ModuleQueue.Enqueue(module);
        var importGate = js.GateNext("import");
        var sut = CreateSut(js);

        var first = sut.AnimateAsync(_target, Animation()).AsTask();
        await importGate.Reached;

        // Queues on the module lock behind the in-flight import.
        var blocked = sut.AnimateAsync(_target, Animation()).AsTask();
        var dispose = sut.DisposeAsync().AsTask();

        importGate.Release();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => blocked);
        await dispose;
        await first;

        Assert.Equal(1, ImportCount(js));
        Assert.Equal(1, module.DisposeCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnimateAsync_ConfigureReceivesRespectReducedMotionFromOptions(bool respectReducedMotion)
    {
        var js = new FakeJSRuntime();
        var sut = CreateSut(js, new MotionOptions { RespectReducedMotion = respectReducedMotion });

        await sut.AnimateAsync(_target, Animation());

        var configure = Assert.Single(CallsTo(js.Module.Calls), c => c.Identifier == "configure");
        Assert.Equal(respectReducedMotion, ReadRespectReducedMotion(configure.Args));
    }

    [Fact]
    public async Task PlayAnimateAndCancelAll_OnSameInstance_ConfigureCalledExactlyOnce()
    {
        var js = new FakeJSRuntime();
        var sut = CreateSut(js);
        var timeline = new MotionTimeline().AddAt(new ElementReference("a"), Animation(), TimeSpan.Zero);

        await sut.PlayAsync(timeline);
        await sut.AnimateAsync(_target, Animation());
        await sut.CancelAllAsync(_target);

        Assert.Single(CallsTo(js.Module.Calls), c => c.Identifier == "configure");
        Assert.Equal(1, ImportCount(js));
    }

    [Fact]
    public async Task CancelAllAsync_FirstCall_ImportsModuleThenCancels()
    {
        var js = new FakeJSRuntime();
        var sut = CreateSut(js);

        await sut.CancelAllAsync(_target);

        Assert.Equal(1, ImportCount(js));
        Assert.Equal(new[] { "configure", "cancelAll" }, CallsTo(js.Module.Calls).Select(c => c.Identifier));
    }

    private static int ImportCount(FakeJSRuntime js) => CallsTo(js.Calls).Count(c => c.Identifier == "import");

    private static bool ReadRespectReducedMotion(object?[]? args)
    {
        var arg = Assert.Single(args!);
        var property = arg!.GetType().GetProperty("respectReducedMotion");
        Assert.NotNull(property);
        return Assert.IsType<bool>(property.GetValue(arg));
    }

    private static MotionInterop CreateSut(FakeJSRuntime js, MotionOptions? options = null) =>
        new(js, Options.Create(options ?? new MotionOptions()));

    private static MotionAnimation Animation() =>
        new(
            [
                new MotionKeyframe(new Dictionary<string, string> { ["opacity"] = "0" }, 0),
                new MotionKeyframe(new Dictionary<string, string> { ["opacity"] = "1" }, 1),
            ],
            MotionTransition.Default);

    /// <summary>Copies the recorded calls under the list's lock, so a background watcher cannot modify it mid-enumeration.</summary>
    private static IReadOnlyList<JSCall> CallsTo(List<JSCall> calls)
    {
        lock (calls)
        {
            return calls.ToArray();
        }
    }
}
