using Microsoft.Extensions.DependencyInjection;

namespace BlazorMotion.Tests;

public class MotionFactoryTests
{
    [Fact]
    public void CreateBuilder_UsesConfiguredDefaultTransition()
    {
        using var provider = BuildProvider(o => o.DefaultTransition = MotionTransition.Default with
        {
            Duration = TimeSpan.FromMilliseconds(400),
            Easing = MotionEasing.EaseOut,
        });
        var factory = provider.GetRequiredService<IMotionFactory>();

        var animation = factory.CreateBuilder().From(opacity: 0).To(opacity: 1).Build();

        Assert.Equal(TimeSpan.FromMilliseconds(400), animation.Transition.Duration);
        Assert.Equal(MotionEasing.EaseOut, animation.Transition.Easing);
    }

    [Fact]
    public void CreateBuilder_ThenWithTransitionDelay_KeepsConfiguredDuration()
    {
        using var provider = BuildProvider(o => o.DefaultTransition = MotionTransition.Default with
        {
            Duration = TimeSpan.FromMilliseconds(400),
        });
        var factory = provider.GetRequiredService<IMotionFactory>();

        var animation = factory.CreateBuilder()
            .To(opacity: 1)
            .WithTransition(t => t.Delay(TimeSpan.FromMilliseconds(100)))
            .Build();

        Assert.Equal(TimeSpan.FromMilliseconds(400), animation.Transition.Duration);
        Assert.Equal(TimeSpan.FromMilliseconds(100), animation.Transition.Delay);
    }

    [Fact]
    public void NewMotionBuilder_IsUnaffectedByConfiguredDefault()
    {
        using var provider = BuildProvider(o => o.DefaultTransition = MotionTransition.Default with
        {
            Duration = TimeSpan.FromMilliseconds(400),
            Easing = MotionEasing.EaseOut,
        });
        _ = provider.GetRequiredService<IMotionFactory>();

        var animation = new MotionBuilder().To(opacity: 1).Build();

        Assert.Equal(MotionTransition.Default, animation.Transition);
    }

    [Fact]
    public void MotionBuilderConstructor_NullTransition_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("defaultTransition", () => new MotionBuilder(null!));
    }

    [Fact]
    public void AddBlazorMotion_RegistersFactoryOnce()
    {
        var services = new ServiceCollection();

        services.AddBlazorMotion();
        services.AddBlazorMotion();

        Assert.Single(services, d => d.ServiceType == typeof(IMotionFactory));
    }

    private static ServiceProvider BuildProvider(Action<MotionOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddBlazorMotion(configure);
        return services.BuildServiceProvider(validateScopes: true);
    }
}
