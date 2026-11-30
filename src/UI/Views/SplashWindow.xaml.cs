// NEXUS Optimizer - Startup splash window
// MIT License

using NexusOptimizer.Core;
using System.Windows;
using System.Windows.Media.Animation;

namespace NexusOptimizer.UI.Views;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
        VersionText.Text = AppInfo.VersionBadge;
    }

    /// <summary>Plays the logo reveal while the application services are prepared.</summary>
    public async Task PlayIntroAsync()
    {
        await WaitForLoadedAsync();
        if (!SystemParameters.ClientAreaAnimation)
        {
            // Reduced-motion path: show the final state immediately.
            LogoGroup.Opacity = 1;
            ProgressScale.ScaleX = 1;
            return;
        }

        BeginStoryboard("IntroStoryboard");
        await Task.Delay(850);
    }

    /// <summary>Fades the splash away as the main window arrives.</summary>
    public async Task PlayExitAsync()
    {
        if (!SystemParameters.ClientAreaAnimation)
            return;

        BeginStoryboard("ExitStoryboard");
        await Task.Delay(340);
    }

    private void BeginStoryboard(string key)
    {
        if (FindResource(key) is Storyboard storyboard)
        {
            // Clone so the same storyboard can be replayed safely.
            var instance = storyboard.Clone();
            instance.Begin(this, isControllable: true);
        }
    }

    private Task WaitForLoadedAsync()
    {
        if (IsLoaded)
            return Task.CompletedTask;

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RoutedEventHandler? handler = null;
        handler = (_, _) =>
        {
            Loaded -= handler;
            completion.TrySetResult();
        };
        Loaded += handler;

        // Defensive fallback so startup can never hang on a missed event.
        _ = Task.Delay(1200).ContinueWith(_ => completion.TrySetResult(),
            TaskScheduler.Default);

        return completion.Task;
    }
}
