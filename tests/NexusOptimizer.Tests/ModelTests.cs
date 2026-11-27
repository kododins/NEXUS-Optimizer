// NEXUS Optimizer - Model tests
// MIT License

using NexusOptimizer.Core.Models;

namespace NexusOptimizer.Tests;

public sealed class ModelTests
{
    [Fact]
    public void CleanerItem_RaisesNotificationsAndSuppressesDuplicates()
    {
        var item = new CleanerItem();
        var events = new List<string?>();
        item.PropertyChanged += (_, e) => events.Add(e.PropertyName);

        item.SizeBytes = 123456;
        Assert.Contains(nameof(CleanerItem.SizeBytes), events);
        Assert.Contains(nameof(CleanerItem.SizeDisplay), events);

        events.Clear();
        item.FileCount = 3;
        Assert.Contains(nameof(CleanerItem.FileCount), events);
        Assert.Contains(nameof(CleanerItem.FileCountDisplay), events);

        events.Clear();
        item.IsSelected = false;
        Assert.Contains(nameof(CleanerItem.IsSelected), events);

        events.Clear();
        item.SizeBytes = 123456;
        Assert.Empty(events);
    }

    [Fact]
    public void OptimizationAction_RaisesNotifications()
    {
        var action = new OptimizationAction();
        var events = new List<string?>();
        action.PropertyChanged += (_, e) => events.Add(e.PropertyName);

        action.Status = OptimizationStatus.Running;
        Assert.Contains(nameof(OptimizationAction.Status), events);

        events.Clear();
        action.StatusMessage = "done";
        Assert.Contains(nameof(OptimizationAction.StatusMessage), events);

        events.Clear();
        action.IsAvailable = false;
        Assert.Contains(nameof(OptimizationAction.IsAvailable), events);
    }

    [Fact]
    public void LogEntry_FormatsDisplayValues()
    {
        var entry = new LogEntry
        {
            Level = LogLevel.Warning,
            Category = "Tests",
            Message = "message"
        };

        Assert.Equal("WARNING", entry.LevelDisplay);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$", entry.TimestampDisplay);
    }
}
