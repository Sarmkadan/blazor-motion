namespace BlazorMotion;

/// <summary>
/// Creates <see cref="MotionBuilder"/> instances that start from <see cref="MotionOptions.DefaultTransition"/>.
/// Use it instead of <c>new MotionBuilder()</c> when the global default transition should apply.
/// </summary>
public interface IMotionFactory
{
    /// <summary>
    /// Creates an empty builder. The options are read at call time, so each builder gets the default
    /// that is in effect when it is created.
    /// </summary>
    /// <returns>A new, empty builder seeded with the configured default transition.</returns>
    MotionBuilder CreateBuilder();
}
