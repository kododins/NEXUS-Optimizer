using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace NexusOptimizer.UI.Services;

public static class ThemedMessageDialog
{
    public static MessageBoxResult Show(
        string message,
        string title,
        MessageBoxButton buttons,
        MessageBoxImage image)
    {
        if (buttons is not (MessageBoxButton.OK or MessageBoxButton.YesNo))
            throw new ArgumentOutOfRangeException(nameof(buttons), "Only OK and Yes/No dialogs are supported.");

        var application = Application.Current
            ?? throw new InvalidOperationException("The themed dialog requires a running WPF application.");
        var owner = application.MainWindow is { IsVisible: true } mainWindow ? mainWindow : null;
        var warning = image == MessageBoxImage.Warning;
        var error = image is MessageBoxImage.Error or MessageBoxImage.Hand or MessageBoxImage.Stop;
        var accentResource = error ? "ErrorBrush" : warning ? "WarningBrush" : "InfoBrush";
        var surfaceResource = error ? "SurfaceRose" : warning ? "SurfaceSand" : "SurfaceSage";

        var dialog = new Window
        {
            Title = title,
            Width = 480,
            MinWidth = 360,
            MaxWidth = 560,
            SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            WindowStartupLocation = owner is null
                ? WindowStartupLocation.CenterScreen
                : WindowStartupLocation.CenterOwner,
            Owner = owner
        };

        var frame = new Border
        {
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(22)
        };
        frame.SetResourceReference(Border.BackgroundProperty, "DialogGradient");
        frame.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        frame.SetResourceReference(Border.EffectProperty, "WindowShadow");

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 14)
        };
        var badge = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(11),
            Margin = new Thickness(0, 0, 11, 0),
            Child = new TextBlock
            {
                Text = error ? "×" : warning ? "!" : "i",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        badge.SetResourceReference(Border.BackgroundProperty, surfaceResource);
        ((TextBlock)badge.Child).SetResourceReference(TextBlock.ForegroundProperty, accentResource);
        header.Children.Add(badge);

        var heading = new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        header.Children.Add(heading);
        Grid.SetRow(header, 0);
        layout.Children.Add(header);

        var body = new TextBlock
        {
            Text = message,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 20)
        };
        body.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        Grid.SetRow(body, 1);
        layout.Children.Add(body);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var acceptButton = CreateButton(
            application,
            GetLocalizedText(
                application,
                buttons == MessageBoxButton.OK ? "Dialog.Button.OK" : "Dialog.Button.Yes",
                buttons == MessageBoxButton.OK ? "OK" : "Yes"),
            "PrimaryButton");
        acceptButton.IsDefault = true;
        acceptButton.Click += (_, _) => dialog.DialogResult = true;
        actions.Children.Add(acceptButton);

        if (buttons == MessageBoxButton.YesNo)
        {
            var rejectButton = CreateButton(
                application,
                GetLocalizedText(application, "Dialog.Button.No", "No"),
                "SecondaryButton");
            rejectButton.Margin = new Thickness(10, 0, 0, 0);
            rejectButton.IsCancel = true;
            rejectButton.Click += (_, _) => dialog.DialogResult = false;
            actions.Children.Add(rejectButton);
        }

        Grid.SetRow(actions, 2);
        layout.Children.Add(actions);
        frame.Child = layout;
        dialog.Content = frame;
        dialog.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape)
            {
                dialog.DialogResult = false;
                args.Handled = true;
            }
        };

        var result = dialog.ShowDialog() == true;
        if (buttons == MessageBoxButton.YesNo)
            return result ? MessageBoxResult.Yes : MessageBoxResult.No;
        return result ? MessageBoxResult.OK : MessageBoxResult.Cancel;
    }

    private static Button CreateButton(Application application, string content, string styleKey)
    {
        if (application.TryFindResource(styleKey) is not Style style)
            throw new InvalidOperationException($"The application resource '{styleKey}' is missing.");

        return new Button
        {
            Content = content,
            Style = style,
            MinWidth = 84,
            Padding = new Thickness(16, 9, 16, 9)
        };
    }

    private static string GetLocalizedText(Application application, string key, string fallback) =>
        application.TryFindResource(key) as string ?? fallback;
}
