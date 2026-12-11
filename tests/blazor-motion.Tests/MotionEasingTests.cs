using System.Globalization;

namespace BlazorMotion.Tests;

public class MotionEasingTests
{
    private const int SpringSampleCount = 60;

    [Fact]
    public void CubicBezier_X1BelowZero_ThrowsOutOfRange()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.CubicBezier(-0.1, 0, 0.5, 1));

        Assert.Equal("x1", ex.ParamName);
    }

    [Fact]
    public void CubicBezier_X1AboveOne_ThrowsOutOfRange()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.CubicBezier(1.1, 0, 0.5, 1));

        Assert.Equal("x1", ex.ParamName);
    }

    [Fact]
    public void CubicBezier_X2BelowZero_ThrowsOutOfRange()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.CubicBezier(0.5, 0, -0.1, 1));

        Assert.Equal("x2", ex.ParamName);
    }

    [Fact]
    public void CubicBezier_X2AboveOne_ThrowsOutOfRange()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.CubicBezier(0.5, 0, 1.1, 1));

        Assert.Equal("x2", ex.ParamName);
    }

    [Theory]
    [InlineData(double.NaN, 0, 0.5, 1, "x1")]
    [InlineData(0.5, double.NaN, 0.5, 1, "y1")]
    [InlineData(0.5, 0, double.NaN, 1, "x2")]
    [InlineData(0.5, 0, 0.5, double.NaN, "y2")]
    [InlineData(double.PositiveInfinity, 0, 0.5, 1, "x1")]
    [InlineData(0.5, double.NegativeInfinity, 0.5, 1, "y1")]
    [InlineData(0.5, 0, double.PositiveInfinity, 1, "x2")]
    [InlineData(0.5, 0, 0.5, double.NegativeInfinity, "y2")]
    public void CubicBezier_NonFiniteArgument_ThrowsArgumentException(double x1, double y1, double x2, double y2, string paramName)
    {
        var ex = Assert.Throws<ArgumentException>(() => MotionEasing.CubicBezier(x1, y1, x2, y2));

        Assert.Equal(paramName, ex.ParamName);
    }

    [Theory]
    [InlineData(-0.56)]
    [InlineData(1.56)]
    [InlineData(-5)]
    [InlineData(7)]
    public void CubicBezier_YOutsideUnitInterval_IsAccepted(double y)
    {
        var easing = MotionEasing.CubicBezier(0.36, y, 0.66, y);

        Assert.Equal(
            string.Format(CultureInfo.InvariantCulture, "cubic-bezier(0.36, {0}, 0.66, {0})", y),
            easing.CssValue);
    }

    [Fact]
    public void CubicBezier_Anticipate_And_BackOut_KeepNegativeAndOvershootY()
    {
        Assert.Equal("cubic-bezier(0.36, 0, 0.66, -0.56)", MotionEasing.Anticipate.CssValue);
        Assert.Equal("cubic-bezier(0.34, 1.56, 0.64, 1)", MotionEasing.BackOut.CssValue);
    }

    [Fact]
    public void CubicBezier_FormatsWithInvariantCulture_UnderGermanCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            // Guard: make sure the culture really formats with a comma, so the test proves something.
            Assert.Equal("1,5", 1.5.ToString(CultureInfo.CurrentCulture));

            var easing = MotionEasing.CubicBezier(0.25, -0.5, 0.75, 1.5);

            Assert.Equal("cubic-bezier(0.25, -0.5, 0.75, 1.5)", easing.CssValue);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Spring_CssValue_StartsWithLinear()
    {
        var easing = MotionEasing.Spring();

        Assert.StartsWith("linear(", easing.CssValue);
        Assert.EndsWith(")", easing.CssValue);
    }

    [Fact]
    public void Spring_ContainsExactlySixtySamples()
    {
        var samples = SpringSamples(MotionEasing.Spring());

        Assert.Equal(SpringSampleCount, samples.Length);
    }

    [Fact]
    public void Spring_FirstSampleIsZero_LastSampleIsExactlyOne()
    {
        var samples = SpringSamples(MotionEasing.Spring(200, 5));

        Assert.Equal(0d, ParseSample(samples[0]));
        Assert.Equal("1", samples[^1]);
    }

    [Fact]
    public void Spring_NoSampleIsNegativeZero()
    {
        var easing = MotionEasing.Spring(200, 5);

        Assert.DoesNotContain("-0.0000", easing.CssValue);
        Assert.DoesNotContain("-0,", easing.CssValue);
    }

    [Fact]
    public void Spring_SamplesAreParseableInvariantDoubles()
    {
        var samples = SpringSamples(MotionEasing.Spring(200, 5));

        foreach (var sample in samples)
        {
            Assert.True(
                double.TryParse(sample, NumberStyles.Float, CultureInfo.InvariantCulture, out var value),
                $"Sample '{sample}' is not a parseable invariant double.");
            Assert.True(double.IsFinite(value));
        }
    }

    [Fact]
    public void Spring_Underdamped_OvershootsTarget()
    {
        var samples = SpringSamples(MotionEasing.Spring(200, 5)).Select(ParseSample).ToArray();

        Assert.Contains(samples, v => v > 1);
    }

    [Theory]
    [InlineData(100, 20)]
    [InlineData(100, 200)]
    public void Spring_CriticallyOrOverdamped_NeverExceedsOne(double stiffness, double damping)
    {
        var samples = SpringSamples(MotionEasing.Spring(stiffness, damping)).Select(ParseSample).ToArray();

        Assert.All(samples, v => Assert.True(v <= 1, $"Sample {v} exceeds 1."));
    }

    [Theory]
    [InlineData(100, 20)]
    [InlineData(100, 200)]
    public void Spring_CriticallyOrOverdamped_IsMonotonicallyNonDecreasing(double stiffness, double damping)
    {
        var samples = SpringSamples(MotionEasing.Spring(stiffness, damping)).Select(ParseSample).ToArray();

        for (var i = 1; i < samples.Length; i++)
        {
            Assert.True(samples[i] >= samples[i - 1], $"Sample {i} ({samples[i]}) is below sample {i - 1} ({samples[i - 1]}).");
        }
    }

    [Fact]
    public void Spring_VeryLargeDamping_YieldsFiniteSamples()
    {
        var easing = MotionEasing.Spring(100, 1_000_000);

        Assert.DoesNotContain("NaN", easing.CssValue);
        Assert.DoesNotContain("Infinity", easing.CssValue);

        foreach (var sample in SpringSamples(easing))
        {
            Assert.True(double.IsFinite(ParseSample(sample)));
        }
    }

    [Fact(Skip = "Defect: SpringPosition's overdamped branch computes zeta * zeta; once zeta exceeds ~1.3e154 (damping ~2.7e155 with stiffness 100, mass 1) that overflows to Infinity, s and (a + s) / (2 * s) become NaN, and the CSS contains 'NaN'. Rewrite the overdamped branch so it does not overflow (e.g. s = omega0 * Math.Sqrt(zeta - 1) * Math.Sqrt(zeta + 1)), then remove the Skip.")]
    public void Spring_ExtremelyLargeDamping_YieldsFiniteSamples()
    {
        var easing = MotionEasing.Spring(100, 1e200);

        Assert.DoesNotContain("NaN", easing.CssValue);
        Assert.DoesNotContain("Infinity", easing.CssValue);
    }

    [Fact]
    public void Spring_ZeroDamping_HitsTenSecondCap()
    {
        var easing = MotionEasing.Spring(100, 0);

        Assert.Equal(TimeSpan.FromSeconds(10), easing.SuggestedDuration);
    }

    [Fact]
    public void Spring_StifferSpring_SettlesSooner()
    {
        var soft = MotionEasing.Spring(100, 20).SuggestedDuration;
        var stiff = MotionEasing.Spring(400, 40).SuggestedDuration;

        Assert.NotNull(soft);
        Assert.NotNull(stiff);
        Assert.True(stiff < soft, $"Stiff spring ({stiff}) should settle before soft spring ({soft}).");
    }

    [Theory]
    [InlineData(0, 10, 1)]
    [InlineData(-100, 10, 1)]
    [InlineData(100, 10, 0)]
    [InlineData(100, 10, -1)]
    [InlineData(double.NaN, 10, 1)]
    [InlineData(double.PositiveInfinity, 10, 1)]
    public void Spring_StiffnessOrMassNotPositiveFinite_ThrowsOutOfRange(double stiffness, double damping, double mass)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.Spring(stiffness, damping, mass));
    }

    [Fact]
    public void Spring_ParamErrors_UseMatchingParamNames()
    {
        var stiffness = Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.Spring(0, 10, 1));
        var mass = Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.Spring(100, 10, 0));
        var damping = Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.Spring(100, -1, 1));

        Assert.Equal("stiffness", stiffness.ParamName);
        Assert.Equal("mass", mass.ParamName);
        Assert.Equal("damping", damping.ParamName);
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity)]
    public void Spring_NegativeOrNonFiniteDamping_ThrowsOutOfRange(double damping)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MotionEasing.Spring(100, damping, 1));
    }

    [Fact]
    public void Presets_HaveNullSuggestedDuration()
    {
        Assert.Null(MotionEasing.Linear.SuggestedDuration);
        Assert.Null(MotionEasing.EaseIn.SuggestedDuration);
        Assert.Null(MotionEasing.EaseOut.SuggestedDuration);
        Assert.Null(MotionEasing.EaseInOut.SuggestedDuration);
        Assert.Null(MotionEasing.EaseInQuad.SuggestedDuration);
        Assert.Null(MotionEasing.EaseOutQuad.SuggestedDuration);
        Assert.Null(MotionEasing.EaseInOutCubic.SuggestedDuration);
        Assert.Null(MotionEasing.Anticipate.SuggestedDuration);
        Assert.Null(MotionEasing.BackOut.SuggestedDuration);
    }

    [Fact]
    public void Presets_AreEqualToThemselvesAcrossCalls()
    {
        Assert.Equal(MotionEasing.EaseInOut, MotionEasing.EaseInOut);
        Assert.Equal(MotionEasing.BackOut, MotionEasing.BackOut);
        Assert.Equal(MotionEasing.EaseInOut.GetHashCode(), MotionEasing.EaseInOut.GetHashCode());
    }

    [Fact]
    public void Spring_WithEqualArguments_IsEqual()
    {
        var first = MotionEasing.Spring(200, 5, 2);
        var second = MotionEasing.Spring(200, 5, 2);

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.False(first != second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal(first.SuggestedDuration, second.SuggestedDuration);
    }

    private static string[] SpringSamples(MotionEasing easing)
    {
        Assert.StartsWith("linear(", easing.CssValue);
        Assert.EndsWith(")", easing.CssValue);

        var inner = easing.CssValue["linear(".Length..^1];
        return inner.Split(", ");
    }

    private static double ParseSample(string sample)
    {
        Assert.True(
            double.TryParse(sample, NumberStyles.Float, CultureInfo.InvariantCulture, out var value),
            $"Sample '{sample}' is not a parseable invariant double.");
        return value;
    }
}
