// NEXUS Optimizer - Elevated helper result-path tests
// MIT License

using System.IO;
using System.Reflection;

namespace NexusOptimizer.Tests;

public sealed class ElevationSafetyTests
{
    private static readonly MethodInfo IsSafeResultPathMethod = typeof(NexusOptimizer.App)
        .GetMethod("IsSafeResultPath", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("App.IsSafeResultPath was not found.");

    private static readonly MethodInfo TryWriteResultAsyncMethod = typeof(NexusOptimizer.App)
        .GetMethod("TryWriteResultAsync", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("App.TryWriteResultAsync was not found.");

    private static bool IsSafeResultPath(string path) =>
        (bool)IsSafeResultPathMethod.Invoke(null, new object?[] { path })!;

    private static Task<bool> TryWriteResultAsync(string path, string payload) =>
        (Task<bool>)TryWriteResultAsyncMethod.Invoke(null, new object?[] { path, payload })!;

    private static string NewTempResultPath() =>
        Path.Combine(Path.GetTempPath(), $"nexus-elevated-{Guid.NewGuid():N}.txt");

    [Fact]
    public void ExpectedTempResultPath_IsAccepted()
    {
        Assert.True(IsSafeResultPath(NewTempResultPath()));
    }

    [Fact]
    public void PathOutsideTemp_IsRejected()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            $"nexus-elevated-{Guid.NewGuid():N}.txt");

        Assert.False(IsSafeResultPath(path));
    }

    [Fact]
    public void UnexpectedFileName_IsRejected()
    {
        var path = Path.Combine(Path.GetTempPath(), $"unexpected-{Guid.NewGuid():N}.txt");

        Assert.False(IsSafeResultPath(path));
    }

    [Fact]
    public void TraversalOutsideTemp_IsRejected()
    {
        var path = Path.Combine(Path.GetTempPath(), "..", $"nexus-elevated-{Guid.NewGuid():N}.txt");

        Assert.False(IsSafeResultPath(path));
    }

    [Fact]
    public void ExistingFile_IsRejected()
    {
        var path = NewTempResultPath();
        try
        {
            File.WriteAllText(path, "existing");
            Assert.False(IsSafeResultPath(path));
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public async Task UnsafeResultPath_IsNotWritten()
    {
        var path = Path.Combine(Path.GetTempPath(), $"unsafe-{Guid.NewGuid():N}.txt");

        Assert.False(await TryWriteResultAsync(path, "SUCCESS"));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SafeResultPath_WritesPayload()
    {
        var path = NewTempResultPath();
        try
        {
            Assert.True(await TryWriteResultAsync(path, "SUCCESS"));
            Assert.Equal("SUCCESS", await File.ReadAllTextAsync(path));
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }
}
