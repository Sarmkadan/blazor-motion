namespace BlazorMotion.Tests;

public class MotionOptionsValidatorTests
{
    private static readonly MotionOptionsValidator _sut = new();

    [Fact]
    public void Validate_DefaultOptions_Succeeds()
    {
        var result = _sut.Validate(null, new MotionOptions());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_NullModulePath_Fails()
    {
        var result = _sut.Validate(null, new MotionOptions { ModulePath = null! });

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains(nameof(MotionOptions.ModulePath)));
    }

    [Fact]
    public void Validate_EmptyModulePath_Fails()
    {
        var result = _sut.Validate(null, new MotionOptions { ModulePath = string.Empty });

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains(nameof(MotionOptions.ModulePath)));
    }

    [Fact]
    public void Validate_WhitespaceModulePath_Fails()
    {
        var result = _sut.Validate(null, new MotionOptions { ModulePath = "   " });

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains(nameof(MotionOptions.ModulePath)));
    }

    [Fact]
    public void Validate_NullDefaultTransition_Fails()
    {
        var result = _sut.Validate(null, new MotionOptions { DefaultTransition = null! });

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains(nameof(MotionOptions.DefaultTransition)));
    }

    [Fact]
    public void Validate_NegativeDuration_Fails()
    {
        var result = _sut.Validate(null, WithTransition(MotionTransition.Default with { Duration = TimeSpan.FromMilliseconds(-1) }));

        Assert.True(result.Failed);
        var failure = Assert.Single(result.Failures);
        Assert.Contains(nameof(MotionTransition.Duration), failure);
    }

    [Fact]
    public void Validate_NegativeDelay_Fails()
    {
        var result = _sut.Validate(null, WithTransition(MotionTransition.Default with { Delay = TimeSpan.FromMilliseconds(-1) }));

        Assert.True(result.Failed);
        var failure = Assert.Single(result.Failures);
        Assert.Contains(nameof(MotionTransition.Delay), failure);
    }

    [Fact]
    public void Validate_BlankModulePathAndNegativeDurationAndDelay_ReportsEveryFailure()
    {
        var options = new MotionOptions
        {
            ModulePath = " ",
            DefaultTransition = MotionTransition.Default with
            {
                Duration = TimeSpan.FromMilliseconds(-1),
                Delay = TimeSpan.FromMilliseconds(-1),
            },
        };

        var result = _sut.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Equal(3, result.Failures.Count());
        Assert.Contains(result.Failures, f => f.Contains(nameof(MotionOptions.ModulePath)));
        Assert.Contains(result.Failures, f => f.Contains(nameof(MotionTransition.Duration)));
        Assert.Contains(result.Failures, f => f.Contains(nameof(MotionTransition.Delay)));
    }

    [Fact]
    public void Validate_NullOptions_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("options", () => _sut.Validate(null, null!));
    }

    private static MotionOptions WithTransition(MotionTransition transition) => new() { DefaultTransition = transition };
}
