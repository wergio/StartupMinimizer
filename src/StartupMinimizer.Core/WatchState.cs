namespace StartupMinimizer.Core;

/// <summary>How a watch is going, as a picture that can be handed to another thread.</summary>
/// <param name="IsOver">Whether there is nothing left to wait for.</param>
/// <param name="SawTheLogon">
/// Whether it looked for long enough, and to the end, to say who opened no window.
/// </param>
/// <param name="StillAwaited">The names of the programs that have not opened a window yet.</param>
/// <param name="EndsAt">When it will be over, if nothing else happens until then.</param>
public sealed record WatchState(bool IsOver, bool SawTheLogon, IReadOnlyList<string> StillAwaited, DateTimeOffset EndsAt)
{
    public bool IsWatching => !IsOver;
}
