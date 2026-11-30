// NEXUS Optimizer - Optimization service tests
// MIT License

using NexusOptimizer.Core.Models;
using NexusOptimizer.Optimizations;
using System.Reflection;

namespace NexusOptimizer.Tests;

public sealed class OptimizationServiceTests
{
    private static readonly MethodInfo RunCommandAsyncMethod = typeof(OptimizationService)
        .GetMethod("RunCommandAsync", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("OptimizationService.RunCommandAsync was not found.");

    [Fact]
    public void GetAvailableOptimizations_ReturnsDocumentedUniqueActions()
    {
        var actions = new OptimizationService().GetAvailableOptimizations();

        Assert.Equal(6, actions.Count);
        Assert.Equal(actions.Count, actions.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count());

        foreach (var action in actions)
        {
            Assert.False(string.IsNullOrWhiteSpace(action.Id));
            Assert.False(string.IsNullOrWhiteSpace(action.Name));
            Assert.False(string.IsNullOrWhiteSpace(action.Description));
            Assert.False(string.IsNullOrWhiteSpace(action.WhatItDoes));
            Assert.False(string.IsNullOrWhiteSpace(action.WhatItChanges));
            Assert.False(string.IsNullOrWhiteSpace(action.SideEffects));
            Assert.False(string.IsNullOrWhiteSpace(action.HowToReverse));
        }
    }

    [Fact]
    public void ActionDescriptions_MatchImplementedCommands()
    {
        var actions = new OptimizationService().GetAvailableOptimizations();

        var diskCleanup = Assert.Single(actions, a => a.Id == "disk-cleanup");
        Assert.Contains("cleanmgr.exe", diskCleanup.WhatItDoes);
        Assert.DoesNotContain("/sagerun", diskCleanup.WhatItDoes);

        var storageSense = Assert.Single(actions, a => a.Id == "storage-sense");
        Assert.Contains("ms-settings:storagesense", storageSense.WhatItDoes);
        Assert.Contains("settings", storageSense.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownAction_EndsInFailedState()
    {
        var service = new OptimizationService();
        var action = new OptimizationAction { Name = "Nonexistent Test Action" };
        var statusTrail = new List<string>();

        action.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OptimizationAction.Status))
                statusTrail.Add(action.Status.ToString());
        };

        var result = await service.ExecuteAsync(action);

        Assert.False(result);
        Assert.Equal(OptimizationStatus.Failed, action.Status);
        Assert.False(string.IsNullOrWhiteSpace(action.StatusMessage));
        Assert.Equal(["Running", "Failed"], statusTrail);
    }

    [Fact]
    public async Task RunCommandAsync_DrainsLargeStdoutWithoutDeadlock()
    {
        var line = new string('x', 120);
        var args = $"/c \"for /L %i in (1,1,2000) do @echo {line}\"";

        var task = (Task<bool>)RunCommandAsyncMethod.Invoke(null, new object?[] { "cmd.exe", args })!;
        var completed = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(30)));

        Assert.Same(task, completed);
        Assert.True(await task);
    }
}
