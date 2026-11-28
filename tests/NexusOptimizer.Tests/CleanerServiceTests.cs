// NEXUS Optimizer - Cleaner service tests
// MIT License

using NexusOptimizer.Cleaner;
using NexusOptimizer.Core.Models;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace NexusOptimizer.Tests;

public sealed class CleanerServiceTests
{
    private static readonly MethodInfo IsProtectedMethod = typeof(CleanerService)
        .GetMethod("IsProtected", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("CleanerService.IsProtected was not found.");

    private static readonly MethodInfo QueryRecycleBinMethod = typeof(CleanerService)
        .GetMethod("QueryRecycleBin", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("CleanerService.QueryRecycleBin was not found.");

    private static bool IsProtected(string path) =>
        (bool)IsProtectedMethod.Invoke(null, new object?[] { path })!;

    private static CleanerItem Item(
        string path,
        bool selected = true,
        string pattern = "*",
        CleanerItemType type = CleanerItemType.UserTemp) => new()
    {
        Category = "Tests",
        Description = "Isolated test item",
        Path = path,
        ItemType = type,
        FilePattern = pattern,
        IsSafeToDelete = true,
        IsSelected = selected
    };

    private static string CreateTestDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "nexus-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    [Fact]
    public void ProtectedSystemAndPersonalPaths_AreRejected()
    {
        Assert.True(IsProtected(Environment.GetFolderPath(Environment.SpecialFolder.Windows)));
        Assert.True(IsProtected(Environment.GetFolderPath(Environment.SpecialFolder.System)));
        Assert.True(IsProtected(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
        Assert.True(IsProtected(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")));
    }

    [Fact]
    public void WindowsTemp_IsExplicitlyAllowed()
    {
        var windowsTemp = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");

        Assert.False(IsProtected(windowsTemp));
        Assert.False(IsProtected(Path.Combine(windowsTemp, "nested")));
        Assert.False(IsProtected(windowsTemp + "\\"));
        Assert.False(IsProtected(windowsTemp.ToLowerInvariant()));
    }

    [Fact]
    public void PrefixCollisions_AreNotTreatedAsProtectedRoots()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var windowsTemp = Path.Combine(windows, "Temp");

        Assert.True(IsProtected(windowsTemp + "Evil"));
        Assert.False(IsProtected(windows + "10"));
    }

    [Fact]
    public void EmptyPath_IsProtected()
    {
        Assert.True(IsProtected(string.Empty));
        Assert.True(IsProtected("   "));
    }

    [Fact]
    public async Task CleanAsync_DeletesSelectedFilesAndReportsTotals()
    {
        var directory = CreateTestDirectory();
        try
        {
            File.WriteAllBytes(Path.Combine(directory, "a.tmp"), new byte[100]);
            File.WriteAllBytes(Path.Combine(directory, "b.tmp"), new byte[200]);

            var (freed, deleted, errors) = await new CleanerService()
                .CleanAsync([Item(directory)]);

            Assert.Equal(300, freed);
            Assert.Equal(2, deleted);
            Assert.Empty(errors);
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    [Fact]
    public async Task CleanAsync_DoesNotTouchUnselectedItems()
    {
        var directory = CreateTestDirectory();
        try
        {
            var file = Path.Combine(directory, "keep.tmp");
            File.WriteAllBytes(file, new byte[50]);

            var (freed, deleted, errors) = await new CleanerService()
                .CleanAsync([Item(directory, selected: false)]);

            Assert.Equal(0, freed);
            Assert.Equal(0, deleted);
            Assert.Empty(errors);
            Assert.True(File.Exists(file));
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    [Fact]
    public async Task CleanAsync_SkipsLockedFileAndReportsIt()
    {
        var directory = CreateTestDirectory();
        try
        {
            File.WriteAllBytes(Path.Combine(directory, "keep.tmp"), new byte[100]);
            var locked = Path.Combine(directory, "locked.tmp");
            File.WriteAllBytes(locked, new byte[200]);

            using (var stream = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var (_, deleted, errors) = await new CleanerService()
                    .CleanAsync([Item(directory)]);

                Assert.Equal(1, deleted);
                var error = Assert.Single(errors);
                Assert.Contains("locked.tmp", error);
            }
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    [Fact]
    public async Task CleanAsync_ThumbnailCache_DeletesOnlyScannedPattern()
    {
        var directory = CreateTestDirectory();
        try
        {
            var thumbnail = Path.Combine(directory, "thumbcache_1.db");
            var icon = Path.Combine(directory, "iconcache_1.db");
            File.WriteAllBytes(thumbnail, new byte[100]);
            File.WriteAllBytes(icon, new byte[200]);

            var (freed, deleted, errors) = await new CleanerService()
                .CleanAsync([Item(directory, pattern: "thumbcache_*.db", type: CleanerItemType.ThumbnailCache)]);

            Assert.Equal(100, freed);
            Assert.Equal(1, deleted);
            Assert.Empty(errors);
            Assert.False(File.Exists(thumbnail));
            Assert.True(File.Exists(icon));
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    [Fact]
    public async Task CleanAsync_DoesNotFollowReparsePointRoot()
    {
        var target = CreateTestDirectory();
        var link = Path.Combine(Path.GetTempPath(), "nexus-link-" + Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllBytes(Path.Combine(target, "keep.tmp"), new byte[50]);
            Assert.True(TryCreateJunction(link, target), "Could not create test junction.");

            var (freed, deleted, errors) = await new CleanerService()
                .CleanAsync([Item(link)]);

            Assert.Equal(0, freed);
            Assert.Equal(0, deleted);
            Assert.Empty(errors);
            Assert.True(File.Exists(Path.Combine(target, "keep.tmp")));
        }
        finally
        {
            try { if (Directory.Exists(link)) Directory.Delete(link); } catch { }
            try { Directory.Delete(target, true); } catch { }
        }
    }

    private static bool TryCreateJunction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo(
            "cmd.exe",
            $"/c mklink /J \"{link}\" \"{target}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        });
        if (process is null) return false;

        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0;
    }

    [Fact]
    public async Task CleanAsync_SkipsProtectedPaths()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        var (freed, deleted, errors) = await new CleanerService()
            .CleanAsync([Item(windows)]);

        Assert.Equal(0, freed);
        Assert.Equal(0, deleted);
        Assert.Empty(errors);
    }

    [Fact]
    public void QueryRecycleBin_ReturnsNonNegativeValues()
    {
        var result = QueryRecycleBinMethod.Invoke(null, null)!;
        var (size, items) = ((long, int))result;

        Assert.True(size >= 0);
        Assert.True(items >= 0);
    }
}
