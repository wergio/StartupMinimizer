namespace StartupMinimizer.Core;

/// <summary>A program whose windows are to be minimized while it starts.</summary>
/// <param name="Name">What the user knows it as.</param>
/// <param name="Identity">How its windows are recognized.</param>
/// <param name="IsExpected">
/// Whether it is going to start at this logon, so that the watch has to wait for it.
/// </param>
public sealed record WatchedProgram(string Name, ProgramIdentity Identity, bool IsExpected = true);
