# Troubleshooting

## The application does not start

- Confirm that you extracted the ZIP and are running `NexusOptimizer.exe` from
  the extracted folder.
- The published archive targets Windows x64. Check the release requirements
  before running it on another platform.
- Verify the ZIP using the accompanying SHA256 asset. If the hashes do not
  match, do not run the file; download the ZIP and checksum again from the
  [official V1.2.0-beta release](https://github.com/kododins/NEXUS-Optimizer/releases/tag/v1.2.0-beta).
- If startup still fails, record the Windows version and any displayed
  message. Do not include usernames, private paths, or unredacted logs in a
  public report.

## Windows SmartScreen shows a warning

The release executable is unsigned, so SmartScreen may not be able to identify
its publisher. This warning is not a checksum result. Verify the ZIP against
the checksum from the official release page first. Do not disable SmartScreen
globally; only proceed with a verified download if you trust the source.

## An action requires permission

Some Windows optimizations and System Tools require Administrator permission.
Approve the UAC prompt only if you intend to run that action. Declining the
prompt cancels the elevated operation. Ordinary monitoring and settings do not
require launching the whole app as Administrator.

## Cleaner leaves files behind

Files in use or inaccessible to the current account may be skipped. Close
applications that may be using temporary files, run a new scan, and review the
Cleaner page's status or error details. The cleaner protects personal and
system locations; do not bypass those checks by changing permissions or
linking protected paths.

Scanning is read-only. Before choosing **Clean Selected Files**, review the
selected categories; results may be selected by default. Selecting the Recycle
Bin requires an additional confirmation.

## Memory readings or cleanup do not have the expected effect

- Windows cached-memory counters may be unavailable on some systems. The app
  reports when those readings cannot be obtained.
- Memory usage changes as Windows and applications allocate or release pages;
  readings are not a promise of available memory.
- Manual working-set trimming asks Windows to trim only NEXUS Optimizer's own
  working set. It cannot clean other applications or the system cache and does
  not guarantee a lasting increase in available RAM.
- Automatic alerts are opt-in. They only notify and never clean memory or
  terminate processes.

## Theme or language does not persist

Theme and language changes apply immediately and are saved in the current
user's local settings file:

```text
%LOCALAPPDATA%\NexusOptimizer\memory-monitoring.json
```

Confirm that the Windows account can write to its Local AppData folder and
check the status text in Settings. Restart the app once to confirm the saved
selection is loaded. If the issue continues, include the app version and
Windows version in a report, but do not attach the settings file publicly.

## Find application logs

Open **Activity Logs** in the app, or browse to:

```text
%LOCALAPPDATA%\NexusOptimizer\Logs
```

Logs are local. Redact usernames, personal paths, and other identifying
details before sharing excerpts.
