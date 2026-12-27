using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace WinPersonalization.App.Views;

public sealed partial class SupportPage : Page
{
    // Strict HTTPS host allowlist: blocks arbitrary protocols, local files, or untrusted redirects.
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "github.com",
        "ko-fi.com",
        "buymeacoffee.com",
        "liberapay.com",
        "opencollective.com",
        "polar.sh"
    };

    public SupportPage()
    {
        InitializeComponent();
    }

    private static bool TryValidateSupportUri(string? raw, out Uri? safeUri)
    {
        safeUri = null;
        if (string.IsNullOrWhiteSpace(raw) || !Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!AllowedHosts.Contains(uri.Host))
        {
            return false;
        }

        safeUri = uri;
        return true;
    }

    private void OpenLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string raw } || !TryValidateSupportUri(raw, out var safeUri) || safeUri is null)
        {
            SupportStatusText.Text = "Blocked unsafe link.";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = safeUri.AbsoluteUri,
                UseShellExecute = true
            });
            SupportStatusText.Text = $"Opened {safeUri.Host} securely.";
        }
        catch (Exception ex)
        {
            SupportStatusText.Text = $"Could not open browser: {ex.Message}";
        }
    }

    private void CopyLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string raw } || !TryValidateSupportUri(raw, out var safeUri) || safeUri is null)
        {
            SupportStatusText.Text = "Blocked unsafe link.";
            return;
        }

        try
        {
            var pkg = new DataPackage();
            pkg.SetText(safeUri.AbsoluteUri);
            Clipboard.SetContent(pkg);
            SupportStatusText.Text = $"Copied {safeUri.Host} link.";
        }
        catch (Exception ex)
        {
            SupportStatusText.Text = $"Copy failed: {ex.Message}";
        }
    }
}
