using Microsoft.Extensions.Options;

namespace BlazorMotion;

/// <summary>
/// Default <see cref="IMotionFactory"/>. Seeds each builder from the validated <see cref="MotionOptions.DefaultTransition"/>.
/// </summary>
internal sealed class MotionFactory : IMotionFactory
{
    private readonly IOptions<MotionOptions> _options;

    public MotionFactory(IOptions<MotionOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _options = options;
    }

    /// <inheritdoc/>
    public MotionBuilder CreateBuilder() => new(_options.Value.DefaultTransition);
}
