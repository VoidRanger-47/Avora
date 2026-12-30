using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Shell;
using WinPersonalization.Platform.Windowing;
using XamlPath = Microsoft.UI.Xaml.Shapes.Path;

namespace WinPersonalization.App.FloatingShell;

internal sealed record HubQuickAction(string Title, string Sub, string Glyph, bool Highlight, Color Tint, Func<Task> Run);
internal sealed record HubAppItem(string Label, string ShortLabel, string Glyph, string Target);

internal sealed class HubContext
{
    public required ResolvedShellPalette P { get; init; }
    public required DesktopShellController Controller { get; init; }
    public required DynamicIslandService IslandService { get; init; }
    public required AppSettings Settings { get; init; }
    public required Windows.Graphics.RectInt32 AnchorBounds { get; init; }
    public required Func<ShellPopupKind, Windows.Graphics.RectInt32, Task> SwitchPopupAsync { get; init; }
    public required Action HidePopup { get; init; }
    public required Func<Task> RebuildAsync { get; init; }
    public required Action<FrameworkElement> AttachMotion { get; init; }

    public DateTime Now { get; init; } = DateTime.Now;
    public string HourStr => Settings.DesktopShell.Use24HourClock ? Now.ToString("HH") : Now.ToString("hh");
    public string MinStr => Now.ToString("mm");
    public string AmPmStr => Settings.DesktopShell.Use24HourClock ? "24H" : Now.ToString("tt");
    public string UserName => string.IsNullOrWhiteSpace(Environment.UserName) ? "User" : Environment.UserName;
    public string UserInitial => UserName[..1].ToUpperInvariant();
    public string MachineTag => $"@{Environment.MachineName.ToLowerInvariant()}";

    public bool IsGlass => P.HubLayout == AvoraHubLayoutKind.LiquidGlass;
    public bool UseMono => P.UseMono;
    public FontFamily MonoFont { get; } = new("Cascadia Mono, Consolas");
    public FontFamily IconFont { get; } = new("Segoe MDL2 Assets, Segoe Fluent Icons");
    public FontFamily PrimaryFont => P.UseMono ? MonoFont : new FontFamily("Segoe UI Variable Text, Segoe UI");

    public required MediaSessionSnapshot Media { get; init; }
    public required SystemTelemetrySnapshot Telemetry { get; init; }
    public required DiskUsageSnapshot Disk { get; init; }
    public required int CurVol { get; init; }
    public required bool BrightSupported { get; init; }
    public required int CurBright { get; init; }
    public required IReadOnlyList<ShellTaskItem> OpenTasks { get; init; }
    public required IReadOnlyList<HubQuickAction> QuickActions { get; init; }
    public required IReadOnlyList<HubAppItem> Apps { get; init; }
    public required int UpdateCount { get; init; }

    public double MediaProgress => Media.Duration.TotalSeconds > 1
        ? Math.Clamp(Media.Position.TotalSeconds / Media.Duration.TotalSeconds, 0, 1)
        : 0.38;

    public string MediaTitle => Media.HasActiveSession ? Media.Title : "No Media Playing";
    public string MediaSubtitle => Media.HasActiveSession
        ? (string.IsNullOrWhiteSpace(Media.Artist) ? Media.SourceAppId : Media.Artist)
        : "Start Spotify or browser media";
}

/// <summary>
/// Theme-authentic UI/UX primitives shared across all Avora Hub look layouts:
/// beveled Minecraft slots, hard-shadow Arcade/Neo cards, dot-matrix LEDs,
/// XP progress troughs, wavy Material scrubbers, and optical Liquid Glass panes.
/// </summary>
internal static class AvoraHubWidgets
{
    public static Color InkFor(Color bg) =>
        ColorConversionHelper.IsLightColor(bg)
            ? Color.FromArgb(255, 18, 22, 24)
            : Color.FromArgb(255, 248, 251, 255);

    public static SolidColorBrush InkBrushFor(Color bg) => new(InkFor(bg));

    public static Brush ControlBg(HubContext ctx) =>
        ctx.IsGlass ? AvoraDesignSystem.CreateControlWellBrush(ctx.P.IsLight) : ctx.P.PillIdleBrush;

    public static Brush ControlBorder(HubContext ctx) =>
        ctx.IsGlass
            ? AvoraDesignSystem.CreateFresnelBorderBrush(ctx.P.IsLight, hover: false)
            : (ctx.P.IsMinimalTheme && !ctx.P.IsLight ? new SolidColorBrush(Colors.Transparent) : ctx.P.BorderBrush);

    public static TextBlock Eyebrow(HubContext ctx, string text, Color? overrideColor = null) => new()
    {
        Text = text,
        FontFamily = ctx.MonoFont,
        FontSize = ctx.P.HubLayout == AvoraHubLayoutKind.Neo ? 9.5 : 9.0,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        CharacterSpacing = ctx.P.HubLayout == AvoraHubLayoutKind.Monochrome ? 140 : 110,
        Foreground = overrideColor is { } c ? new SolidColorBrush(c) : ctx.P.MutedBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    public static FrameworkElement BuildMinecraftGrassStrip(int cols = 52)
    {
        var grassShades = new[]
        {
            Color.FromArgb(255, 94, 168, 58),
            Color.FromArgb(255, 118, 198, 68),
            Color.FromArgb(255, 74, 140, 43)
        };
        var dirtShades = new[]
        {
            Color.FromArgb(255, 108, 74, 46),
            Color.FromArgb(255, 86, 58, 36)
        };

        var grid = new Grid
        {
            Height = 10,
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Color.FromArgb(255, 72, 48, 32)),
            IsHitTestVisible = false
        };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) });

        for (var c = 0; c < cols; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var top = new Border { Background = new SolidColorBrush(grassShades[(c * 7) % grassShades.Length]) };
            Grid.SetRow(top, 0);
            Grid.SetColumn(top, c);
            grid.Children.Add(top);

            var drip = c % 3 == 0 || c % 5 == 0;
            var bot = new Border
            {
                Background = new SolidColorBrush(drip ? grassShades[(c + 1) % grassShades.Length] : dirtShades[c % dirtShades.Length]),
                VerticalAlignment = VerticalAlignment.Top,
                Height = drip ? (c % 2 == 0 ? 4.5 : 3.0) : 5.0
            };
            Grid.SetRow(bot, 1);
            Grid.SetColumn(bot, c);
            grid.Children.Add(bot);
        }

        return grid;
    }

    public static FrameworkElement BuildCard(
        HubContext ctx,
        UIElement content,
        double padding = 12,
        bool elevated = false,
        double? radiusOverride = null,
        Color? bgOverride = null,
        Color? borderOverride = null)
    {
        var p = ctx.P;
        var rad = radiusOverride ?? p.CardRadius;

        if (p.HubLayout == AvoraHubLayoutKind.Minecraft)
        {
            var outer = new Border
            {
                Background = new SolidColorBrush(borderOverride ?? p.BorderColor),
                Padding = new Thickness(2),
                CornerRadius = new CornerRadius(0)
            };
            var innerGrid = new Grid
            {
                Background = new SolidColorBrush(bgOverride ?? (elevated ? ColorConversionHelper.Blend(p.CardBg, Colors.White, 0.05) : p.CardBg))
            };
            innerGrid.Children.Add(new Border { Height = 2, VerticalAlignment = VerticalAlignment.Top, Background = new SolidColorBrush(Color.FromArgb(72, 255, 255, 255)), IsHitTestVisible = false });
            innerGrid.Children.Add(new Border { Width = 2, HorizontalAlignment = HorizontalAlignment.Left, Background = new SolidColorBrush(Color.FromArgb(62, 255, 255, 255)), IsHitTestVisible = false });
            innerGrid.Children.Add(new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, Background = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0)), IsHitTestVisible = false });
            innerGrid.Children.Add(new Border { Width = 2, HorizontalAlignment = HorizontalAlignment.Right, Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), IsHitTestVisible = false });

            var padded = new Border { Padding = new Thickness(padding), Child = content };
            innerGrid.Children.Add(padded);
            outer.Child = innerGrid;
            return outer;
        }

        if (p.HubLayout is AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo)
        {
            var off = Math.Max(2.0, p.HardShadowOffset);
            var wrap = new Grid();
            var shadow = new Border
            {
                CornerRadius = new CornerRadius(rad),
                Background = new SolidColorBrush(Color.FromArgb(240, 4, 5, 8)),
                Margin = new Thickness(off, off, 0, 0),
                IsHitTestVisible = false
            };
            var face = new Border
            {
                CornerRadius = new CornerRadius(rad),
                Background = new SolidColorBrush(bgOverride ?? p.CardBg),
                BorderBrush = new SolidColorBrush(borderOverride ?? p.BorderColor),
                BorderThickness = new Thickness(2),
                Margin = new Thickness(0, 0, off, off),
                Padding = new Thickness(padding),
                Child = content
            };
            wrap.Children.Add(shadow);
            wrap.Children.Add(face);
            return wrap;
        }

        var border = new Border
        {
            Padding = new Thickness(padding)
        };

        if (ctx.IsGlass)
        {
            AvoraDesignSystem.ApplyGlassCard(border, p.IsLight, elevated: elevated, radius: rad);
            var g = new Grid();
            g.Children.Add(content);
            g.Children.Add(AvoraDesignSystem.CreateTopSpecularHairline(p.IsLight, insetHorizontal: 8));
            border.Child = g;
            return border;
        }

        border.Child = content;

        if (p.HubLayout == AvoraHubLayoutKind.Minimal)
        {
            border.CornerRadius = new CornerRadius(rad);
            border.Background = bgOverride is { } mc
                ? new SolidColorBrush(mc)
                : new SolidColorBrush(elevated ? ColorConversionHelper.Blend(p.CardBg, p.PrimaryText, p.IsLight ? 0.03 : 0.04) : p.CardBg);
            if (p.IsLight)
            {
                border.BorderBrush = new SolidColorBrush(Color.FromArgb(28, 20, 21, 25));
                border.BorderThickness = new Thickness(0.75);
            }
            else
            {
                border.BorderThickness = new Thickness(0);
            }
            return border;
        }

        border.CornerRadius = new CornerRadius(rad);
        border.Background = bgOverride is { } bc ? new SolidColorBrush(bc) : p.CardBrush;
        border.BorderBrush = borderOverride is { } brc ? new SolidColorBrush(brc) : p.BorderBrush;
        border.BorderThickness = new Thickness(p.OuterBorderThickness);
        return border;
    }

    public static FrameworkElement BuildNeoNumberedCard(HubContext ctx, string tag, string title, Color stripColor, UIElement body, double padding = 10)
    {
        var inner = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = new GridLength(1, GridUnitType.Star) } } };
        var strip = new Border
        {
            Background = new SolidColorBrush(stripColor),
            BorderBrush = new SolidColorBrush(ctx.P.BorderColor),
            BorderThickness = new Thickness(0, 0, 0, 1.5),
            Padding = new Thickness(10, 4, 10, 4),
            CornerRadius = new CornerRadius(Math.Max(0, ctx.P.CardRadius - 2), Math.Max(0, ctx.P.CardRadius - 2), 0, 0)
        };
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 6 };
        row.Children.Add(new TextBlock
        {
            Text = tag,
            FontFamily = ctx.MonoFont,
            FontSize = 9.5,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = InkBrushFor(stripColor),
            VerticalAlignment = VerticalAlignment.Center
        });
        var tBlock = new TextBlock
        {
            Text = title,
            FontFamily = ctx.MonoFont,
            FontSize = 9.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            CharacterSpacing = 80,
            Foreground = InkBrushFor(stripColor),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(tBlock, 1);
        row.Children.Add(tBlock);
        strip.Child = row;
        inner.Children.Add(strip);

        var bodyWrap = new Border { Padding = new Thickness(padding), Child = body };
        Grid.SetRow(bodyWrap, 1);
        inner.Children.Add(bodyWrap);

        return BuildCard(ctx, inner, padding: 0, elevated: false);
    }

    public static Button MakeUtilityIconButton(HubContext ctx, string tip, string glyph, Action act, double size = 30, Color? fillOverride = null)
    {
        var p = ctx.P;
        var radius = p.HubLayout switch
        {
            AvoraHubLayoutKind.Minecraft => 0.0,
            AvoraHubLayoutKind.Arcade => 4.0,
            AvoraHubLayoutKind.Neo => 6.0,
            AvoraHubLayoutKind.MicaQuiet => 7.0,
            AvoraHubLayoutKind.Minimal => size / 2.0,
            _ => size / 2.0
        };
        var b = new Button
        {
            Width = size,
            Height = size,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(radius),
            Background = fillOverride is { } fc ? new SolidColorBrush(fc) : ControlBg(ctx),
            Foreground = fillOverride is { } fc2 ? InkBrushFor(fc2) : p.SecondaryBrush,
            BorderBrush = ControlBorder(ctx),
            BorderThickness = new Thickness(p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 1.5 : (p.IsMinimalTheme ? 0 : 0.85)),
            Content = new FontIcon { Glyph = glyph, FontSize = size <= 28 ? 11 : 12 }
        };
        ToolTipService.SetToolTip(b, tip);
        b.Click += (_, _) => act();
        ctx.AttachMotion(b);
        return b;
    }

    public static StackPanel BuildQuickIconRow(HubContext ctx, double size = 30, double spacing = 7)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        row.Children.Add(MakeUtilityIconButton(ctx, "Toggle Dark / Light", ctx.P.IsLight ? "\uE708" : "\uE706", () => _ = ctx.Controller.ToggleLightDarkThemeAsync(), size));
        row.Children.Add(MakeUtilityIconButton(ctx, "Wallpapers & Styles", "\uEB9F", () => _ = ctx.SwitchPopupAsync(ShellPopupKind.Wallpaper, ctx.AnchorBounds), size));
        row.Children.Add(MakeUtilityIconButton(ctx, "Open Avora Studio", "\uE713", () => { ctx.HidePopup(); ctx.Controller.BringStudioToFront(); }, size));
        return row;
    }

    public static Button MakeTransportButton(HubContext ctx, string glyph, bool isPrimary, double width, double height, Func<Task> onClick)
    {
        var p = ctx.P;
        var rad = p.HubLayout switch
        {
            AvoraHubLayoutKind.Minecraft => 0.0,
            AvoraHubLayoutKind.Arcade => 4.0,
            AvoraHubLayoutKind.Neo => 6.0,
            AvoraHubLayoutKind.Material => height / 2.0,
            AvoraHubLayoutKind.Monochrome => height / 2.0,
            AvoraHubLayoutKind.MicaQuiet => 6.0,
            _ => 8.0
        };
        var bg = isPrimary
            ? (ctx.IsGlass ? AvoraDesignSystem.CreatePrimaryButtonBrush(p.IsLight) : p.AccentBrush)
            : ControlBg(ctx);
        var fg = isPrimary ? p.AccentFgBrush : p.PrimaryBrush;
        var b = new Button
        {
            Width = width,
            Height = height,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(rad),
            Background = bg,
            Foreground = fg,
            BorderBrush = isPrimary
                ? (p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? p.BorderBrush : null)
                : ControlBorder(ctx),
            BorderThickness = new Thickness(p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 1.5 : (isPrimary || p.IsMinimalTheme ? 0 : 0.8)),
            Content = new FontIcon { Glyph = glyph, FontSize = isPrimary ? 12.5 : 11 }
        };
        b.Click += async (_, _) => await onClick();
        ctx.AttachMotion(b);
        return b;
    }

    public static StackPanel BuildTransportRow(HubContext ctx, double height = 27, double spacing = 7)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(MakeTransportButton(ctx, "\uE892", false, height + 2, height, () => ctx.IslandService.MediaProvider.PreviousTrackAsync()));
        row.Children.Add(MakeTransportButton(ctx, ctx.Media.IsPlaying ? "\uE769" : "\uE768", true, height + 10, height, () => ctx.IslandService.MediaProvider.TogglePlayPauseAsync()));
        row.Children.Add(MakeTransportButton(ctx, "\uE893", false, height + 2, height, () => ctx.IslandService.MediaProvider.NextTrackAsync()));
        return row;
    }

    public static Button MakeLyricsButton(HubContext ctx)
    {
        var p = ctx.P;
        var b = new Button
        {
            Content = p.HubLayout is AvoraHubLayoutKind.Monochrome or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo or AvoraHubLayoutKind.Minecraft ? "LYRICS" : "Lyrics",
            Padding = new Thickness(9, 3, 9, 3),
            FontFamily = ctx.UseMono ? ctx.MonoFont : ctx.PrimaryFont,
            FontSize = 10,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            CornerRadius = new CornerRadius(p.HubLayout == AvoraHubLayoutKind.Minecraft ? 0 : (p.HubLayout is AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 4 : 9)),
            Background = ControlBg(ctx),
            Foreground = p.SecondaryBrush,
            BorderBrush = ControlBorder(ctx),
            BorderThickness = new Thickness(p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 1.5 : (p.IsMinimalTheme ? 0 : 0.8))
        };
        b.Click += (_, _) => { ctx.HidePopup(); ctx.Controller.ShowLyricsOverlay(); };
        ctx.AttachMotion(b);
        return b;
    }

    public static Grid BuildHorizontalSliderRow(HubContext ctx, string glyph, string label, int initialVal, Action<int> onChanged, string tip, Color? fillTint = null)
    {
        var p = ctx.P;
        var row = new Grid
        {
            ColumnSpacing = 9,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(36) }
            }
        };

        var iconHost = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        iconHost.Children.Add(new FontIcon { Glyph = glyph, FontSize = 12, Foreground = fillTint is { } fc ? new SolidColorBrush(fc) : p.SecondaryBrush });
        if (!string.IsNullOrEmpty(label))
        {
            iconHost.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = ctx.UseMono ? ctx.MonoFont : ctx.PrimaryFont,
                FontSize = 10,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = p.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 28
            });
        }
        row.Children.Add(iconHost);

        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = initialVal,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (fillTint is { } tint)
        {
            slider.Foreground = new SolidColorBrush(tint);
        }
        ToolTipService.SetToolTip(slider, tip);

        var valTxt = new TextBlock
        {
            Text = $"{initialVal}%",
            FontFamily = ctx.MonoFont,
            FontSize = 10.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        slider.ValueChanged += (_, args) =>
        {
            var v = (int)Math.Round(args.NewValue);
            valTxt.Text = $"{v}%";
            onChanged(v);
        };

        Grid.SetColumn(slider, 1);
        Grid.SetColumn(valTxt, 2);
        row.Children.Add(slider);
        row.Children.Add(valTxt);
        return row;
    }

    public static StackPanel BuildVerticalSliderCol(HubContext ctx, string glyph, string tag, int initialVal, Action<int> onChanged, string tip, double height = 92, Color? tint = null)
    {
        var p = ctx.P;
        var sp = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center };
        sp.Children.Add(new FontIcon { Glyph = glyph, FontSize = 11.5, Foreground = tint is { } tc ? new SolidColorBrush(tc) : p.SecondaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
        var valLabel = new TextBlock
        {
            Text = string.IsNullOrEmpty(tag) ? initialVal.ToString() : $"{tag} {initialVal}",
            FontFamily = ctx.MonoFont,
            FontSize = 9.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var slider = new Slider
        {
            Orientation = Orientation.Vertical,
            Minimum = 0,
            Maximum = 100,
            Value = initialVal,
            Height = height,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        if (tint is { } t) slider.Foreground = new SolidColorBrush(t);
        ToolTipService.SetToolTip(slider, tip);
        slider.ValueChanged += (_, args) =>
        {
            var v = (int)Math.Round(args.NewValue);
            valLabel.Text = string.IsNullOrEmpty(tag) ? v.ToString() : $"{tag} {v}";
            onChanged(v);
        };
        sp.Children.Add(slider);
        sp.Children.Add(valLabel);
        return sp;
    }

    public static FrameworkElement BuildMediaVisualizer(HubContext ctx, double width, double height)
    {
        var p = ctx.P;
        var pct = ctx.MediaProgress;
        var w = Math.Max(100, width);
        var h = Math.Max(12, height);
        var midY = h * 0.5;

        switch (p.HubLayout)
        {
            case AvoraHubLayoutKind.Material:
            {
                // Playful Material You wavy sine scrubber (~~~●───)
                var host = new Grid { Height = h, HorizontalAlignment = HorizontalAlignment.Stretch };
                var splitX = Math.Clamp(w * pct, 8, w - 8);
                var track = new Border
                {
                    Height = 3.5,
                    Margin = new Thickness(splitX, 0, 0, 0),
                    CornerRadius = new CornerRadius(2),
                    Background = new SolidColorBrush(Color.FromArgb(80, p.MutedText.R, p.MutedText.G, p.MutedText.B)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                host.Children.Add(track);

                var fig = new PathFigure { StartPoint = new Point(0, midY), IsClosed = false };
                for (double x = 2; x <= splitX; x += 3)
                {
                    var y = midY + Math.Sin(x * 0.24) * Math.Min(4.5, h * 0.28);
                    fig.Segments.Add(new LineSegment { Point = new Point(x, y) });
                }
                var geo = new PathGeometry();
                geo.Figures.Add(fig);
                var wave = new XamlPath
                {
                    Data = geo,
                    Stroke = p.AccentBrush,
                    StrokeThickness = 2.6,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                host.Children.Add(wave);
                var thumb = new Ellipse
                {
                    Width = 9,
                    Height = 9,
                    Fill = p.AccentBrush,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(splitX - 4.5, 0, 0, 0)
                };
                host.Children.Add(thumb);
                return host;
            }

            case AvoraHubLayoutKind.Minecraft:
            {
                // Iconic 20-segment glowing green Minecraft XP progress bar
                var trough = new Border
                {
                    Height = 14,
                    Background = new SolidColorBrush(Color.FromArgb(255, 16, 20, 14)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(255, 10, 12, 9)),
                    BorderThickness = new Thickness(1.5),
                    Padding = new Thickness(2),
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                const int segs = 20;
                var filled = (int)Math.Round(pct * segs);
                var grid = new Grid { ColumnSpacing = 2 };
                for (var i = 0; i < segs; i++)
                {
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var cell = new Grid
                    {
                        Background = new SolidColorBrush(i < filled
                            ? (i % 2 == 0 ? Color.FromArgb(255, 126, 232, 86) : Color.FromArgb(255, 94, 168, 58))
                            : Color.FromArgb(255, 36, 44, 32))
                    };
                    if (i < filled)
                    {
                        cell.Children.Add(new Border
                        {
                            Height = 2.5,
                            VerticalAlignment = VerticalAlignment.Top,
                            Background = new SolidColorBrush(Color.FromArgb(148, 224, 255, 160))
                        });
                    }
                    Grid.SetColumn(cell, i);
                    grid.Children.Add(cell);
                }
                trough.Child = grid;
                return trough;
            }

            case AvoraHubLayoutKind.Arcade:
            {
                // Chunky rainbow stepped arcade equalizer
                var colors = new[]
                {
                    Color.FromArgb(255, 255, 107, 158),
                    Color.FromArgb(255, 167, 139, 250),
                    Color.FromArgb(255, 76, 201, 240)
                };
                const int bars = 22;
                var filled = (int)Math.Round(pct * bars);
                var grid = new Grid { Height = h, ColumnSpacing = 2.5, HorizontalAlignment = HorizontalAlignment.Stretch };
                for (var i = 0; i < bars; i++)
                {
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var amp = 0.28 + 0.72 * Math.Abs(Math.Sin(i * 0.74 + 0.6));
                    var bar = new Border
                    {
                        Height = Math.Max(4, amp * h),
                        VerticalAlignment = VerticalAlignment.Center,
                        CornerRadius = new CornerRadius(1),
                        Background = new SolidColorBrush(i <= filled ? colors[(i * 3) / bars % 3] : Color.FromArgb(62, p.MutedText.R, p.MutedText.G, p.MutedText.B))
                    };
                    Grid.SetColumn(bar, i);
                    grid.Children.Add(bar);
                }
                return grid;
            }

            case AvoraHubLayoutKind.Neo:
            {
                // Crisp outlined blue/lavender block equalizer
                const int bars = 20;
                var filled = (int)Math.Round(pct * bars);
                var grid = new Grid { Height = h, ColumnSpacing = 2.5, HorizontalAlignment = HorizontalAlignment.Stretch };
                for (var i = 0; i < bars; i++)
                {
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var amp = 0.30 + 0.70 * Math.Abs(Math.Sin(i * 0.68 + 0.3));
                    var bar = new Border
                    {
                        Height = Math.Max(5, amp * h),
                        VerticalAlignment = VerticalAlignment.Center,
                        CornerRadius = new CornerRadius(1),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(200, 5, 5, 8)),
                        BorderThickness = new Thickness(i <= filled ? 1 : 0),
                        Background = new SolidColorBrush(i <= filled
                            ? (i % 3 == 0 ? p.Accent2 : p.AccentColor)
                            : Color.FromArgb(56, p.MutedText.R, p.MutedText.G, p.MutedText.B))
                    };
                    Grid.SetColumn(bar, i);
                    grid.Children.Add(bar);
                }
                return grid;
            }

            case AvoraHubLayoutKind.Monochrome:
            {
                // Signature Nothing OS 3-row dot-matrix equalizer
                const int cols = 24;
                const int rows = 5;
                var filled = (int)Math.Round(pct * cols);
                var grid = new Grid { Height = Math.Max(22, h), ColumnSpacing = 4, RowSpacing = 2.5, HorizontalAlignment = HorizontalAlignment.Stretch };
                for (var r = 0; r < rows; r++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                for (var c = 0; c < cols; c++)
                {
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var reach = 1 + (int)Math.Round(Math.Abs(Math.Sin(c * 0.8 + 0.5)) * 2.0);
                    for (var r = 0; r < rows; r++)
                    {
                        var dist = Math.Abs(r - 2);
                        if (dist > reach) continue;
                        var isHead = c == filled;
                        var dotCol = isHead
                            ? p.AccentColor
                            : (c < filled ? Color.FromArgb(245, 245, 245, 247) : Color.FromArgb(62, 160, 160, 170));
                        var dot = new Ellipse
                        {
                            Width = 3.2,
                            Height = 3.2,
                            Fill = new SolidColorBrush(dotCol),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        Grid.SetRow(dot, r);
                        Grid.SetColumn(dot, c);
                        grid.Children.Add(dot);
                    }
                }
                return grid;
            }

            case AvoraHubLayoutKind.LiquidGlass:
            {
                // Sleek vertical rounded translucent pill bars
                const int pills = 26;
                var filled = (int)Math.Round(pct * pills);
                var grid = new Grid { Height = h, ColumnSpacing = 3, HorizontalAlignment = HorizontalAlignment.Stretch };
                for (var i = 0; i < pills; i++)
                {
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var amp = 0.24 + 0.76 * Math.Abs(Math.Sin(i * 0.65 + 0.8));
                    var bar = new Border
                    {
                        Height = Math.Max(4, amp * h),
                        CornerRadius = new CornerRadius(3),
                        VerticalAlignment = VerticalAlignment.Center,
                        Background = new SolidColorBrush(i <= filled
                            ? (p.IsLight ? p.ReadableAccent : p.AccentColor)
                            : Color.FromArgb(p.IsLight ? (byte)54 : (byte)52, p.IsLight ? (byte)28 : (byte)222, p.IsLight ? (byte)48 : (byte)238, p.IsLight ? (byte)76 : (byte)255))
                    };
                    Grid.SetColumn(bar, i);
                    grid.Children.Add(bar);
                }
                return grid;
            }

            case AvoraHubLayoutKind.MicaQuiet:
            case AvoraHubLayoutKind.Minimal:
            {
                // Serene flat thin rounded progress track + thumb dot
                var host = new Grid { Height = Math.Max(14, h), HorizontalAlignment = HorizontalAlignment.Stretch };
                var track = new Border
                {
                    Height = p.HubLayout == AvoraHubLayoutKind.Minimal ? 5 : 4,
                    CornerRadius = new CornerRadius(3),
                    Background = new SolidColorBrush(Color.FromArgb(p.IsLight ? (byte)36 : (byte)48, p.PrimaryText.R, p.PrimaryText.G, p.PrimaryText.B)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var fillPct = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(Math.Max(0.02, pct), GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(Math.Max(0.01, 1.0 - pct), GridUnitType.Star) } }, VerticalAlignment = VerticalAlignment.Center };
                var fillBar = new Border
                {
                    Height = p.HubLayout == AvoraHubLayoutKind.Minimal ? 5 : 4,
                    CornerRadius = new CornerRadius(3),
                    Background = p.AccentBrush
                };
                var thumb = new Ellipse
                {
                    Width = 10,
                    Height = 10,
                    Fill = p.AccentBrush,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, -3, -5, -3)
                };
                var fillWrap = new Grid();
                fillWrap.Children.Add(fillBar);
                fillWrap.Children.Add(thumb);
                fillPct.Children.Add(fillWrap);
                host.Children.Add(track);
                host.Children.Add(fillPct);
                return host;
            }

            default:
            {
                // Matte & WarmClassic: dual-tone organic mountain area waveform
                var waveBg = p.IsLight ? Color.FromArgb(62, 42, 56, 76) : Color.FromArgb(66, 214, 228, 250);
                var waveFg = p.IsLight ? p.ReadableAccent : p.AccentColor;
                return WaveformPathHelper.BuildOrganicWaveform(w, Math.Max(18, h), pct, ctx.Media.IsPlaying ? 0.45 : 0.0, waveFg, waveBg);
            }
        }
    }

    public static FrameworkElement BuildTelemetryRow(HubContext ctx, string label, string value, double normalized, double warnAt, Color slotColor)
    {
        var p = ctx.P;
        var norm = Math.Clamp(normalized, 0, 1);

        var row = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(p.HubLayout == AvoraHubLayoutKind.Minecraft ? 44 : 38) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(36) }
            }
        };

        var lbl = new TextBlock
        {
            Text = label,
            FontFamily = ctx.MonoFont,
            FontSize = 9.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.HubLayout == AvoraHubLayoutKind.Minecraft ? new SolidColorBrush(slotColor) : p.MutedBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(lbl);

        FrameworkElement meter;
        switch (p.HubLayout)
        {
            case AvoraHubLayoutKind.Minecraft:
            {
                var trough = new Border
                {
                    Height = 12,
                    Background = new SolidColorBrush(Color.FromArgb(255, 16, 20, 14)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(255, 10, 12, 9)),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(1.5),
                    VerticalAlignment = VerticalAlignment.Center
                };
                const int segs = 10;
                var lit = (int)Math.Round(norm * segs);
                var g = new Grid { ColumnSpacing = 2 };
                for (var i = 0; i < segs; i++)
                {
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var c = new Border { Background = new SolidColorBrush(i < lit ? slotColor : Color.FromArgb(255, 36, 40, 34)) };
                    Grid.SetColumn(c, i);
                    g.Children.Add(c);
                }
                trough.Child = g;
                meter = trough;
                break;
            }

            case AvoraHubLayoutKind.Arcade:
            case AvoraHubLayoutKind.Neo:
            {
                const int segs = 10;
                var lit = (int)Math.Round(norm * segs);
                var g = new Grid { Height = 12, ColumnSpacing = 2.5, VerticalAlignment = VerticalAlignment.Center };
                for (var i = 0; i < segs; i++)
                {
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var c = new Border
                    {
                        CornerRadius = new CornerRadius(1),
                        Background = new SolidColorBrush(i < lit ? slotColor : Color.FromArgb(52, p.MutedText.R, p.MutedText.G, p.MutedText.B)),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(210, 5, 5, 8)),
                        BorderThickness = new Thickness(p.HubLayout == AvoraHubLayoutKind.Neo && i < lit ? 1 : 0)
                    };
                    Grid.SetColumn(c, i);
                    g.Children.Add(c);
                }
                meter = g;
                break;
            }

            case AvoraHubLayoutKind.Monochrome:
            {
                const int dots = 14;
                var lit = (int)Math.Round(norm * dots);
                var g = new Grid { Height = 12, ColumnSpacing = 3, VerticalAlignment = VerticalAlignment.Center };
                for (var i = 0; i < dots; i++)
                {
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var dotCol = i < lit
                        ? (norm >= warnAt ? p.AccentColor : Color.FromArgb(245, 245, 245, 247))
                        : Color.FromArgb(58, 130, 130, 140);
                    var d = new Ellipse
                    {
                        Width = 5.5,
                        Height = 5.5,
                        Fill = new SolidColorBrush(dotCol),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(d, i);
                    g.Children.Add(d);
                }
                meter = g;
                break;
            }

            case AvoraHubLayoutKind.Material:
            {
                var wrap = new Border { CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Color.FromArgb(52, slotColor.R, slotColor.G, slotColor.B)), VerticalAlignment = VerticalAlignment.Center };
                var inner = new Grid { Height = 10, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(Math.Max(0.05, norm), GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(Math.Max(0.01, 1.0 - norm), GridUnitType.Star) } } };
                inner.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(slotColor) });
                wrap.Child = inner;
                meter = wrap;
                break;
            }

            case AvoraHubLayoutKind.MicaQuiet:
            case AvoraHubLayoutKind.Matte:
            case AvoraHubLayoutKind.Minimal:
            case AvoraHubLayoutKind.WarmClassic:
            {
                var h = p.HubLayout == AvoraHubLayoutKind.Minimal ? 4.5 : 5.5;
                var wrap = new Border
                {
                    CornerRadius = new CornerRadius(h / 2.0),
                    Height = h,
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = new SolidColorBrush(Color.FromArgb(p.IsLight ? (byte)36 : (byte)46, p.PrimaryText.R, p.PrimaryText.G, p.PrimaryText.B))
                };
                var inner = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(Math.Max(0.04, norm), GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(Math.Max(0.01, 1.0 - norm), GridUnitType.Star) } } };
                inner.Children.Add(new Border { CornerRadius = new CornerRadius(h / 2.0), Background = new SolidColorBrush(norm >= warnAt ? p.AccentColor : slotColor) });
                wrap.Child = inner;
                meter = wrap;
                break;
            }

            default:
            {
                // Liquid Glass: sleek segmented optical LED bars
                const int totalBars = 12;
                var litBars = (int)Math.Round(norm * totalBars);
                var activeBrush = norm >= warnAt ? p.AccentBrush : p.ReadableAccentBrush;
                var idleBrush = new SolidColorBrush(p.IsLight ? Color.FromArgb(44, 24, 42, 68) : Color.FromArgb(42, 224, 238, 255));
                var segStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
                for (var i = 0; i < totalBars; i++)
                {
                    segStack.Children.Add(new Border
                    {
                        Width = 6,
                        Height = 12,
                        CornerRadius = new CornerRadius(2.5),
                        Background = i < litBars ? activeBrush : idleBrush
                    });
                }
                meter = segStack;
                break;
            }
        }

        Grid.SetColumn(meter, 1);
        row.Children.Add(meter);

        var valTxt = new TextBlock
        {
            Text = value,
            FontFamily = ctx.MonoFont,
            FontSize = 10.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = norm >= warnAt ? p.ReadableAccentBrush : p.PrimaryBrush,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(valTxt, 2);
        row.Children.Add(valTxt);
        return row;
    }

    public static Button MakeUpNextButton(HubContext ctx, bool compact = false)
    {
        var p = ctx.P;
        var count = ctx.OpenTasks.Count;
        var btn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(compact ? 8 : 0, compact ? 6 : 0, compact ? 8 : 0, compact ? 6 : 0),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        var sp = new StackPanel { Spacing = 3 };
        var hdr = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        hdr.Children.Add(Eyebrow(ctx, p.HubLayout == AvoraHubLayoutKind.Minecraft ? "QUESTS" : "UP NEXT"));
        var pill = new Border
        {
            Padding = new Thickness(6.5, 1.5, 6.5, 1.5),
            CornerRadius = new CornerRadius(p.HubLayout == AvoraHubLayoutKind.Minecraft ? 0 : 6),
            Background = p.HubLayout == AvoraHubLayoutKind.Monochrome && count > 0
                ? p.AccentBrush
                : ControlBg(ctx),
            BorderBrush = ControlBorder(ctx),
            BorderThickness = new Thickness(p.IsMinimalTheme ? 0 : 0.75),
            Child = new TextBlock
            {
                Text = count > 0 ? $"{count} open" : "All clear",
                FontFamily = ctx.UseMono ? ctx.MonoFont : ctx.PrimaryFont,
                FontSize = 9.0,
                Foreground = p.HubLayout == AvoraHubLayoutKind.Monochrome && count > 0 ? p.AccentFgBrush : p.PrimaryBrush
            }
        };
        Grid.SetColumn(pill, 1);
        hdr.Children.Add(pill);
        sp.Children.Add(hdr);
        sp.Children.Add(new TextBlock
        {
            Text = count > 0 ? ctx.OpenTasks[0].Title : "No pending tasks on checklist",
            FontFamily = ctx.UseMono ? ctx.MonoFont : ctx.PrimaryFont,
            FontSize = 11.2,
            Foreground = p.PrimaryBrush,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        btn.Content = sp;
        btn.Click += async (_, _) => await ctx.SwitchPopupAsync(ShellPopupKind.TasksTimer, ctx.AnchorBounds);
        ctx.AttachMotion(btn);
        return btn;
    }

    public static Button MakeQuickActionButton(HubContext ctx, HubQuickAction qa, double padX = 8, double padY = 7, bool solidTint = false)
    {
        var p = ctx.P;
        var rad = p.HubLayout switch
        {
            AvoraHubLayoutKind.Minecraft => 0.0,
            AvoraHubLayoutKind.Arcade => 4.0,
            AvoraHubLayoutKind.Neo => 6.0,
            AvoraHubLayoutKind.Material => 16.0,
            AvoraHubLayoutKind.MicaQuiet => 7.0,
            AvoraHubLayoutKind.Minimal => 11.0,
            _ => 10.0
        };
        var bg = solidTint
            ? new SolidColorBrush(qa.Tint)
            : (qa.Highlight && p.HubLayout == AvoraHubLayoutKind.Monochrome
                ? new SolidColorBrush(Color.FromArgb(42, p.AccentColor.R, p.AccentColor.G, p.AccentColor.B))
                : ControlBg(ctx));
        var fgPrimary = solidTint ? InkBrushFor(qa.Tint) : p.PrimaryBrush;
        var fgMuted = solidTint ? new SolidColorBrush(Color.FromArgb(200, InkFor(qa.Tint).R, InkFor(qa.Tint).G, InkFor(qa.Tint).B)) : p.MutedBrush;

        var tile = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(padX, padY, padX, padY),
            CornerRadius = new CornerRadius(rad),
            Background = bg,
            BorderBrush = solidTint && p.HubLayout is AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo or AvoraHubLayoutKind.Minecraft
                ? p.BorderBrush
                : (qa.Highlight ? p.AccentBrush : ControlBorder(ctx)),
            BorderThickness = new Thickness(p.HubLayout is AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo or AvoraHubLayoutKind.Minecraft ? 1.5 : (p.IsMinimalTheme && !qa.Highlight ? 0 : 0.85))
        };

        var inner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        if (p.HubLayout == AvoraHubLayoutKind.Matte)
        {
            // Industrial hardware LED dot indicator instead of chunky icon box
            inner.Children.Add(new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = new SolidColorBrush(qa.Highlight ? p.AccentColor : qa.Tint),
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        else
        {
            inner.Children.Add(new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(p.HubLayout == AvoraHubLayoutKind.Minecraft ? 0 : (p.HubLayout == AvoraHubLayoutKind.Material ? 11 : 6)),
                Background = solidTint
                    ? new SolidColorBrush(Color.FromArgb(40, InkFor(qa.Tint).R, InkFor(qa.Tint).G, InkFor(qa.Tint).B))
                    : (qa.Highlight ? p.AccentBrush : (ctx.IsGlass ? AvoraDesignSystem.CreateElevatedCardBrush(p.IsLight) : p.CardBrush)),
                Child = new FontIcon
                {
                    Glyph = qa.Glyph,
                    FontSize = 10.5,
                    Foreground = solidTint ? fgPrimary : (qa.Highlight ? p.AccentFgBrush : p.SecondaryBrush)
                }
            });
        }
        var col = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        col.Children.Add(new TextBlock
        {
            Text = qa.Title,
            FontFamily = ctx.UseMono ? ctx.MonoFont : ctx.PrimaryFont,
            FontSize = 10.2,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = fgPrimary,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        col.Children.Add(new TextBlock
        {
            Text = qa.Sub,
            FontFamily = ctx.UseMono ? ctx.MonoFont : ctx.PrimaryFont,
            FontSize = 9.0,
            Foreground = fgMuted,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        inner.Children.Add(col);
        tile.Content = inner;
        tile.Click += async (_, _) => await qa.Run();
        ctx.AttachMotion(tile);
        return tile;
    }

    public static Button MakeAppButton(HubContext ctx, HubAppItem app, bool compactPill = false, bool showGlyphPrefix = false)
    {
        var p = ctx.P;
        var rad = p.HubLayout switch
        {
            AvoraHubLayoutKind.Minecraft => 0.0,
            AvoraHubLayoutKind.Arcade => 4.0,
            AvoraHubLayoutKind.Neo => 6.0,
            AvoraHubLayoutKind.Material => 16.0,
            AvoraHubLayoutKind.Minimal => 14.0,
            _ => AvoraDesignSystem.RadiusControl
        };
        var btn = new Button
        {
            HorizontalAlignment = compactPill ? HorizontalAlignment.Left : HorizontalAlignment.Stretch,
            HorizontalContentAlignment = compactPill ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            Padding = new Thickness(compactPill ? 10 : 9, compactPill ? 5.5 : 6, compactPill ? 10 : 9, compactPill ? 5.5 : 6),
            CornerRadius = new CornerRadius(rad),
            Background = ControlBg(ctx),
            Foreground = p.PrimaryBrush,
            BorderBrush = ControlBorder(ctx),
            BorderThickness = new Thickness(p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 1.5 : (p.IsMinimalTheme ? 0 : 0.75))
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        if (showGlyphPrefix)
        {
            row.Children.Add(new TextBlock { Text = ">", FontFamily = ctx.MonoFont, FontSize = 10.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.AccentBrush, VerticalAlignment = VerticalAlignment.Center });
        }
        row.Children.Add(new FontIcon { Glyph = app.Glyph, FontSize = 11.5, Foreground = p.ReadableAccentBrush });
        row.Children.Add(new TextBlock
        {
            Text = compactPill ? app.ShortLabel : app.Label,
            FontFamily = ctx.UseMono ? ctx.MonoFont : ctx.PrimaryFont,
            FontSize = compactPill ? 10.5 : 11.0,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Foreground = p.PrimaryBrush
        });
        btn.Content = row;
        btn.Click += (_, _) => { ctx.HidePopup(); WindowsSystemShellActions.LaunchShellTarget(app.Target); };
        ctx.AttachMotion(btn);
        return btn;
    }

    public static Grid BuildQuickActionGrid(HubContext ctx, int cols = 2, bool solidTint = false, double spacing = 6, double padX = 8, double padY = 6.5)
    {
        var g = new Grid { RowSpacing = spacing, ColumnSpacing = spacing };
        for (var c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var rows = (int)Math.Ceiling(ctx.QuickActions.Count / (double)cols);
        for (var r = 0; r < rows; r++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < ctx.QuickActions.Count; i++)
        {
            var btn = MakeQuickActionButton(ctx, ctx.QuickActions[i], padX, padY, solidTint);
            Grid.SetRow(btn, i / cols);
            Grid.SetColumn(btn, i % cols);
            g.Children.Add(btn);
        }
        return g;
    }

    public static FrameworkElement BuildAvatar(HubContext ctx, double size = 46, double? radiusOverride = null, Color? tint = null)
    {
        var p = ctx.P;
        var rad = radiusOverride ?? (p.HubLayout switch
        {
            AvoraHubLayoutKind.Minecraft => 0.0,
            AvoraHubLayoutKind.Arcade => 5.0,
            AvoraHubLayoutKind.Neo => 6.0,
            AvoraHubLayoutKind.Material => size / 2.0,
            AvoraHubLayoutKind.Monochrome => size / 2.0,
            AvoraHubLayoutKind.Minimal => size / 2.0,
            _ => 13.0
        });
        Brush bg = tint is { } tc
            ? new SolidColorBrush(tc)
            : (ctx.IsGlass
                ? AvoraDesignSystem.CreateControlWellBrush(p.IsLight)
                : new SolidColorBrush(ColorConversionHelper.WithOpacity(p.SecondaryAccentColor, 0.28)));
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(rad),
            Background = bg,
            BorderBrush = tint is not null ? p.BorderBrush : (ctx.IsGlass ? AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight, hover: true) : p.BorderBrush),
            BorderThickness = new Thickness(p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 1.5 : (p.IsMinimalTheme ? 0 : 1.0)),
            Child = new TextBlock
            {
                Text = ctx.UserInitial,
                FontFamily = ctx.UseMono ? ctx.MonoFont : ctx.PrimaryFont,
                FontSize = Math.Round(size * 0.40),
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = tint is { } t2 ? InkBrushFor(t2) : p.PrimaryBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }

    public static Border BuildBadge(HubContext ctx, string text, Color bg, double fontSize = 9.0) => new()
    {
        Padding = new Thickness(7, 2, 7, 2),
        CornerRadius = new CornerRadius(ctx.P.HubLayout == AvoraHubLayoutKind.Minecraft ? 0 : (ctx.P.HubLayout is AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 3 : 6)),
        Background = new SolidColorBrush(bg),
        BorderBrush = ctx.P.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? ctx.P.BorderBrush : null,
        BorderThickness = new Thickness(ctx.P.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 1 : 0),
        Child = new TextBlock
        {
            Text = text,
            FontFamily = ctx.MonoFont,
            FontSize = fontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = InkBrushFor(bg),
            VerticalAlignment = VerticalAlignment.Center
        }
    };
}
