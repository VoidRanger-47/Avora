using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Shell;
using WinPersonalization.Platform.Windowing;

namespace WinPersonalization.App.FloatingShell;

/// <summary>
/// Builds the unified Avora Hub floating control centre, plus its Windows Updates sheet,
/// using the shared <see cref="AvoraDesignSystem"/> 5-tier Liquid Glass material hierarchy.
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
        var isGlass = p.StylePreset == ShellStylePreset.Glass;
        var hub = new Grid { ColumnSpacing = 12 };
        hub.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(178) });
        hub.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hub.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) });

        // ── COLUMN 1: Profile Identity Card + Quick Launcher Rail ────────────────────────────
        var col1 = new StackPanel { Spacing = 10 };

        var profileCard = GlassCard(p, 14, elevated: true, isGlass: isGlass);
        var profStack = new StackPanel { Spacing = 7, HorizontalAlignment = HorizontalAlignment.Center };
        var avatar = new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(15),
            Background = isGlass
                ? AvoraDesignSystem.CreateControlWellBrush(p.IsLight)
                : new SolidColorBrush(ColorConversionHelper.WithOpacity(p.SecondaryAccentColor, 0.28)),
            BorderBrush = isGlass
                ? AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight, hover: true)
                : new SolidColorBrush(p.SecondaryAccentColor),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var initial = string.IsNullOrWhiteSpace(Environment.UserName) ? "A" : Environment.UserName[..1].ToUpperInvariant();
        avatar.Child = new TextBlock
        {
            Text = initial,
            FontSize = 21,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        profStack.Children.Add(avatar);
        profStack.Children.Add(new TextBlock
        {
            Text = Environment.UserName,
            FontSize = 13.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        profStack.Children.Add(new TextBlock
        {
            Text = $"@{Environment.MachineName.ToLowerInvariant()}",
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10,
            Foreground = p.MutedBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var quickCircleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
        void AddProfCircle(string tip, string glyph, Action act)
        {
            var b = new Button
            {
                Width = 30,
                Height = 30,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(15),
                Background = ControlBg(p, isGlass),
                Foreground = p.SecondaryBrush,
                BorderBrush = ControlBorder(p, isGlass),
                BorderThickness = new Thickness(0.9),
                Content = new FontIcon { Glyph = glyph, FontSize = 11.5 }
            };
            ToolTipService.SetToolTip(b, tip);
            b.Click += (_, _) => act();
            attachMotion(b);
            quickCircleRow.Children.Add(b);
        }

        AddProfCircle("Toggle Dark / Light", p.IsLight ? "\uE708" : "\uE706", () => _ = controller.ToggleLightDarkThemeAsync());
        AddProfCircle("Wallpapers & Styles", "\uEB9F", () => _ = switchPopupAsync(ShellPopupKind.Wallpaper, anchorBounds));
        AddProfCircle("Open Avora Studio", "\uE713", () => { hidePopup(); controller.BringStudioToFront(); });
        profStack.Children.Add(quickCircleRow);
        profileCard.Child = WrapWithSpecular(profStack, p.IsLight, isGlass);
        col1.Children.Add(profileCard);

        var appsCard = GlassCard(p, 10, elevated: false, isGlass: isGlass);
        var appsStack = new StackPanel { Spacing = 5, Margin = new Thickness(0, 2, 0, 0) };
        appsStack.Children.Add(Eyebrow(p, "WORKSPACE"));
        var railApps = new (string Label, string Glyph, string Target)[]
        {
            ("Browser", "\uE774", "https://"),
            ("Terminal", "\uE756", "wt.exe"),
            ("File Explorer", "\uE8B7", "explorer.exe"),
            ("Notepad", "\uE70B", "notepad.exe"),
            ("Calculator", "\uE8EF", "calc.exe"),
            ("Settings", "\uE713", "ms-settings:")
        };
        foreach (var app in railApps)
        {
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(10, 6.5, 10, 6.5),
                CornerRadius = new CornerRadius(AvoraDesignSystem.RadiusControl),
                Background = ControlBg(p, isGlass),
                Foreground = p.PrimaryBrush,
                BorderBrush = isGlass ? new SolidColorBrush(Color.FromArgb(p.IsLight ? (byte)55 : (byte)28, 255, 255, 255)) : null,
                BorderThickness = new Thickness(isGlass ? 0.75 : 0)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
            row.Children.Add(new FontIcon { Glyph = app.Glyph, FontSize = 12, Foreground = p.ReadableAccentBrush });
            row.Children.Add(new TextBlock { Text = app.Label, FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.Medium });
            btn.Content = row;
            btn.Click += (_, _) => { hidePopup(); WindowsSystemShellActions.LaunchShellTarget(app.Target); };
            attachMotion(btn);
            appsStack.Children.Add(btn);
        }

        appsCard.Child = WrapWithSpecular(appsStack, p.IsLight, isGlass);
        col1.Children.Add(appsCard);
        Grid.SetColumn(col1, 0);
        hub.Children.Add(col1);

        // ── COLUMN 2: Clock + Weather | Dual Sliders + Media Player + Links ──────────────────
        var col2 = new StackPanel { Spacing = 10 };

        var topGrid = new Grid { ColumnSpacing = 10 };
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });

        var clockWeatherStack = new StackPanel { Spacing = 10 };

        // Sculpted Flip-Style Clock Card
        var now = DateTime.Now;
        var hourStr = settings.DesktopShell.Use24HourClock ? now.ToString("HH") : now.ToString("hh");
        var minStr = now.ToString("mm");
        var amPmStr = settings.DesktopShell.Use24HourClock ? "24H" : now.ToString("tt");
        var clockCard = GlassCard(p, 12, elevated: true, isGlass: isGlass);
        var clockRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };

        Border MakeTimeDigit(string txt, bool accented) => new()
        {
            Padding = new Thickness(11, 6, 11, 6),
            CornerRadius = new CornerRadius(10),
            Background = accented
                ? (isGlass ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight) : p.AccentBrush)
                : ControlBg(p, isGlass),
            BorderBrush = ControlBorder(p, isGlass),
            BorderThickness = new Thickness(0.9),
            Child = new TextBlock
            {
                Text = txt,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 22,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = accented ? p.AccentFgBrush : p.PrimaryBrush
            }
        };

        clockRow.Children.Add(MakeTimeDigit(hourStr, accented: true));
        clockRow.Children.Add(new TextBlock { Text = ":", FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.MutedBrush, VerticalAlignment = VerticalAlignment.Center });
        clockRow.Children.Add(MakeTimeDigit(minStr, accented: false));

        var dateCol = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        dateCol.Children.Add(Eyebrow(p, $"{now:ddd} • {amPmStr}".ToUpperInvariant()));
        dateCol.Children.Add(new TextBlock { Text = now.ToString("MMM dd").ToUpperInvariant(), FontSize = 13.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush });
        clockRow.Children.Add(dateCol);
        clockCard.Child = WrapWithSpecular(clockRow, p.IsLight, isGlass);
        clockWeatherStack.Children.Add(clockCard);

        // Weather & Location Card
        var weatherCard = GlassCard(p, 12, elevated: false, isGlass: isGlass);
        var weatherRow = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 11 };
        var weatherIconBox = new Border
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(11),
            Background = isGlass
                ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight)
                : p.AccentBrush,
            BorderBrush = ControlBorder(p, isGlass),
            BorderThickness = new Thickness(0.8),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new FontIcon { Glyph = "\uE753", FontSize = 18, Foreground = p.AccentFgBrush }
        };
        var weatherInfo = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        var tempLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        tempLine.Children.Add(new TextBlock { Text = settings.DesktopShell.WeatherTempLabel, FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Light, Foreground = p.PrimaryBrush });
        tempLine.Children.Add(new TextBlock { Text = settings.DesktopShell.WeatherConditionLabel, FontSize = 11.5, Foreground = p.SecondaryBrush, VerticalAlignment = VerticalAlignment.Center });
        weatherInfo.Children.Add(tempLine);
        weatherInfo.Children.Add(new TextBlock { Text = settings.DesktopShell.WeatherCityLabel, FontSize = 10.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(weatherInfo, 1);
        weatherRow.Children.Add(weatherIconBox);
        weatherRow.Children.Add(weatherInfo);
        weatherCard.Child = WrapWithSpecular(weatherRow, p.IsLight, isGlass);
        clockWeatherStack.Children.Add(weatherCard);

        Grid.SetColumn(clockWeatherStack, 0);
        topGrid.Children.Add(clockWeatherStack);

        // Dual Vertical Sliders (Volume + Brightness)
        var slidersCard = GlassCard(p, 10, elevated: true, isGlass: isGlass);
        var slidersGrid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 8 };

        var curVol = MasterAudioAndBrightnessService.GetMasterVolumePercent() ?? 50;
        var (brightSupported, curBright) = MasterAudioAndBrightnessService.GetMonitorBrightnessPercent();

        StackPanel MakeVerticalSliderCol(string glyph, int initialVal, Action<int> onChanged, string tip)
        {
            var sp = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new FontIcon { Glyph = glyph, FontSize = 11.5, Foreground = p.SecondaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            var valLabel = new TextBlock { Text = initialVal.ToString(), FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 10.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, HorizontalAlignment = HorizontalAlignment.Center };
            var slider = new Slider
            {
                Orientation = Orientation.Vertical,
                Minimum = 0,
                Maximum = 100,
                Value = initialVal,
                Height = 96,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            ToolTipService.SetToolTip(slider, tip);
            slider.ValueChanged += (_, args) =>
            {
                var v = (int)Math.Round(args.NewValue);
                valLabel.Text = v.ToString();
                onChanged(v);
            };
            sp.Children.Add(slider);
            sp.Children.Add(valLabel);
            return sp;
        }

        var volCol = MakeVerticalSliderCol("\uE767", curVol, v => _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v), "Master System Volume");
        var brightCol = MakeVerticalSliderCol("\uE706", curBright, MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent,
            brightSupported ? "Hardware Display Brightness (WMI / DDC-CI)" : "Display brightness unsupported on current panel");
        Grid.SetColumn(brightCol, 1);
        slidersGrid.Children.Add(volCol);
        slidersGrid.Children.Add(brightCol);
        slidersCard.Child = WrapWithSpecular(slidersGrid, p.IsLight, isGlass);
        Grid.SetColumn(slidersCard, 1);
        topGrid.Children.Add(slidersCard);
        col2.Children.Add(topGrid);

        // Organic Waveform Media Player Card
        var media = islandService.MediaProvider.Current;
        var mediaCard = GlassCard(p, 12, elevated: true, isGlass: isGlass);
        var mediaGrid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 12 };

        var artBox = new Border
        {
            Width = 66,
            Height = 66,
            CornerRadius = new CornerRadius(12),
            Background = isGlass
                ? AvoraDesignSystem.CreateControlWellBrush(p.IsLight)
                : new SolidColorBrush(ColorConversionHelper.WithOpacity(p.AccentColor, 0.28)),
            BorderBrush = ControlBorder(p, isGlass),
            BorderThickness = new Thickness(0.9),
            Child = new FontIcon { Glyph = "\uE8D6", FontSize = 20, Foreground = p.ReadableAccentBrush }
        };
        mediaGrid.Children.Add(artBox);

        var mediaRight = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        var titleRow = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        var titleStack = new StackPanel { Spacing = 1 };
        titleStack.Children.Add(new TextBlock { Text = media.HasActiveSession ? media.Title : "No Media Playing", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        titleStack.Children.Add(new TextBlock { Text = media.HasActiveSession ? (string.IsNullOrWhiteSpace(media.Artist) ? media.SourceAppId : media.Artist) : "Start Spotify or browser media", FontSize = 10.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        var lyricsBtn = new Button
        {
            Content = "Lyrics",
            Padding = new Thickness(9, 3, 9, 3),
            FontSize = 10.5,
            CornerRadius = new CornerRadius(AvoraDesignSystem.RadiusChip),
            Background = ControlBg(p, isGlass),
            Foreground = p.SecondaryBrush,
            BorderBrush = ControlBorder(p, isGlass),
            BorderThickness = new Thickness(0.8)
        };
        lyricsBtn.Click += (_, _) => { hidePopup(); controller.ShowLyricsOverlay(); };
        attachMotion(lyricsBtn);
        Grid.SetColumn(lyricsBtn, 1);
        titleRow.Children.Add(titleStack);
        titleRow.Children.Add(lyricsBtn);
        mediaRight.Children.Add(titleRow);

        var frac = media.Duration.TotalSeconds > 1 ? Math.Clamp(media.Position.TotalSeconds / media.Duration.TotalSeconds, 0, 1) : 0.32;
        var waveBg = p.IsLight ? Color.FromArgb(62, 42, 56, 76) : Color.FromArgb(62, 214, 228, 250);
        var waveFg = p.IsLight ? p.ReadableAccent : p.AccentColor;
        mediaRight.Children.Add(WaveformPathHelper.BuildOrganicWaveform(248, 20, frac, media.IsPlaying ? 0.45 : 0.0, waveFg, waveBg));

        var transportRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        var prevBtn = new Button { Content = "\uE892", FontFamily = new FontFamily("Segoe MDL2 Assets, Segoe Fluent Icons"), Width = 28, Height = 26, Padding = new Thickness(0), CornerRadius = new CornerRadius(8), Background = ControlBg(p, isGlass), Foreground = p.PrimaryBrush, BorderBrush = ControlBorder(p, isGlass), BorderThickness = new Thickness(0.8) };
        var playBtn = new Button { Content = media.IsPlaying ? "\uE769" : "\uE768", FontFamily = new FontFamily("Segoe MDL2 Assets, Segoe Fluent Icons"), Width = 34, Height = 26, Padding = new Thickness(0), CornerRadius = new CornerRadius(8), Background = isGlass ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight) : p.AccentBrush, Foreground = p.AccentFgBrush, BorderThickness = new Thickness(0) };
        var nextBtn = new Button { Content = "\uE893", FontFamily = new FontFamily("Segoe MDL2 Assets, Segoe Fluent Icons"), Width = 28, Height = 26, Padding = new Thickness(0), CornerRadius = new CornerRadius(8), Background = ControlBg(p, isGlass), Foreground = p.PrimaryBrush, BorderBrush = ControlBorder(p, isGlass), BorderThickness = new Thickness(0.8) };
        prevBtn.Click += async (_, _) => await islandService.MediaProvider.PreviousTrackAsync();
        playBtn.Click += async (_, _) => await islandService.MediaProvider.TogglePlayPauseAsync();
        nextBtn.Click += async (_, _) => await islandService.MediaProvider.NextTrackAsync();
        foreach (var b in new[] { prevBtn, playBtn, nextBtn }) attachMotion(b);
        transportRow.Children.Add(prevBtn);
        transportRow.Children.Add(playBtn);
        transportRow.Children.Add(nextBtn);
        mediaRight.Children.Add(transportRow);

        Grid.SetColumn(mediaRight, 1);
        mediaGrid.Children.Add(mediaRight);
        mediaCard.Child = WrapWithSpecular(mediaGrid, p.IsLight, isGlass);
        col2.Children.Add(mediaCard);

        // Quick Links Strip
        var linksCard = GlassCard(p, 10, elevated: false, isGlass: isGlass);
        var linksStack = new StackPanel { Spacing = 7, Margin = new Thickness(0, 2, 0, 0) };
        linksStack.Children.Add(Eyebrow(p, "QUICK LINKS"));
        var linksRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var quickLinks = new (string Tip, string Glyph, bool Accent, Action Act)[]
        {
            ("GitHub Web", "\uE774", false, () => { hidePopup(); WindowsSystemShellActions.LaunchShellTarget("https://github.com"); }),
            ("Terminal", "\uE756", false, () => { hidePopup(); WindowsSystemShellActions.LaunchShellTarget("wt.exe"); }),
            ("Screen Snip", "\uE722", true, () => { hidePopup(); WindowsSystemShellActions.LaunchShellTarget("ms-screenclip:"); }),
            ("Files", "\uE8B7", false, () => { hidePopup(); WindowsSystemShellActions.LaunchShellTarget("explorer.exe"); }),
            ("Close Hub", "\uE80A", false, () => { hidePopup(); }),
            ("Avora Studio", "\uE790", false, () => { hidePopup(); controller.BringStudioToFront(); })
        };
        foreach (var l in quickLinks)
        {
            var lb = new Button
            {
                Width = 34,
                Height = 34,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(17),
                Background = l.Accent ? (isGlass ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight) : p.AccentBrush) : ControlBg(p, isGlass),
                Foreground = l.Accent ? p.AccentFgBrush : p.PrimaryBrush,
                BorderBrush = ControlBorder(p, isGlass),
                BorderThickness = new Thickness(0.9),
                Content = new FontIcon { Glyph = l.Glyph, FontSize = 13 }
            };
            ToolTipService.SetToolTip(lb, l.Tip);
            lb.Click += (_, _) => l.Act();
            attachMotion(lb);
            linksRow.Children.Add(lb);
        }
        linksStack.Children.Add(linksRow);
        linksCard.Child = WrapWithSpecular(linksStack, p.IsLight, isGlass);
        col2.Children.Add(linksCard);

        Grid.SetColumn(col2, 1);
        hub.Children.Add(col2);

        // ── COLUMN 3: Quick Actions 2x3 + Segmented LED Telemetry + Up Next Tasks ───────────
        var col3 = new StackPanel { Spacing = 10 };

        var qaCard = GlassCard(p, 11, elevated: false, isGlass: isGlass);
        var qaStack = new StackPanel { Spacing = 8, Margin = new Thickness(0, 2, 0, 0) };
        qaStack.Children.Add(Eyebrow(p, "QUICK ACTIONS"));

        var qaGrid = new Grid { RowSpacing = 6, ColumnSpacing = 6 };
        qaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        qaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        qaGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        qaGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        qaGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var binInfo = SystemMaintenanceActions.ReadRecycleBinInfo();
        var tempInfo = SystemMaintenanceActions.EstimateUserTempSize();
        var updCount = islandService.CachedWingetUpdates.Count;

        var quickActionTiles = new (string Title, string Sub, string Glyph, bool Highlight, Func<Task> Act)[]
        {
            ("Look style", p.StylePreset.ToString(), "\uE790", false, () => switchPopupAsync(ShellPopupKind.Wallpaper, anchorBounds)),
            ("Recycle bin", binInfo.ItemCount > 0 ? $"{binInfo.ItemCount} items" : "Empty", "\uE74D", false, async () =>
            {
                _ = SystemMaintenanceActions.TryEmptyRecycleBin();
                controller.ShowBriefDesktopToast("Recycle Bin Emptied");
                await rebuildAsync();
            }),
            ("Clean memory", "Free up", "\uE9D9", false, async () =>
            {
                var freed = SystemMaintenanceActions.TrimProcessWorkingSet();
                controller.ShowBriefDesktopToast($"Memory: {freed}");
                await rebuildAsync();
            }),
            ("Night light", "Windows", "\uE708", false, () =>
            {
                hidePopup();
                WindowsSystemShellActions.LaunchShellTarget("ms-settings:nightlight");
                return Task.CompletedTask;
            }),
            ("Temp size", tempInfo, "\uE74C", false, () =>
            {
                hidePopup();
                WindowsSystemShellActions.LaunchShellTarget(Path.GetTempPath());
                return Task.CompletedTask;
            }),
            ("App updates", updCount > 0 ? $"{updCount} pending" : "Check", "\uE777", updCount > 0, () => switchPopupAsync(ShellPopupKind.Updates, anchorBounds))
        };

        for (var idx = 0; idx < quickActionTiles.Length; idx++)
        {
            var qa = quickActionTiles[idx];
            var tile = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 7, 8, 7),
                CornerRadius = new CornerRadius(10),
                Background = ControlBg(p, isGlass),
                BorderBrush = qa.Highlight ? p.AccentBrush : ControlBorder(p, isGlass),
                BorderThickness = new Thickness(0.9)
            };
            var inner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            inner.Children.Add(new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(6),
                Background = qa.Highlight ? p.AccentBrush : (isGlass ? AvoraDesignSystem.CreateElevatedCardBrush(p.IsLight) : p.CardBrush),
                Child = new FontIcon { Glyph = qa.Glyph, FontSize = 10.5, Foreground = qa.Highlight ? p.AccentFgBrush : p.SecondaryBrush }
            });
            var textCol = new StackPanel { Spacing = 0 };
            textCol.Children.Add(new TextBlock { Text = qa.Title, FontSize = 10.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush });
            textCol.Children.Add(new TextBlock { Text = qa.Sub, FontSize = 9.5, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            inner.Children.Add(textCol);
            tile.Content = inner;
            tile.Click += async (_, _) => await qa.Act();
            attachMotion(tile);
            Grid.SetRow(tile, idx / 2);
            Grid.SetColumn(tile, idx % 2);
            qaGrid.Children.Add(tile);
        }

        qaStack.Children.Add(qaGrid);
        qaCard.Child = WrapWithSpecular(qaStack, p.IsLight, isGlass);
        col3.Children.Add(qaCard);

        // Segmented LED System Telemetry (CPU / RAM / DISK)
        var t = islandService.SharedMonitor.LatestSnapshot;
        var disk = SystemMaintenanceActions.GetSystemDiskUsage();
        var vitalsCard = GlassCard(p, 11, elevated: false, isGlass: isGlass);
        var vitalsStack = new StackPanel { Spacing = 7 };
        vitalsStack.Children.Add(BuildSegmentedLedRow(p, "CPU", $"{t.CpuPercent:F0}%", t.CpuPercent / 100.0, warnAt: 0.78));
        vitalsStack.Children.Add(BuildSegmentedLedRow(p, "RAM", $"{t.RamPercent:F0}%", t.RamPercent / 100.0, warnAt: 0.85));
        vitalsStack.Children.Add(BuildSegmentedLedRow(p, "DISK", $"{disk.UsedPercent:F0}%", disk.UsedPercent / 100.0, warnAt: 0.88));
        vitalsCard.Child = WrapWithSpecular(vitalsStack, p.IsLight, isGlass);
        col3.Children.Add(vitalsCard);

        // Up Next Tasks Card
        var openTasks = settings.DesktopShell.Tasks.Where(x => !x.IsCompleted).ToList();
        var tasksCard = GlassCard(p, 11, elevated: true, isGlass: isGlass);
        var tasksBtn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        var tasksStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 2, 0, 0) };
        var taskHdr = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        taskHdr.Children.Add(Eyebrow(p, "UP NEXT"));
        var countPill = new Border
        {
            Padding = new Thickness(7, 2, 7, 2),
            CornerRadius = new CornerRadius(6),
            Background = ControlBg(p, isGlass),
            BorderBrush = ControlBorder(p, isGlass),
            BorderThickness = new Thickness(0.75),
            Child = new TextBlock { Text = openTasks.Count > 0 ? $"{openTasks.Count} open" : "All clear", FontSize = 9.5, Foreground = p.PrimaryBrush }
        };
        Grid.SetColumn(countPill, 1);
        taskHdr.Children.Add(countPill);
        tasksStack.Children.Add(taskHdr);

        tasksStack.Children.Add(new TextBlock
        {
            Text = openTasks.Count > 0 ? openTasks[0].Title : "No pending tasks on checklist",
            FontSize = 11.5,
            Foreground = p.PrimaryBrush,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        tasksBtn.Content = tasksStack;
        tasksBtn.Click += async (_, _) => await switchPopupAsync(ShellPopupKind.TasksTimer, anchorBounds);
        attachMotion(tasksBtn);
        tasksCard.Child = WrapWithSpecular(tasksBtn, p.IsLight, isGlass);
        col3.Children.Add(tasksCard);

        Grid.SetColumn(col3, 2);
        hub.Children.Add(col3);

        return hub;
    }

    public static UIElement BuildUpdatesUi(
        ResolvedShellPalette p,
        DynamicIslandService islandService,
        DesktopShellController controller,
        Func<Task> rebuildAsync,
        Action<FrameworkElement> attachMotion)
    {
        var isGlass = p.StylePreset == ShellStylePreset.Glass;
        var stack = new StackPanel { Spacing = 10 };
        var items = islandService.CachedWingetUpdates;
        var selectedIds = new HashSet<string>(items.Select(x => x.PackageId), StringComparer.OrdinalIgnoreCase);

        if (items.Count == 0)
        {
            var emptyCard = GlassCard(p, 16, elevated: true, isGlass: isGlass);
            var inner = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
            inner.Children.Add(new FontIcon { Glyph = "\uE777", FontSize = 20, Foreground = p.SecondaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            inner.Children.Add(new TextBlock { Text = "No pending app updates cached", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            var checkBtn = new Button
            {
                Content = "Scan via Windows winget",
                CornerRadius = new CornerRadius(10),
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
            emptyCard.Child = WrapWithSpecular(inner, p.IsLight, isGlass);
            stack.Children.Add(emptyCard);
            return stack;
        }

        var listCard = GlassCard(p, 10, elevated: false, isGlass: isGlass);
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
        listCard.Child = WrapWithSpecular(listStack, p.IsLight, isGlass);
        stack.Children.Add(listCard);

        var btnGrid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 8 };
        var selBtn = new Button
        {
            Content = $"Update selected ({selectedIds.Count})",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(12),
            Background = ControlBg(p, isGlass),
            Foreground = p.PrimaryBrush,
            BorderBrush = ControlBorder(p, isGlass),
            BorderThickness = new Thickness(0.9)
        };
        var allBtn = new Button
        {
            Content = "Update all",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(12),
            Background = isGlass ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight) : p.AccentBrush,
            Foreground = p.AccentFgBrush,
            BorderThickness = new Thickness(0)
        };
        selBtn.Click += async (_, _) =>
        {
            selBtn.IsEnabled = false;
            allBtn.IsEnabled = false;
            foreach (var id in selectedIds.ToList())
            {
                _ = await WingetUpdateProbeService.UpgradePackageAsync(id);
            }
            await islandService.RefreshWingetUpdatesAsync(force: true);
            controller.ShowBriefDesktopToast("Selected updates processed");
            await rebuildAsync();
        };
        allBtn.Click += async (_, _) =>
        {
            selBtn.IsEnabled = false;
            allBtn.IsEnabled = false;
            foreach (var u in items)
            {
                _ = await WingetUpdateProbeService.UpgradePackageAsync(u.PackageId);
            }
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

    private static UIElement BuildSegmentedLedRow(ResolvedShellPalette p, string label, string value, double normalized, double warnAt)
    {
        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(40) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(36) }
            },
            ColumnSpacing = 8
        };

        row.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 9.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.MutedBrush,
            VerticalAlignment = VerticalAlignment.Center
        });

        const int totalBars = 12;
        var litBars = (int)Math.Round(Math.Clamp(normalized, 0, 1) * totalBars);
        var activeColor = normalized >= warnAt ? p.AccentBrush : p.ReadableAccentBrush;
        var idleColor = p.StylePreset == ShellStylePreset.Glass
            ? new SolidColorBrush(p.IsLight ? Color.FromArgb(44, 24, 42, 68) : Color.FromArgb(42, 224, 238, 255))
            : p.PillIdleBrush;

        var segStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        for (var i = 0; i < totalBars; i++)
        {
            segStack.Children.Add(new Border
            {
                Width = 6,
                Height = 13,
                CornerRadius = new CornerRadius(2.5),
                Background = i < litBars ? activeColor : idleColor
            });
        }
        Grid.SetColumn(segStack, 1);
        row.Children.Add(segStack);

        var valTxt = new TextBlock
        {
            Text = value,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = normalized >= warnAt ? p.ReadableAccentBrush : p.PrimaryBrush,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(valTxt, 2);
        row.Children.Add(valTxt);
        return row;
    }

    private static TextBlock Eyebrow(ResolvedShellPalette p, string text) => new()
    {
        Text = text,
        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
        FontSize = 9.5,
        FontWeight = Microsoft.UI.Text.FontWeights.Medium,
        CharacterSpacing = 110,
        Foreground = p.MutedBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    private static Brush ControlBg(ResolvedShellPalette p, bool isGlass) =>
        isGlass ? AvoraDesignSystem.CreateControlWellBrush(p.IsLight) : p.PillIdleBrush;

    private static Brush ControlBorder(ResolvedShellPalette p, bool isGlass) =>
        isGlass ? AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight, hover: false) : p.BorderBrush;

    private static UIElement WrapWithSpecular(UIElement content, bool isLight, bool isGlass)
    {
        if (!isGlass) return content;
        var g = new Grid();
        g.Children.Add(content);
        g.Children.Add(AvoraDesignSystem.CreateTopSpecularHairline(isLight, insetHorizontal: 8));
        return g;
    }

    private static Border GlassCard(ResolvedShellPalette p, double padding, bool elevated, bool isGlass)
    {
        var border = new Border { Padding = new Thickness(padding) };
        if (isGlass)
        {
            AvoraDesignSystem.ApplyGlassCard(border, p.IsLight, elevated: elevated, radius: AvoraDesignSystem.RadiusHubCard);
        }
        else
        {
            border.CornerRadius = new CornerRadius(Math.Clamp(p.CapsuleRadius - 2, 8, 16));
            border.Background = p.CardBrush;
            border.BorderBrush = p.BorderBrush;
            border.BorderThickness = new Thickness(p.OuterBorderThickness);
        }
        return border;
    }
}
