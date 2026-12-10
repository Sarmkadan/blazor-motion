using System.Globalization;

namespace BlazorMotion;

/// <summary>
/// Structural checks for a keyframe sequence, shared by <see cref="MotionBuilder.Build"/> and
/// <see cref="MotionAnimation.FromKeyframes"/> so the rules live in one place.
/// </summary>
internal static class MotionKeyframeValidator
{
    /// <summary>
    /// Checks keyframes in playback order: no null keyframe or Properties dictionary, and every explicit offset
    /// is a number within 0..1 that is not less than the previous explicit offset. Keyframes with a <c>null</c>
    /// offset are skipped for the ordering check.
    /// </summary>
    /// <param name="keyframes">The keyframes to check.</param>
    /// <returns>A description of the first problem found, or <c>null</c> when the sequence is valid.</returns>
    internal static string? Validate(IReadOnlyList<MotionKeyframe> keyframes)
    {
        double? previous = null;

        for (var i = 0; i < keyframes.Count; i++)
        {
            var keyframe = keyframes[i];
            if (keyframe is null)
            {
                return $"Keyframe at index {i} must not be null.";
            }

            if (keyframe.Properties is null)
            {
                return $"Keyframe at index {i} must have a non-null Properties dictionary.";
            }

            if (keyframe.Offset is not { } offset)
            {
                continue;
            }

            // Written as a positive check so NaN fails it; NaN compares false against both bounds.
            if (!(offset >= 0 && offset <= 1))
            {
                return $"Keyframe offset {Format(offset)} must be within 0..1.";
            }

            if (previous is { } last && offset < last)
            {
                return $"Keyframe offsets must be non-decreasing, but {Format(offset)} follows {Format(last)}.";
            }

            previous = offset;
        }

        return null;
    }

    private static string Format(double value) => value.ToString(CultureInfo.InvariantCulture);
}
