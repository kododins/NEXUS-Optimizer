# Security Policy

## Supported versions

| Version | Supported |
|---------|-----------|
| 1.x     | Yes       |

## Reporting a vulnerability

Please do not publish vulnerability details, proof-of-concept code, or
exploitation steps in a public issue.

Check the repository's **Security** tab for **Report a vulnerability**. Use
GitHub's private vulnerability reporting feature if that option is available
to you; its availability is controlled by repository settings and is not
assumed here. If private reporting is unavailable, contact the maintainers
through a private channel listed on the repository profile. If no private
channel is listed, open a minimal public issue asking for a private reporting
contact without including sensitive details.

Include, when safe to do so:

- A description of the issue and its impact.
- Steps to reproduce or a minimal proof of concept.
- The NEXUS Optimizer version and Windows version.
- Relevant log excerpts with personal paths and usernames removed.

There is no published response-time guarantee. Please allow maintainers time
to assess a report and coordinate a fix before public disclosure.

## Scope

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

The currently published prerelease includes a SHA256 checksum asset. Verify
the downloaded archive before running it:

- [V1.2.0-beta release page](https://github.com/kododins/NEXUS-Optimizer/releases/tag/v1.2.0-beta)
- [V1.2.0-beta ZIP checksum](https://github.com/kododins/NEXUS-Optimizer/releases/download/v1.2.0-beta/NexusOptimizer-v1.2.0-beta-win-x64.zip.sha256)

For PowerShell verification steps, see the [installation guide](docs/INSTALLATION.md).

## Privacy

Application logs and settings are stored locally. The app does not send logs
or user data to a remote logging service.
