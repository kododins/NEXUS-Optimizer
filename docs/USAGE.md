# Usage

NEXUS Optimizer exposes Windows information and user-controlled maintenance
actions. Review each action before running it; some operations can permanently
delete files or change Windows settings.

## Dashboard

The Dashboard refreshes CPU, RAM, and disk readings and shows hardware,
Windows, and uptime information. These are readings for the current computer.

## System Cleaner

1. Choose **Scan for Junk Files**. Scanning reports estimates for user
   temporary files, Windows temporary files, thumbnail cache files, and the
   Recycle Bin; it does not delete files.
2. Review the categories and sizes. Scan results may be selected by default.
   Uncheck categories you want to keep, or choose **Select None** before
   selecting only the categories you intend to clean.
3. Choose **Clean Selected Files** only after reviewing the selection.

The cleaner protects personal folders (including Documents, Downloads,
Pictures, Music, Videos, and Desktop), Windows system locations, and Program
Files locations. It does not intentionally follow junctions or symbolic
links. Locked or inaccessible files may be skipped and cleanup errors are
shown in the page. If the Recycle Bin is selected, the app asks for an
additional confirmation before emptying it.

## Optimizations

Select an action to review its description, what it changes, side effects, and
reversal guidance before choosing **Run Optimization**. Available actions
include:

- Flush the Windows DNS resolver cache.
- Switch to the High Performance or Balanced power plan.
- Open the built-in Windows Disk Cleanup utility.
- Open Storage Sense settings; the app does not start Storage Sense cleanup
  automatically.
- Trigger Windows scheduled maintenance.

Some actions require Administrator permission and use UAC. Follow the
action-specific reversal guidance shown in the app. Windows Disk Cleanup and
Storage Sense may delete files only after you choose the relevant options in
those Windows interfaces.

## System Tools

System Tools opens built-in Windows utilities or settings such as Task Manager,
Device Manager, Disk Cleanup, Windows Update, Network Settings, Event Viewer,
and Services. SFC and DISM checks run in a visible elevated command window and
require UAC approval.

## Memory Manager

Memory Manager shows live physical-memory usage, total/used/available RAM,
cached memory, recent readings, and a usage chart. Cached-memory counters can
be unavailable on some systems.

**Trim App Working Set** is a manual operation that asks Windows to trim only
the NEXUS Optimizer process's working set. The app asks for confirmation and
shows before/after measurements. It does not target other processes or the
system cache, and any increase in available RAM may not last.

Automatic memory alerts are disabled until you opt in. When enabled, choose a
monitoring interval and warning/critical thresholds. Alerts notify you when
thresholds are reached; they never clean memory or terminate processes.

## Themes and language

Open **Settings** to choose **Light**, **Dark**, or **System** theme and
**English** or **Türkçe** language. System follows the Windows app appearance
preference when available. Changes apply immediately without navigating away
or restarting the app.

Theme, language, and memory-monitoring preferences are stored locally in:

```text
%LOCALAPPDATA%\NexusOptimizer\memory-monitoring.json
```

## Activity Logs

Activity Logs displays recorded application actions and messages. Use its
filter to narrow the list, or open the local log folder from the page. Log
files are stored under:

```text
%LOCALAPPDATA%\NexusOptimizer\Logs
```

Review log entries before sharing them and remove personal paths or other
identifying information.
