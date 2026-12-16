using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using WinPersonalization.Core;
using WinPersonalization.Core.Models;
using WinRT.Interop;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Declarative JSON sharing and importing for Avora user-created Modes and Widgets.
/// Rejects arbitrary scripts/code and clamps imported geometry to safe bounds.
/// </summary>
public static class AvoraShareHelper
{
    public const string CurrentSchema = "avora.share.v1";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public sealed class AvoraShareEnvelope
    {
        public string Schema { get; set; } = CurrentSchema;
        public string Kind { get; set; } = string.Empty;
        public string AppVersion { get; set; } = AppMetadata.AppVersion;
        public DateTimeOffset ExportedUtc { get; set; } = DateTimeOffset.UtcNow;
        public DesktopModeProfile? Mode { get; set; }
        public DesktopWidgetConfig? Widget { get; set; }
    }

    public static string SerializeMode(DesktopModeProfile mode)
    {
        var clone = new DesktopModeProfile
        {
            Id = string.Empty,
            Name = mode.Name,
            Description = mode.Description,
            Kind = BuiltInDesktopModeKind.Custom,
            IsBuiltIn = false,
            ThemeId = mode.ThemeId,
            IslandPresetId = mode.IslandPresetId,
            EnableFocusSuppression = mode.EnableFocusSuppression,
            ReduceAnimations = mode.ReduceAnimations,
            EnableDock = mode.EnableDock,
            ActiveWidgetIds = [.. mode.ActiveWidgetIds],
            AutoSwitchProcessTriggers = [.. mode.AutoSwitchProcessTriggers],
            ScheduledStartLocal = mode.ScheduledStartLocal
        };

        return JsonSerializer.Serialize(new AvoraShareEnvelope
        {
            Kind = "Mode",
            Mode = clone
        }, JsonOptions);
    }

    public static string SerializeWidget(DesktopWidgetConfig widget)
    {
        var clone = new DesktopWidgetConfig
        {
            Id = string.Empty,
            WidgetType = widget.WidgetType,
            Title = widget.Title,
            IsEnabled = true,
            X = widget.X,
            Y = widget.Y,
            Width = widget.Width,
            Height = widget.Height,
            Opacity = widget.Opacity,
            CornerRadius = widget.CornerRadius,
            AlwaysOnTop = widget.AlwaysOnTop,
            FollowActiveTheme = widget.FollowActiveTheme,
            CustomBackgroundHex = widget.CustomBackgroundHex,
            CustomAccentHex = widget.CustomAccentHex
        };

        return JsonSerializer.Serialize(new AvoraShareEnvelope
        {
            Kind = "Widget",
            Widget = clone
        }, JsonOptions);
    }

    public static bool TryDeserializeMode(string rawJson, out DesktopModeProfile? mode, out string error)
    {
        mode = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            error = "Share data is empty.";
            return false;
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<AvoraShareEnvelope>(rawJson, JsonOptions);
            DesktopModeProfile? candidate = envelope?.Mode;
            if (candidate is null && envelope?.Schema is null)
            {
                candidate = JsonSerializer.Deserialize<DesktopModeProfile>(rawJson, JsonOptions);
            }

            if (candidate is null || string.IsNullOrWhiteSpace(candidate.Name))
            {
                error = "Could not find a valid Mode in the provided JSON.";
                return false;
            }

            candidate.Id = $"mode-shared-{Guid.NewGuid():N}"[..20];
            candidate.Kind = BuiltInDesktopModeKind.Custom;
            candidate.Name = candidate.Name.Trim();
            if (candidate.Name.Length > 60) candidate.Name = candidate.Name[..60];
            candidate.Description = (candidate.Description ?? string.Empty).Trim();
            if (candidate.Description.Length > 200) candidate.Description = candidate.Description[..200];
            candidate.IsBuiltIn = false;
            candidate.AutoSwitchProcessTriggers = candidate.AutoSwitchProcessTriggers
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .Take(16)
                .ToList();

            mode = candidate;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Invalid Mode share JSON: {ex.Message}";
            return false;
        }
    }

    public static bool TryDeserializeWidget(string rawJson, out DesktopWidgetConfig? widget, out string error)
    {
        widget = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            error = "Share data is empty.";
            return false;
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<AvoraShareEnvelope>(rawJson, JsonOptions);
            DesktopWidgetConfig? candidate = envelope?.Widget;
            if (candidate is null && envelope?.Schema is null)
            {
                candidate = JsonSerializer.Deserialize<DesktopWidgetConfig>(rawJson, JsonOptions);
            }

            if (candidate is null || string.IsNullOrWhiteSpace(candidate.Title))
            {
                error = "Could not find a valid Widget in the provided JSON.";
                return false;
            }

            candidate.Id = $"widget-shared-{Guid.NewGuid():N}"[..22];
            candidate.Title = candidate.Title.Trim();
            if (candidate.Title.Length > 60) candidate.Title = candidate.Title[..60];
            candidate.Width = Math.Clamp(candidate.Width, 160, 600);
            candidate.Height = Math.Clamp(candidate.Height, 90, 460);
            candidate.X = Math.Clamp(candidate.X, 0, 3840);
            candidate.Y = Math.Clamp(candidate.Y, 0, 2160);
            candidate.Opacity = Math.Clamp(candidate.Opacity, 0.25, 1.0);
            candidate.CornerRadius = Math.Clamp(candidate.CornerRadius, 0, 28);

            widget = candidate;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Invalid Widget share JSON: {ex.Message}";
            return false;
        }
    }

    public static void CopyToClipboard(string text)
    {
        var dp = new DataPackage();
        dp.SetText(text);
        Clipboard.SetContent(dp);
    }

    public static async Task ShowShareDialogAsync(
        XamlRoot xamlRoot,
        string heading,
        string shareJson,
        string suggestedFileName)
    {
        CopyToClipboard(shareJson);

        var previewBox = new TextBox
        {
            Text = shareJson,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            Height = 200,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11.5
        };

        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock
        {
            Text = "Share code copied to your clipboard! Anyone with Avora can paste it or import the saved .json file.",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(previewBox);

        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = heading,
            Content = panel,
            PrimaryButtonText = "Save .json File",
            CloseButtonText = "Done",
            DefaultButton = ContentDialogButton.Close
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && App.MainHwnd != IntPtr.Zero)
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = suggestedFileName
            };
            picker.FileTypeChoices.Add("Avora Share JSON", [".json"]);
            InitializeWithWindow.Initialize(picker, App.MainHwnd);
            var file = await picker.PickSaveFileAsync();
            if (file is not null)
            {
                await File.WriteAllTextAsync(file.Path, shareJson);
            }
        }
    }

    public static async Task<string?> PromptImportJsonAsync(XamlRoot xamlRoot, string heading, string hint)
    {
        var inputBox = new TextBox
        {
            PlaceholderText = "Paste shared JSON here, or click 'Pick .json File' below...",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 190,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11.5
        };

        var pickBtn = new Button
        {
            Content = "Pick .json File..."
        };

        string? pickedContent = null;
        pickBtn.Click += async (_, _) =>
        {
            if (App.MainHwnd == IntPtr.Zero) return;
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".json");
            InitializeWithWindow.Initialize(picker, App.MainHwnd);
            var file = await picker.PickSingleFileAsync();
            if (file is not null)
            {
                pickedContent = await File.ReadAllTextAsync(file.Path);
                inputBox.Text = pickedContent;
            }
        };

        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(pickBtn);
        panel.Children.Add(inputBox);

        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = heading,
            Content = panel,
            PrimaryButtonText = "Import",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(inputBox.Text) ? pickedContent : inputBox.Text;
    }
}
