namespace StartupMinimizer.Core;

/// <summary>Everything a window says about the program it belongs to.</summary>
/// <param name="ProgramPath">The executable of its process, when it can be read.</param>
/// <param name="WindowAppId">
/// The application identifier set on the window itself. Browsers set it to tell the windows of
/// an installed web application from their own.
/// </param>
/// <param name="ProcessAppId">
/// The <c>Family!App</c> identifier of its process, which only packaged applications have.
/// </param>
public sealed record WindowIdentity(string? ProgramPath, string? WindowAppId = null, string? ProcessAppId = null);
