namespace StartupMinimizer.Core;

/// <summary>A window as it was at the instant it was read.</summary>
/// <param name="Handle">What names it for the operating system.</param>
/// <param name="Identity">What it says about its program.</param>
/// <param name="IsVisible">Whether it is visible.</param>
/// <param name="IsDialog">
/// Whether it belongs to another window the user can see: minimizing it would leave the user
/// in front of a program that does not answer, with nothing on screen to explain why.
/// </param>
/// <param name="HasTaskbarButton">
/// Whether it is on the taskbar. Minimizing a window that is not leaves a strip of title bar on
/// the desktop instead of taking it away.
/// </param>
/// <param name="IsMinimized">Whether it is already minimized.</param>
/// <param name="IsPlaceholder">
/// Whether it has no room for anything but a title bar. Programs written in Delphi (Navicat is
/// one) hold their place on the taskbar with a window like this while they load, and their real
/// window comes later.
/// </param>
/// <param name="CanBeMaximized">Whether it is made to fill the screen: a splash screen is not.</param>
public sealed record ObservedWindow(
    WindowHandle Handle,
    WindowIdentity Identity,
    bool IsVisible,
    bool IsDialog,
    bool HasTaskbarButton,
    bool IsMinimized,
    bool IsPlaceholder = false,
    bool CanBeMaximized = false)
{
    /// <summary>Whether it is a window this application may minimize at all.</summary>
    public bool IsEligible => IsVisible && !IsDialog && HasTaskbarButton;
}
