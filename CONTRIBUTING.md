# Contributing to NEXUS Optimizer

Thanks for helping improve NEXUS Optimizer. This project is a Windows desktop
app built with WPF and .NET 8.

## Before you start

- Read the [README](README.md) and [safety principles](README.md#safety-principles).
- Open an issue before large changes so the approach can be discussed.
- Never include personal paths, usernames, tokens, or log files in commits,
  issues, or screenshots.

## Development setup

Requirements:

- Windows 10 or Windows 11, x64
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Git

```powershell
git clone https://github.com/kododins/NEXUS-Optimizer.git
cd NEXUS-Optimizer
dotnet restore NexusOptimizer.sln
dotnet build NexusOptimizer.sln -c Release
```

Run the app:

```powershell
dotnet run --project src\NexusOptimizer.csproj -c Release
```

## Tests

```powershell
dotnet test NexusOptimizer.sln -c Release
```

All tests must pass before a pull request is merged. Tests must not empty the
real Recycle Bin or modify personal files; use isolated temporary directories.

## Code guidelines

- Keep the existing MVVM structure and constructor injection.
- Register new services and view models in
  `src/Core/Composition/ServiceRegistration.cs`.
- Do not bypass the cleaner's protected-path checks or add silent destructive
  behavior.
- Keep actions transparent: document what changes, side effects, and reversal.
- Follow the existing C# style and `.editorconfig` settings.
- Avoid new dependencies unless they are clearly justified.
- Do not add telemetry, remote logging, or network calls for user data.

## Pull requests

- Keep changes focused and describe the user-visible effect.
- Include tests for service or model changes.
- Confirm `dotnet build NexusOptimizer.sln -c Release` reports 0 warnings and
  0 errors.
- Update `README.md` or `CHANGELOG.md` when behavior or setup changes.
- Do not commit build output, logs, publish artifacts, or local settings.

## Reporting bugs and requesting features

Use the GitHub issue templates. For security issues, follow
[SECURITY.md](SECURITY.md) instead of opening a public issue.
