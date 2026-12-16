using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Core;
using WinPersonalization.App.FloatingShell;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Controls;

public sealed partial class VisualKeymapControl : UserControl
{
    private readonly record struct KeyDef(string Label, double Weight, string? MatchToken = null);

    private static readonly KeyDef[][] QwertyRows =
    [
        [
            new("`", 1.0), new("1", 1.0), new("2", 1.0), new("3", 1.0), new("4", 1.0),
            new("5", 1.0), new("6", 1.0), new("7", 1.0), new("8", 1.0), new("9", 1.0),
            new("0", 1.0), new("-", 1.0), new("=", 1.0), new("Backspace", 2.0, "Back")
        ],
        [
            new("Tab", 1.5), new("Q", 1.0), new("W", 1.0), new("E", 1.0), new("R", 1.0),
            new("T", 1.0), new("Y", 1.0), new("U", 1.0), new("I", 1.0), new("O", 1.0),
            new("P", 1.0), new("[", 1.0), new("]", 1.0), new("\\", 1.5)
        ],
        [
            new("Caps", 1.8), new("A", 1.0), new("S", 1.0), new("D", 1.0), new("F", 1.0),
            new("G", 1.0), new("H", 1.0), new("J", 1.0), new("K", 1.0), new("L", 1.0),
            new(";", 1.0), new("'", 1.0), new("Enter", 2.2)
        ],
        [
            new("Shift", 2.3), new("Z", 1.0), new("X", 1.0), new("C", 1.0), new("V", 1.0),
            new("B", 1.0), new("N", 1.0), new("M", 1.0), new(",", 1.0), new(".", 1.0),
            new("/", 1.0), new("Shift", 2.7)
        ],
        [
            new("Ctrl", 1.4), new("Win", 1.2), new("Alt", 1.2), new("Space", 6.2),
            new("Alt", 1.2), new("Fn", 1.2), new("Menu", 1.2), new("Ctrl", 1.4)
        ]
    ];

    private static readonly IReadOnlyList<(string Action, string DefaultBinding)> DefaultBindings =
    [
        ("Search", "Win+S"),
        ("Clipboard history", "Win+V"),
        ("Notifications", "Win+N"),
        ("Dashboard", "Win+A"),
        ("Calendar & clock", "Win+C")
    ];

    private DesktopShellSettings? _shellSettings;
    private string? _capturingAction;
    private bool _isBinding;

    public event EventHandler<string>? BindingUpdated;

    public VisualKeymapControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.Services.ThemeEngine.ActiveThemeChanged += OnActiveThemeChanged;
        await ReloadAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        App.Services.ThemeEngine.ActiveThemeChanged -= OnActiveThemeChanged;
    }

    private void OnActiveThemeChanged(object? sender, ThemeManifest e)
    {
        DispatcherQueue.TryEnqueue(RenderAll);
    }

    public async Task ReloadAsync()
    {
        var settings = await App.Services.SettingsStore.LoadAsync();
        _shellSettings = settings.DesktopShell;
        EnsureDefaultBindings(_shellSettings);
        RenderAll();
    }

    public void RenderAll()
    {
        if (_shellSettings is null)
        {
            return;
        }

        var p = ShellThemePalette.Resolve(App.Services.ThemeEngine.ActiveTheme);
        RootContainer.RequestedTheme = p.Theme;

        KeyboardPanelBorder.Background = p.CardBrush;
        KeyboardPanelBorder.BorderBrush = p.BorderBrush;
        ShortcutsPanelBorder.Background = p.CardBrush;
        ShortcutsPanelBorder.BorderBrush = p.BorderBrush;

        KeyboardTitleText.Foreground = p.PrimaryBrush;
        KeyboardSubtitleText.Foreground = p.MutedBrush;
        CaptureHintText.Foreground = string.IsNullOrWhiteSpace(_capturingAction) ? p.MutedBrush : p.ReadableAccentBrush;
        CaptureHintText.Text = string.IsNullOrWhiteSpace(_capturingAction)
            ? "Click a lit key or a shortcut on the right, then press the new keys."
            : $"Listening for '{_capturingAction}' — press a key or click any keycap (Esc cancels)";
        CancelCaptureBtn.Visibility = string.IsNullOrWhiteSpace(_capturingAction) ? Visibility.Collapsed : Visibility.Visible;
        CancelCaptureBtn.Background = p.PillIdleBrush;
        CancelCaptureBtn.Foreground = p.PrimaryBrush;

        HeaderIconBox.Background = p.PillIdleBrush;
        HeaderIconGlyph.Foreground = p.SecondaryBrush;
        ShortcutsTitleText.Foreground = p.PrimaryBrush;
        ShortcutsSubtitleText.Foreground = p.MutedBrush;
        TopDivider.Background = p.BorderBrush;
        MidDivider.Background = p.BorderBrush;
        KeysHeaderText.Foreground = p.PrimaryBrush;
        ResetKeysBtn.Background = p.PillIdleBrush;
        ResetKeysBtn.Foreground = p.SecondaryBrush;

        foreach (var icon in new[] { IconAltTab, IconClipboard, IconWallpaper, IconGameMode })
        {
            icon.Foreground = p.MutedBrush;
        }

        foreach (var lbl in new[] { LabelAltTab, LabelClipboard, LabelWallpaper, LabelGameMode })
        {
            lbl.Foreground = p.PrimaryBrush;
        }

        SubGameMode.Foreground = p.MutedBrush;

        _isBinding = true;
        try
        {
            AltTabToggle.IsOn = _shellSettings.EnableAltTabSwitcher;
            ClipboardToggle.IsOn = _shellSettings.EnableClipboardHotkey;
            WallpaperToggle.IsOn = _shellSettings.EnableWallpaperChangerHotkey;
            GameModeToggle.IsOn = _shellSettings.EnableGameModeQuiet;
        }
        finally
        {
            _isBinding = false;
        }

        BuildKeyboardRows(p);
        BuildBindingsList(p);
    }

    private void BuildKeyboardRows(ResolvedShellPalette p)
    {
        KeyboardRowsHost.Children.Clear();

        var keyToAction = BuildKeyActionMap(_shellSettings!);
        Brush litFill = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.SecondaryAccentColor, p.IsLight ? 0.16 : 0.24));
        Brush litBorder = p.SecondaryAccentBrush;
        var litText = new SolidColorBrush(p.IsLight
            ? p.PrimaryText
            : ColorConversionHelper.WithOpacity(p.PrimaryText, 1.0));
        var idleFill = p.SurfaceBrush;

        foreach (var rowDefs in QwertyRows)
        {
            var rowGrid = new Grid { ColumnSpacing = 4 };
            foreach (var def in rowDefs)
            {
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(def.Weight, GridUnitType.Star) });
            }

            for (var col = 0; col < rowDefs.Length; col++)
            {
                var def = rowDefs[col];
                var matchKey = (def.MatchToken ?? def.Label).ToUpperInvariant();
                var isModifierWin = string.Equals(matchKey, "WIN", StringComparison.Ordinal);
                var hasBinding = keyToAction.TryGetValue(matchKey, out var boundAction);
                var isLit = isModifierWin || hasBinding;

                var keyBtn = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Height = 36,
                    MinWidth = 0,
                    Padding = new Thickness(2, 0, 2, 0),
                    CornerRadius = new CornerRadius(7),
                    Background = isLit ? litFill : idleFill,
                    BorderBrush = isLit ? litBorder : p.BorderBrush,
                    BorderThickness = new Thickness(isLit ? 1.2 : 1.0),
                    Content = new TextBlock
                    {
                        Text = def.Label == "Space" ? "" : def.Label,
                        FontSize = def.Label.Length > 2 ? 9.5 : 10.5,
                        FontWeight = isLit ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = isLit ? litText : p.SecondaryBrush,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };

                var tip = hasBinding
                    ? $"Win+{def.Label} → {boundAction}\nClick to change binding"
                    : isModifierWin
                        ? "Holding Win reveals active desktop shortcuts"
                        : $"{def.Label}\nClick a shortcut action, then click here to bind Win+{def.Label}";
                ToolTipService.SetToolTip(keyBtn, tip);

                var capturedLabel = def.Label;
                var capturedAction = boundAction;
                keyBtn.Click += async (_, _) => await OnKeycapClickedAsync(capturedLabel, capturedAction);

                IslandMotionHelper.AttachTactilePop(
                    keyBtn,
                    () => App.Services.DynamicIslandService.GetEffectiveConfig().ExpansionSpeed,
                    pressScale: 0.91f,
                    hoverScale: 1.04f);

                Grid.SetColumn(keyBtn, col);
                rowGrid.Children.Add(keyBtn);
            }

            KeyboardRowsHost.Children.Add(rowGrid);
        }
    }

    private void BuildBindingsList(ResolvedShellPalette p)
    {
        BindingsHost.Children.Clear();
        if (_shellSettings is null) return;

        foreach (var (action, binding) in _shellSettings.CustomShortcutBindings)
        {
            var isCapturingThis = string.Equals(_capturingAction, action, StringComparison.Ordinal);

            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new TextBlock
            {
                Text = action,
                FontSize = 12,
                Foreground = p.PrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var pill = new Button
            {
                Content = isCapturingThis ? "Press key..." : binding,
                MinWidth = 88,
                Padding = new Thickness(10, 4, 10, 4),
                CornerRadius = new CornerRadius(12),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Background = isCapturingThis ? p.AccentBrush : p.PillIdleBrush,
                Foreground = isCapturingThis ? p.AccentFgBrush : p.PrimaryBrush,
                BorderBrush = isCapturingThis ? p.AccentBrush : p.BorderBrush,
                BorderThickness = new Thickness(1)
            };

            var targetAction = action;
            pill.Click += (_, _) => BeginCaptureFor(targetAction);
            IslandMotionHelper.AttachTactilePop(pill, () => App.Services.DynamicIslandService.GetEffectiveConfig().ExpansionSpeed);

            Grid.SetColumn(pill, 1);
            row.Children.Add(pill);
            BindingsHost.Children.Add(row);
        }
    }

    private void BeginCaptureFor(string actionName)
    {
        _capturingAction = string.Equals(_capturingAction, actionName, StringComparison.Ordinal)
            ? null
            : actionName;
        RenderAll();
        Focus(FocusState.Programmatic);
    }

    private async Task OnKeycapClickedAsync(string keyLabel, string? existingAction)
    {
        if (string.Equals(keyLabel, "Win", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_capturingAction))
        {
            await AssignBindingAsync(_capturingAction, $"Win+{keyLabel}");
            return;
        }

        if (!string.IsNullOrWhiteSpace(existingAction) && _shellSettings!.CustomShortcutBindings.ContainsKey(existingAction))
        {
            BeginCaptureFor(existingAction);
            return;
        }

        if (_shellSettings?.CustomShortcutBindings.Keys.FirstOrDefault() is { } firstAction)
        {
            BeginCaptureFor(firstAction);
        }
    }

    private async void RootContainer_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_capturingAction))
        {
            return;
        }

        e.Handled = true;

        if (e.Key == VirtualKey.Escape)
        {
            _capturingAction = null;
            RenderAll();
            return;
        }

        var token = FormatVirtualKey(e.Key);
        if (token is null)
        {
            return;
        }

        var parts = new List<string>();
        var ctrlDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
        var shiftDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        var altDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);

        parts.Add("Win");
        if (ctrlDown) parts.Add("Ctrl");
        if (shiftDown) parts.Add("Shift");
        if (altDown) parts.Add("Alt");
        parts.Add(token);

        await AssignBindingAsync(_capturingAction, string.Join("+", parts));
    }

    private async Task AssignBindingAsync(string action, string newBinding)
    {
        var settings = await App.Services.SettingsStore.LoadAsync();
        EnsureDefaultBindings(settings.DesktopShell);
        settings.DesktopShell.CustomShortcutBindings[action] = newBinding;
        await App.Services.SettingsStore.SaveAsync(settings);

        _shellSettings = settings.DesktopShell;
        _capturingAction = null;
        RenderAll();
        BindingUpdated?.Invoke(this, $"{action} → {newBinding}");
        App.Services.DesktopShell?.ShowBriefDesktopToast($"{action}: {newBinding}");
    }

    private async void FeatureToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isBinding || _shellSettings is null)
        {
            return;
        }

        var settings = await App.Services.SettingsStore.LoadAsync();
        settings.DesktopShell.EnableAltTabSwitcher = AltTabToggle.IsOn;
        settings.DesktopShell.EnableClipboardHotkey = ClipboardToggle.IsOn;
        settings.DesktopShell.EnableWallpaperChangerHotkey = WallpaperToggle.IsOn;
        settings.DesktopShell.EnableGameModeQuiet = GameModeToggle.IsOn;
        await App.Services.SettingsStore.SaveAsync(settings);

        App.Services.DynamicIslandService.UpdatePreviewConfig(cfg =>
        {
            cfg.EnsureAllModulesPresent();
            var clipMod = cfg.Modules.FirstOrDefault(m => m.ModuleId == IslandModuleId.ClipboardHistory);
            if (clipMod is not null)
            {
                clipMod.IsEnabled = ClipboardToggle.IsOn;
            }
        });

        _shellSettings = settings.DesktopShell;
        RenderAll();
    }

    private async void ResetKeysBtn_Click(object sender, RoutedEventArgs e)
    {
        var settings = await App.Services.SettingsStore.LoadAsync();
        settings.DesktopShell.CustomShortcutBindings = DefaultBindings.ToDictionary(x => x.Action, x => x.DefaultBinding);
        await App.Services.SettingsStore.SaveAsync(settings);
        _shellSettings = settings.DesktopShell;
        _capturingAction = null;
        RenderAll();
        App.Services.DesktopShell?.ShowBriefDesktopToast("Shortcuts reset to defaults");
    }

    private void CancelCaptureBtn_Click(object sender, RoutedEventArgs e)
    {
        _capturingAction = null;
        RenderAll();
    }

    private static void EnsureDefaultBindings(DesktopShellSettings shell)
    {
        foreach (var (action, def) in DefaultBindings)
        {
            if (!shell.CustomShortcutBindings.ContainsKey(action))
            {
                shell.CustomShortcutBindings[action] = def;
            }
        }
    }

    private static Dictionary<string, string> BuildKeyActionMap(DesktopShellSettings shell)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (shell.EnableAltTabSwitcher) map["TAB"] = "Alt+Tab switcher";
        if (shell.EnableWallpaperChangerHotkey) map["W"] = "Wallpaper changer";

        foreach (var (action, binding) in shell.CustomShortcutBindings)
        {
            if (!shell.EnableClipboardHotkey && action.Contains("Clipboard", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var last = binding.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .LastOrDefault();
            if (!string.IsNullOrWhiteSpace(last))
            {
                map[last.ToUpperInvariant()] = action;
            }
        }

        return map;
    }

    private static string? FormatVirtualKey(VirtualKey key) => key switch
    {
        VirtualKey.LeftWindows or VirtualKey.RightWindows or VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl
            or VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift or VirtualKey.Menu or VirtualKey.LeftMenu or VirtualKey.RightMenu => null,
        >= VirtualKey.A and <= VirtualKey.Z => key.ToString(),
        >= VirtualKey.Number0 and <= VirtualKey.Number9 => ((char)('0' + (key - VirtualKey.Number0))).ToString(),
        >= VirtualKey.F1 and <= VirtualKey.F12 => key.ToString(),
        VirtualKey.Space => "Space",
        VirtualKey.Tab => "Tab",
        VirtualKey.Enter => "Enter",
        VirtualKey.Back => "Back",
        VirtualKey.Up => "Up",
        VirtualKey.Down => "Down",
        VirtualKey.Left => "Left",
        VirtualKey.Right => "Right",
        _ => null
    };
}
