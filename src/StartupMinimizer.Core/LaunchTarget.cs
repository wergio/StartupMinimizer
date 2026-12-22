namespace StartupMinimizer.Core;

/// <summary>What a Startup entry asks Windows to launch.</summary>
/// <param name="Executable">
/// The path of the executable, or <see langword="null" /> when the entry launches a packaged
/// application by its identifier, or names something that is not a path.
/// </param>
/// <param name="Arguments">What follows the executable, as it is written.</param>
/// <param name="AppUserModelId">
/// The <c>Family!App</c> identifier of a packaged application, when that is what is launched.
/// </param>
public sealed record LaunchTarget(string? Executable, string Arguments = "", string? AppUserModelId = null);
