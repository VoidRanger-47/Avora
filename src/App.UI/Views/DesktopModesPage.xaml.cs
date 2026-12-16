using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class DesktopModesPage : Page
{
    private IDesktopModeEngine? _modeEngine;
    private IWindowLayoutManager? _layoutManager;
    private IDesktopSnapshotService? _snapshotService;

    private IReadOnlyList<ThemeManifest> _themes = [];
    private IReadOnlyList<DynamicIslandPreset> _islandPresets = [];
    private IReadOnlyList<DesktopModeProfile> _modes = [];
    private IReadOnlyList<WindowLayoutPreset> _layouts = [];
    private IReadOnlyList<DesktopSnapshotBundle> _snapshots = [];

    private string? _editingModeId;
    private string? _editingLayoutId;
    private readonly List<WindowLayoutSlot> _editingSlots = [];
    private bool _isBinding;

    public DesktopModesPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        _modeEngine = App.Services.ResolvePhaseService<IDesktopModeEngine>();
        _layoutManager = App.Services.ResolvePhaseService<IWindowLayoutManager>();
        _snapshotService = App.Services.ResolvePhaseService<IDesktopSnapshotService>();

        if (_modeEngine is null || _layoutManager is null || _snapshotService is null)
        {
            var missing = new List<string>();
            if (_modeEngine is null) missing.Add(nameof(IDesktopModeEngine));
            if (_layoutManager is null) missing.Add(nameof(IWindowLayoutManager));
            if (_snapshotService is null) missing.Add(nameof(IDesktopSnapshotService));
            ShowStatus($"Phase 4 service(s) pending coordinator registration: {string.Join(", ", missing)}.", InfoBarSeverity.Warning);
        }

        if (_editingSlots.Count == 0)
        {
            ResetLayoutEditorToDefault();
        }

        await RefreshAllAsync();
    }

    private async Task RefreshAllAsync()
    {
        _isBinding = true;
        try
        {
            _themes = await App.Services.ThemeEngine.GetAllThemesAsync();
            _islandPresets = await App.Services.DynamicIslandService.GetPresetsAsync();

            ModeThemeCombo.ItemsSource = _themes;
            ModeIslandCombo.ItemsSource = _islandPresets;
            if (ModeThemeCombo.SelectedIndex < 0 && _themes.Count > 0) ModeThemeCombo.SelectedIndex = 0;
            if (ModeIslandCombo.SelectedIndex < 0 && _islandPresets.Count > 0) ModeIslandCombo.SelectedIndex = 0;

            if (_modeEngine is not null)
            {
                await _modeEngine.LoadAsync();
                _modes = _modeEngine.Modes;
            }
            else
            {
                _modes = [];
            }

            if (_layoutManager is not null)
            {
                await _layoutManager.LoadAsync();
                _layouts = _layoutManager.Presets;
            }
            else
            {
                _layouts = [];
            }

            _snapshots = _snapshotService is not null
                ? await _snapshotService.GetSnapshotsAsync()
                : [];

            BindModes();
            BindLayouts();
            BindSnapshots();
            BindLayoutEditorSlots();
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void BindModes()
    {
        var activeId = _modeEngine?.ActiveMode?.Id;
        ActiveModePillText.Text = _modeEngine?.ActiveMode is { } active
            ? $"Active: {active.Name}"
            : "Active: None";

        var accentBrush = ResolveThemeBrush("StudioAccentBrush", Color.FromArgb(255, 214, 122, 25));
        var defaultBorder = ResolveThemeBrush("StudioCardBorderBrush", Color.FromArgb(51, 243, 210, 175));

        var items = _modes.Select(m =>
        {
            var isActive = !string.IsNullOrEmpty(activeId) &&
                           string.Equals(m.Id, activeId, StringComparison.OrdinalIgnoreCase);

            var themeName = _themes.FirstOrDefault(t => string.Equals(t.Id, m.ThemeId, StringComparison.OrdinalIgnoreCase))?.Name ?? m.ThemeId;
            var islandName = _islandPresets.FirstOrDefault(p => string.Equals(p.Id, m.IslandPresetId, StringComparison.OrdinalIgnoreCase))?.Name ?? m.IslandPresetId;

            var triggerParts = new List<string>();
            if (m.AutoSwitchProcessTriggers.Count > 0)
            {
                triggerParts.Add($"Apps: {string.Join(", ", m.AutoSwitchProcessTriggers)}");
            }

            if (m.ScheduledStartLocal is TimeSpan start)
            {
                triggerParts.Add($"Schedule: {start:hh\\:mm}");
            }

            return new DesktopModeCardItem
            {
                Id = m.Id,
                Name = m.Name,
                Description = string.IsNullOrWhiteSpace(m.Description) ? "Custom desktop configuration profile." : m.Description,
                KindGlyph = ResolveModeGlyph(m.Kind),
                OriginLabel = m.IsBuiltIn ? "Built-in" : "Custom",
                ConfigSummary = $"Theme: {themeName} • Island: {islandName}",
                BehaviorSummary = $"Focus {(m.EnableFocusSuppression ? "ON" : "OFF")} • Motion {(m.ReduceAnimations ? "Reduced" : "Standard")} • Dock {(m.EnableDock ? "ON" : "OFF")}",
                TriggerSummary = triggerParts.Count > 0 ? string.Join(" • ", triggerParts) : "Manual activation",
                ActiveBadgeVisibility = isActive ? Visibility.Visible : Visibility.Collapsed,
                DeleteVisibility = m.IsBuiltIn ? Visibility.Collapsed : Visibility.Visible,
                CardBorderBrush = isActive ? accentBrush : defaultBorder
            };
        }).ToList();

        ModesGridView.ItemsSource = items;
    }

    private void BindLayouts()
    {
        var items = _layouts.Select(preset =>
        {
            var slotTargets = preset.Slots
                .Select(s => string.IsNullOrWhiteSpace(s.ProcessName) ? "*" : s.ProcessName)
                .Distinct()
                .ToList();

            var summary = $"{preset.Slots.Count} slot(s)";
            if (slotTargets.Count > 0)
            {
                summary += $" • {string.Join(", ", slotTargets.Take(2))}";
            }

            var isBuiltIn = preset.Id.StartsWith("layout-", StringComparison.OrdinalIgnoreCase) &&
                            preset.Id is "layout-split-50-50" or "layout-focus-center-side" or "layout-dev-ide-terminal" or "layout-quad-grid";

            return new WindowLayoutItem
            {
                Id = preset.Id,
                Name = preset.Name,
                Description = string.IsNullOrWhiteSpace(preset.Description) ? "Custom window tiling arrangement." : preset.Description,
                SlotsSummary = summary,
                DeleteVisibility = isBuiltIn ? Visibility.Collapsed : Visibility.Visible
            };
        }).ToList();

        LayoutsItemsControl.ItemsSource = items;
    }

    private void BindSnapshots()
    {
        var items = _snapshots.Select(snap =>
        {
            var preview = snap.ConfigJson.ReplaceLineEndings(" ").Trim();
            if (preview.Length > 220)
            {
                preview = preview[..220] + "...";
            }

            return new DesktopSnapshotItem
            {
                SnapshotId = snap.SnapshotId,
                Name = snap.Name,
                TimestampText = snap.CreatedUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                SummaryText = $"Theme: {snap.ActiveThemeId} • Island: {snap.ActiveIslandPresetId} • Mode: {snap.ActiveDesktopModeId ?? "None"}",
                ConfigPreviewText = preview
            };
        }).ToList();

        SnapshotsItemsControl.ItemsSource = items;
    }

    private void BindLayoutEditorSlots()
    {
        var items = _editingSlots.Select((slot, idx) => new EditableLayoutSlotItem
        {
            Index = idx,
            SlotLabel = $"Slot {idx + 1}",
            ProcessName = slot.ProcessName,
            MonitorIndexText = slot.MonitorIndex.ToString(CultureInfo.InvariantCulture),
            XText = slot.NormalizedX.ToString("0.00", CultureInfo.InvariantCulture),
            YText = slot.NormalizedY.ToString("0.00", CultureInfo.InvariantCulture),
            WidthText = slot.NormalizedWidth.ToString("0.00", CultureInfo.InvariantCulture),
            HeightText = slot.NormalizedHeight.ToString("0.00", CultureInfo.InvariantCulture)
        }).ToList();

        LayoutSlotsItemsControl.ItemsSource = items;
        RenderLayoutPreviewCanvas();
    }

    private void RenderLayoutPreviewCanvas()
    {
        LayoutPreviewCanvas.Children.Clear();
        const double canvasW = 320;
        const double canvasH = 168;

        Color[] palette =
        [
            Color.FromArgb(115, 165, 87, 4),
            Color.FromArgb(115, 25, 94, 71),
            Color.FromArgb(115, 214, 122, 25),
            Color.FromArgb(115, 243, 210, 175)
        ];

        for (var i = 0; i < _editingSlots.Count; i++)
        {
            var slot = _editingSlots[i];
            var nx = Math.Clamp(slot.NormalizedX, 0.0, 0.95);
            var ny = Math.Clamp(slot.NormalizedY, 0.0, 0.95);
            var nw = Math.Clamp(slot.NormalizedWidth, 0.05, 1.0 - nx);
            var nh = Math.Clamp(slot.NormalizedHeight, 0.05, 1.0 - ny);

            var color = palette[i % palette.Length];
            var box = new Border
            {
                Width = Math.Max(20, nw * canvasW - 4),
                Height = Math.Max(20, nh * canvasH - 4),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(color),
                BorderBrush = new SolidColorBrush(Color.FromArgb(220, color.R, color.G, color.B)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4)
            };

            var procLabel = string.IsNullOrWhiteSpace(slot.ProcessName) ? "*" : slot.ProcessName;
            box.Child = new TextBlock
            {
                Text = $"#{i + 1}: {procLabel}",
                FontSize = 10.5,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            Canvas.SetLeft(box, nx * canvasW + 2);
            Canvas.SetTop(box, ny * canvasH + 2);
            LayoutPreviewCanvas.Children.Add(box);
        }
    }

    private void ResetLayoutEditorToDefault()
    {
        _editingLayoutId = null;
        LayoutEditorHeaderText.Text = "Custom Layout Slot Editor";
        LayoutNameBox.Text = string.Empty;
        LayoutDescBox.Text = string.Empty;
        _editingSlots.Clear();
        _editingSlots.Add(new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.0, NormalizedY = 0.0, NormalizedWidth = 0.5, NormalizedHeight = 1.0 });
        _editingSlots.Add(new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.5, NormalizedY = 0.0, NormalizedWidth = 0.5, NormalizedHeight = 1.0 });
    }

    private void ResetModeEditor()
    {
        _editingModeId = null;
        ModeEditorHeaderText.Text = "Custom Mode & Trigger Editor";
        SaveModeButton.Content = "Create Custom Mode";
        ModeNameBox.Text = string.Empty;
        ModeDescriptionBox.Text = string.Empty;
        ModeProcessTriggersBox.Text = string.Empty;
        ModeFocusToggle.IsOn = false;
        ModeReduceMotionToggle.IsOn = false;
        ModeDockToggle.IsOn = true;

        _isBinding = true;
        try
        {
            ModeScheduleToggle.IsOn = false;
            ModeScheduleTimePicker.IsEnabled = false;
            ModeScheduleTimePicker.SelectedTime = new TimeSpan(21, 0, 0);
            if (_themes.Count > 0) ModeThemeCombo.SelectedIndex = 0;
            if (_islandPresets.Count > 0) ModeIslandCombo.SelectedIndex = 0;
        }
        finally
        {
            _isBinding = false;
        }
    }

    private DesktopModeProfile BuildModeFromEditor(string? forceNewId)
    {
        var selectedTheme = ModeThemeCombo.SelectedItem as ThemeManifest;
        var selectedIsland = ModeIslandCombo.SelectedItem as DynamicIslandPreset;

        var triggers = ModeProcessTriggersBox.Text
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existing = forceNewId is null && _editingModeId is not null
            ? _modes.FirstOrDefault(m => string.Equals(m.Id, _editingModeId, StringComparison.OrdinalIgnoreCase))
            : null;

        return new DesktopModeProfile
        {
            Id = forceNewId ?? _editingModeId ?? $"mode-{Guid.NewGuid().ToString("N")[..8]}",
            Name = ModeNameBox.Text.Trim(),
            Description = ModeDescriptionBox.Text.Trim(),
            Kind = existing?.Kind ?? BuiltInDesktopModeKind.Custom,
            IsBuiltIn = existing?.IsBuiltIn ?? false,
            ThemeId = selectedTheme?.Id ?? existing?.ThemeId ?? "obsidian-linear",
            IslandPresetId = selectedIsland?.Id ?? existing?.IslandPresetId ?? "fluent-dark-pill",
            EnableFocusSuppression = ModeFocusToggle.IsOn,
            ReduceAnimations = ModeReduceMotionToggle.IsOn,
            EnableDock = ModeDockToggle.IsOn,
            ActiveWidgetIds = existing is not null ? [.. existing.ActiveWidgetIds] : ["clock"],
            AutoSwitchProcessTriggers = triggers,
            ScheduledStartLocal = ModeScheduleToggle.IsOn ? ModeScheduleTimePicker.SelectedTime : null
        };
    }

    private async void RefreshAll_Click(object sender, RoutedEventArgs e)
    {
        await RefreshAllAsync();
        ShowStatus("Refreshed desktop modes, window layouts, and snapshots.", InfoBarSeverity.Informational);
    }

    private void EvaluateTimeTrigger_Click(object sender, RoutedEventArgs e)
    {
        if (_modeEngine is null)
        {
            ShowStatus("IDesktopModeEngine is not registered.", InfoBarSeverity.Warning);
            return;
        }

        var match = _modeEngine.EvaluateAutomaticMode(null, DateTimeOffset.Now);
        TriggerTestResultText.Text = match is not null
            ? $"Matched scheduled mode at {DateTimeOffset.Now:HH:mm}: {match.Name} ({match.Id})"
            : $"No scheduled mode matches current local time {DateTimeOffset.Now:HH:mm}.";
    }

    private async void QuickSnapshot_Click(object sender, RoutedEventArgs e)
    {
        if (_snapshotService is null)
        {
            ShowStatus("IDesktopSnapshotService is not registered.", InfoBarSeverity.Warning);
            return;
        }

        var snapshot = await _snapshotService.CreateSnapshotAsync($"Quick Snapshot {DateTimeOffset.Now:HH:mm:ss}");
        await RefreshAllAsync();
        ShowStatus($"Captured snapshot '{snapshot.Name}' ({snapshot.SnapshotId}).", InfoBarSeverity.Success);
    }

    private async void ActivateMode_Click(object sender, RoutedEventArgs e)
    {
        if (_modeEngine is null || sender is not Button { Tag: string modeId }) return;

        var (ok, message) = await _modeEngine.ActivateModeAsync(modeId);
        await RefreshAllAsync();
        ShowStatus(message, ok ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private void EditMode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string modeId }) return;
        var mode = _modes.FirstOrDefault(m => string.Equals(m.Id, modeId, StringComparison.OrdinalIgnoreCase));
        if (mode is null) return;

        _editingModeId = mode.Id;
        ModeEditorHeaderText.Text = $"Editing: {mode.Name}";
        SaveModeButton.Content = mode.IsBuiltIn ? "Save Mode Settings" : "Update Custom Mode";
        ModeNameBox.Text = mode.Name;
        ModeDescriptionBox.Text = mode.Description;
        ModeProcessTriggersBox.Text = string.Join(", ", mode.AutoSwitchProcessTriggers);
        ModeFocusToggle.IsOn = mode.EnableFocusSuppression;
        ModeReduceMotionToggle.IsOn = mode.ReduceAnimations;
        ModeDockToggle.IsOn = mode.EnableDock;

        _isBinding = true;
        try
        {
            ModeThemeCombo.SelectedItem = _themes.FirstOrDefault(t => string.Equals(t.Id, mode.ThemeId, StringComparison.OrdinalIgnoreCase))
                                           ?? _themes.FirstOrDefault();
            ModeIslandCombo.SelectedItem = _islandPresets.FirstOrDefault(p => string.Equals(p.Id, mode.IslandPresetId, StringComparison.OrdinalIgnoreCase))
                                            ?? _islandPresets.FirstOrDefault();
            ModeScheduleToggle.IsOn = mode.ScheduledStartLocal.HasValue;
            ModeScheduleTimePicker.IsEnabled = mode.ScheduledStartLocal.HasValue;
            ModeScheduleTimePicker.SelectedTime = mode.ScheduledStartLocal ?? new TimeSpan(22, 0, 0);
        }
        finally
        {
            _isBinding = false;
        }

        ShowStatus($"Loaded '{mode.Name}' into the editor.", InfoBarSeverity.Informational);
    }

    private async void DuplicateMode_Click(object sender, RoutedEventArgs e)
    {
        if (_modeEngine is null || sender is not Button { Tag: string modeId }) return;
        var source = _modes.FirstOrDefault(m => string.Equals(m.Id, modeId, StringComparison.OrdinalIgnoreCase));
        if (source is null) return;

        var copy = new DesktopModeProfile
        {
            Id = $"mode-{Guid.NewGuid().ToString("N")[..8]}",
            Name = $"{source.Name} (Copy)",
            Description = source.Description,
            Kind = BuiltInDesktopModeKind.Custom,
            IsBuiltIn = false,
            ThemeId = source.ThemeId,
            IslandPresetId = source.IslandPresetId,
            EnableFocusSuppression = source.EnableFocusSuppression,
            ReduceAnimations = source.ReduceAnimations,
            EnableDock = source.EnableDock,
            ActiveWidgetIds = [.. source.ActiveWidgetIds],
            AutoSwitchProcessTriggers = [.. source.AutoSwitchProcessTriggers],
            ScheduledStartLocal = source.ScheduledStartLocal
        };

        await _modeEngine.SaveModeAsync(copy);
        await RefreshAllAsync();
        ShowStatus($"Duplicated '{source.Name}' as custom mode '{copy.Name}'.", InfoBarSeverity.Success);
    }

    private async void DeleteMode_Click(object sender, RoutedEventArgs e)
    {
        if (_modeEngine is null || sender is not Button { Tag: string modeId }) return;

        if (await _modeEngine.DeleteModeAsync(modeId))
        {
            if (string.Equals(_editingModeId, modeId, StringComparison.OrdinalIgnoreCase))
            {
                ResetModeEditor();
            }

            await RefreshAllAsync();
            ShowStatus("Deleted custom desktop mode.", InfoBarSeverity.Success);
        }
        else
        {
            ShowStatus("Built-in desktop modes cannot be deleted.", InfoBarSeverity.Warning);
        }
    }

    private async void ShareMode_Click(object sender, RoutedEventArgs e)
    {
        if (XamlRoot is null || sender is not Button { Tag: string modeId }) return;
        var mode = _modes.FirstOrDefault(m => string.Equals(m.Id, modeId, StringComparison.OrdinalIgnoreCase));
        if (mode is null) return;

        var json = AvoraShareHelper.SerializeMode(mode);
        var slug = new string(mode.Name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(slug)) slug = "mode";
        await AvoraShareHelper.ShowShareDialogAsync(
            XamlRoot,
            $"Share Mode: {mode.Name}",
            json,
            $"avora-mode-{slug}");
        ShowStatus($"Copied share code for '{mode.Name}' to your clipboard.", InfoBarSeverity.Success);
    }

    private async void ImportMode_Click(object sender, RoutedEventArgs e)
    {
        if (_modeEngine is null || XamlRoot is null) return;
        var raw = await AvoraShareHelper.PromptImportJsonAsync(
            XamlRoot,
            "Import Shared Mode",
            "Add a custom mode shared by another Avora user via .json file or share code.");
        if (raw is null) return;

        if (!AvoraShareHelper.TryDeserializeMode(raw, out var imported, out var error) || imported is null)
        {
            ShowStatus(error, InfoBarSeverity.Error);
            return;
        }

        await _modeEngine.SaveModeAsync(imported);
        await RefreshAllAsync();
        ShowStatus($"Imported mode '{imported.Name}'! Click Activate anytime.", InfoBarSeverity.Success);
    }

    private void NewMode_Click(object sender, RoutedEventArgs e)
    {
        ResetModeEditor();
        ShowStatus("Cleared editor to create a new custom desktop mode.", InfoBarSeverity.Informational);
    }

    private void ModeScheduleToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        ModeScheduleTimePicker.IsEnabled = ModeScheduleToggle.IsOn;
    }

    private async void SaveMode_Click(object sender, RoutedEventArgs e)
    {
        if (_modeEngine is null)
        {
            ShowStatus("IDesktopModeEngine is not registered.", InfoBarSeverity.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(ModeNameBox.Text))
        {
            ShowStatus("Mode name is required.", InfoBarSeverity.Warning);
            return;
        }

        var profile = BuildModeFromEditor(forceNewId: null);
        await _modeEngine.SaveModeAsync(profile);
        _editingModeId = profile.Id;
        await RefreshAllAsync();
        ShowStatus($"Saved desktop mode '{profile.Name}'.", InfoBarSeverity.Success);
    }

    private async void SaveModeAsCopy_Click(object sender, RoutedEventArgs e)
    {
        if (_modeEngine is null)
        {
            ShowStatus("IDesktopModeEngine is not registered.", InfoBarSeverity.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(ModeNameBox.Text))
        {
            ShowStatus("Mode name is required.", InfoBarSeverity.Warning);
            return;
        }

        var profile = BuildModeFromEditor(forceNewId: $"mode-{Guid.NewGuid().ToString("N")[..8]}");
        profile.Kind = BuiltInDesktopModeKind.Custom;
        profile.IsBuiltIn = false;
        if (!profile.Name.EndsWith("(Custom)", StringComparison.OrdinalIgnoreCase))
        {
            profile.Name += " (Custom)";
        }

        await _modeEngine.SaveModeAsync(profile);
        _editingModeId = profile.Id;
        await RefreshAllAsync();
        ShowStatus($"Saved new custom mode '{profile.Name}'.", InfoBarSeverity.Success);
    }

    private void TestProcessTrigger_Click(object sender, RoutedEventArgs e)
    {
        if (_modeEngine is null)
        {
            ShowStatus("IDesktopModeEngine is not registered.", InfoBarSeverity.Warning);
            return;
        }

        var proc = TestProcessNameBox.Text.Trim();
        var match = _modeEngine.EvaluateAutomaticMode(proc, DateTimeOffset.Now);
        TriggerTestResultText.Text = match is not null
            ? $"Trigger matched: {match.Name} ({match.Kind}) -> Theme: {match.ThemeId}"
            : $"No process or schedule trigger matched '{proc}'.";
    }

    private async void ApplyLayout_Click(object sender, RoutedEventArgs e)
    {
        if (_layoutManager is null || sender is not Button { Tag: string presetId }) return;

        var (count, message) = await _layoutManager.ApplyLayoutAsync(presetId);
        ShowStatus(message, count > 0 ? InfoBarSeverity.Success : InfoBarSeverity.Informational);
    }

    private void EditLayout_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string presetId }) return;
        var preset = _layouts.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
        if (preset is null) return;

        _editingLayoutId = preset.Id;
        LayoutEditorHeaderText.Text = $"Editing Layout: {preset.Name}";
        LayoutNameBox.Text = preset.Name;
        LayoutDescBox.Text = preset.Description;
        _editingSlots.Clear();
        foreach (var s in preset.Slots)
        {
            _editingSlots.Add(new WindowLayoutSlot
            {
                ProcessName = s.ProcessName,
                MonitorIndex = s.MonitorIndex,
                NormalizedX = s.NormalizedX,
                NormalizedY = s.NormalizedY,
                NormalizedWidth = s.NormalizedWidth,
                NormalizedHeight = s.NormalizedHeight
            });
        }

        BindLayoutEditorSlots();
        ShowStatus($"Loaded layout '{preset.Name}' into the slot editor.", InfoBarSeverity.Informational);
    }

    private async void DeleteLayout_Click(object sender, RoutedEventArgs e)
    {
        if (_layoutManager is null || sender is not Button { Tag: string presetId }) return;

        if (await _layoutManager.DeletePresetAsync(presetId))
        {
            if (string.Equals(_editingLayoutId, presetId, StringComparison.OrdinalIgnoreCase))
            {
                ResetLayoutEditorToDefault();
            }

            await RefreshAllAsync();
            ShowStatus("Deleted custom window layout preset.", InfoBarSeverity.Success);
        }
        else
        {
            ShowStatus("Built-in window layouts cannot be deleted.", InfoBarSeverity.Warning);
        }
    }

    private void NewLayout_Click(object sender, RoutedEventArgs e)
    {
        ResetLayoutEditorToDefault();
        BindLayoutEditorSlots();
        ShowStatus("Started a new custom window layout preset.", InfoBarSeverity.Informational);
    }

    private void AddLayoutSlot_Click(object sender, RoutedEventArgs e)
    {
        _editingSlots.Add(new WindowLayoutSlot
        {
            ProcessName = "*",
            MonitorIndex = 0,
            NormalizedX = 0.0,
            NormalizedY = 0.0,
            NormalizedWidth = 0.5,
            NormalizedHeight = 1.0
        });
        BindLayoutEditorSlots();
    }

    private void RemoveLayoutSlot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int idx } || idx < 0 || idx >= _editingSlots.Count) return;
        _editingSlots.RemoveAt(idx);
        BindLayoutEditorSlots();
    }

    private void QuickLeftHalfSlot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int idx } || idx < 0 || idx >= _editingSlots.Count) return;
        var slot = _editingSlots[idx];
        slot.NormalizedX = 0.0;
        slot.NormalizedY = 0.0;
        slot.NormalizedWidth = 0.5;
        slot.NormalizedHeight = 1.0;
        BindLayoutEditorSlots();
    }

    private void QuickRightHalfSlot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int idx } || idx < 0 || idx >= _editingSlots.Count) return;
        var slot = _editingSlots[idx];
        slot.NormalizedX = 0.5;
        slot.NormalizedY = 0.0;
        slot.NormalizedWidth = 0.5;
        slot.NormalizedHeight = 1.0;
        BindLayoutEditorSlots();
    }

    private void SlotProcess_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { Tag: int idx } box && idx >= 0 && idx < _editingSlots.Count)
        {
            _editingSlots[idx].ProcessName = string.IsNullOrWhiteSpace(box.Text) ? "*" : box.Text.Trim();
            RenderLayoutPreviewCanvas();
        }
    }

    private void SlotMonitor_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { Tag: int idx } box && idx >= 0 && idx < _editingSlots.Count &&
            int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mon))
        {
            _editingSlots[idx].MonitorIndex = Math.Max(0, mon);
        }
    }

    private void SlotX_LostFocus(object sender, RoutedEventArgs e) => UpdateSlotDouble(sender, (s, v) => s.NormalizedX = Math.Clamp(v, 0.0, 0.95));
    private void SlotY_LostFocus(object sender, RoutedEventArgs e) => UpdateSlotDouble(sender, (s, v) => s.NormalizedY = Math.Clamp(v, 0.0, 0.95));
    private void SlotWidth_LostFocus(object sender, RoutedEventArgs e) => UpdateSlotDouble(sender, (s, v) => s.NormalizedWidth = Math.Clamp(v, 0.05, 1.0));
    private void SlotHeight_LostFocus(object sender, RoutedEventArgs e) => UpdateSlotDouble(sender, (s, v) => s.NormalizedHeight = Math.Clamp(v, 0.05, 1.0));

    private void UpdateSlotDouble(object sender, Action<WindowLayoutSlot, double> assign)
    {
        if (sender is TextBox { Tag: int idx } box && idx >= 0 && idx < _editingSlots.Count &&
            double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
        {
            assign(_editingSlots[idx], val);
            RenderLayoutPreviewCanvas();
        }
    }

    private async void SaveLayout_Click(object sender, RoutedEventArgs e)
    {
        await SaveCurrentLayoutAsync(applyImmediately: false);
    }

    private async void SaveAndApplyLayout_Click(object sender, RoutedEventArgs e)
    {
        await SaveCurrentLayoutAsync(applyImmediately: true);
    }

    private async Task SaveCurrentLayoutAsync(bool applyImmediately)
    {
        if (_layoutManager is null)
        {
            ShowStatus("IWindowLayoutManager is not registered.", InfoBarSeverity.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(LayoutNameBox.Text))
        {
            ShowStatus("Layout preset name is required.", InfoBarSeverity.Warning);
            return;
        }

        if (_editingSlots.Count == 0)
        {
            ShowStatus("Add at least one window slot before saving.", InfoBarSeverity.Warning);
            return;
        }

        var preset = new WindowLayoutPreset
        {
            Id = _editingLayoutId ?? $"layout-{Guid.NewGuid().ToString("N")[..8]}",
            Name = LayoutNameBox.Text.Trim(),
            Description = LayoutDescBox.Text.Trim(),
            Slots = _editingSlots.Select(s => new WindowLayoutSlot
            {
                ProcessName = s.ProcessName,
                MonitorIndex = s.MonitorIndex,
                NormalizedX = s.NormalizedX,
                NormalizedY = s.NormalizedY,
                NormalizedWidth = s.NormalizedWidth,
                NormalizedHeight = s.NormalizedHeight
            }).ToList()
        };

        await _layoutManager.SavePresetAsync(preset);
        _editingLayoutId = preset.Id;
        await RefreshAllAsync();

        if (applyImmediately)
        {
            var (count, msg) = await _layoutManager.ApplyLayoutAsync(preset.Id);
            ShowStatus($"Saved '{preset.Name}'. {msg}", count > 0 ? InfoBarSeverity.Success : InfoBarSeverity.Informational);
        }
        else
        {
            ShowStatus($"Saved window layout preset '{preset.Name}'.", InfoBarSeverity.Success);
        }
    }

    private async void CreateSnapshot_Click(object sender, RoutedEventArgs e)
    {
        if (_snapshotService is null)
        {
            ShowStatus("IDesktopSnapshotService is not registered.", InfoBarSeverity.Warning);
            return;
        }

        var name = string.IsNullOrWhiteSpace(SnapshotNameBox.Text)
            ? $"Snapshot {DateTimeOffset.Now:yyyy-MM-dd HH:mm}"
            : SnapshotNameBox.Text.Trim();

        var created = await _snapshotService.CreateSnapshotAsync(name);
        SnapshotNameBox.Text = string.Empty;
        await RefreshAllAsync();
        ShowStatus($"Created snapshot '{created.Name}' ({created.SnapshotId}).", InfoBarSeverity.Success);
    }

    private async void RestoreSnapshot_Click(object sender, RoutedEventArgs e)
    {
        if (_snapshotService is null || sender is not Button { Tag: string snapshotId }) return;

        var (ok, message) = await _snapshotService.RestoreSnapshotAsync(snapshotId);
        await RefreshAllAsync();
        ShowStatus(message, ok ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusInfoBar.Severity = severity;
        StatusInfoBar.Message = message;
        StatusInfoBar.IsOpen = true;
    }

    private static string ResolveModeGlyph(BuiltInDesktopModeKind kind) => kind switch
    {
        BuiltInDesktopModeKind.Productivity => "\uE82D",
        BuiltInDesktopModeKind.Gaming => "\uE7FC",
        BuiltInDesktopModeKind.Developer => "\uE943",
        BuiltInDesktopModeKind.Minimal => "\uE71D",
        BuiltInDesktopModeKind.Creative => "\uE790",
        BuiltInDesktopModeKind.Entertainment => "\uE714",
        BuiltInDesktopModeKind.Night => "\uE708",
        _ => "\uE8F1"
    };

    private static Brush ResolveThemeBrush(string key, Color fallback)
    {
        if (Application.Current.Resources.TryGetValue(key, out var val) && val is Brush brush)
        {
            return brush;
        }

        return new SolidColorBrush(fallback);
    }
}

public sealed class DesktopModeCardItem
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string KindGlyph { get; init; } = "\uE8F1";
    public string OriginLabel { get; init; } = "Built-in";
    public string ConfigSummary { get; init; } = string.Empty;
    public string BehaviorSummary { get; init; } = string.Empty;
    public string TriggerSummary { get; init; } = string.Empty;
    public Visibility ActiveBadgeVisibility { get; init; } = Visibility.Collapsed;
    public Visibility DeleteVisibility { get; init; } = Visibility.Collapsed;
    public Brush CardBorderBrush { get; init; } = new SolidColorBrush(Color.FromArgb(51, 243, 210, 175));
}

public sealed class WindowLayoutItem
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string SlotsSummary { get; init; } = string.Empty;
    public Visibility DeleteVisibility { get; init; } = Visibility.Collapsed;
}

public sealed class EditableLayoutSlotItem
{
    public int Index { get; init; }
    public string SlotLabel { get; init; } = string.Empty;
    public string ProcessName { get; init; } = "*";
    public string MonitorIndexText { get; init; } = "0";
    public string XText { get; init; } = "0.00";
    public string YText { get; init; } = "0.00";
    public string WidthText { get; init; } = "0.50";
    public string HeightText { get; init; } = "1.00";
}

public sealed class DesktopSnapshotItem
{
    public string SnapshotId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string TimestampText { get; init; } = string.Empty;
    public string SummaryText { get; init; } = string.Empty;
    public string ConfigPreviewText { get; init; } = string.Empty;
}
