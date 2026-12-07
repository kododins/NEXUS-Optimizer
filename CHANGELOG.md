# Changelog

All notable changes to NEXUS Optimizer are documented here.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.2.0-beta] - 2026-12-07

### Added

- Memory Manager with live physical RAM usage, available and cached memory
  readings, and a live usage chart.
- User-confirmed cleanup that attempts to trim only NEXUS Optimizer's own
  process working set and reports before/after memory measurements.
- Configurable automatic memory monitoring and threshold-crossing alerts;
  monitoring only observes and notifies and never cleans memory automatically.
- Light, Dark, and System themes, plus English and Turkish language selection,
  with runtime switching and persisted preferences.

### Improved

- Interface labels and dynamic status, dialog, and alert text are localized in
  English and Turkish across the dashboard, cleaner, optimizations, memory
  manager, system tools, logs, settings, and navigation.
- Theme resources are centralized for runtime theme changes; the Light theme
  retains the Premium Warm Cream design.
- Activity Logs render timestamp, level, category, and message columns, with
  log details available as a tooltip.
- Dashboard polling stops when navigating away from the dashboard.

### Fixed

- Project, assembly, informational, displayed, and package versions now target
  `1.2.0-beta`; release packaging validates the matching `v1.2.0-beta` tag.
- The Activity Logs search watermark is localized.

## [1.1.0-beta] - 2026-11-30

### Changed

- Complete visual redesign built on a Premium Warm Cream design system: warm
  ivory, cream, beige, and taupe surfaces, muted sage accents, soft rounded
  corners, layered shadows, and calm low-contrast typography.
- Every page (Dashboard, System Cleaner, Optimizations, System Tools, Activity
  Logs) and the main window were rebuilt on the shared design system. Commands,
  bindings, view models, services, and optimization behavior are unchanged.
- Startup now shows the existing logo on a splash that crossfades into the main
  window, with animated page transitions and a matching shutdown sequence.
- Branding and assembly metadata now report NEXUS Optimizer V1.1 Beta
  (`1.1.0-beta`); the sidebar and title bar read the version from metadata.

### Added

- `SmoothProgressBar`, a soft animated progress control used by the dashboard.
- `AppInfo`, a single source for the display version and beta badge.
- `logo.png` is embedded as a resource and shown unchanged in the shell.

## [1.1.0] - 2026-11-30

### Changed

- Theme and user interface redesigned to Premium Warm Cream color scheme.
- Fixed DispatcherTimer overlap in Dashboard view model that could cause concurrent refresh operations.
- Fixed IsRunning not being reset when optimization elevation path is taken, preventing command CanExecute from being permanently blocked.

## [1.0.0] - 2026-11-28

First stable release: a self-contained, single-file `win-x64` build for
Windows 10 and Windows 11, validated by 31 automated tests.

### Added

- Release packaging script (`scripts/publish.ps1`) that builds, tests,
  publishes, creates a ZIP, and writes a SHA256 checksum.
- GitHub Actions workflows for CI builds and tag-driven release packaging.
- Repository documentation, screenshots, issue and pull request templates,
  security policy, and code of conduct.
- Explicit assembly metadata (`AssemblyVersion`, `FileVersion`,
  `InformationalVersion`) for the 1.0.0 release.

### Changed

- The dashboard version now comes from assembly metadata instead of a
  hardcoded string, so the UI cannot drift from the build.
- Windows 11 is shown as "Windows 11" even though the registry product name
  still reports "Windows 10".
- Storage Sense is now "Open Storage Sense Settings", documented as opening
  Settings rather than running cleanup, and marked non-destructive.

### Fixed

- Thumbnail Cache cleanup now deletes only the files matched by the scan
  pattern instead of every file in the Explorer cache folder.
- The cleaner refuses to traverse a reparse-point root, so a junction cannot
  redirect cleanup into personal or system folders.
- The elevated helper only writes its result to a validated, newly created
  file in the current user's temp directory.
- Corrected Disk Cleanup and Storage Sense descriptions to match their actual
  behavior.

Earlier milestone records (P0–P2) are kept below for project history.

## P2 — Engineering and release readiness

### Added

- Solution file containing the application and an xUnit test project.
- 21 automated tests for cleaner safety, models, optimization state, logging,
  dependency injection, navigation, and DI validation failures.
- Central composition root: `ServiceRegistration.AddNexusOptimizer()`.
- Global UI, AppDomain, and unobserved-task exception handlers.
- Guarded startup path with a startup error dialog and non-zero exit code.
- `README.md`, MIT `LICENSE`, `.gitignore`, and `.editorconfig`.

### Changed

- Services and view models now use constructor injection.
- `MainWindow` receives its `MainViewModel` from the DI container.
- Relay commands consolidated into `Core/Helpers/RelayCommand.cs`.
- Logging is deadlock-safe, serializes file writes, and exposes `LogException`.
- Dashboard refresh, optimization execution, system tools, and async commands
  now log handled failures.
- Solution and direct builds share `bin\Release` via
  `AppendPlatformToOutputPath=false`.
- Removed the unused `CommunityToolkit.Mvvm` package and a dead monitor field.

## P1 — Core features

### Added

- System Cleaner with user temp, Windows temp, thumbnail cache, and Recycle Bin
  categories, safe-path protection, and explicit Recycle Bin confirmation.
- Optimizations page with documented actions, side effects, and reversal notes.
- System Tools shortcuts and SFC/DISM health checks.
- In-app activity log mirrored to a dated local log file.
- UAC elevation flow that reports elevated action results to the main window.

### Changed

- Cleaner and optimization status, selection totals, and result badges surfaced
  consistently in the UI.
- Locked or inaccessible files are skipped and reported instead of aborting.

## P0 — Application foundation

### Added

- WPF / .NET 8 application shell with custom title bar and sidebar navigation.
- Dashboard with live CPU, RAM, and disk monitoring plus hardware, Windows,
  uptime, and architecture details.
- Dark theme, shared styles, converters, and MVVM view-model structure.
- Local-only logging with no telemetry.
