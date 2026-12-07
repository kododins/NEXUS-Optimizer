# NEXUS Optimizer V1.1 Beta

A Windows desktop optimization and cleanup utility built with WPF and .NET 8.
NEXUS Optimizer V1.1 Beta features a complete visual redesign on a Premium Warm
Cream design system: warm ivory, soft cream, natural beige, taupe, muted sage
accents, soft rounded corners, layered shadows, and calm low-contrast
typography. Every optimization action remains transparent and reversible — what
it changes, its side effects, and how to undo it are still clearly documented.

## Preview

### Dashboard

![Dashboard showing live CPU, RAM, and disk usage](docs/screenshots/dashboard.png)

### System Cleaner

![System Cleaner after scanning temporary files](docs/screenshots/system-cleaner.png)

### Optimizations

![Optimizations page with a documented action selected](docs/screenshots/optimizations.png)

## Features

- **Dashboard** — live CPU, RAM, and disk usage plus hardware and Windows details
  in the V1.1 Beta Warm Cream theme.
- **System Cleaner** — scans user temp, Windows temp, thumbnail cache, and the
  Recycle Bin. Protected personal and system paths are never touched. Designed
  for the V1.1 Beta rounded-card aesthetic.
- **Optimizations** — documented actions such as DNS cache flush, power-plan
  switching, Disk Cleanup, Storage Sense, and Windows Maintenance, presented
  in the V1.1 Beta UI.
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
them up afterwards. The current suite does not empty the user's Recycle Bin. The current
suite covers 33 tests.

## Publish

The project is configured for a self-contained, single-file `win-x64` publish:

```powershell
dotnet publish src\NexusOptimizer.csproj -c Release
```

For a complete release package, use the publish script. It performs a clean
Release build, runs the test suite, publishes the self-contained app, creates a
ZIP, and writes a SHA256 checksum:

```powershell
.\scripts\publish.ps1
```

Output is written to `dist\`:

```text
NexusOptimizer-v1.1.0-beta-win-x64.zip
NexusOptimizer-v1.1.0-beta-win-x64.zip.sha256
```

## Releases

Release builds are self-contained and unsigned. Because the executable is not
code-signed, Windows SmartScreen may show a warning on first launch; verify the
downloaded archive against the published SHA256 checksum before running it:

```powershell
Get-FileHash .\NexusOptimizer-v1.1.0-beta-win-x64.zip -Algorithm SHA256
```

Each release is produced from an annotated tag (for example `v1.1.0-beta`) by
`.github/workflows/release.yml`.

## Project layout

```text
NexusOptimizer.sln
logo.png                   Application logo (embedded, artwork unchanged)
.github\                   Issue and pull request templates
assets\icons\              Application icon
docs\screenshots\          Application screenshots
scripts\publish.ps1        Release build, publish, ZIP, and checksum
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

## Documentation

- [Changelog](CHANGELOG.md)
- [Contributing](CONTRIBUTING.md)
- [Security policy](SECURITY.md)
- [Code of conduct](CODE_OF_CONDUCT.md)
- [License](LICENSE)

## License

MIT — see [LICENSE](LICENSE).

## Disclaimer

NEXUS Optimizer modifies Windows settings and deletes temporary files. Review
each action's description before running it. The software is provided "as is",
without warranty of any kind. Use at your own risk.