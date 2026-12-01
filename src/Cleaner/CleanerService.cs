// NEXUS Optimizer - Cleaner Service
// MIT License
// Safety rules: never deletes personal docs, downloads, or system-critical files.

using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using System.IO;
using System.Runtime.InteropServices;
using LogLevel = NexusOptimizer.Core.Models.LogLevel;

namespace NexusOptimizer.Cleaner;

/// <summary>
/// Scans and cleans temporary files safely.
/// Protected paths are never touched. Locked files are skipped.
/// </summary>
public sealed class CleanerService
{
    // Absolute paths that must never be touched
    private static readonly HashSet<string> _protectedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads",
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.System),
        Environment.GetFolderPath(Environment.SpecialFolder.SystemX86),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
    };

    // Sub-paths of protected directories that are explicitly allowed (junk-only).
    private static readonly string[] _allowedPaths =
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")
    };

    private readonly LoggingService _log;

    public CleanerService(LoggingService? log = null)
    {
        _log = log ?? LoggingService.Instance;
    }

    /// <summary>Scans all temporary file categories and returns size estimates.</summary>
    public async Task<List<CleanerItem>> ScanAsync(IProgress<string>? progress = null)
    {
        var results = new List<CleanerItem>();

        await Task.Run(() =>
        {
            progress?.Report("Scanning user temporary files...");
            results.Add(ScanDirectory(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "\\Temp",
                "User Temp Files",
                "Temporary files created by applications in your user profile.",
                CleanerItemType.UserTemp));

            progress?.Report("Scanning Windows temporary files...");
            results.Add(ScanDirectory(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"),
                "Windows Temp Files",
                "Temporary files created by Windows and system processes.",
                CleanerItemType.WindowsTemp));

            progress?.Report("Scanning thumbnail cache...");
            results.Add(ScanDirectory(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) +
                    "\\Microsoft\\Windows\\Explorer",
                "Thumbnail Cache",
                "Cached thumbnail images for the Windows file explorer.",
                CleanerItemType.ThumbnailCache,
                pattern: "thumbcache_*.db"));

            progress?.Report("Checking Recycle Bin...");
            results.Add(GetRecycleBinInfo());
        });

        return results.Where(r => r.FileCount > 0 || r.ItemType == CleanerItemType.RecycleBin).ToList();
    }

    private CleanerItem ScanDirectory(
        string path,
        string category,
        string description,
        CleanerItemType type,
        string pattern = "*")
    {
        var item = new CleanerItem
        {
            Category = category,
            Description = description,
            Path = path,
            ItemType = type,
            IsSafeToDelete = true,
            FilePattern = pattern
        };

        if (!Directory.Exists(path) || IsProtected(path))
            return item;

        try
        {
            foreach (var file in EnumerateFilesSafe(path, pattern))
            {
                try
                {
                    var fi = new FileInfo(file);
                    if (fi.Exists && !IsProtected(fi.DirectoryName ?? ""))
                    {
                        item.SizeBytes += fi.Length;
                        item.FileCount++;
                    }
                }
                catch { /* Skip locked/inaccessible */ }
            }
        }
        catch { /* Skip inaccessible directories */ }

        return item;
    }

    private static CleanerItem GetRecycleBinInfo()
    {
        var item = new CleanerItem
        {
            Category = "Recycle Bin",
            Description = "Files deleted but still occupying disk space in the Recycle Bin.",
            Path = "Shell:RecycleBinFolder",
            ItemType = CleanerItemType.RecycleBin,
            IsSafeToDelete = true
        };

        var (size, count) = QueryRecycleBin();
        item.SizeBytes = size;
        item.FileCount = count;
        return item;
    }

    // ── Windows Shell API (Recycle Bin) ───────────────────────────────────
    [StructLayout(LayoutKind.Sequential)]
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    private const uint SHERB_NOCONFIRMATION = 0x00000001;
    private const uint SHERB_NOPROGRESSUI  = 0x00000002;
    private const uint SHERB_NOSOUND       = 0x00000004;

    /// <summary>Returns total Recycle Bin size and item count for all ready fixed drives.</summary>
    private static (long size, int items) QueryRecycleBin()
    {
        long size = 0;
        int items = 0;
        bool queried = false;

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;

                var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
                if (SHQueryRecycleBin(drive.RootDirectory.FullName, ref info) == 0)
                {
                    size += info.i64Size;
                    items += (int)info.i64NumItems;
                    queried = true;
                }
            }
            catch { /* Unreadable drive — skip */ }
        }

        if (!queried)
        {
            // Read-only fallback if the Shell API is unavailable.
            try
            {
                var recyclePath = Path.Combine(
                    Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\", "$Recycle.Bin");
                if (Directory.Exists(recyclePath))
                {
                    foreach (var f in EnumerateFilesSafe(recyclePath, "*"))
                    {
                        try { size += new FileInfo(f).Length; items++; }
                        catch { }
                    }
                }
            }
            catch { }
        }

        return (size, items);
    }

    /// <summary>Deletes files for the selected cleaner items. Returns bytes freed.</summary>
    public async Task<(long bytesFreed, int filesDeleted, List<string> errors)> CleanAsync(
        IEnumerable<CleanerItem> items,
        IProgress<string>? progress = null)
    {
        long bytesFreed = 0;
        int filesDeleted = 0;
        var errors = new List<string>();

        await Task.Run(() =>
        {
            foreach (var item in items.Where(i => i.IsSelected && i.IsSafeToDelete))
            {
                progress?.Report($"Cleaning: {item.Category}...");

                if (item.ItemType == CleanerItemType.RecycleBin)
                {
                    EmptyRecycleBin(ref bytesFreed, ref filesDeleted, errors);
                    continue;
                }

                if (!Directory.Exists(item.Path) || IsProtected(item.Path))
                    continue;

                CleanDirectory(item.Path, item.FilePattern, ref bytesFreed, ref filesDeleted, errors);
            }
        });

        _log.Log(LogLevel.Success, "Cleaner",
            $"Cleaned {filesDeleted:N0} files, freed {FormatBytes(bytesFreed)}.",
            errors.Count > 0 ? $"{errors.Count} errors skipped." : null);

        return (bytesFreed, filesDeleted, errors);
    }

    private void CleanDirectory(
        string path,
        string pattern,
        ref long bytesFreed,
        ref int filesDeleted,
        List<string> errors)
    {
        try
        {
            foreach (var file in EnumerateFilesSafe(path, pattern))
            {
                if (IsProtected(Path.GetDirectoryName(file) ?? ""))
                    continue;
                try
                {
                    var fi = new FileInfo(file);
                    long size = fi.Length;
                    fi.Delete();
                    bytesFreed += size;
                    filesDeleted++;
                }
                catch (Exception ex)
                {
                    // Thumbnail cache DBs are frequently locked by Explorer. Skipping them
                    // must never abort the rest of the category or surface as an error.
                    if (IsThumbnailCacheFile(file))
                        continue;

                    errors.Add($"Skip: {file} ({ex.Message})");
                }
            }
        }
        catch (Exception ex)
        {
            errors.Add($"Skip dir: {path} ({ex.Message})");
        }
    }

    private void EmptyRecycleBin(ref long bytesFreed, ref int filesDeleted, List<string> errors)
    {
        // Measure before emptying so reported savings reflect reality.
        var (sizeBefore, itemsBefore) = QueryRecycleBin();

        // Nothing to do: skip the Shell call entirely. Calling SHEmptyRecycleBin on an
        // already-empty bin can return 0x8000FFFF (E_UNEXPECTED) on some systems.
        if (itemsBefore == 0 && sizeBefore == 0)
            return;

        // User confirmation is handled at the UI layer.
        int hr = SHEmptyRecycleBin(
            IntPtr.Zero,
            null, // all drives
            SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);

        if (hr >= 0) // S_OK, or S_FALSE when already empty
        {
            bytesFreed += sizeBefore;
            filesDeleted += itemsBefore;
        }
        else if (unchecked((uint)hr) == 0x8000FFFF)
        {
            // E_UNEXPECTED: bin reported empty / per-drive locked; nothing to reclaim.
            // Treat as a benign no-op instead of surfacing an error to the user.
        }
        else
        {
            errors.Add($"Recycle Bin: Shell API returned 0x{hr:X8}.");
        }
    }

    /// <summary>
    /// Recursively enumerates files without letting one unreadable folder abort the walk.
    /// Reparse points (junctions/symlinks) are skipped to avoid loops and double-counting.
    /// </summary>
    private static IEnumerable<string> EnumerateFilesSafe(string root, string pattern)
    {
        // Never traverse a reparse-point root: a junction could redirect a temp
        // path into personal or system folders.
        if (IsReparsePoint(root))
            yield break;

        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var dir = pending.Pop();

            string[] files;
            try { files = Directory.GetFiles(dir, pattern); }
            catch { files = []; }

            foreach (var file in files)
                yield return file;

            string[] subdirs;
            try { subdirs = Directory.GetDirectories(dir); }
            catch { subdirs = []; }

            foreach (var sub in subdirs)
            {
                if (IsReparsePoint(sub))
                    continue; // Do not follow junctions/symlinks

                pending.Push(sub);
            }
        }
    }

    /// <summary>Treats unreadable paths as reparse points so they are never followed.</summary>
    private static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return true;
        }
    }

    private static bool IsProtected(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return true;

        string normalized;
        try
        {
            normalized = Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return true; // Unparseable paths are never touched
        }

        // Explicitly allowed junk locations win over broad protected roots (e.g. C:\Windows\Temp).
        foreach (var allowed in _allowedPaths)
        {
            if (!string.IsNullOrEmpty(allowed) && IsSameOrUnder(normalized, allowed))
                return false;
        }

        foreach (var p in _protectedPaths)
        {
            if (!string.IsNullOrEmpty(p) && IsSameOrUnder(normalized, p))
                return true;
        }
        return false;
    }

    /// <summary>True when <paramref name="path"/> equals the root or lives inside it.</summary>
    private static bool IsSameOrUnder(string path, string root)
    {
        var r = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (r.Length == 0) return false;
        return path.Equals(r, StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsThumbnailCacheFile(string path)
    {
        try
        {
            var name = Path.GetFileName(path);
            return name.StartsWith("thumbcache_", StringComparison.OrdinalIgnoreCase) &&
                   name.EndsWith(".db", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static string FormatBytes(long bytes)
    {
        const double mb = 1024.0 * 1024;
        const double gb = 1024.0 * 1024 * 1024;
        return bytes >= (long)gb ? $"{bytes / gb:F2} GB"
             : bytes >= (long)mb ? $"{bytes / mb:F1} MB"
             : $"{bytes / 1024.0:F0} KB";
    }
}
