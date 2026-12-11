using BlazorMotion.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

namespace BlazorMotion.Tests;

public class ServiceCollectionExtensionsTests
{
    private static readonly ElementReference _target = new("blazor-motion-target");

    [Fact]
    public void AddBlazorMotion_NullServices_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("services", () => ((IServiceCollection)null!).AddBlazorMotion());
    }

    [Fact]
    public void AddBlazorMotionWithConfigure_NullServices_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("services", () => ((IServiceCollection)null!).AddBlazorMotion(_ => { }));
    }

    [Fact]
    public void AddBlazorMotionWithConfigure_NullConfigure_ThrowsArgumentNullException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentNullException>("configure", () => services.AddBlazorMotion((Action<MotionOptions>)null!));
    }

    [Fact]
    public void AddBlazorMotion_ReturnsSameCollection()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddBlazorMotion());
    }

    [Fact]
    public async Task AddBlazorMotion_ResolvesInteropAsScoped()
    {
        await using var provider = BuildProvider(new FakeJSRuntime());

        await using var first = provider.CreateAsyncScope();
        await using var second = provider.CreateAsyncScope();

        var a = first.ServiceProvider.GetRequiredService<IMotionInterop>();
        var b = first.ServiceProvider.GetRequiredService<IMotionInterop>();
        var c = second.ServiceProvider.GetRequiredService<IMotionInterop>();

        Assert.Same(a, b);
        Assert.NotSame(a, c);
    }

    [Fact]
    public void AddBlazorMotion_CalledTwice_RegistersOneInteropAndOneValidator()
    {
        var services = new ServiceCollection();

        services.AddBlazorMotion();
        services.AddBlazorMotion();

        Assert.Single(services, d => d.ServiceType == typeof(IMotionInterop));
        Assert.Single(services, d => d.ServiceType == typeof(IValidateOptions<MotionOptions>));
    }

    [Fact]
    public void AddBlazorMotion_UserRegisteredInterop_IsNotReplaced()
    {
        var services = new ServiceCollection();
        services.AddScoped<IMotionInterop, UserMotionInterop>();

        services.AddBlazorMotion();

        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IMotionInterop));
        Assert.Equal(typeof(UserMotionInterop), descriptor.ImplementationType);
    }

    [Fact]
    public void AddBlazorMotionWithConfigure_AppliesDelegateToOptionsValue()
    {
        using var provider = BuildProvider(new FakeJSRuntime(), o => o.ModulePath = "./_content/Custom/motion.js");

        var options = provider.GetRequiredService<IOptions<MotionOptions>>().Value;

        Assert.Equal("./_content/Custom/motion.js", options.ModulePath);
    }

    [Fact]
    public void AddBlazorMotionWithConfigure_InvalidValue_ResolvingOptionsThrowsOptionsValidationException()
    {
        using var provider = BuildProvider(new FakeJSRuntime(), o => o.ModulePath = " ");

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<MotionOptions>>().Value);
    }

    [Fact]
    public async Task AddBlazorMotionWithConfigure_InvalidValue_FirstAnimateCallThrowsWithoutImporting()
    {
        var js = new FakeJSRuntime();
        await using var provider = BuildProvider(js, o => o.ModulePath = " ");
        await using var scope = provider.CreateAsyncScope();
        var sut = scope.ServiceProvider.GetRequiredService<IMotionInterop>();

        await Assert.ThrowsAsync<OptionsValidationException>(() => sut.AnimateAsync(_target, Animation()).AsTask());

        Assert.DoesNotContain(js.Calls, c => c.Identifier == "import");
    }

    private static ServiceProvider BuildProvider(IJSRuntime js, Action<MotionOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(js);
        if (configure is null)
        {
            services.AddBlazorMotion();
        }
        else
        {
            services.AddBlazorMotion(configure);
        }

        return services.BuildServiceProvider(validateScopes: true);
    }

    private static MotionAnimation Animation() =>
        new(
            [
                new MotionKeyframe(new Dictionary<string, string> { ["opacity"] = "0" }, 0),
                new MotionKeyframe(new Dictionary<string, string> { ["opacity"] = "1" }, 1),
            ],
            MotionTransition.Default);

    private sealed class UserMotionInterop : IMotionInterop
    {
        public ValueTask<IMotionHandle> AnimateAsync(ElementReference target, MotionAnimation animation, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask<IMotionHandle> PlayAsync(MotionTimeline timeline, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask CancelAllAsync(ElementReference target, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
