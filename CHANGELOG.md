# Changelog

All notable changes to NEXUS Optimizer are documented here.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Fixed

- Thumbnail Cache cleanup now deletes only the files matched by the scan
  pattern instead of every file in the Explorer cache folder.
- The cleaner refuses to traverse a reparse-point root, so a junction cannot
  redirect cleanup into personal or system folders.
- The elevated helper only writes its result to a validated, newly created
  file in the current user's temp directory.
- Corrected Disk Cleanup and Storage Sense descriptions to match their actual
  behavior; Storage Sense now opens Settings instead of claiming to run cleanup.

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
