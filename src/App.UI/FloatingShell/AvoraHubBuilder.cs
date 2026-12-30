using System.IO;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Shell;
using WinPersonalization.Platform.Windowing;
using static WinPersonalization.App.FloatingShell.AvoraHubWidgets;

namespace WinPersonalization.App.FloatingShell;

/// <summary>
/// Builds Avora Hub with genuinely distinct UI/UX architecture, geometry,
/// typography, visualizers, meters, and ornaments for every Island theme/style look.
/// </summary>
internal static class AvoraHubBuilder
{
    public static UIElement BuildAvoraHub(
        ResolvedShellPalette p,
        DesktopShellController controller,
        DynamicIslandService islandService,
        AppSettings settings,
        Windows.Graphics.RectInt32 anchorBounds,
        Func<ShellPopupKind, Windows.Graphics.RectInt32, Task> switchPopupAsync,
        Action hidePopup,
        Func<Task> rebuildAsync,
        Action<FrameworkElement> attachMotion)
    {
        var binInfo = SystemMaintenanceActions.ReadRecycleBinInfo();
        var tempInfo = SystemMaintenanceActions.EstimateUserTempSize();
        var updCount = islandService.CachedWingetUpdates.Count;
        var curVol = MasterAudioAndBrightnessService.GetMasterVolumePercent() ?? 50;
        var (brightSupported, curBright) = MasterAudioAndBrightnessService.GetMonitorBrightnessPercent();

        var quickActions = new List<HubQuickAction>
        {
            new("Look style", p.ThemeLabel, "\uE790", false, p.Accent2,
                () => switchPopupAsync(ShellPopupKind.Wallpaper, anchorBounds)),
            new("Recycle bin", binInfo.ItemCount > 0 ? $"{binInfo.ItemCount} items" : "Empty", "\uE74D", false, p.Accent3, async () =>
            {
                _ = SystemMaintenanceActions.TryEmptyRecycleBin();
                controller.ShowBriefDesktopToast("Recycle Bin Emptied");
                await rebuildAsync();
            }),
            new("Clean RAM", "Free up", "\uE9D9", false, p.Accent4, async () =>
            {
                var freed = SystemMaintenanceActions.TrimProcessWorkingSet();
                controller.ShowBriefDesktopToast($"Memory: {freed}");
                await rebuildAsync();
            }),
            new("Night light", "Windows", "\uE708", false, p.AccentColor, () =>
            {
                hidePopup();
                WindowsSystemShellActions.LaunchShellTarget("ms-settings:nightlight");
                return Task.CompletedTask;
            }),
            new("Temp size", tempInfo, "\uE74C", false, p.Accent2, () =>
            {
                hidePopup();
                WindowsSystemShellActions.LaunchShellTarget(System.IO.Path.GetTempPath());
                return Task.CompletedTask;
            }),
            new("App updates", updCount > 0 ? $"{updCount} pending" : "Check", "\uE777", updCount > 0, p.AccentColor,
                () => switchPopupAsync(ShellPopupKind.Updates, anchorBounds))
        };

        var apps = new List<HubAppItem>
        {
            new("Browser", "Web", "\uE774", "https://"),
            new("Terminal", "Term", "\uE756", "wt.exe"),
            new("File Explorer", "Files", "\uE8B7", "explorer.exe"),
            new("Notepad", "Notes", "\uE70B", "notepad.exe"),
            new("Calculator", "Calc", "\uE8EF", "calc.exe"),
            new("Settings", "Set", "\uE713", "ms-settings:")
        };

        var ctx = new HubContext
        {
            P = p,
            Controller = controller,
            IslandService = islandService,
            Settings = settings,
            AnchorBounds = anchorBounds,
            SwitchPopupAsync = switchPopupAsync,
            HidePopup = hidePopup,
            RebuildAsync = rebuildAsync,
            AttachMotion = attachMotion,
            Media = islandService.MediaProvider.Current,
            Telemetry = islandService.SharedMonitor.LatestSnapshot,
            Disk = SystemMaintenanceActions.GetSystemDiskUsage(),
            CurVol = curVol,
            BrightSupported = brightSupported,
            CurBright = curBright,
            OpenTasks = settings.DesktopShell.Tasks.Where(x => !x.IsCompleted).ToList(),
            QuickActions = quickActions,
            Apps = apps,
            UpdateCount = updCount
        };

        return p.HubLayout switch
        {
            AvoraHubLayoutKind.LiquidGlass => BuildLiquidGlassHub(ctx),
            AvoraHubLayoutKind.Material => BuildMaterialHub(ctx),
            AvoraHubLayoutKind.Arcade => BuildArcadeHub(ctx),
            AvoraHubLayoutKind.MicaQuiet => BuildMicaQuietHub(ctx),
            AvoraHubLayoutKind.Neo => BuildNeoHub(ctx),
            AvoraHubLayoutKind.Monochrome => BuildMonochromeHub(ctx),
            AvoraHubLayoutKind.Matte => BuildMatteHub(ctx),
            AvoraHubLayoutKind.Minecraft => BuildMinecraftHub(ctx),
            AvoraHubLayoutKind.Minimal => BuildMinimalHub(ctx),
            _ => BuildWarmClassicHub(ctx)
        };
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 1. LIQUID GLASS — Serene 3-column floating optical crystal control center (iOS 26 inspired)
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildLiquidGlassHub(HubContext ctx)
    {
        var p = ctx.P;
        var hub = new Grid { ColumnSpacing = 12 };
        hub.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(178) });
        hub.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hub.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(288) });

        // Col 1: Profile + Workspace
        var col1 = new StackPanel { Spacing = 10 };
        var profStack = new StackPanel { Spacing = 7, HorizontalAlignment = HorizontalAlignment.Center };
        profStack.Children.Add(BuildAvatar(ctx, 50, 15));
        profStack.Children.Add(new TextBlock { Text = ctx.UserName, FontSize = 13.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
        profStack.Children.Add(new TextBlock { Text = ctx.MachineTag, FontFamily = ctx.MonoFont, FontSize = 9.5, Foreground = p.MutedBrush, HorizontalAlignment = HorizontalAlignment.Center });
        var qRow = BuildQuickIconRow(ctx, 30, 8);
        qRow.HorizontalAlignment = HorizontalAlignment.Center;
        qRow.Margin = new Thickness(0, 2, 0, 0);
        profStack.Children.Add(qRow);
        col1.Children.Add(BuildCard(ctx, profStack, 13, elevated: true));

        var appsStack = new StackPanel { Spacing = 5 };
        appsStack.Children.Add(Eyebrow(ctx, "WORKSPACE"));
        foreach (var app in ctx.Apps) appsStack.Children.Add(MakeAppButton(ctx, app));
        col1.Children.Add(BuildCard(ctx, appsStack, 10));
        Grid.SetColumn(col1, 0);
        hub.Children.Add(col1);

        // Col 2: Clock + Weather | Dual vertical sliders | Pill-bar Media | Quick Links
        var col2 = new StackPanel { Spacing = 10 };
        var topGrid = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(114) } } };
        var cwStack = new StackPanel { Spacing = 10 };

        var clockRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        Border MakeDigit(string txt, bool accented) => new()
        {
            Padding = new Thickness(11, 5, 11, 5),
            CornerRadius = new CornerRadius(10),
            Background = accented ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight) : ControlBg(ctx),
            BorderBrush = ControlBorder(ctx),
            BorderThickness = new Thickness(0.9),
            Child = new TextBlock { Text = txt, FontFamily = ctx.MonoFont, FontSize = 21, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = accented ? p.AccentFgBrush : p.PrimaryBrush }
        };
        clockRow.Children.Add(MakeDigit(ctx.HourStr, true));
        clockRow.Children.Add(new TextBlock { Text = ":", FontSize = 19, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.MutedBrush, VerticalAlignment = VerticalAlignment.Center });
        clockRow.Children.Add(MakeDigit(ctx.MinStr, false));
        var dCol = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) };
        dCol.Children.Add(Eyebrow(ctx, $"{ctx.Now:ddd} • {ctx.AmPmStr}".ToUpperInvariant()));
        dCol.Children.Add(new TextBlock { Text = ctx.Now.ToString("MMM dd").ToUpperInvariant(), FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush });
        clockRow.Children.Add(dCol);
        cwStack.Children.Add(BuildCard(ctx, clockRow, 11, elevated: true));

        var wxRow = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        wxRow.Children.Add(new Border
        {
            Width = 40,
            Height = 40,
            CornerRadius = new CornerRadius(11),
            Background = AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight),
            BorderBrush = ControlBorder(ctx),
            BorderThickness = new Thickness(0.8),
            Child = new FontIcon { Glyph = "\uE753", FontSize = 17, Foreground = p.AccentFgBrush }
        });
        var wxInfo = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        var tempLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        tempLine.Children.Add(new TextBlock { Text = ctx.Settings.DesktopShell.WeatherTempLabel, FontSize = 21, FontWeight = Microsoft.UI.Text.FontWeights.Light, Foreground = p.PrimaryBrush });
        tempLine.Children.Add(new TextBlock { Text = ctx.Settings.DesktopShell.WeatherConditionLabel, FontSize = 11, Foreground = p.SecondaryBrush, VerticalAlignment = VerticalAlignment.Center });
        wxInfo.Children.Add(tempLine);
        wxInfo.Children.Add(new TextBlock { Text = ctx.Settings.DesktopShell.WeatherCityLabel, FontSize = 10, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(wxInfo, 1);
        wxRow.Children.Add(wxInfo);
        cwStack.Children.Add(BuildCard(ctx, wxRow, 11));
        topGrid.Children.Add(cwStack);

        var slGrid = new Grid { ColumnSpacing = 6, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        slGrid.Children.Add(BuildVerticalSliderCol(ctx, "\uE767", "", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master System Volume", 92));
        var bCol = BuildVerticalSliderCol(ctx, "\uE706", "", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, ctx.BrightSupported ? "Display Brightness" : "Unavailable", 92);
        Grid.SetColumn(bCol, 1);
        slGrid.Children.Add(bCol);
        var slCard = BuildCard(ctx, slGrid, 10, elevated: true);
        Grid.SetColumn(slCard, 1);
        topGrid.Children.Add(slCard);
        col2.Children.Add(topGrid);

        var mediaGrid = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        mediaGrid.Children.Add(new Border
        {
            Width = 64,
            Height = 64,
            CornerRadius = new CornerRadius(12),
            Background = AvoraDesignSystem.CreateControlWellBrush(p.IsLight),
            BorderBrush = ControlBorder(ctx),
            BorderThickness = new Thickness(0.9),
            Child = new FontIcon { Glyph = "\uE8D6", FontSize = 20, Foreground = p.ReadableAccentBrush }
        });
        var mRight = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        var tRow = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        var tStack = new StackPanel { Spacing = 1 };
        tStack.Children.Add(new TextBlock { Text = ctx.MediaTitle, FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        tStack.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontSize = 10.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        var lyrBtn = MakeLyricsButton(ctx);
        Grid.SetColumn(lyrBtn, 1);
        tRow.Children.Add(tStack);
        tRow.Children.Add(lyrBtn);
        mRight.Children.Add(tRow);
        mRight.Children.Add(BuildMediaVisualizer(ctx, 250, 22));
        var tr = BuildTransportRow(ctx, 26, 8);
        tr.HorizontalAlignment = HorizontalAlignment.Center;
        mRight.Children.Add(tr);
        Grid.SetColumn(mRight, 1);
        mediaGrid.Children.Add(mRight);
        col2.Children.Add(BuildCard(ctx, mediaGrid, 12, elevated: true));

        var linksStack = new StackPanel { Spacing = 7 };
        linksStack.Children.Add(Eyebrow(ctx, "QUICK LINKS"));
        var linksRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
        linksRow.Children.Add(MakeUtilityIconButton(ctx, "GitHub", "\uE774", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("https://github.com"); }, 34));
        linksRow.Children.Add(MakeUtilityIconButton(ctx, "Terminal", "\uE756", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("wt.exe"); }, 34));
        linksRow.Children.Add(MakeUtilityIconButton(ctx, "Screen Snip", "\uE722", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("ms-screenclip:"); }, 34, p.AccentColor));
        linksRow.Children.Add(MakeUtilityIconButton(ctx, "Files", "\uE8B7", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("explorer.exe"); }, 34));
        linksRow.Children.Add(MakeUtilityIconButton(ctx, "Close Hub", "\uE80A", () => ctx.HidePopup(), 34));
        linksRow.Children.Add(MakeUtilityIconButton(ctx, "Avora Studio", "\uE790", () => { ctx.HidePopup(); ctx.Controller.BringStudioToFront(); }, 34));
        linksStack.Children.Add(linksRow);
        col2.Children.Add(BuildCard(ctx, linksStack, 10));
        Grid.SetColumn(col2, 1);
        hub.Children.Add(col2);

        // Col 3: Quick Actions + Optical LED Telemetry + Up Next
        var col3 = new StackPanel { Spacing = 10 };
        var qaStack = new StackPanel { Spacing = 8 };
        qaStack.Children.Add(Eyebrow(ctx, "QUICK ACTIONS"));
        qaStack.Children.Add(BuildQuickActionGrid(ctx, cols: 2));
        col3.Children.Add(BuildCard(ctx, qaStack, 11));

        var vStack = new StackPanel { Spacing = 7 };
        vStack.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, p.AccentColor));
        vStack.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.Accent2));
        vStack.Children.Add(BuildTelemetryRow(ctx, "DISK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.Accent4));
        col3.Children.Add(BuildCard(ctx, vStack, 11));

        col3.Children.Add(BuildCard(ctx, MakeUpNextButton(ctx), 11, elevated: true));
        Grid.SetColumn(col3, 2);
        hub.Children.Add(col3);

        return hub;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 2. MATERIAL — Expressive rounded 2-row asymmetric bento + wavy scrubber + tonal pill chips
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildMaterialHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new StackPanel { Spacing = 11 };

        // Row 1: Giant organic Clock+Greeting Hero | Pill Weather Sphere | Utility Stack
        var row1 = new Grid { ColumnSpacing = 11, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(210) }, new ColumnDefinition { Width = new GridLength(180) } } };

        var heroGrid = new Grid { ColumnSpacing = 16, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        heroGrid.Children.Add(BuildAvatar(ctx, 56, 28, p.AccentColor));
        var heroText = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        heroText.Children.Add(new TextBlock { Text = $"{ctx.Now:dddd, MMMM d}", FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.AccentBrush });
        heroText.Children.Add(new TextBlock { Text = $"{ctx.HourStr}:{ctx.MinStr}  {ctx.AmPmStr}", FontSize = 31, FontWeight = Microsoft.UI.Text.FontWeights.Bold, CharacterSpacing = -20, Foreground = p.PrimaryBrush });
        heroText.Children.Add(new TextBlock { Text = $"Welcome back, {ctx.UserName}", FontSize = 11, Foreground = p.MutedBrush });
        Grid.SetColumn(heroText, 1);
        heroGrid.Children.Add(heroText);
        var heroChip = BuildBadge(ctx, "MATERIAL", p.Accent2, 9.5);
        heroChip.CornerRadius = new CornerRadius(12);
        heroChip.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(heroChip, 2);
        heroGrid.Children.Add(heroChip);
        row1.Children.Add(BuildCard(ctx, heroGrid, 15, elevated: true, radiusOverride: 24));

        var wxStack = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var wxTop = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        wxTop.Children.Add(new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(p.Accent4),
            Child = new FontIcon { Glyph = "\uE753", FontSize = 16, Foreground = InkBrushFor(p.Accent4) }
        });
        wxTop.Children.Add(new TextBlock { Text = ctx.Settings.DesktopShell.WeatherTempLabel, FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, VerticalAlignment = VerticalAlignment.Center });
        wxStack.Children.Add(wxTop);
        wxStack.Children.Add(new TextBlock { Text = $"{ctx.Settings.DesktopShell.WeatherConditionLabel} • {ctx.Settings.DesktopShell.WeatherCityLabel}", FontSize = 10.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center });
        var wxCard = BuildCard(ctx, wxStack, 13, radiusOverride: 24, bgOverride: ColorConversionHelper.Blend(p.CardBg, p.Accent2, 0.14));
        Grid.SetColumn(wxCard, 1);
        row1.Children.Add(wxCard);

        var utilStack = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        utilStack.Children.Add(Eyebrow(ctx, "CONTROLS", p.AccentColor));
        utilStack.Children.Add(BuildQuickIconRow(ctx, 36, 9));
        var utilCard = BuildCard(ctx, utilStack, 12, radiusOverride: 24);
        Grid.SetColumn(utilCard, 2);
        row1.Children.Add(utilCard);
        root.Children.Add(row1);

        // Row 2: Media Wave Player (Left) | Pastel Quick Actions + Sliders (Center) | Capsule Vitals + Apps (Right)
        var row2 = new Grid { ColumnSpacing = 11, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(308) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(252) } } };

        var mStack = new StackPanel { Spacing = 14, VerticalAlignment = VerticalAlignment.Center };
        var mTop = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        mTop.Children.Add(new Border
        {
            Width = 68,
            Height = 68,
            CornerRadius = new CornerRadius(34),
            Background = new SolidColorBrush(p.Accent3),
            Child = new FontIcon { Glyph = "\uE8D6", FontSize = 23, Foreground = InkBrushFor(p.Accent3) }
        });
        var mMeta = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        mMeta.Children.Add(Eyebrow(ctx, "NOW PLAYING", p.Accent3));
        mMeta.Children.Add(new TextBlock { Text = ctx.MediaTitle, FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        mMeta.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontSize = 11, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(mMeta, 1);
        mTop.Children.Add(mMeta);
        mStack.Children.Add(mTop);
        mStack.Children.Add(BuildMediaVisualizer(ctx, 276, 26));
        var mBot = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        mBot.Children.Add(BuildTransportRow(ctx, 34, 10));
        var mLyr = MakeLyricsButton(ctx);
        mLyr.CornerRadius = new CornerRadius(14);
        mLyr.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(mLyr, 1);
        mBot.Children.Add(mLyr);
        mStack.Children.Add(mBot);
        row2.Children.Add(BuildCard(ctx, mStack, 16, radiusOverride: 22));

        // Center: Solid pastel tonal pill Quick Actions (2x3) + Horizontal pill Sliders below
        var centerStack = new StackPanel { Spacing = 10 };
        var qaCardStack = new StackPanel { Spacing = 9 };
        qaCardStack.Children.Add(Eyebrow(ctx, "QUICK TILES", p.AccentColor));
        qaCardStack.Children.Add(BuildQuickActionGrid(ctx, cols: 2, solidTint: true, spacing: 7, padX: 10, padY: 11));
        centerStack.Children.Add(BuildCard(ctx, qaCardStack, 13, radiusOverride: 22));

        var slCardStack = new StackPanel { Spacing = 2 };
        slCardStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE767", "", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master Volume", p.AccentColor));
        slCardStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE706", "", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Display Brightness", p.Accent3));
        centerStack.Children.Add(BuildCard(ctx, slCardStack, 10, radiusOverride: 20));
        Grid.SetColumn(centerStack, 1);
        row2.Children.Add(centerStack);

        // Right: Thick organic capsule Vitals + Up Next + Wrapped App Pills
        var rightStack = new StackPanel { Spacing = 10 };
        var vitStack = new StackPanel { Spacing = 8 };
        vitStack.Children.Add(Eyebrow(ctx, "SYSTEM BALANCE", p.Accent2));
        vitStack.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, p.AccentColor));
        vitStack.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.Accent2));
        vitStack.Children.Add(BuildTelemetryRow(ctx, "DISK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.Accent3));
        rightStack.Children.Add(BuildCard(ctx, vitStack, 12, radiusOverride: 20));

        var appsGrid = new Grid { RowSpacing = 6, ColumnSpacing = 6 };
        for (var c = 0; c < 3; c++) appsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var r = 0; r < 2; r++) appsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < ctx.Apps.Count; i++)
        {
            var ab = MakeAppButton(ctx, ctx.Apps[i], compactPill: true);
            ab.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetRow(ab, i / 3);
            Grid.SetColumn(ab, i % 3);
            appsGrid.Children.Add(ab);
        }
        rightStack.Children.Add(BuildCard(ctx, appsGrid, 10, radiusOverride: 20));
        rightStack.Children.Add(BuildCard(ctx, MakeUpNextButton(ctx), 11, radiusOverride: 20, bgOverride: ColorConversionHelper.Blend(p.CardBg, p.AccentColor, 0.14)));
        Grid.SetColumn(rightStack, 2);
        row2.Children.Add(rightStack);
        root.Children.Add(row2);

        return root;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 3. ARCADE — Retro CRT marquee deck + hard-shadow cards + rainbow EQ + HP/MP/XP meters
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildArcadeHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new StackPanel { Spacing = 10 };

        // Top Arcade CRT Marquee Bar
        var marquee = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto } } };
        var p1Row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        p1Row.Children.Add(BuildBadge(ctx, "P1", p.AccentColor, 10));
        p1Row.Children.Add(new TextBlock { Text = ctx.UserName.ToUpperInvariant(), FontFamily = ctx.MonoFont, FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush, VerticalAlignment = VerticalAlignment.Center });
        marquee.Children.Add(p1Row);

        var scoreRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        scoreRow.Children.Add(new TextBlock { Text = $"{ctx.HourStr}:{ctx.MinStr}", FontFamily = ctx.MonoFont, FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(p.Accent3) });
        scoreRow.Children.Add(new TextBlock { Text = $"// {ctx.Now:ddd MMM dd}".ToUpperInvariant(), FontFamily = ctx.MonoFont, FontSize = 11, Foreground = p.Accent2Brush, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(scoreRow, 1);
        marquee.Children.Add(scoreRow);

        var wxTag = BuildBadge(ctx, $"{ctx.Settings.DesktopShell.WeatherTempLabel} • {ctx.Settings.DesktopShell.WeatherCityLabel.ToUpperInvariant()}", p.Accent2, 9.5);
        wxTag.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(wxTag, 2);
        marquee.Children.Add(wxTag);

        var uRow = BuildQuickIconRow(ctx, 29, 6);
        Grid.SetColumn(uRow, 3);
        marquee.Children.Add(uRow);
        root.Children.Add(BuildCard(ctx, marquee, 10, bgOverride: ColorConversionHelper.Blend(p.CardBg, p.Accent4, 0.14)));

        // Main 3-Col Stacked Deck
        var deck = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(222) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(226) } } };

        // Left: Cartridge Launcher 2x3 + Quest Box
        var lStack = new StackPanel { Spacing = 10 };
        var appStack = new StackPanel { Spacing = 7 };
        appStack.Children.Add(Eyebrow(ctx, "LOAD // CARTRIDGE", p.Accent2));
        var appGrid = new Grid { RowSpacing = 6, ColumnSpacing = 6 };
        appGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        appGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var r = 0; r < 3; r++) appGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < ctx.Apps.Count; i++)
        {
            var ab = MakeAppButton(ctx, ctx.Apps[i], compactPill: true);
            ab.HorizontalAlignment = HorizontalAlignment.Stretch;
            ab.Padding = new Thickness(8, 9, 8, 9);
            Grid.SetRow(ab, i / 2);
            Grid.SetColumn(ab, i % 2);
            appGrid.Children.Add(ab);
        }
        appStack.Children.Add(appGrid);
        lStack.Children.Add(BuildCard(ctx, appStack, 10));

        var hostInfo = new StackPanel { Spacing = 4 };
        hostInfo.Children.Add(Eyebrow(ctx, "HOST // TELEMETRY", p.Accent2));
        hostInfo.Children.Add(new TextBlock { Text = $"{ctx.MachineTag.ToUpperInvariant()}  •  READY", FontFamily = ctx.MonoFont, FontSize = 10.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        hostInfo.Children.Add(new TextBlock { Text = $"{ctx.Disk.DriveLabel} {ctx.Disk.DetailText}", FontFamily = ctx.MonoFont, FontSize = 9.5, Foreground = p.Accent3Brush, TextTrimming = TextTrimming.CharacterEllipsis });
        lStack.Children.Add(BuildCard(ctx, hostInfo, 10));

        lStack.Children.Add(BuildCard(ctx, MakeUpNextButton(ctx), 11));
        deck.Children.Add(lStack);

        // Center: Rainbow EQ Soundstage + Vivid Chunky Turbo Triggers
        var cStack = new StackPanel { Spacing = 10 };
        var soundStack = new StackPanel { Spacing = 8 };
        var sHdr = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        var sTitle = new StackPanel { Spacing = 1 };
        sTitle.Children.Add(Eyebrow(ctx, "SOUNDSTAGE // STEREO", p.AccentColor));
        sTitle.Children.Add(new TextBlock { Text = ctx.MediaTitle.ToUpperInvariant(), FontFamily = ctx.MonoFont, FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        sTitle.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontFamily = ctx.MonoFont, FontSize = 9.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        var lBtn = MakeLyricsButton(ctx);
        Grid.SetColumn(lBtn, 1);
        sHdr.Children.Add(sTitle);
        sHdr.Children.Add(lBtn);
        soundStack.Children.Add(sHdr);
        soundStack.Children.Add(BuildMediaVisualizer(ctx, 360, 30));
        var tRow = BuildTransportRow(ctx, 29, 8);
        tRow.HorizontalAlignment = HorizontalAlignment.Center;
        soundStack.Children.Add(tRow);
        cStack.Children.Add(BuildCard(ctx, soundStack, 12));

        var qaStack = new StackPanel { Spacing = 8 };
        qaStack.Children.Add(Eyebrow(ctx, "TURBO ACTIONS", p.Accent3));
        qaStack.Children.Add(BuildQuickActionGrid(ctx, cols: 3, solidTint: true, spacing: 7, padX: 7, padY: 12));
        cStack.Children.Add(BuildCard(ctx, qaStack, 11));
        Grid.SetColumn(cStack, 1);
        deck.Children.Add(cStack);

        // Right: Dual Arcade Faders + HP/MP/XP Telemetry
        var rStack = new StackPanel { Spacing = 10 };
        var fadGrid = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        fadGrid.Children.Add(BuildVerticalSliderCol(ctx, "\uE767", "VOL", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master Volume", 120, p.AccentColor));
        var bFad = BuildVerticalSliderCol(ctx, "\uE706", "BRT", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Display Brightness", 120, p.Accent3);
        Grid.SetColumn(bFad, 1);
        fadGrid.Children.Add(bFad);
        rStack.Children.Add(BuildCard(ctx, fadGrid, 10));

        var hpStack = new StackPanel { Spacing = 8 };
        hpStack.Children.Add(Eyebrow(ctx, "STATUS // BARS", p.Accent4));
        hpStack.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, p.AccentColor));
        hpStack.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.Accent2));
        hpStack.Children.Add(BuildTelemetryRow(ctx, "DSK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.Accent3));
        rStack.Children.Add(BuildCard(ctx, hpStack, 11));
        Grid.SetColumn(rStack, 2);
        deck.Children.Add(rStack);

        root.Children.Add(deck);
        return root;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 4. MICA QUIET — Native Windows 11 Fluent Control Center (Quick Settings 2-column split)
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildMicaQuietHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new Grid { ColumnSpacing = 14 };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(396) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left: Classic Windows 11 Quick Settings 3x2 + Horizontal Fluent Sliders + Docked Media
        var left = new StackPanel { Spacing = 10 };
        var qsStack = new StackPanel { Spacing = 9 };
        qsStack.Children.Add(Eyebrow(ctx, "QUICK SETTINGS"));
        qsStack.Children.Add(BuildQuickActionGrid(ctx, cols: 2, solidTint: false, spacing: 7, padX: 9, padY: 8));
        left.Children.Add(BuildCard(ctx, qsStack, 12));

        var slStack = new StackPanel { Spacing = 4 };
        slStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE767", "", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master System Volume", p.AccentColor));
        slStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE706", "", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Display Brightness", p.AccentColor));
        left.Children.Add(BuildCard(ctx, slStack, 11));

        var mStack = new StackPanel { Spacing = 7 };
        var mTop = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        mTop.Children.Add(new Border
        {
            Width = 38,
            Height = 38,
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.AccentColor, 0.22)),
            Child = new FontIcon { Glyph = "\uE8D6", FontSize = 15, Foreground = p.ReadableAccentBrush }
        });
        var mMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        mMeta.Children.Add(new TextBlock { Text = ctx.MediaTitle, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        mMeta.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontSize = 10, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(mMeta, 1);
        mTop.Children.Add(mMeta);
        var tr = BuildTransportRow(ctx, 26, 5);
        Grid.SetColumn(tr, 2);
        mTop.Children.Add(tr);
        mStack.Children.Add(mTop);
        var pRow = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        pRow.Children.Add(BuildMediaVisualizer(ctx, 280, 14));
        var lBtn = MakeLyricsButton(ctx);
        Grid.SetColumn(lBtn, 1);
        pRow.Children.Add(lBtn);
        mStack.Children.Add(pRow);
        left.Children.Add(BuildCard(ctx, mStack, 12));
        root.Children.Add(left);

        // Right: Fluent Time+Weather Banner | System Health | Pinned Apps 3x2 | User + Up Next Footer
        var right = new StackPanel { Spacing = 10 };
        var banGrid = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        var tCol = new StackPanel { Spacing = 1 };
        tCol.Children.Add(new TextBlock { Text = $"{ctx.HourStr}:{ctx.MinStr}", FontSize = 34, FontWeight = Microsoft.UI.Text.FontWeights.Light, CharacterSpacing = -20, Foreground = p.PrimaryBrush });
        tCol.Children.Add(new TextBlock { Text = ctx.Now.ToString("dddd, MMMM d"), FontSize = 11.5, Foreground = p.SecondaryBrush });
        banGrid.Children.Add(tCol);
        var wxCol = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var wxLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        wxLine.Children.Add(new FontIcon { Glyph = "\uE753", FontSize = 16, Foreground = p.Accent2Brush });
        wxLine.Children.Add(new TextBlock { Text = ctx.Settings.DesktopShell.WeatherTempLabel, FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.Light, Foreground = p.PrimaryBrush });
        wxCol.Children.Add(wxLine);
        wxCol.Children.Add(new TextBlock { Text = $"{ctx.Settings.DesktopShell.WeatherConditionLabel} • {ctx.Settings.DesktopShell.WeatherCityLabel}", FontSize = 10, Foreground = p.MutedBrush, HorizontalAlignment = HorizontalAlignment.Right });
        Grid.SetColumn(wxCol, 1);
        banGrid.Children.Add(wxCol);
        right.Children.Add(BuildCard(ctx, banGrid, 14));

        var sysStack = new StackPanel { Spacing = 9 };
        sysStack.Children.Add(Eyebrow(ctx, "SYSTEM HEALTH"));
        sysStack.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, p.AccentColor));
        sysStack.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.Accent4));
        sysStack.Children.Add(BuildTelemetryRow(ctx, "DISK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.Accent2));
        right.Children.Add(BuildCard(ctx, sysStack, 13));

        var pinStack = new StackPanel { Spacing = 7 };
        pinStack.Children.Add(Eyebrow(ctx, "PINNED APPS"));
        var pGrid = new Grid { RowSpacing = 6, ColumnSpacing = 6 };
        for (var c = 0; c < 3; c++) pGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var r = 0; r < 2; r++) pGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < ctx.Apps.Count; i++)
        {
            var ab = MakeAppButton(ctx, ctx.Apps[i], compactPill: true);
            ab.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetRow(ab, i / 3);
            Grid.SetColumn(ab, i % 3);
            pGrid.Children.Add(ab);
        }
        pinStack.Children.Add(pGrid);
        right.Children.Add(BuildCard(ctx, pinStack, 11));

        var footGrid = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        footGrid.Children.Add(BuildAvatar(ctx, 32, 16));
        var sep = new Border { Width = 1, Height = 22, Background = p.BorderBrush, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(sep, 1);
        footGrid.Children.Add(sep);
        var taskBtn = MakeUpNextButton(ctx, compact: true);
        Grid.SetColumn(taskBtn, 2);
        footGrid.Children.Add(taskBtn);
        var uRow = BuildQuickIconRow(ctx, 28, 5);
        uRow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(uRow, 3);
        footGrid.Children.Add(uRow);
        right.Children.Add(BuildCard(ctx, footGrid, 9));

        Grid.SetColumn(right, 1);
        root.Children.Add(right);
        return root;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 5. NEO — Numbered [01]..[06] blueprint grid with color header stripes & hard offset shadows
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildNeoHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new StackPanel { Spacing = 10 };

        var row1 = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(240) }, new ColumnDefinition { Width = new GridLength(334) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };

        // [01] TIME & ID
        var idBody = new StackPanel { Spacing = 7 };
        var idTop = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        idTop.Children.Add(BuildAvatar(ctx, 36, 5, p.Accent2));
        var clkStack = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        clkStack.Children.Add(new TextBlock { Text = $"{ctx.HourStr}:{ctx.MinStr}", FontFamily = ctx.MonoFont, FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush });
        clkStack.Children.Add(new TextBlock { Text = $"{ctx.Now:ddd dd MMM}".ToUpperInvariant() + $" • {ctx.UserName.ToUpperInvariant()}", FontFamily = ctx.MonoFont, FontSize = 9.0, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(clkStack, 1);
        idTop.Children.Add(clkStack);
        idBody.Children.Add(idTop);
        idBody.Children.Add(BuildQuickIconRow(ctx, 28, 7));
        row1.Children.Add(BuildNeoNumberedCard(ctx, "[01]", "SYS // CLOCK", p.AccentColor, idBody, 10));

        // [02] AUDIO DECK
        var audBody = new StackPanel { Spacing = 6 };
        var audHdr = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        var audMeta = new StackPanel { Spacing = 0 };
        audMeta.Children.Add(new TextBlock { Text = ctx.MediaTitle, FontFamily = ctx.MonoFont, FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        audMeta.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontFamily = ctx.MonoFont, FontSize = 9.2, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        var lBtn = MakeLyricsButton(ctx);
        Grid.SetColumn(lBtn, 1);
        audHdr.Children.Add(audMeta);
        audHdr.Children.Add(lBtn);
        audBody.Children.Add(audHdr);
        audBody.Children.Add(BuildMediaVisualizer(ctx, 290, 22));
        var tr = BuildTransportRow(ctx, 24, 6);
        audBody.Children.Add(tr);
        var audCard = BuildNeoNumberedCard(ctx, "[02]", "AUDIO_DECK", p.Accent2, audBody, 10);
        Grid.SetColumn(audCard, 1);
        row1.Children.Add(audCard);

        // [03] LEVELS & SKY
        var lvlBody = new StackPanel { Spacing = 4 };
        lvlBody.Children.Add(BuildHorizontalSliderRow(ctx, "\uE767", "VOL", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master Volume", p.AccentColor));
        lvlBody.Children.Add(BuildHorizontalSliderRow(ctx, "\uE706", "BRT", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Display Brightness", p.Accent3));
        lvlBody.Children.Add(new TextBlock
        {
            Text = $"WX> {ctx.Settings.DesktopShell.WeatherTempLabel} • {ctx.Settings.DesktopShell.WeatherConditionLabel} • {ctx.Settings.DesktopShell.WeatherCityLabel}",
            FontFamily = ctx.MonoFont,
            FontSize = 9.5,
            Foreground = p.SecondaryBrush,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0)
        });
        var lvlCard = BuildNeoNumberedCard(ctx, "[03]", "LEVELS // WX", p.Accent3, lvlBody, 9);
        Grid.SetColumn(lvlCard, 2);
        row1.Children.Add(lvlCard);
        root.Children.Add(row1);

        // Row 2: [04] WORKSPACE | [05] COMMANDS | [06] TELEMETRY & QUEUE
        var row2 = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(210) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(250) } } };

        var wsStack = new StackPanel { Spacing = 4.5 };
        foreach (var app in ctx.Apps) wsStack.Children.Add(MakeAppButton(ctx, app, compactPill: false, showGlyphPrefix: true));
        row2.Children.Add(BuildNeoNumberedCard(ctx, "[04]", "WORKSPACE", p.Accent4, wsStack, 9));

        var cmdCard = BuildNeoNumberedCard(ctx, "[05]", "COMMANDS", p.AccentColor, BuildQuickActionGrid(ctx, cols: 2, solidTint: true, spacing: 8, padX: 8, padY: 16), 11);
        Grid.SetColumn(cmdCard, 1);
        row2.Children.Add(cmdCard);

        var telBody = new StackPanel { Spacing = 10 };
        telBody.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, p.AccentColor));
        telBody.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.Accent2));
        telBody.Children.Add(BuildTelemetryRow(ctx, "DSK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.Accent3));
        telBody.Children.Add(new Border { Height = 1.5, Background = p.BorderBrush, Margin = new Thickness(0, 4, 0, 2) });
        telBody.Children.Add(MakeUpNextButton(ctx));
        var telCard = BuildNeoNumberedCard(ctx, "[06]", "TELEMETRY", p.Accent2, telBody, 11);
        Grid.SetColumn(telCard, 2);
        row2.Children.Add(telCard);

        root.Children.Add(row2);
        return root;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 6. MONOCHROME — Nothing OS stark 2-column OLED console + dot-matrix EQ & dot-matrix LEDs
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildMonochromeHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new Grid { ColumnSpacing = 14 };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(334) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left: Giant OLED Clock + Red Colon | Weather | 14-Dot Telemetry Matrix | Up Next
        var left = new StackPanel { Spacing = 12 };
        var clkStack = new StackPanel { Spacing = 6 };
        var liveHdr = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        liveHdr.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = p.AccentBrush, VerticalAlignment = VerticalAlignment.Center });
        liveHdr.Children.Add(Eyebrow(ctx, $"{ctx.Now:dddd}  //  {ctx.AmPmStr}".ToUpperInvariant()));
        clkStack.Children.Add(liveHdr);

        var bigClock = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        bigClock.Children.Add(new TextBlock { Text = ctx.HourStr, FontFamily = ctx.MonoFont, FontSize = 54, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush });
        var colonStack = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        colonStack.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = p.AccentBrush });
        colonStack.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = p.AccentBrush });
        bigClock.Children.Add(colonStack);
        bigClock.Children.Add(new TextBlock { Text = ctx.MinStr, FontFamily = ctx.MonoFont, FontSize = 54, FontWeight = Microsoft.UI.Text.FontWeights.Light, Foreground = p.SecondaryBrush });
        clkStack.Children.Add(bigClock);

        var wxLine = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        wxLine.Children.Add(new TextBlock { Text = $"{ctx.Now:MMM dd, yyyy}".ToUpperInvariant(), FontFamily = ctx.MonoFont, FontSize = 11, Foreground = p.MutedBrush, VerticalAlignment = VerticalAlignment.Center });
        var wxChip = new TextBlock { Text = $"{ctx.Settings.DesktopShell.WeatherTempLabel}  {ctx.Settings.DesktopShell.WeatherCityLabel.ToUpperInvariant()}", FontFamily = ctx.MonoFont, FontSize = 11, Foreground = p.PrimaryBrush, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(wxChip, 1);
        wxLine.Children.Add(wxChip);
        clkStack.Children.Add(new Border { Height = 1, Background = p.BorderBrush, Margin = new Thickness(0, 4, 0, 4) });
        clkStack.Children.Add(wxLine);
        left.Children.Add(BuildCard(ctx, clkStack, 16));

        var dotStack = new StackPanel { Spacing = 13 };
        dotStack.Children.Add(Eyebrow(ctx, "MATRIX // VITALS"));
        dotStack.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, p.PrimaryText));
        dotStack.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.PrimaryText));
        dotStack.Children.Add(BuildTelemetryRow(ctx, "DSK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.PrimaryText));
        left.Children.Add(BuildCard(ctx, dotStack, 15));

        var monoFoot = new StackPanel { Spacing = 8 };
        var idLine = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        idLine.Children.Add(Eyebrow(ctx, $"{ctx.UserName.ToUpperInvariant()} // {ctx.MachineTag.ToUpperInvariant()}"));
        var memBadge = new TextBlock { Text = $"{ctx.Disk.DriveLabel} {ctx.Disk.UsedPercent:F0}%", FontFamily = ctx.MonoFont, FontSize = 9.0, Foreground = p.MutedBrush };
        Grid.SetColumn(memBadge, 1);
        idLine.Children.Add(memBadge);
        monoFoot.Children.Add(idLine);
        monoFoot.Children.Add(new Border { Height = 1, Background = p.BorderBrush });
        monoFoot.Children.Add(MakeUpNextButton(ctx));
        left.Children.Add(BuildCard(ctx, monoFoot, 14));
        root.Children.Add(left);

        // Right: Dot-Matrix Audio Deck | Hairline Sliders | Stark 2x3 Actions | Circular Dock Rail
        var right = new StackPanel { Spacing = 12 };
        var audStack = new StackPanel { Spacing = 10 };
        var aHdr = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        aHdr.Children.Add(new Border
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(21),
            Background = new SolidColorBrush(Color.FromArgb(255, 24, 24, 28)),
            BorderBrush = p.AccentBrush,
            BorderThickness = new Thickness(1.2),
            Child = new Ellipse { Width = 10, Height = 10, Fill = p.AccentBrush }
        });
        var aMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        aMeta.Children.Add(Eyebrow(ctx, "PLAYBACK // DOT MATRIX"));
        aMeta.Children.Add(new TextBlock { Text = ctx.MediaTitle.ToUpperInvariant(), FontFamily = ctx.MonoFont, FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        aMeta.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontFamily = ctx.MonoFont, FontSize = 10, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(aMeta, 1);
        aHdr.Children.Add(aMeta);
        var lBtn = MakeLyricsButton(ctx);
        lBtn.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(lBtn, 2);
        aHdr.Children.Add(lBtn);
        audStack.Children.Add(aHdr);
        audStack.Children.Add(BuildMediaVisualizer(ctx, 470, 28));
        var aBot = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        aBot.Children.Add(BuildTransportRow(ctx, 29, 8));
        var sLine = new TextBlock { Text = $"{(ctx.Media.IsPlaying ? "ACTIVE" : "IDLE")}", FontFamily = ctx.MonoFont, FontSize = 9.5, CharacterSpacing = 120, Foreground = ctx.Media.IsPlaying ? p.AccentBrush : p.MutedBrush, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(sLine, 1);
        aBot.Children.Add(sLine);
        audStack.Children.Add(aBot);
        right.Children.Add(BuildCard(ctx, audStack, 14));

        var slStack = new StackPanel { Spacing = 2 };
        slStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE767", "VOL", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master Volume", p.PrimaryText));
        slStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE706", "BRT", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Display Brightness", p.AccentColor));
        right.Children.Add(BuildCard(ctx, slStack, 10));

        right.Children.Add(BuildCard(ctx, BuildQuickActionGrid(ctx, cols: 3, solidTint: false, spacing: 7, padX: 9, padY: 8), 11));

        // Icon-Only Circular Dock Rail
        var dockGrid = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        var appIcons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        foreach (var app in ctx.Apps)
        {
            appIcons.Children.Add(MakeUtilityIconButton(ctx, app.Label, app.Glyph, () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget(app.Target); }, 34));
        }
        dockGrid.Children.Add(appIcons);
        var utilIcons = BuildQuickIconRow(ctx, 34, 8);
        Grid.SetColumn(utilIcons, 1);
        dockGrid.Children.Add(utilIcons);
        right.Children.Add(BuildCard(ctx, dockGrid, 10));

        Grid.SetColumn(right, 1);
        root.Children.Add(right);
        return root;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 7. MATTE — Braun / Teenage Engineering industrial studio console + mountain waveform
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildMatteHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new StackPanel { Spacing = 11 };

        // Top Hardware Readout & Fader Bar
        var topBar = new Grid { ColumnSpacing = 18, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        var idStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        idStack.Children.Add(BuildAvatar(ctx, 34, 9));
        var clkStack = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        clkStack.Children.Add(new TextBlock { Text = $"{ctx.HourStr}:{ctx.MinStr}", FontFamily = ctx.MonoFont, FontSize = 21, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush });
        clkStack.Children.Add(new TextBlock { Text = $"{ctx.Now:ddd MMM dd}".ToUpperInvariant(), FontFamily = ctx.MonoFont, FontSize = 9.0, Foreground = p.MutedBrush });
        idStack.Children.Add(clkStack);
        topBar.Children.Add(idStack);

        var wxChip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        wxChip.Children.Add(new FontIcon { Glyph = "\uE753", FontSize = 14, Foreground = p.Accent2Brush });
        wxChip.Children.Add(new TextBlock { Text = $"{ctx.Settings.DesktopShell.WeatherTempLabel}  {ctx.Settings.DesktopShell.WeatherConditionLabel}", FontSize = 11.5, Foreground = p.SecondaryBrush, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(wxChip, 1);
        topBar.Children.Add(wxChip);

        var faders = new Grid { ColumnSpacing = 22, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, VerticalAlignment = VerticalAlignment.Center };
        faders.Children.Add(BuildHorizontalSliderRow(ctx, "\uE767", "V", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master Volume", p.AccentColor));
        var bSl = BuildHorizontalSliderRow(ctx, "\uE706", "B", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Display Brightness", p.Accent2);
        Grid.SetColumn(bSl, 1);
        faders.Children.Add(bSl);
        Grid.SetColumn(faders, 2);
        topBar.Children.Add(faders);

        var uRow = BuildQuickIconRow(ctx, 29, 6);
        Grid.SetColumn(uRow, 3);
        topBar.Children.Add(uRow);
        root.Children.Add(BuildCard(ctx, topBar, 11));

        // Middle: Wide Mountain-Waveform Audio Unit | 2x3 LED-Dot Hardware Pads
        var mid = new Grid { ColumnSpacing = 11, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(346) } } };

        var audStack = new StackPanel { Spacing = 10 };
        var aTop = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        aTop.Children.Add(new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.AccentColor, 0.22)),
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            Child = new FontIcon { Glyph = "\uE8D6", FontSize = 18, Foreground = p.ReadableAccentBrush }
        });
        var aMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        aMeta.Children.Add(Eyebrow(ctx, "STUDIO MONITOR"));
        aMeta.Children.Add(new TextBlock { Text = ctx.MediaTitle, FontSize = 13.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        aMeta.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontSize = 10.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(aMeta, 1);
        aTop.Children.Add(aMeta);
        var lBtn = MakeLyricsButton(ctx);
        lBtn.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(lBtn, 2);
        aTop.Children.Add(lBtn);
        audStack.Children.Add(aTop);
        audStack.Children.Add(BuildMediaVisualizer(ctx, 480, 44));
        var trRow = BuildTransportRow(ctx, 30, 8);
        trRow.HorizontalAlignment = HorizontalAlignment.Center;
        audStack.Children.Add(trRow);
        mid.Children.Add(BuildCard(ctx, audStack, 14));

        var padStack = new StackPanel { Spacing = 9 };
        padStack.Children.Add(Eyebrow(ctx, "CONSOLE SWITCHES"));
        padStack.Children.Add(BuildQuickActionGrid(ctx, cols: 2, solidTint: false, spacing: 7, padX: 10, padY: 11));
        var padCard = BuildCard(ctx, padStack, 13);
        Grid.SetColumn(padCard, 1);
        mid.Children.Add(padCard);
        root.Children.Add(mid);

        // Bottom: 3 Large Numeric Precision Gauges + Inline Workspace Strip
        var gauges = new Grid { ColumnSpacing = 11, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(244) } } };
        FrameworkElement MakeGauge(string label, string val, double frac, Color col)
        {
            var st = new StackPanel { Spacing = 6 };
            var hdr = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
            hdr.Children.Add(Eyebrow(ctx, label));
            var vTxt = new TextBlock { Text = val, FontFamily = ctx.MonoFont, FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.Light, Foreground = p.PrimaryBrush };
            Grid.SetColumn(vTxt, 1);
            hdr.Children.Add(vTxt);
            st.Children.Add(hdr);
            var bar = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = p.PillIdleBrush };
            var fg = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(Math.Max(0.03, Math.Clamp(frac, 0, 1)), GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(Math.Max(0.01, 1.0 - Math.Clamp(frac, 0, 1)), GridUnitType.Star) } } };
            fg.Children.Add(new Border { CornerRadius = new CornerRadius(2.5), Background = new SolidColorBrush(col) });
            bar.Child = fg;
            st.Children.Add(bar);
            return BuildCard(ctx, st, 11);
        }

        gauges.Children.Add(MakeGauge("CPU LOAD", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, p.AccentColor));
        var ramG = MakeGauge("MEMORY", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, p.Accent2);
        Grid.SetColumn(ramG, 1);
        gauges.Children.Add(ramG);
        var dskG = MakeGauge("STORAGE", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, p.Accent3);
        Grid.SetColumn(dskG, 2);
        gauges.Children.Add(dskG);
        var upNext = BuildCard(ctx, MakeUpNextButton(ctx), 11);
        Grid.SetColumn(upNext, 3);
        gauges.Children.Add(upNext);
        root.Children.Add(gauges);

        // Sleek Inline Launcher Rail
        var rail = new Grid { ColumnSpacing = 7 };
        for (var i = 0; i < ctx.Apps.Count; i++)
        {
            rail.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var ab = MakeAppButton(ctx, ctx.Apps[i], compactPill: true);
            ab.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetColumn(ab, i);
            rail.Children.Add(ab);
        }
        root.Children.Add(BuildCard(ctx, rail, 7));

        return root;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 8. MINECRAFT — Overworld beveled crafting HUD + 20-seg XP bar + 9-slot numbered hotbar
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildMinecraftHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new StackPanel { Spacing = 9 };

        // Row 1: Furnace Clock Slot | Biome Weather Slot | Potion Sliders + Mode Icons
        var row1 = new Grid { ColumnSpacing = 9, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(240) }, new ColumnDefinition { Width = new GridLength(222) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };

        var clkGrid = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        clkGrid.Children.Add(BuildAvatar(ctx, 44, 0, p.AccentColor));
        var clkInfo = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        clkInfo.Children.Add(new TextBlock { Text = $"{ctx.HourStr}:{ctx.MinStr} {ctx.AmPmStr}", FontFamily = ctx.MonoFont, FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(p.Accent3) });
        clkInfo.Children.Add(new TextBlock { Text = $"DAY • {ctx.Now:ddd MMM dd}".ToUpperInvariant(), FontFamily = ctx.MonoFont, FontSize = 9.5, Foreground = p.SecondaryBrush });
        Grid.SetColumn(clkInfo, 1);
        clkGrid.Children.Add(clkInfo);
        row1.Children.Add(BuildCard(ctx, clkGrid, 11));

        var wxGrid = new Grid { ColumnSpacing = 9, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        wxGrid.Children.Add(new Border
        {
            Width = 38,
            Height = 38,
            Background = new SolidColorBrush(p.AccentColor),
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1.5),
            Child = new FontIcon { Glyph = "\uE753", FontSize = 16, Foreground = InkBrushFor(p.AccentColor) }
        });
        var wxMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 0 };
        wxMeta.Children.Add(new TextBlock { Text = ctx.Settings.DesktopShell.WeatherTempLabel, FontFamily = ctx.MonoFont, FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush });
        wxMeta.Children.Add(new TextBlock { Text = $"{ctx.Settings.DesktopShell.WeatherConditionLabel} • {ctx.Settings.DesktopShell.WeatherCityLabel}", FontFamily = ctx.MonoFont, FontSize = 9.0, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(wxMeta, 1);
        wxGrid.Children.Add(wxMeta);
        var wxCard = BuildCard(ctx, wxGrid, 11);
        Grid.SetColumn(wxCard, 1);
        row1.Children.Add(wxCard);

        var potStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        potStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE767", "VOL", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Volume", p.AccentColor));
        potStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE706", "BRT", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Brightness", p.Accent3));
        var potCard = BuildCard(ctx, potStack, 8);
        Grid.SetColumn(potCard, 2);
        row1.Children.Add(potCard);
        root.Children.Add(row1);

        // Row 2: Jukebox Music Block (XP Bar!) | 2x3 Crafting Grid Quick Actions + Quests
        var row2 = new Grid { ColumnSpacing = 9, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(334) } } };

        var jukeStack = new StackPanel { Spacing = 9 };
        var jHdr = new Grid { ColumnSpacing = 11, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        jHdr.Children.Add(new Border
        {
            Width = 48,
            Height = 48,
            Background = new SolidColorBrush(Color.FromArgb(255, 22, 26, 20)),
            BorderBrush = new SolidColorBrush(p.Accent2),
            BorderThickness = new Thickness(2),
            Child = new FontIcon { Glyph = "\uE8D6", FontSize = 19, Foreground = new SolidColorBrush(p.Accent2) }
        });
        var jMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        jMeta.Children.Add(Eyebrow(ctx, "JUKEBOX // MUSIC DISC", p.AccentColor));
        jMeta.Children.Add(new TextBlock { Text = ctx.MediaTitle, FontFamily = ctx.MonoFont, FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        jMeta.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontFamily = ctx.MonoFont, FontSize = 9.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(jMeta, 1);
        jHdr.Children.Add(jMeta);
        var jLyr = MakeLyricsButton(ctx);
        jLyr.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(jLyr, 2);
        jHdr.Children.Add(jLyr);
        jukeStack.Children.Add(jHdr);

        var xpLblRow = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        xpLblRow.Children.Add(Eyebrow(ctx, "EXPERIENCE PROGRESS", p.AccentColor));
        var xpPct = new TextBlock { Text = $"LVL {(int)Math.Round(ctx.MediaProgress * 100)}", FontFamily = ctx.MonoFont, FontSize = 9.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromArgb(255, 126, 232, 86)) };
        Grid.SetColumn(xpPct, 1);
        xpLblRow.Children.Add(xpPct);
        jukeStack.Children.Add(xpLblRow);
        jukeStack.Children.Add(BuildMediaVisualizer(ctx, 450, 16));

        var jTr = BuildTransportRow(ctx, 29, 8);
        jTr.HorizontalAlignment = HorizontalAlignment.Center;
        jukeStack.Children.Add(jTr);

        // RPG Vitals inside bottom of left zone so row heights match crafting deck cleanly
        jukeStack.Children.Add(new Border { Height = 1.5, Background = p.BorderBrush, Margin = new Thickness(0, 2, 0, 2) });
        jukeStack.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, Color.FromArgb(255, 126, 232, 86)));
        jukeStack.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.Accent2));
        jukeStack.Children.Add(BuildTelemetryRow(ctx, "DISK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.Accent3));
        row2.Children.Add(BuildCard(ctx, jukeStack, 12));

        var craftStack = new StackPanel { Spacing = 8 };
        craftStack.Children.Add(Eyebrow(ctx, "CRAFTING // ACTIONS", p.Accent3));
        craftStack.Children.Add(BuildQuickActionGrid(ctx, cols: 2, solidTint: false, spacing: 6, padX: 8, padY: 9));
        craftStack.Children.Add(new Border { Height = 1.5, Background = p.BorderBrush, Margin = new Thickness(0, 2, 0, 0) });
        craftStack.Children.Add(MakeUpNextButton(ctx));
        var craftCard = BuildCard(ctx, craftStack, 11);
        Grid.SetColumn(craftCard, 1);
        row2.Children.Add(craftCard);
        root.Children.Add(row2);

        // Row 3: Authentic 9-Slot Numbered Minecraft Hotbar Dock!
        var hotbar = new Grid { ColumnSpacing = 4 };
        var slots = new List<(string Label, string Glyph, Action Act, bool Active)>
        {
            ("Browser", "\uE774", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("https://"); }, true),
            ("Terminal", "\uE756", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("wt.exe"); }, false),
            ("Files", "\uE8B7", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("explorer.exe"); }, false),
            ("Notepad", "\uE70B", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("notepad.exe"); }, false),
            ("Calc", "\uE8EF", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("calc.exe"); }, false),
            ("Settings", "\uE713", () => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget("ms-settings:"); }, false),
            ("Mode", p.IsLight ? "\uE708" : "\uE706", () => _ = ctx.Controller.ToggleLightDarkThemeAsync(), false),
            ("Walls", "\uEB9F", () => _ = ctx.SwitchPopupAsync(ShellPopupKind.Wallpaper, ctx.AnchorBounds), false),
            ("Studio", "\uE790", () => { ctx.HidePopup(); ctx.Controller.BringStudioToFront(); }, false)
        };
        for (var i = 0; i < slots.Count; i++)
        {
            var s = slots[i];
            hotbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Padding = new Thickness(4, 3, 4, 5),
                CornerRadius = new CornerRadius(0),
                Background = new SolidColorBrush(s.Active ? Color.FromArgb(255, 58, 72, 50) : Color.FromArgb(255, 42, 46, 40)),
                BorderBrush = new SolidColorBrush(s.Active ? Color.FromArgb(255, 198, 224, 168) : Color.FromArgb(255, 11, 12, 10)),
                BorderThickness = new Thickness(s.Active ? 2 : 1.5)
            };
            var inner = new Grid();
            inner.Children.Add(new TextBlock
            {
                Text = (i + 1).ToString(),
                FontFamily = ctx.MonoFont,
                FontSize = 8.5,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = s.Active ? new SolidColorBrush(Color.FromArgb(255, 198, 224, 168)) : p.MutedBrush,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(1, -1, 0, 0)
            });
            var contentStack = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
            contentStack.Children.Add(new FontIcon { Glyph = s.Glyph, FontSize = 13, Foreground = s.Active ? new SolidColorBrush(Color.FromArgb(255, 126, 232, 86)) : p.PrimaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            contentStack.Children.Add(new TextBlock { Text = s.Label, FontFamily = ctx.MonoFont, FontSize = 8.5, Foreground = p.SecondaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            inner.Children.Add(contentStack);
            btn.Content = inner;
            btn.Click += (_, _) => s.Act();
            ctx.AttachMotion(btn);
            ToolTipService.SetToolTip(btn, $"Slot {i + 1}: {s.Label}");
            Grid.SetColumn(btn, i);
            hotbar.Children.Add(btn);
        }
        root.Children.Add(BuildCard(ctx, hotbar, 5));

        return root;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 9. MINIMAL — Windhawk clean borderless flat-material sheet (all 8 Minimal themes!)
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildMinimalHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new StackPanel { Spacing = 14 };

        // Airy Borderless Top Greeting & Time Band
        var top = new Grid { ColumnSpacing = 14, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto } } };
        var clk = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        clk.Children.Add(new TextBlock { Text = $"{ctx.HourStr}:{ctx.MinStr}", FontSize = 36, FontWeight = Microsoft.UI.Text.FontWeights.Light, CharacterSpacing = -20, Foreground = p.PrimaryBrush });
        clk.Children.Add(new Border { Width = 1, Height = 26, Background = new SolidColorBrush(Color.FromArgb(52, p.PrimaryText.R, p.PrimaryText.G, p.PrimaryText.B)), VerticalAlignment = VerticalAlignment.Center });
        var gStack = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        gStack.Children.Add(new TextBlock { Text = ctx.Now.ToString("dddd, MMMM d"), FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = p.PrimaryBrush });
        gStack.Children.Add(new TextBlock { Text = $"{p.ThemeLabel} • {ctx.UserName}", FontSize = 10.5, Foreground = p.MutedBrush });
        clk.Children.Add(gStack);
        top.Children.Add(clk);

        var wxStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        wxStack.Children.Add(new FontIcon { Glyph = "\uE753", FontSize = 15, Foreground = p.AccentBrush });
        wxStack.Children.Add(new TextBlock { Text = $"{ctx.Settings.DesktopShell.WeatherTempLabel} • {ctx.Settings.DesktopShell.WeatherCityLabel}", FontSize = 12, Foreground = p.SecondaryBrush, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(wxStack, 2);
        top.Children.Add(wxStack);

        var uRow = BuildQuickIconRow(ctx, 32, 7);
        uRow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(uRow, 3);
        top.Children.Add(uRow);
        root.Children.Add(BuildCard(ctx, top, 14, elevated: true));

        // Serene 2-Zone Split (Media + Sliders Left | Actions + Flat Vitals Right)
        var mid = new Grid { ColumnSpacing = 14, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(362) } } };

        var leftStack = new StackPanel { Spacing = 12 };
        var mStack = new StackPanel { Spacing = 11 };
        var mHdr = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        mHdr.Children.Add(new Border
        {
            Width = 46,
            Height = 46,
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.FromArgb(40, p.AccentColor.R, p.AccentColor.G, p.AccentColor.B)),
            Child = new FontIcon { Glyph = "\uE8D6", FontSize = 17, Foreground = p.AccentBrush }
        });
        var mMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        mMeta.Children.Add(new TextBlock { Text = ctx.MediaTitle, FontSize = 13.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        mMeta.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontSize = 10.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(mMeta, 1);
        mHdr.Children.Add(mMeta);
        var lBtn = MakeLyricsButton(ctx);
        lBtn.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(lBtn, 2);
        mHdr.Children.Add(lBtn);
        mStack.Children.Add(mHdr);
        mStack.Children.Add(BuildMediaVisualizer(ctx, 440, 14));
        var tr = BuildTransportRow(ctx, 29, 9);
        tr.HorizontalAlignment = HorizontalAlignment.Center;
        mStack.Children.Add(tr);
        leftStack.Children.Add(BuildCard(ctx, mStack, 15));

        var slStack = new StackPanel { Spacing = 4 };
        slStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE767", "", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master Volume", p.AccentColor));
        slStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE706", "", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Display Brightness", p.Accent2));
        leftStack.Children.Add(BuildCard(ctx, slStack, 12));
        mid.Children.Add(leftStack);

        var rightStack = new StackPanel { Spacing = 12 };
        rightStack.Children.Add(BuildCard(ctx, BuildQuickActionGrid(ctx, cols: 2, solidTint: false, spacing: 7, padX: 9, padY: 8), 11));
        var vStack = new StackPanel { Spacing = 9 };
        vStack.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, p.AccentColor));
        vStack.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.Accent2));
        vStack.Children.Add(BuildTelemetryRow(ctx, "DISK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.Accent3));
        rightStack.Children.Add(BuildCard(ctx, vStack, 12));
        Grid.SetColumn(rightStack, 1);
        mid.Children.Add(rightStack);
        root.Children.Add(mid);

        // Sleek Borderless Bottom Rail: 6 Uniform App Pills + Up Next
        var foot = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(210) } } };
        var appGrid = new Grid { ColumnSpacing = 7, VerticalAlignment = VerticalAlignment.Center };
        for (var i = 0; i < ctx.Apps.Count; i++)
        {
            appGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var ab = MakeAppButton(ctx, ctx.Apps[i], compactPill: true);
            ab.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetColumn(ab, i);
            appGrid.Children.Add(ab);
        }
        foot.Children.Add(BuildCard(ctx, appGrid, 9));
        var tCard = BuildCard(ctx, MakeUpNextButton(ctx), 9, elevated: true);
        Grid.SetColumn(tCard, 1);
        foot.Children.Add(tCard);
        root.Children.Add(foot);

        return root;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════
    // 10. WARM CLASSIC — WabiSabi Warm Stone & ForestAmber editorial sanctuary
    // ══════════════════════════════════════════════════════════════════════════════════════════
    private static UIElement BuildWarmClassicHub(HubContext ctx)
    {
        var p = ctx.P;
        var root = new StackPanel { Spacing = 12 };

        var headerCard = new Grid { ColumnSpacing = 14, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto } } };
        headerCard.Children.Add(BuildAvatar(ctx, 44, 14));
        var hText = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        hText.Children.Add(new TextBlock { Text = $"{ctx.HourStr}:{ctx.MinStr}  •  {ctx.Now:ddd MMM dd}".ToUpperInvariant(), FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush });
        hText.Children.Add(new TextBlock { Text = $"{ctx.Settings.DesktopShell.WeatherTempLabel} {ctx.Settings.DesktopShell.WeatherConditionLabel} — {ctx.Settings.DesktopShell.WeatherCityLabel}", FontSize = 11, Foreground = p.MutedBrush });
        Grid.SetColumn(hText, 1);
        headerCard.Children.Add(hText);
        var uRow = BuildQuickIconRow(ctx, 31, 7);
        uRow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(uRow, 3);
        headerCard.Children.Add(uRow);
        root.Children.Add(BuildCard(ctx, headerCard, 12));

        var cols = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(210) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(270) } } };

        var c1 = new StackPanel { Spacing = 10 };
        var wsStack = new StackPanel { Spacing = 5 };
        wsStack.Children.Add(Eyebrow(ctx, "WORKSPACE"));
        foreach (var app in ctx.Apps) wsStack.Children.Add(MakeAppButton(ctx, app));
        c1.Children.Add(BuildCard(ctx, wsStack, 11));
        c1.Children.Add(BuildCard(ctx, MakeUpNextButton(ctx), 11));
        cols.Children.Add(c1);

        var c2 = new StackPanel { Spacing = 10 };
        var mStack = new StackPanel { Spacing = 10 };
        mStack.Children.Add(Eyebrow(ctx, "NOW PLAYING"));
        mStack.Children.Add(new TextBlock { Text = ctx.MediaTitle, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        mStack.Children.Add(new TextBlock { Text = ctx.MediaSubtitle, FontSize = 11, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        mStack.Children.Add(BuildMediaVisualizer(ctx, 340, 34));
        var mFoot = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        mFoot.Children.Add(BuildTransportRow(ctx, 29, 8));
        var lBtn = MakeLyricsButton(ctx);
        Grid.SetColumn(lBtn, 1);
        mFoot.Children.Add(lBtn);
        mStack.Children.Add(mFoot);
        c2.Children.Add(BuildCard(ctx, mStack, 14));

        var slStack = new StackPanel { Spacing = 4 };
        slStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE767", "VOL", ctx.CurVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master Volume", p.AccentColor));
        slStack.Children.Add(BuildHorizontalSliderRow(ctx, "\uE706", "BRT", ctx.CurBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent, "Display Brightness", p.SecondaryAccentColor));
        c2.Children.Add(BuildCard(ctx, slStack, 11));
        Grid.SetColumn(c2, 1);
        cols.Children.Add(c2);

        var c3 = new StackPanel { Spacing = 10 };
        var qaStack = new StackPanel { Spacing = 8 };
        qaStack.Children.Add(Eyebrow(ctx, "QUICK ACTIONS"));
        qaStack.Children.Add(BuildQuickActionGrid(ctx, cols: 2));
        c3.Children.Add(BuildCard(ctx, qaStack, 11));

        var vStack = new StackPanel { Spacing = 8 };
        vStack.Children.Add(Eyebrow(ctx, "VITALS"));
        vStack.Children.Add(BuildTelemetryRow(ctx, "CPU", $"{ctx.Telemetry.CpuPercent:F0}%", ctx.Telemetry.CpuPercent / 100.0, 0.78, p.AccentColor));
        vStack.Children.Add(BuildTelemetryRow(ctx, "RAM", $"{ctx.Telemetry.RamPercent:F0}%", ctx.Telemetry.RamPercent / 100.0, 0.85, p.SecondaryAccentColor));
        vStack.Children.Add(BuildTelemetryRow(ctx, "DISK", $"{ctx.Disk.UsedPercent:F0}%", ctx.Disk.UsedPercent / 100.0, 0.88, p.AccentColor));
        c3.Children.Add(BuildCard(ctx, vStack, 11));
        Grid.SetColumn(c3, 2);
        cols.Children.Add(c3);

        root.Children.Add(cols);
        return root;
    }

    public static UIElement BuildUpdatesUi(
        ResolvedShellPalette p,
        DynamicIslandService islandService,
        DesktopShellController controller,
        Func<Task> rebuildAsync,
        Action<FrameworkElement> attachMotion)
    {
        var isGlass = p.HubLayout == AvoraHubLayoutKind.LiquidGlass;
        var stack = new StackPanel { Spacing = 10 };
        var items = islandService.CachedWingetUpdates;
        var selectedIds = new HashSet<string>(items.Select(x => x.PackageId), StringComparer.OrdinalIgnoreCase);

        if (items.Count == 0)
        {
            var emptyCard = new Border
            {
                Padding = new Thickness(16),
                CornerRadius = new CornerRadius(p.CardRadius),
                Background = isGlass ? AvoraDesignSystem.CreateElevatedCardBrush(p.IsLight) : p.CardBrush,
                BorderBrush = isGlass ? AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight, hover: false) : p.BorderBrush,
                BorderThickness = new Thickness(p.IsMinimalTheme ? 0 : Math.Max(0.95, p.OuterBorderThickness))
            };
            var inner = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
            inner.Children.Add(new FontIcon { Glyph = "\uE777", FontSize = 20, Foreground = p.SecondaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            inner.Children.Add(new TextBlock { Text = "No pending app updates cached", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            var checkBtn = new Button
            {
                Content = "Scan via Windows winget",
                CornerRadius = new CornerRadius(p.HubLayout == AvoraHubLayoutKind.Minecraft ? 0 : 10),
                Background = isGlass ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight) : p.AccentBrush,
                Foreground = p.AccentFgBrush,
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            checkBtn.Click += async (_, _) =>
            {
                checkBtn.IsEnabled = false;
                checkBtn.Content = "Scanning winget...";
                await islandService.RefreshWingetUpdatesAsync(force: true);
                await rebuildAsync();
            };
            attachMotion(checkBtn);
            inner.Children.Add(checkBtn);
            emptyCard.Child = inner;
            stack.Children.Add(emptyCard);
            return stack;
        }

        var listCard = new Border
        {
            Padding = new Thickness(10),
            CornerRadius = new CornerRadius(p.CardRadius),
            Background = isGlass ? AvoraDesignSystem.CreatePrimaryCardBrush(p.IsLight) : p.CardBrush,
            BorderBrush = isGlass ? AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight, hover: false) : p.BorderBrush,
            BorderThickness = new Thickness(p.IsMinimalTheme ? 0 : Math.Max(0.95, p.OuterBorderThickness))
        };
        var listStack = new StackPanel { Spacing = 6 };
        foreach (var item in items.Take(6))
        {
            var row = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 8 };
            var cb = new CheckBox { IsChecked = true, MinWidth = 28 };
            cb.Checked += (_, _) => selectedIds.Add(item.PackageId);
            cb.Unchecked += (_, _) => selectedIds.Remove(item.PackageId);
            var meta = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(new TextBlock { Text = item.Name, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            meta.Children.Add(new TextBlock { Text = $"{item.InstalledVersion} \u2192 {item.AvailableVersion}", FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 10.5, Foreground = p.MutedBrush });
            Grid.SetColumn(meta, 1);
            row.Children.Add(cb);
            row.Children.Add(meta);
            listStack.Children.Add(row);
        }
        listCard.Child = listStack;
        stack.Children.Add(listCard);

        var btnGrid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 8 };
        var selBtn = new Button
        {
            Content = $"Update selected ({selectedIds.Count})",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(p.HubLayout == AvoraHubLayoutKind.Minecraft ? 0 : 12),
            Background = isGlass ? AvoraDesignSystem.CreateControlWellBrush(p.IsLight) : p.PillIdleBrush,
            Foreground = p.PrimaryBrush,
            BorderBrush = isGlass ? AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight, hover: false) : p.BorderBrush,
            BorderThickness = new Thickness(0.9)
        };
        var allBtn = new Button
        {
            Content = "Update all",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(p.HubLayout == AvoraHubLayoutKind.Minecraft ? 0 : 12),
            Background = isGlass ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight) : p.AccentBrush,
            Foreground = p.AccentFgBrush,
            BorderThickness = new Thickness(0)
        };
        selBtn.Click += async (_, _) =>
        {
            selBtn.IsEnabled = false;
            allBtn.IsEnabled = false;
            foreach (var id in selectedIds.ToList()) _ = await WingetUpdateProbeService.UpgradePackageAsync(id);
            await islandService.RefreshWingetUpdatesAsync(force: true);
            controller.ShowBriefDesktopToast("Selected updates processed");
            await rebuildAsync();
        };
        allBtn.Click += async (_, _) =>
        {
            selBtn.IsEnabled = false;
            allBtn.IsEnabled = false;
            foreach (var u in items) _ = await WingetUpdateProbeService.UpgradePackageAsync(u.PackageId);
            await islandService.RefreshWingetUpdatesAsync(force: true);
            controller.ShowBriefDesktopToast("All updates processed");
            await rebuildAsync();
        };
        attachMotion(selBtn);
        attachMotion(allBtn);
        Grid.SetColumn(allBtn, 1);
        btnGrid.Children.Add(selBtn);
        btnGrid.Children.Add(allBtn);
        stack.Children.Add(btnGrid);
        return stack;
    }
}
