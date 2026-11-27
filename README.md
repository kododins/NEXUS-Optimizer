# NEXUS Optimizer

A Windows desktop optimization and cleanup utility built with WPF and .NET 8.
NEXUS Optimizer focuses on transparent, reversible actions: every optimization
explains what it changes, its side effects, and how to undo it.

## Features

- **Dashboard** — live CPU, RAM, and disk usage plus hardware and Windows details.
- **System Cleaner** — scans user temp, Windows temp, thumbnail cache, and the
  Recycle Bin. Protected personal and system paths are never touched.
- **Optimizations** — documented actions such as DNS cache flush, power-plan
  switching, Disk Cleanup, Storage Sense, and Windows Maintenance.
- **System Tools** — shortcuts for Task Manager, Device Manager, Event Viewer,
  Services, Windows Update settings, and SFC/DISM health checks.
- **Logs** — an in-app audit log mirrored to a dated local log file.
- **Elevation** — actions that require Administrator rights relaunch through UAC
  and report their result back to the main window.

## Safety principles

- No disabling of Microsoft Defender, Windows Firewall, Windows Update, or
  critical services.
- Personal folders (Documents, Downloads, Pictures, Music, Videos, Desktop) and
  Windows/Program Files roots are protected.
- Junctions and symbolic links are not followed during cleanup.
- Locked or inaccessible files are skipped and listed in the UI instead of
  aborting the operation.
- Emptying the Recycle Bin requires explicit confirmation.
- Destructive optimization actions are labelled and confirmed before running.
- All processing is local. There is no telemetry or remote logging.

## Requirements

- Windows 10 or Windows 11, x64
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build
- .NET 8 Desktop Runtime only if running a framework-dependent build; published
  releases are self-contained by default
- Visual Studio 2022 is optional; the `dotnet` CLI is sufficient

## Build and run

```powershell
dotnet restore NexusOptimizer.sln
dotnet build NexusOptimizer.sln -c Release
dotnet run --project src\NexusOptimizer.csproj -c Release
```

The executable is written to:

```text
src\bin\Release\net8.0-windows\win-x64\NexusOptimizer.exe
```

## Test

The test project references the real application project and exercises the
cleaner, optimization service, models, logging, DI composition, and UI-free
navigation logic.

```powershell
dotnet test NexusOptimizer.sln -c Release
```

Tests create isolated folders under the current user's temp directory and clean
them up afterwards. The suite does not empty the user's Recycle Bin.

## Publish

The project is configured for a self-contained, single-file `win-x64` publish:

```powershell
dotnet publish src\NexusOptimizer.csproj -c Release
```

## Project layout

```text
NexusOptimizer.sln
assets\icons\              Application icon
src\
  App.xaml / App.xaml.cs   Startup, DI composition, global error handling
  Cleaner\                 Safe scan/clean service
  Core\
    Composition\           Service registration
    Helpers\               MVVM commands
    Models\                Cleaner, optimization, log, and system models
  Optimizations\           Documented Windows optimization actions
  Services\                Logging, elevation, and system-tool services
  SystemMonitor\           Real OS performance counters and WMI data
  UI\
    ViewModels\            Page and window view models
    Views\                 WPF views and window
    Styles\                Colors, typography, and controls
tests\NexusOptimizer.Tests\ xUnit test project
```

Dependencies are composed once in `src\Core\Composition\ServiceRegistration.cs`
and resolved in `App.xaml.cs`. View models receive their services through
constructor injection; views are created by WPF data templates.

## Logs

Application logs are written to:

```text
%LOCALAPPDATA%\NexusOptimizer\Logs\nexus_YYYYMMDD.log
```

The log is local-only and can be opened from the **Logs** page.

## License

MIT — see [LICENSE](LICENSE).

## Disclaimer

NEXUS Optimizer modifies Windows settings and deletes temporary files. Review
each action's description before running it. The software is provided "as is",
without warranty of any kind. Use at your own risk.
