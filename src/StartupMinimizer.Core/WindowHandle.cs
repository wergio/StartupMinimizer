using System.Globalization;

namespace StartupMinimizer.Core;

/// <summary>
/// What names one window for the operating system. It is a type rather than a bare
/// <see cref="nint" /> so that a handle cannot be confused with the other numbers the seam
/// deals in — a process identifier above all — and so that what is written in the diagnostic
/// log is the form Windows tools show.
/// </summary>
/// <param name="Value">The handle as the operating system hands it over.</param>
/// <remarks>
/// Windows reuses the handles of windows that have closed. The spec weighs the consequence and
/// accepts it: for a handle to name a different window from the one it named a moment ago, the
/// same program would have to open and close windows in rapid succession inside the Watch
/// period, so the identity carries no timestamp.
/// </remarks>
public readonly record struct WindowHandle(nint Value)
{
    /// <summary>The hexadecimal form window handles are read in everywhere else.</summary>
    public override string ToString() => "0x" + Value.ToString("X", CultureInfo.InvariantCulture);
}
