using BlazorMotion.Interop;

namespace BlazorMotion.Tests;

public class MotionEasingDefaultTests
{
    [Fact]
    public void Default_CssValue_IsLinear()
    {
        var easing = default(MotionEasing);

        Assert.Equal("linear", easing.CssValue);
    }

    [Fact]
    public void Default_EqualsLinear()
    {
        var easing = default(MotionEasing);

        Assert.Equal(MotionEasing.Linear, easing);
        Assert.True(easing == MotionEasing.Linear);
        Assert.False(easing != MotionEasing.Linear);
    }

    [Fact]
    public void Default_GetHashCode_MatchesLinear()
    {
        var easing = default(MotionEasing);

        Assert.Equal(MotionEasing.Linear.GetHashCode(), easing.GetHashCode());
    }

    [Fact]
    public void Default_ToString_IsNonNullAndLinear()
    {
        var easing = default(MotionEasing);

        var str = easing.ToString();

        Assert.NotNull(str);
        Assert.Equal("linear", str);
    }

    [Fact]
    public void Default_SuggestedDuration_IsNull()
    {
        var easing = default(MotionEasing);

        Assert.Null(easing.SuggestedDuration);
    }

    [Fact]
    public void MotionPayloadMapper_DefaultEasing_YieldsLinearInTiming()
    {
        var animation = new MotionAnimation(
            [
                new MotionKeyframe(new Dictionary<string, string> { ["opacity"] = "0" }, 0),
                new MotionKeyframe(new Dictionary<string, string> { ["opacity"] = "1" }, 1),
            ],
            new MotionTransition(
                Duration: TimeSpan.FromMilliseconds(300),
                Delay: TimeSpan.Zero,
                Easing: default,
                Repeat: 0,
                Direction: MotionDirection.Normal),
            FillForwards: true);

        var payload = MotionPayloadMapper.ToPayload(animation);

        Assert.Equal("linear", payload.Timing.Easing);
    }

    [Fact]
    public void MotionTransition_WithDefaultEasing_HasLinearCssValue()
    {
        var transition = new MotionTransition(
            Duration: TimeSpan.FromMilliseconds(300),
            Delay: TimeSpan.Zero,
            Easing: default,
            Repeat: 0,
            Direction: MotionDirection.Normal);

        Assert.Equal("linear", transition.Easing.CssValue);
    }

    [Fact]
    public void MotionTransitionBuilder_EaseDefault_SetsLinear()
    {
        var transition = new MotionTransitionBuilder().Ease(default).Build();

        Assert.Equal("linear", transition.Easing.CssValue);
        Assert.Equal(MotionEasing.Linear, transition.Easing);
    }
}
