// NEXUS Optimizer - MainWindow code-behind
// MIT License

using NexusOptimizer.UI.ViewModels;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NexusOptimizer.UI.Views;

public partial class MainWindow : Window
{
    private MainViewModel? _viewModel;
    private bool _shutdownStarted;
    private bool _allowClose;
    private bool _introPlayed;

    public MainWindow()
    {
        InitializeComponent();

        DataContextChanged += MainWindow_DataContextChanged;
        StateChanged += MainWindow_StateChanged;
        SizeChanged += (_, _) => UpdateWindowClip();
        SourceInitialized += MainWindow_SourceInitialized;
    }

    // Keep a borderless window inside the monitor work area when maximized,
    // so the taskbar is never covered.
    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(WindowProc);
    }

    private static IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_GETMINMAXINFO = 0x0024;
        const int WM_NCHITTEST = 0x0084;

        if (msg == WM_GETMINMAXINFO)
        {
            try
            {
                var info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

                if (GetMonitorInfo(monitor, ref monitorInfo))
                {
                    info.ptMaxPosition.X = monitorInfo.rcWork.Left - monitorInfo.rcMonitor.Left;
                    info.ptMaxPosition.Y = monitorInfo.rcWork.Top - monitorInfo.rcMonitor.Top;
                    info.ptMaxSize.X = monitorInfo.rcWork.Right - monitorInfo.rcWork.Left;
                    info.ptMaxSize.Y = monitorInfo.rcWork.Bottom - monitorInfo.rcWork.Top;

                    Marshal.StructureToPtr(info, lParam, false);
                    handled = true;
                }
            }
            catch
            {
                // Never let monitor probing interfere with window handling.
            }

            return IntPtr.Zero;
        }

        if (msg == WM_NCHITTEST && !IsZoomed(hwnd))
        {
            // A transparent, borderless window has no OS resize frame, so the
            // transparent 14px margin and the rounded frame edge are mapped to
            // real resize zones here.
            int screenX = unchecked((short)(long)lParam);
            int screenY = unchecked((short)((long)lParam >> 16));

            if (GetWindowRect(hwnd, out var rect))
            {
                const int edge = 20;
                bool left = screenX < rect.Left + edge;
                bool right = screenX > rect.Right - edge;
                bool top = screenY < rect.Top + edge;
                bool bottom = screenY > rect.Bottom - edge;

                int hit = 0;
                if (top && left) hit = HTTOPLEFT;
                else if (top && right) hit = HTTOPRIGHT;
                else if (bottom && left) hit = HTBOTTOMLEFT;
                else if (bottom && right) hit = HTBOTTOMRIGHT;
                else if (left) hit = HTLEFT;
                else if (right) hit = HTRIGHT;
                else if (top) hit = HTTOP;
                else if (bottom) hit = HTBOTTOM;

                if (hit != 0)
                {
                    handled = true;
                    return (IntPtr)hit;
                }
            }
        }

        return IntPtr.Zero;
    }

    private const int MONITOR_DEFAULTTONEAREST = 2;
    private const int HTLEFT = 10;
    private const int HTRIGHT = 11;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int HTBOTTOM = 15;
    private const int HTBOTTOMLEFT = 16;
    private const int HTBOTTOMRIGHT = 17;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hwnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
    }

    /// <summary>Sets the window to its pre-reveal state before it is shown.</summary>
    public void PrepareIntro()
    {
        Opacity = 0;
        WindowRootScale.ScaleX = 0.985;
        WindowRootScale.ScaleY = 0.985;
    }

    /// <summary>Reveals the window with a soft fade and scale.</summary>
    public async Task PlayIntroAsync()
    {
        if (_introPlayed) return;
        _introPlayed = true;

        if (!SystemParameters.ClientAreaAnimation)
        {
            Opacity = 1;
            WindowRootScale.ScaleX = 1;
            WindowRootScale.ScaleY = 1;
            return;
        }

        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(360))
        {
            EasingFunction = easing
        };
        var grow = new DoubleAnimation(0.985, 1, TimeSpan.FromMilliseconds(430))
        {
            EasingFunction = easing
        };

        BeginAnimation(OpacityProperty, fade);
        WindowRootScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        WindowRootScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);

        await Task.Delay(440);

        BeginAnimation(OpacityProperty, null);
        WindowRootScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        WindowRootScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        Opacity = 1;
        WindowRootScale.ScaleX = 1;
        WindowRootScale.ScaleY = 1;
    }

    private void MainWindow_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;

        _viewModel = e.NewValue as MainViewModel;

        if (_viewModel is not null)
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentPageViewModel))
            AnimatePageTransition();
    }

    private void AnimatePageTransition()
    {
        if (!SystemParameters.ClientAreaAnimation)
            return;

        PageHost.BeginAnimation(OpacityProperty, null);
        PageTranslate.BeginAnimation(TranslateTransform.YProperty, null);

        PageHost.Opacity = 0;
        PageTranslate.Y = 10;

        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(230))
        {
            EasingFunction = easing
        };
        var slide = new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(320))
        {
            EasingFunction = easing
        };

        PageHost.BeginAnimation(OpacityProperty, fade);
        PageTranslate.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        bool maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
        UpdateWindowSkin();
    }

    private void WindowContent_SizeChanged(object sender, SizeChangedEventArgs e)
        => UpdateWindowClip();

    private void UpdateWindowSkin()
    {
        bool maximized = WindowState == WindowState.Maximized;
        var margin = new Thickness(maximized ? 0 : 14);
        double radius = maximized ? 0 : 24;

        WindowFrame.Margin = margin;
        WindowFrame.CornerRadius = new CornerRadius(radius);
        ShutdownOverlay.Margin = margin;
        ShutdownOverlay.CornerRadius = new CornerRadius(radius);

        UpdateWindowClip();
    }

    private void UpdateWindowClip()
    {
        if (WindowContent.ActualWidth <= 0 || WindowContent.ActualHeight <= 0)
            return;

        double radius = WindowState == WindowState.Maximized ? 0 : 24;
        WindowContent.Clip = new RectangleGeometry(
            new Rect(0, 0, WindowContent.ActualWidth, WindowContent.ActualHeight),
            radius,
            radius);
    }

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // DragMove can race a released mouse button; ignore and stay put.
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        => ToggleMaximize();

    private void CloseButton_Click(object sender, RoutedEventArgs e)
        => Close();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_allowClose || Environment.HasShutdownStarted)
        {
            base.OnClosing(e);
            return;
        }

        // Intercept exactly once, animate, then close for real.
        e.Cancel = true;
        if (_shutdownStarted)
            return;

        _shutdownStarted = true;
        _ = RunShutdownAsync();
    }

    private async Task RunShutdownAsync()
    {
        try
        {
            if (SystemParameters.ClientAreaAnimation)
            {
                ShutdownOverlay.Visibility = Visibility.Visible;

                var easing = new CubicEase { EasingMode = EasingMode.EaseIn };
                var reveal = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280))
                {
                    EasingFunction = easing
                };
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(320))
                {
                    EasingFunction = easing
                };
                var shrink = new DoubleAnimation(1, 0.985, TimeSpan.FromMilliseconds(340))
                {
                    EasingFunction = easing
                };

                ShutdownOverlay.BeginAnimation(OpacityProperty, reveal);
                WindowFrame.BeginAnimation(OpacityProperty, fade);
                WindowRootScale.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
                WindowRootScale.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);

                // Short, bounded wait: the close can never be blocked.
                await Task.Delay(360);
            }
        }
        catch
        {
            // Never let a visual transition prevent shutdown.
        }
        finally
        {
            _allowClose = true;
            Close();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_viewModel is not null)
            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;

        base.OnClosed(e);
    }
}
