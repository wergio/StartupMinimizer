# StartupMinimizer

A small Windows application that minimizes the windows of the programs that start with Windows, so that you find a clean desktop when you sign in.

Tick them once in StartupMinimizer so, at every sign-in, it minimizes their windows as they open, then closes itself.

![StartupMinimizer settings: the programs that start with Windows, which ones are forced to full screen, where they are started from, whether they can be minimized and what their windows are doing right now](docs/screenshots/main-window.png)

## Features

- **Finds what starts by itself**: registry Run keys, Startup folders, scheduled tasks and
  Store apps are listed for you. Only the programs you tick are minimized.
- **Survives updates**: programs are recognized even when their folder changes at every
  version, as with WhatsApp and the other Store apps.
- **Insists when needed**: splash screens, programs that are slow to load and windows that
  come back up by themselves while starting are all handled. A window you open yourself is
  left alone.
- **Full screen when you need them**: the windows it minimizes open maximized when you bring them
  back, even for programs that forget to. You can turn it off for each program.
- **Gone when done**: it leaves and unload as soon as all the chosen programs have started, usually
  two or three minutes after sign-in. Nothing stays running in the background.
- **Shows only what matters**: programs that only live in the notification area, services,
  disabled entries and programs that no longer exist are hidden. The search finds them all
  the same.
- **Tells you about new programs** that have started to run at sign-in.
- Does not need administrator rights.
- Available in English and Italian (the Windows language by default, English as fallback).

## Download

Get `StartupMinimizer.exe` from the [Releases page](https://github.com/wergio/StartupMinimizer/releases/latest).
There is nothing to install: put the file in a folder of your choice and open it. To update replace the file.

The file is not code-signed yet, so Windows SmartScreen may show "Windows protected your PC":
choose **More info → Run anyway**.

## Requirements

- Windows 10 or 11, 64-bit.
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (or a later
  version). If it is missing, Windows offers to download it when the application starts.

## How to use it

1. Open `StartupMinimizer.exe` and tick the programs to minimize.
2. Press **Save**. From the next sign-in on it works by itself.

Press **Try minimizing the ticked programs now** to see the effect on the windows that
   are open.

If a program is not in the list, for example because another program starts it, add it by
hand with **Add…**.

## Limits

Programs that run as administrator cannot be minimized, because StartupMinimizer does not
  run as administrator. They are marked as such in the list.

If something is not minimized, choose **Open the log of the last run** from the icon in the
notification area: it says what was done with each window.

## Privacy

StartupMinimizer does not connect to the internet and does not send any information.

---

## Building it yourself

Everything from here on is for those who want to build StartupMinimizer from source or work
on the code. 

### Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet test
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

`publish.ps1` builds a single `StartupMinimizer.exe` into `publish\`. Options:

- `-Version 1.2.0` stamps a version into the exe (default: the one in
  `Directory.Build.props`).
- `-Restart` closes the instance running from `publish\` and opens the new one.

To see it at work without signing out, run `StartupMinimizer.exe --simulate-logon` and then
open the chosen programs.

### Project layout

| Folder | What it contains |
|---|---|
| `src/StartupMinimizer.Core` | The decisions: what a program is, which windows to minimize, when it is over. No calls to Windows |
| `src/StartupMinimizer.Shell` | Everything that touches Windows: the user interface, the windows, the registry, the scheduled tasks |
| `tests/StartupMinimizer.Core.Tests` | The tests of the core, with a simulated desktop |

### Translations

Every text is in `src/StartupMinimizer.Shell/UiText.cs`, with all its languages side by side.

## Other files

| What | Where |
|---|---|
| Settings | `%APPDATA%\StartupMinimizer\settings.json` |
| Log of the last run | `%APPDATA%\StartupMinimizer\last-run.txt` |
| Automatic start | Scheduled task `\StartupMinimizer` |

## License

[MIT](LICENSE).
