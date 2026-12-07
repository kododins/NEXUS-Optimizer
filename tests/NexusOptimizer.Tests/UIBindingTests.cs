using System.IO;
using System.Xml.Linq;

namespace NexusOptimizer.Tests;

public sealed class UIBindingTests
{
    private static readonly XNamespace Presentation =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void Cleaner_ErrorCountBinding_IsOneWay()
    {
        var document = XDocument.Load(
            FindRepositoryFile(Path.Combine("src", "UI", "Views", "CleanerView.xaml")));

        var errorCountRun = Assert.Single(
            document.Descendants(Presentation + "Run"),
            run => ((string?)run.Attribute("Text"))?.Contains("CleaningErrors.Count") == true);

        Assert.Equal("{Binding CleaningErrors.Count, Mode=OneWay}", (string?)errorCountRun.Attribute("Text"));
    }

    [Fact]
    public void Settings_ComboBoxesRenderDisplayNamesAndKeepTwoWaySelection()
    {
        var document = XDocument.Load(
            FindRepositoryFile(Path.Combine("src", "UI", "Views", "SettingsView.xaml")));
        var comboBoxes = document.Descendants(Presentation + "ComboBox").ToList();

        Assert.Equal(2, comboBoxes.Count);

        foreach (var comboBox in comboBoxes)
        {
            Assert.EndsWith(", Mode=TwoWay}", (string)comboBox.Attribute("SelectedItem")!);
            Assert.Contains(
                comboBox.Descendants(Presentation + "TextBlock"),
                textBlock => (string?)textBlock.Attribute("Text") == "{Binding DisplayName}");
        }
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
