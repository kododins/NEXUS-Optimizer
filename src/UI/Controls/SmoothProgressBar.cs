// NEXUS Optimizer - Smooth animated progress bar
// MIT License

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NexusOptimizer.UI.Controls;

/// <summary>
/// A progress bar that eases toward new values instead of jumping.
/// The visual fill is a full-width surface scaled from the left edge.
/// </summary>
public sealed class SmoothProgressBar : ProgressBar
{
    private FrameworkElement? _fill;
    private ScaleTransform? _scale;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        _fill = GetTemplateChild("PART_Fill") as FrameworkElement;
        if (_fill is null)
        {
            _scale = null;
            return;
        }

        _scale = new ScaleTransform(0, 1);
        _fill.RenderTransform = _scale;
        _fill.RenderTransformOrigin = new Point(0, 0.5);
        UpdateFill(Value, immediate: true);
    }

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        UpdateFill(newValue, immediate: false);
    }

    private void UpdateFill(double value, bool immediate)
    {
        if (_scale is null) return;

        double range = Maximum - Minimum;
        double target = range <= 0 ? 0 : Math.Clamp((value - Minimum) / range, 0, 1);

        if (immediate || !SystemParameters.ClientAreaAnimation)
        {
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _scale.ScaleX = target;
            return;
        }

        _scale.BeginAnimation(
            ScaleTransform.ScaleXProperty,
            new DoubleAnimation(target, TimeSpan.FromMilliseconds(450))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
    }
}
