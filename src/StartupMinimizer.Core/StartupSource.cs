namespace StartupMinimizer.Core;

/// <summary>Where Windows was told to start a program at logon.</summary>
public enum StartupSource
{
    /// <summary>The <c>Run</c> key of the current user.</summary>
    UserRunKey,

    /// <summary>The <c>Run</c> key of the machine.</summary>
    MachineRunKey,

    /// <summary>The <c>Run</c> key of the machine for 32-bit programs.</summary>
    MachineRunKey32,

    /// <summary>The <c>Run</c> keys written by a policy.</summary>
    PolicyRunKey,

    /// <summary>The Startup folder of the current user.</summary>
    UserStartupFolder,

    /// <summary>The Startup folder shared by every user.</summary>
    CommonStartupFolder,

    /// <summary>A scheduled task triggered by the logon.</summary>
    ScheduledTask,

    /// <summary>The startup task declared by a packaged (Microsoft Store) application.</summary>
    PackagedApp,
}
