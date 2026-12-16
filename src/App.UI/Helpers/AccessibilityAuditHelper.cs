using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Enforces runtime accessibility settings (Reduced Motion, High-Contrast Keyboard Focus Borders,
/// Text Scale Factor) and audits interactive elements for screen-reader AutomationProperties.Name coverage.
/// </summary>
internal static class AccessibilityAuditHelper
{
    public static int ApplyAndAuditTree(FrameworkElement? root, AccessibilitySettings? settings)
    {
        if (root is null)
        {
            return 0;
        }

        if (settings is not null)
        {
            IslandMotionHelper.GlobalReduceMotionOverride = settings.ReduceMotion;

            if (root is Control rootCtrl)
            {
                var clampedScale = Math.Clamp(settings.TextScaleFactor, 0.90, 1.35);
                rootCtrl.FontSize = Math.Round(14.0 * clampedScale, 1);
            }
        }

        var highContrastFocus = settings?.HighContrastFocusBorders == true;
        var labeledCount = 0;

        WalkVisualTree(root, dep =>
        {
            if (dep is TextBlock tb)
            {
                tb.IsTextScaleFactorEnabled = true;
            }
            else if (dep is Control ctrl)
            {
                ctrl.FocusVisualPrimaryThickness = highContrastFocus ? new Thickness(2.5) : new Thickness(1.5);
                ctrl.FocusVisualMargin = highContrastFocus ? new Thickness(1) : new Thickness(0);

                if (dep is ButtonBase or ToggleSwitch or ComboBox or Slider or TextBox or CheckBox or ListViewItem or NavigationViewItem)
                {
                    if (EnsureAccessibleName(ctrl))
                    {
                        labeledCount++;
                    }
                }
            }
        });

        return labeledCount;
    }

    private static bool EnsureAccessibleName(FrameworkElement element)
    {
        var existing = AutomationProperties.GetName(element);
        if (!string.IsNullOrWhiteSpace(existing))
        {
            return true;
        }

        string? derived = null;

        var tooltip = ToolTipService.GetToolTip(element);
        if (tooltip is string tipStr && !string.IsNullOrWhiteSpace(tipStr))
        {
            derived = tipStr.Trim();
        }
        else if (tooltip is ToolTip tt && tt.Content is string ttStr && !string.IsNullOrWhiteSpace(ttStr))
        {
            derived = ttStr.Trim();
        }
        else if (element is ContentControl cc)
        {
            if (cc.Content is string text && !string.IsNullOrWhiteSpace(text))
            {
                derived = text.Trim();
            }
            else if (cc.Content is DependencyObject contentDep)
            {
                derived = FindFirstTextChild(contentDep);
            }
        }
        else if (element is ToggleSwitch ts && ts.Header is string tsHeader && !string.IsNullOrWhiteSpace(tsHeader))
        {
            derived = tsHeader.Trim();
        }
        else if (element is ComboBox cb && cb.Header is string cbHeader && !string.IsNullOrWhiteSpace(cbHeader))
        {
            derived = cbHeader.Trim();
        }
        else if (element is Slider sl && sl.Header is string slHeader && !string.IsNullOrWhiteSpace(slHeader))
        {
            derived = slHeader.Trim();
        }
        else if (element is TextBox tb)
        {
            derived = tb.Header as string ?? tb.PlaceholderText;
        }

        if (!string.IsNullOrWhiteSpace(derived))
        {
            AutomationProperties.SetName(element, derived.Trim());
            return true;
        }

        if (!string.IsNullOrWhiteSpace(element.Name))
        {
            AutomationProperties.SetName(element, element.Name);
            return true;
        }

        return false;
    }

    private static string? FindFirstTextChild(DependencyObject root)
    {
        var queue = new Queue<DependencyObject>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text))
            {
                return tb.Text;
            }

            var count = VisualTreeHelper.GetChildrenCount(current);
            for (var i = 0; i < count; i++)
            {
                queue.Enqueue(VisualTreeHelper.GetChild(current, i));
            }
        }

        return null;
    }

    private static void WalkVisualTree(DependencyObject root, Action<DependencyObject> visitor)
    {
        var queue = new Queue<DependencyObject>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            visitor(current);

            var count = VisualTreeHelper.GetChildrenCount(current);
            for (var i = 0; i < count; i++)
            {
                queue.Enqueue(VisualTreeHelper.GetChild(current, i));
            }
        }
    }
}
