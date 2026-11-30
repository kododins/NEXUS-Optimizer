# Security Policy

## Supported versions

| Version | Supported |
|---------|-----------|
| 1.x     | Yes       |

## Reporting a vulnerability

Please do not report security vulnerabilities in public issues.

Use GitHub's private vulnerability reporting for this repository
(**Security → Report a vulnerability**). If that is unavailable, contact the
maintainers through a private channel listed on the repository profile.

Include:

- A description of the issue and its impact.
- Steps to reproduce, or a minimal proof of concept.
- The NEXUS Optimizer version and Windows version.
- Any relevant log excerpts with personal paths and usernames removed.

You can expect an acknowledgement within a reasonable timeframe and a status
update after the report has been reviewed. Please allow time for a fix before
public disclosure.

## Scope

NEXUS Optimizer runs locally, performs file cleanup and Windows configuration
changes, and requests Administrator rights only for actions that need them.

In scope:

- Protected-path bypasses or unintended file deletion.
- Privilege escalation or unsafe UAC helper behavior.
- Command injection or unsafe process launching.
- Exposure of local logs or personal data.
- Tampering with downloaded release artifacts.

Out of scope:

- Issues caused by unsupported Windows versions or modified builds.
- Expected effects of an optimization that the UI documents and the user
  explicitly confirms.
- Reports that require the user to run untrusted code with Administrator
  rights.

## Release integrity

Release archives are published with a SHA256 checksum. Verify the downloaded
archive before running it:

```powershell
Get-FileHash .\NexusOptimizer-v1.0.0-win-x64.zip -Algorithm SHA256
```

## Privacy

NEXUS Optimizer has no telemetry and makes no network requests for user data.
Logs are stored locally under `%LOCALAPPDATA%\NexusOptimizer\Logs`.
