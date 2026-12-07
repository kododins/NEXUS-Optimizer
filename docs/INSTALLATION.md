# Installation

The currently published download is **NEXUS Optimizer V1.2.0 Beta**, a
prerelease. V1.2.0 stable is the next public target, but it has not been
published. This guide intentionally links only to the existing beta release.

## Requirements

- Windows 10 or Windows 11, x64.
- No separate .NET runtime installation is required for the self-contained
  release ZIP.

## Download and verify

1. Open the [V1.2.0-beta release page](https://github.com/kododins/NEXUS-Optimizer/releases/tag/v1.2.0-beta).
2. Download both `NexusOptimizer-v1.2.0-beta-win-x64.zip` and its
   `NexusOptimizer-v1.2.0-beta-win-x64.zip.sha256` checksum asset.
3. Keep both files in the same folder and run this in PowerShell:

   ```powershell
   $zipPath = '.\NexusOptimizer-v1.2.0-beta-win-x64.zip'
   $checksumPath = "$zipPath.sha256"
   $checksumLine = (Get-Content -LiteralPath $checksumPath -Raw).Trim()
   $expectedHash = ($checksumLine -split '\s+')[0]
   $actualHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash

   if ($actualHash -ine $expectedHash) {
       throw 'SHA256 mismatch. Do not run this archive.'
   }
   'SHA256 verified.'
   ```

   The checksum asset contains the expected SHA256 hash and ZIP filename. If
   verification fails, delete the archive and download both release assets
   again.

## Extract and run

1. In File Explorer, right-click the ZIP and choose **Extract All**.
2. Open the extracted folder and run `NexusOptimizer.exe`.
3. Keep the extracted folder together; the release is distributed as a
   self-contained application package, not an installer.

The release executable is unsigned. Windows SmartScreen may show a warning
because Windows cannot verify a publisher signature. First verify the
downloaded ZIP against the published checksum. If you choose to proceed, use
**More info** and **Run anyway** only for the checksum-verified download from
the official release page. Do not disable SmartScreen globally.

Some individual Windows actions request Administrator permission through UAC.
The app does not need to be run as Administrator for ordinary viewing and
settings.

## Remove the application

There is no installer or uninstaller. Close NEXUS Optimizer, then delete the
folder where you extracted the ZIP.

Preferences and logs are stored under:

```text
%LOCALAPPDATA%\NexusOptimizer
```

To remove those local settings and logs as well, delete that folder after
closing the app. This also removes the saved theme, language, and memory-alert
preferences. Keep or copy the logs first if you may need them.
