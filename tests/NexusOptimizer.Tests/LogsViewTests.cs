// NEXUS Optimizer - Logs view binding tests
// MIT License

using System.IO;
using System.Xml.Linq;

namespace NexusOptimizer.Tests;

public sealed class LogsViewTests
{
    private static readonly XNamespace Presentation =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void LogsView_UsesGridViewContainerSoColumnsRender()
    {
        var document = XDocument.Load(
            FindRepositoryFile(Path.Combine("src", "UI", "Views", "LogsView.xaml")));

        var listView = Assert.Single(document.Descendants(Presentation + "ListView"));
        var containerStyle = (string?)listView.Attribute("ItemContainerStyle") ?? string.Empty;

        // A plain ContentPresenter container would fall back to ToString() and
        // display "NexusOptimizer.Core.Models.LogEntry".
        Assert.Contains("NexusGridViewItem", containerStyle);
        Assert.DoesNotContain("NexusListViewItem", containerStyle);
    }

    [Fact]
    public void LogsView_BindsEntryFieldsInsteadOfWholeObject()
    {
        var document = XDocument.Load(
            FindRepositoryFile(Path.Combine("src", "UI", "Views", "LogsView.xaml")));

        var bindings = document.Descendants()
            .SelectMany(e => e.Attributes())
            .Select(a => a.Value)
            .Where(v => v.StartsWith("{Binding", StringComparison.Ordinal))
            .ToList();

        Assert.Contains(bindings, b => b.Contains("TimestampDisplay"));
        Assert.Contains(bindings, b => b.Contains("LevelDisplay"));
        Assert.Contains(bindings, b => b.Contains("Category"));
        Assert.Contains(bindings, b => b.Contains("Message"));
        Assert.DoesNotContain("{Binding}", bindings);
    }

    private static string FindRepositoryFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate))
                return candidate;

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not locate '{relativePath}' from the test output.");
    }
}
