<p align="center">
  <img src="logo.png" alt="NEXUS Optimizer logo" width="160">
</p>

<h1 align="center">NEXUS Optimizer</h1>

<p align="center">
  A local-first Windows utility for system monitoring, careful temporary-file
  cleanup, and clearly explained Windows maintenance actions.
</p>

<p align="center">
  <a href="https://github.com/kododins/NEXUS-Optimizer/actions/workflows/build.yml">
    <img src="https://github.com/kododins/NEXUS-Optimizer/actions/workflows/build.yml/badge.svg?branch=main" alt="CI status">
  </a>
  <a href="https://github.com/kododins/NEXUS-Optimizer/releases">
    <img src="https://img.shields.io/github/v/release/kododins/NEXUS-Optimizer?include_prereleases&label=latest%20release" alt="Latest release">
  </a>
</p>

<p align="center">
  <a href="https://github.com/kododins/NEXUS-Optimizer/releases/tag/v1.2.0-beta"><strong>Download V1.2.0 Beta for Windows x64</strong></a>
</p>

**Current published version:** `1.2.0-beta` (prerelease). V1.2.0 stable is the
upcoming public target and has not been published yet; the download above points
to the existing beta release.

## Screenshots

The following images are authentic captures of the V1.2.0-beta application.

<table>
  <tr>
    <th>Dashboard - Light</th>
    <th>Dashboard - Dark</th>
  </tr>
  <tr>
    <td><a href="docs/screenshots/dashboard-light-v1.2.0-beta.png"><img src="docs/screenshots/dashboard-light-v1.2.0-beta.png" alt="NEXUS Optimizer Dashboard in the Light theme" width="520"></a></td>
    <td><a href="docs/screenshots/dashboard-dark-v1.2.0-beta.png"><img src="docs/screenshots/dashboard-dark-v1.2.0-beta.png" alt="NEXUS Optimizer Dashboard in the Dark theme" width="520"></a></td>
  </tr>
  <tr>
    <th>System Cleaner</th>
    <th>Memory Manager</th>
  </tr>
  <tr>
    <td><a href="docs/screenshots/cleaner-v1.2.0-beta.png"><img src="docs/screenshots/cleaner-v1.2.0-beta.png" alt="System Cleaner scan results with no categories selected for deletion" width="520"></a></td>
    <td><a href="docs/screenshots/memory-manager-v1.2.0-beta.png"><img src="docs/screenshots/memory-manager-v1.2.0-beta.png" alt="Memory Manager live readings, cached memory, chart, and alert settings" width="520"></a></td>
  </tr>
  <tr>
    <th>Settings</th>
    <th>Optimizations</th>
  </tr>
  <tr>
    <td><a href="docs/screenshots/settings-v1.2.0-beta.png"><img src="docs/screenshots/settings-v1.2.0-beta.png" alt="Settings with Light theme and English language selected" width="520"></a></td>
    <td><a href="docs/screenshots/optimizations-v1.2.0-beta.png"><img src="docs/screenshots/optimizations-v1.2.0-beta.png" alt="Windows optimization actions and their descriptions" width="520"></a></td>
  </tr>
</table>

## Features

### System monitoring and Memory Manager

- The Dashboard displays live CPU, RAM, and disk usage alongside hardware and
  Windows information.
- Memory Manager shows total, used, available, and cached physical memory with
  recent readings and a usage chart. Cached-memory counters may be unavailable
  on some systems.
- Manual memory cleanup asks Windows to trim **only the NEXUS Optimizer
  process's working set**, after confirmation. It does not clean other
  processes or the system cache, and measured changes are not guaranteed to
  last.
- Automatic memory alerts are opt-in. You can set the monitoring interval and
  warning and critical thresholds. Alerts only notify; they never clean memory
  or terminate processes.

### Safe cleanup

- System Cleaner scans user temporary files, Windows temporary files,
  thumbnail cache files, and the Recycle Bin. Scanning itself does not delete
  anything.
- Review the scan results before choosing **Clean Selected Files**. Results
  may be selected by default; use **Select None** or the individual checkboxes
  to exclude categories. Selecting the Recycle Bin triggers an additional
  confirmation.
- Personal folders such as Documents, Downloads, Pictures, Music, Videos, and
  Desktop, along with Windows and Program Files locations, are protected.
  Cleanup does not follow directory junctions or symbolic links. Locked or
  inaccessible files may be skipped.

### Windows optimizations and System Tools

- The Optimizations page offers documented actions including DNS cache flush,
  power-plan switching, Windows Disk Cleanup, Storage Sense settings, and
  Windows Maintenance.
- Each optimization explains its effects, side effects, and available reversal
  guidance before you run it. Some actions require Administrator permission.
- System Tools opens built-in Windows utilities and settings, including Task
  Manager, Device Manager, Event Viewer, Services, Windows Update, and network
  settings. SFC and DISM checks open a visible elevated command window.

### Themes and localization

- Choose Light, Dark, or System. System follows the Windows app appearance
  preference when available.
- The interface supports English and Turkish.
- Theme and language changes apply immediately without closing the current
  page. Preferences are stored locally for the current Windows user.

## Safety principles

- NEXUS Optimizer does not disable Microsoft Defender, Windows Firewall,
  Windows Update, or critical Windows services.
- Cleanup is limited to the supported temporary-file categories and protected
  paths; the app does not intentionally traverse junctions or symbolic links.
- Review each selected cleanup category and optimization before running it.
  Deleting files is not generally reversible. Recycle Bin cleanup requires a
  separate confirmation.
- Administrative actions use Windows User Account Control (UAC). Declining a
  prompt cancels that elevated action.
- Processing and logs are local; the application does not send user data to a
  remote logging service.

## Known limitations

- The published ZIP is a Windows x64 prerelease and is not an installer. There
  is no automatic updater.
- The executable is unsigned, so Windows SmartScreen may show a first-run
  warning. Verify the archive checksum before running it.
- Cached-memory readings depend on Windows performance counters and may be
  unavailable. Working-set trimming is limited to this app and cannot promise
  a lasting increase in available RAM.
- Some Windows operations require Administrator permission, and locked files
  can remain after a cleanup.

## Installation

The release ZIP is self-contained; an additional .NET runtime installation is
not required. See the [installation guide](docs/INSTALLATION.md) for download,
checksum verification, extraction, first launch, and removal steps.

## Documentation

- [Installation guide](docs/INSTALLATION.md)
- [Usage guide](docs/USAGE.md)
- [Troubleshooting](docs/TROUBLESHOOTING.md)
- [Changelog](CHANGELOG.md)
- [Contributing](CONTRIBUTING.md)
- [Security policy](SECURITY.md)
- [Code of Conduct](CODE_OF_CONDUCT.md)
- [License](LICENSE)

## Developer

The application targets Windows x64 and .NET 8. The .NET 8 SDK is needed to
build and test; end users of the self-contained release do not need to install
the .NET runtime.

```powershell
dotnet restore NexusOptimizer.sln
dotnet build NexusOptimizer.sln -c Release
dotnet test NexusOptimizer.sln -c Release
dotnet run --project src\NexusOptimizer.csproj -c Release
```

Release maintainers can create the self-contained ZIP and SHA256 file with:

```powershell
.\scripts\publish.ps1
```

The project currently targets .NET 8, which
[Microsoft lists as out of support](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).
This is a project maintenance limitation; the self-contained package does not
remove that platform support status.

## License

MIT - see [LICENSE](LICENSE).

## Disclaimer

NEXUS Optimizer can delete temporary files and change selected Windows
settings. Review each action before running it. The software is provided "as
is", without warranty of any kind.
