using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Services;

public sealed class AppAppearanceService : IAppAppearanceService
{
    private Window? _window;
    private FrameworkElement? _rootElement;
    private ShellStylePreset _currentPreset = ShellStylePreset.Nothing;
    private AvoraIslandLite.DrapeoLook? _activeIslandLook;
    private AvoraIslandLite.IslandThemeId? _activeIslandTheme;
    private HubToneSet? _activeDarkTone;
    private HubToneSet? _activeLightTone;
    private bool _backdropInitialized;

    public AppThemeMode CurrentThemeMode { get; private set; } = AppThemeMode.Dark;
    public AppBackdropKind CurrentBackdrop { get; private set; } = AppBackdropKind.Mica;
    public bool IsMicaSupported => MicaController.IsSupported();
    public bool IsAcrylicSupported => DesktopAcrylicController.IsSupported();
    public string? ActiveIslandStyleLabel { get; private set; }
    public event EventHandler<string>? IslandStyleApplied;

    public void AttachWindow(Window window, FrameworkElement rootElement)
    {
        _window = window;
        _rootElement = rootElement;
        _rootElement.ActualThemeChanged += (_, _) => SyncTitleBarColors();
    }

    public void ApplyAppearance(AppThemeMode themeMode, AppBackdropKind backdrop)
    {
        var previousBackdrop = CurrentBackdrop;
        CurrentThemeMode = themeMode;
        CurrentBackdrop = backdrop;

        if (_rootElement is not null)
        {
            _rootElement.RequestedTheme = themeMode switch
            {
                AppThemeMode.Dark => ElementTheme.Dark,
                AppThemeMode.Light => ElementTheme.Light,
                _ => ElementTheme.Default
            };
        }

        if (_window is not null && (!_backdropInitialized || previousBackdrop != backdrop))
        {
            _backdropInitialized = true;
            _window.SystemBackdrop = backdrop switch
            {
                AppBackdropKind.Mica when IsMicaSupported => new MicaBackdrop { Kind = MicaKind.Base },
                AppBackdropKind.MicaAlt when IsMicaSupported => new MicaBackdrop { Kind = MicaKind.BaseAlt },
                AppBackdropKind.Acrylic when IsAcrylicSupported => new DesktopAcrylicBackdrop(),
                _ => null
            };

            UpdatePanelFallback();
        }

        // Re-sync global Fluent & DesignTokens brushes with the new Light/Dark theme mode.
        if (_activeIslandLook.HasValue && _activeIslandTheme.HasValue)
        {
            ApplyIslandLookAndThemeCore(_activeIslandLook.Value, _activeIslandTheme.Value, themeMode switch
            {
                AppThemeMode.Light => true,
                AppThemeMode.Dark => false,
                _ => null
            }, raiseEvent: false);
        }
        else
        {
            ApplyStyleTokens(_currentPreset);
        }
    }

    private sealed record HubToneSet(
        Color RootFallback,
        Color SurfacePrimary,
        Color SurfaceElevated,
        Color SurfaceSubtle,
        Color CardBorder,
        Color CardBorderHover,
        Color Divider,
        Color TextPrimary,
        Color TextSecondary,
        Color TextMuted,
        Color Accent,
        Color AccentSubtle,
        Color PrimaryBtnBg,
        Color PrimaryBtnFg,
        Color PrimaryBtnHover,
        Color SuccessDot,
        Color BadgeOfficialBg,
        Color BadgeOfficialFg,
        Color BadgeRegistryBg,
        Color BadgeRegistryFg,
        Color BadgeSimulatedBg,
        Color BadgeSimulatedFg);

    public void ApplyStyleTokens(ShellStylePreset preset)
    {
        _currentPreset = preset;
        _activeIslandLook = null;
        _activeIslandTheme = null;
        var darkTone = ResolveToneSet(preset, isLight: false);
        var lightTone = ResolveToneSet(preset, isLight: true);
        ApplyToneSets(darkTone, lightTone);
    }

    public void ApplyIslandLookAndTheme(string lookName, string themeName, bool? overrideLightMode = null)
    {
        var look = Enum.TryParse<AvoraIslandLite.DrapeoLook>(lookName, ignoreCase: true, out var parsedLook)
            ? parsedLook
            : AvoraIslandLite.DrapeoLook.None;
        var theme = Enum.TryParse<AvoraIslandLite.IslandThemeId>(themeName, ignoreCase: true, out var parsedTheme)
            ? parsedTheme
            : AvoraIslandLite.IslandThemeId.Obsidian;

        ApplyIslandLookAndThemeCore(look, theme, overrideLightMode, raiseEvent: true);
    }

    private void ApplyIslandLookAndThemeCore(
        AvoraIslandLite.DrapeoLook look,
        AvoraIslandLite.IslandThemeId theme,
        bool? overrideLightMode,
        bool raiseEvent)
    {
        _activeIslandLook = look;
        _activeIslandTheme = theme;
        _currentPreset = MapLookToPreset(look);

        var drapeoSpec = AvoraIslandLite.DrapeoStyleSpec.Get(look);
        var minimalPal = AvoraIslandLite.ThemePalette.Get(theme);

        var isLight = overrideLightMode ?? (drapeoSpec is null && minimalPal.IsLight);
        var nextMode = isLight ? AppThemeMode.Light : AppThemeMode.Dark;
        var nextBackdrop = look switch
        {
            AvoraIslandLite.DrapeoLook.LiquidGlass => AppBackdropKind.Acrylic,
            AvoraIslandLite.DrapeoLook.Windows11 => AppBackdropKind.Mica,
            _ => AppBackdropKind.Solid
        };

        var previousBackdrop = CurrentBackdrop;
        CurrentThemeMode = nextMode;
        CurrentBackdrop = nextBackdrop;

        if (_rootElement is not null)
        {
            _rootElement.RequestedTheme = isLight ? ElementTheme.Light : ElementTheme.Dark;
        }

        if (_window is not null && (!_backdropInitialized || previousBackdrop != nextBackdrop))
        {
            _backdropInitialized = true;
            _window.SystemBackdrop = nextBackdrop switch
            {
                AppBackdropKind.Mica when IsMicaSupported => new MicaBackdrop { Kind = MicaKind.Base },
                AppBackdropKind.MicaAlt when IsMicaSupported => new MicaBackdrop { Kind = MicaKind.BaseAlt },
                AppBackdropKind.Acrylic when IsAcrylicSupported => new DesktopAcrylicBackdrop(),
                _ => null
            };
        }

        HubToneSet darkTone;
        HubToneSet lightTone;
        string label;
        if (drapeoSpec is not null)
        {
            darkTone = BuildToneFromDrapeo(drapeoSpec);
            lightTone = ResolveToneSet(_currentPreset, isLight: true);
            label = drapeoSpec.Name;
        }
        else if (minimalPal.IsLight)
        {
            darkTone = ResolveToneSet(ShellStylePreset.Nothing, isLight: false);
            lightTone = BuildToneFromMinimal(minimalPal);
            label = minimalPal.Name;
        }
        else
        {
            darkTone = BuildToneFromMinimal(minimalPal);
            lightTone = ResolveToneSet(ShellStylePreset.Nothing, isLight: true);
            label = minimalPal.Name;
        }

        ActiveIslandStyleLabel = label;
        ApplyToneSets(darkTone, lightTone);

        if (raiseEvent)
        {
            IslandStyleApplied?.Invoke(this, label);
        }
    }

    private void ApplyToneSets(HubToneSet darkTone, HubToneSet lightTone)
    {
        _activeDarkTone = darkTone;
        _activeLightTone = lightTone;

        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        var isLightNow = IsEffectivelyLight();
        var activeTone = isLightNow ? lightTone : darkTone;
        var isLiquidGlass = _activeIslandLook == AvoraIslandLite.DrapeoLook.LiquidGlass ||
                            (!_activeIslandLook.HasValue && _currentPreset == ShellStylePreset.Glass);
        var activeAccent = activeTone.Accent;
        var activeBtnBg = activeTone.PrimaryBtnBg;
        var activeBtnFg = activeTone.PrimaryBtnFg;
        var contentBg = _window?.SystemBackdrop is null ? activeTone.RootFallback : Colors.Transparent;
        var knobOn = ColorLuminance(activeAccent) > 0.56 ? Color.FromArgb(255, 16, 18, 20) : Colors.White;

        // 1. Update global Fluent control accent & shell chrome brushes
        resources["SystemAccentColor"] = activeAccent;
        SetOrCreateSolidBrush(resources, "AccentFillColorDefaultBrush", activeAccent);
        SetOrCreateSolidBrush(resources, "AccentFillColorSecondaryBrush", Blend(activeAccent, Colors.White, 0.14));
        SetOrCreateSolidBrush(resources, "AccentFillColorTertiaryBrush", Blend(activeAccent, Colors.Black, 0.18));
        if (isLiquidGlass)
        {
            resources["AccentButtonBackground"] = LiquidGlassBrushFactory.CreatePrimaryButtonBrush(isLightNow);
            resources["AccentButtonBackgroundPointerOver"] = LiquidGlassBrushFactory.CreatePrimaryButtonBrush(isLightNow, hover: true);
        }
        else
        {
            SetOrCreateSolidBrush(resources, "AccentButtonBackground", activeBtnBg);
            SetOrCreateSolidBrush(resources, "AccentButtonBackgroundPointerOver", activeTone.PrimaryBtnHover);
        }
        SetOrCreateSolidBrush(resources, "AccentButtonBackgroundPressed", Blend(activeBtnBg, activeBtnFg, 0.14));
        SetOrCreateSolidBrush(resources, "AccentButtonForeground", activeBtnFg);
        SetOrCreateSolidBrush(resources, "AccentButtonForegroundPointerOver", activeBtnFg);
        SetOrCreateSolidBrush(resources, "AccentButtonForegroundPressed", activeBtnFg);
        SetOrCreateSolidBrush(resources, "ToggleSwitchFillOn", activeAccent);
        SetOrCreateSolidBrush(resources, "ToggleSwitchFillOnPointerOver", Blend(activeAccent, Colors.White, 0.12));
        SetOrCreateSolidBrush(resources, "ToggleSwitchFillOnPressed", Blend(activeAccent, Colors.Black, 0.15));
        SetOrCreateSolidBrush(resources, "ToggleSwitchKnobFillOn", knobOn);
        SetOrCreateSolidBrush(resources, "SliderTrackValueFill", activeAccent);
        SetOrCreateSolidBrush(resources, "SliderTrackValueFillPointerOver", Blend(activeAccent, Colors.White, 0.12));
        SetOrCreateSolidBrush(resources, "SliderThumbBackground", activeBtnBg);
        SetOrCreateSolidBrush(resources, "SliderThumbBackgroundPointerOver", Colors.White);
        SetOrCreateSolidBrush(resources, "HyperlinkButtonForeground", activeAccent);
        SetOrCreateSolidBrush(resources, "NavigationViewSelectionIndicatorForeground", activeAccent);
        if (isLiquidGlass)
        {
            var chrome = LiquidGlassBrushFactory.CreateShellChromeBrush(isLightNow);
            resources["NavigationViewDefaultPaneBackground"] = chrome;
            resources["NavigationViewExpandedPaneBackground"] = chrome;
            resources["NavigationViewTopPaneBackground"] = chrome;
        }
        else
        {
            SetOrCreateSolidBrush(resources, "NavigationViewDefaultPaneBackground", activeTone.SurfacePrimary);
            SetOrCreateSolidBrush(resources, "NavigationViewExpandedPaneBackground", activeTone.SurfacePrimary);
            SetOrCreateSolidBrush(resources, "NavigationViewTopPaneBackground", activeTone.SurfacePrimary);
        }
        SetOrCreateSolidBrush(resources, "ApplicationPageBackgroundThemeBrush", contentBg);
        SetOrCreateSolidBrush(resources, "NavigationViewContentBackground", contentBg);
        SetOrCreateSolidBrush(resources, "NavigationViewItemBackgroundSelected", activeTone.AccentSubtle);
        SetOrCreateSolidBrush(resources, "NavigationViewItemBackgroundSelectedPointerOver", WithAlpha(activeAccent, (byte)(isLightNow ? 42 : 52)));
        SetOrCreateSolidBrush(resources, "NavigationViewItemBackgroundSelectedPressed", WithAlpha(activeAccent, (byte)(isLightNow ? 32 : 40)));

        // 2. Update Dark & Light DesignTokens (and XamlControlsResources NavigationView chrome) ThemeDictionaries
        foreach (var dict in resources.MergedDictionaries)
        {
            if (dict.ThemeDictionaries.TryGetValue("Dark", out var darkObj) && darkObj is ResourceDictionary dark)
            {
                if (dark.ContainsKey("StudioSurfacePrimaryBrush"))
                {
                    ApplyToneSet(dark, darkTone);
                    if (isLiquidGlass) ApplyLiquidGlassMaterialTier(dark, isLight: false);
                }
                UpdateNavChromeIfPresent(dark, darkTone, _window?.SystemBackdrop is null ? darkTone.RootFallback : Colors.Transparent);
            }

            if (dict.ThemeDictionaries.TryGetValue("Light", out var lightObj) && lightObj is ResourceDictionary light)
            {
                if (light.ContainsKey("StudioSurfacePrimaryBrush"))
                {
                    ApplyToneSet(light, lightTone);
                    if (isLiquidGlass) ApplyLiquidGlassMaterialTier(light, isLight: true);
                }
                UpdateNavChromeIfPresent(light, lightTone, _window?.SystemBackdrop is null ? lightTone.RootFallback : Colors.Transparent);
            }
        }

        UpdatePanelFallback();
        if (_window is MainWindow mw)
        {
            var rootBg = _window.SystemBackdrop is null ? activeTone.RootFallback : Colors.Transparent;
            var paneBg = _window.SystemBackdrop is null
                ? activeTone.SurfacePrimary
                : WithAlpha(activeTone.SurfacePrimary, activeTone.SurfacePrimary.A);
            mw.ApplyShellChrome(rootBg, paneBg, contentBg, activeTone.Divider, isLightNow, isLiquidGlass);
        }
        SyncTitleBarColors();
    }

    private static void ApplyLiquidGlassMaterialTier(ResourceDictionary dict, bool isLight)
    {
        // Multi-tier optical gradients & double-sided Fresnel rims replacing flat uniform tints.
        dict["StudioSurfacePrimaryBrush"] = LiquidGlassBrushFactory.CreatePrimaryCardBrush(isLight);
        dict["StudioSurfaceElevatedBrush"] = LiquidGlassBrushFactory.CreateElevatedCardBrush(isLight);
        dict["StudioSurfaceSubtleBrush"] = LiquidGlassBrushFactory.CreateControlWellBrush(isLight);
        dict["StudioCardBorderBrush"] = LiquidGlassBrushFactory.CreateFresnelBorderBrush(isLight, hover: false);
        dict["StudioCardBorderHoverBrush"] = LiquidGlassBrushFactory.CreateFresnelBorderBrush(isLight, hover: true);
        dict["StudioDividerBrush"] = LiquidGlassBrushFactory.CreateDividerBrush(isLight);
        dict["StudioPrimaryButtonBgBrush"] = LiquidGlassBrushFactory.CreatePrimaryButtonBrush(isLight, hover: false);
        dict["StudioPrimaryButtonHoverBrush"] = LiquidGlassBrushFactory.CreatePrimaryButtonBrush(isLight, hover: true);
    }

    private static void UpdateNavChromeIfPresent(ResourceDictionary dict, HubToneSet tone, Color contentBg)
    {
        TryMutateBrush(dict, "NavigationViewDefaultPaneBackground", tone.SurfacePrimary);
        TryMutateBrush(dict, "NavigationViewExpandedPaneBackground", tone.SurfacePrimary);
        TryMutateBrush(dict, "NavigationViewTopPaneBackground", tone.SurfacePrimary);
        TryMutateBrush(dict, "NavigationViewContentBackground", contentBg);
        TryMutateBrush(dict, "NavigationViewSelectionIndicatorForeground", tone.Accent);
        TryMutateBrush(dict, "NavigationViewItemBackgroundSelected", tone.AccentSubtle);
    }

    private static ShellStylePreset MapLookToPreset(AvoraIslandLite.DrapeoLook look) => look switch
    {
        AvoraIslandLite.DrapeoLook.Material => ShellStylePreset.Material,
        AvoraIslandLite.DrapeoLook.Arcade => ShellStylePreset.Arcade,
        AvoraIslandLite.DrapeoLook.Windows11 => ShellStylePreset.Windows11,
        AvoraIslandLite.DrapeoLook.Neo => ShellStylePreset.Neo,
        AvoraIslandLite.DrapeoLook.Monochrome => ShellStylePreset.Nothing,
        AvoraIslandLite.DrapeoLook.Matte => ShellStylePreset.Matte,
        AvoraIslandLite.DrapeoLook.LiquidGlass => ShellStylePreset.Glass,
        AvoraIslandLite.DrapeoLook.Minecraft => ShellStylePreset.Minecraft,
        _ => ShellStylePreset.Nothing
    };

    private static HubToneSet BuildToneFromDrapeo(AvoraIslandLite.DrapeoStyleSpec spec)
    {
        var outer = ToWinUiColor(spec.OuterBg);
        var card = ToWinUiColor(spec.CardBg);
        var border = ToWinUiColor(spec.Border);
        var accent = ToWinUiColor(spec.Accent);
        var accent2 = ToWinUiColor(spec.Accent2);
        var accent3 = ToWinUiColor(spec.Accent3);
        var textPrimary = ToWinUiColor(spec.TextPrimary);
        var textSecondary = ToWinUiColor(spec.TextSecondary);
        var textMuted = ToWinUiColor(spec.TextMuted);

        if (spec.GlassRim)
        {
            // Liquid Glass: translucent frosted shell matching the Island's Acrylic glass pill.
            var glassAccent = accent2;
            return new HubToneSet(
                RootFallback: Blend(outer, Colors.Black, 0.25),
                SurfacePrimary: WithAlpha(outer, 134),
                SurfaceElevated: WithAlpha(card, 146),
                SurfaceSubtle: WithAlpha(Colors.White, 28),
                CardBorder: WithAlpha(Colors.White, 128),
                CardBorderHover: WithAlpha(Colors.White, 218),
                Divider: WithAlpha(Colors.White, 68),
                TextPrimary: textPrimary,
                TextSecondary: textSecondary,
                TextMuted: textMuted,
                Accent: glassAccent,
                AccentSubtle: WithAlpha(glassAccent, 68),
                PrimaryBtnBg: WithAlpha(Colors.White, 240),
                PrimaryBtnFg: Blend(outer, Colors.Black, 0.35),
                PrimaryBtnHover: Colors.White,
                SuccessDot: ToWinUiColor(spec.Accent4),
                BadgeOfficialBg: WithAlpha(ToWinUiColor(spec.Accent4), 56),
                BadgeOfficialFg: textPrimary,
                BadgeRegistryBg: WithAlpha(glassAccent, 64),
                BadgeRegistryFg: textPrimary,
                BadgeSimulatedBg: WithAlpha(accent3, 48),
                BadgeSimulatedFg: textPrimary);
        }

        var canvas = Blend(outer, Colors.Black, spec.ShadowOffset > 0f ? 0.28 : 0.22);
        var strongBorder = spec.BorderWidth >= 1.5f;
        var cardBorder = strongBorder ? border : WithAlpha(border, 235);
        var cardBorderHover = strongBorder ? WithAlpha(accent, 230) : Blend(border, accent, 0.55);
        var divider = strongBorder ? Blend(card, Colors.White, 0.14) : WithAlpha(Blend(border, textPrimary, 0.18), 115);
        var btnFg = ColorLuminance(accent) > 0.54 ? Blend(outer, Colors.Black, 0.65) : Colors.White;

        return new HubToneSet(
            RootFallback: canvas,
            SurfacePrimary: outer,
            SurfaceElevated: card,
            SurfaceSubtle: WithAlpha(textPrimary, 18),
            CardBorder: cardBorder,
            CardBorderHover: cardBorderHover,
            Divider: divider,
            TextPrimary: textPrimary,
            TextSecondary: textSecondary,
            TextMuted: textMuted,
            Accent: accent,
            AccentSubtle: WithAlpha(accent, 42),
            PrimaryBtnBg: accent,
            PrimaryBtnFg: btnFg,
            PrimaryBtnHover: Blend(accent, Colors.White, 0.16),
            SuccessDot: spec.Look == AvoraIslandLite.DrapeoLook.Monochrome ? accent : accent2,
            BadgeOfficialBg: WithAlpha(accent2, 38),
            BadgeOfficialFg: Blend(accent2, Colors.White, 0.62),
            BadgeRegistryBg: WithAlpha(accent, 44),
            BadgeRegistryFg: Blend(accent, Colors.White, 0.68),
            BadgeSimulatedBg: WithAlpha(accent3, 34),
            BadgeSimulatedFg: Blend(accent3, Colors.White, 0.68));
    }

    private static HubToneSet BuildToneFromMinimal(AvoraIslandLite.ThemePalette pal)
    {
        var topBg = ToWinUiColor(pal.TopBg);
        var botBg = ToWinUiColor(pal.BottomBg);
        var cardBg = ToWinUiColor(pal.CardBg);
        var accent = ToWinUiColor(pal.Accent);
        var textPrimary = ToWinUiColor(pal.TextPrimary);
        var textSecondary = ToWinUiColor(pal.TextSecondary);
        var textMuted = ToWinUiColor(pal.TextMuted);
        var isLight = pal.IsLight;

        var border = Blend(cardBg, textPrimary, isLight ? 0.15 : 0.12);
        var divider = WithAlpha(Blend(topBg, textPrimary, 0.22), (byte)(isLight ? 90 : 75));
        var btnFg = ColorLuminance(accent) > 0.56 ? Blend(botBg, Colors.Black, 0.72) : Colors.White;

        return new HubToneSet(
            RootFallback: botBg,
            SurfacePrimary: topBg,
            SurfaceElevated: cardBg,
            SurfaceSubtle: WithAlpha(textPrimary, (byte)(isLight ? 14 : 18)),
            CardBorder: WithAlpha(border, (byte)(isLight ? 190 : 210)),
            CardBorderHover: WithAlpha(Blend(border, accent, 0.6), 235),
            Divider: divider,
            TextPrimary: textPrimary,
            TextSecondary: textSecondary,
            TextMuted: textMuted,
            Accent: accent,
            AccentSubtle: WithAlpha(accent, (byte)(isLight ? 30 : 42)),
            PrimaryBtnBg: accent,
            PrimaryBtnFg: btnFg,
            PrimaryBtnHover: isLight ? Blend(accent, Colors.Black, 0.12) : Blend(accent, Colors.White, 0.14),
            SuccessDot: accent,
            BadgeOfficialBg: WithAlpha(textPrimary, (byte)(isLight ? 16 : 22)),
            BadgeOfficialFg: textPrimary,
            BadgeRegistryBg: WithAlpha(accent, (byte)(isLight ? 30 : 42)),
            BadgeRegistryFg: isLight ? Blend(accent, Colors.Black, 0.28) : Blend(accent, Colors.White, 0.65),
            BadgeSimulatedBg: WithAlpha(textSecondary, (byte)(isLight ? 20 : 26)),
            BadgeSimulatedFg: textSecondary);
    }

    private bool IsEffectivelyLight() =>
        CurrentThemeMode == AppThemeMode.Light ||
        (CurrentThemeMode == AppThemeMode.System && _rootElement?.ActualTheme == ElementTheme.Light);

    private HubToneSet GetActiveTone()
    {
        var isLight = IsEffectivelyLight();
        if (isLight && _activeLightTone is not null) return _activeLightTone;
        if (!isLight && _activeDarkTone is not null) return _activeDarkTone;
        return ResolveToneSet(_currentPreset, isLight);
    }

    private static Color ToWinUiColor(System.Drawing.Color c, byte? alpha = null) =>
        Color.FromArgb(alpha ?? c.A, c.R, c.G, c.B);

    private static Color WithAlpha(Color c, byte alpha) =>
        Color.FromArgb(alpha, c.R, c.G, c.B);

    private static void ApplyToneSet(ResourceDictionary dict, HubToneSet tone)
    {
        SetSolidBrush(dict, "StudioRootSolidFallbackBrush", tone.RootFallback);
        SetSolidBrush(dict, "StudioSurfacePrimaryBrush", tone.SurfacePrimary);
        SetSolidBrush(dict, "StudioSurfaceElevatedBrush", tone.SurfaceElevated);
        SetSolidBrush(dict, "StudioSurfaceSubtleBrush", tone.SurfaceSubtle);
        SetSolidBrush(dict, "StudioCardBorderBrush", tone.CardBorder);
        SetSolidBrush(dict, "StudioCardBorderHoverBrush", tone.CardBorderHover);
        SetSolidBrush(dict, "StudioDividerBrush", tone.Divider);
        SetSolidBrush(dict, "StudioTextPrimaryBrush", tone.TextPrimary);
        SetSolidBrush(dict, "StudioTextSecondaryBrush", tone.TextSecondary);
        SetSolidBrush(dict, "StudioTextMutedBrush", tone.TextMuted);
        SetSolidBrush(dict, "StudioAccentBrush", tone.Accent);
        SetSolidBrush(dict, "StudioAccentSubtleBrush", tone.AccentSubtle);
        SetSolidBrush(dict, "StudioPrimaryButtonBgBrush", tone.PrimaryBtnBg);
        SetSolidBrush(dict, "StudioPrimaryButtonFgBrush", tone.PrimaryBtnFg);
        SetSolidBrush(dict, "StudioPrimaryButtonHoverBrush", tone.PrimaryBtnHover);
        SetSolidBrush(dict, "StudioSuccessDotBrush", tone.SuccessDot);
        SetSolidBrush(dict, "StudioBadgeOfficialBgBrush", tone.BadgeOfficialBg);
        SetSolidBrush(dict, "StudioBadgeOfficialFgBrush", tone.BadgeOfficialFg);
        SetSolidBrush(dict, "StudioBadgeRegistryBgBrush", tone.BadgeRegistryBg);
        SetSolidBrush(dict, "StudioBadgeRegistryFgBrush", tone.BadgeRegistryFg);
        SetSolidBrush(dict, "StudioBadgeSimulatedBgBrush", tone.BadgeSimulatedBg);
        SetSolidBrush(dict, "StudioBadgeSimulatedFgBrush", tone.BadgeSimulatedFg);
    }

    private static HubToneSet ResolveToneSet(ShellStylePreset preset, bool isLight) => preset switch
    {
        ShellStylePreset.Glass when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 8, 20, 38),
            SurfacePrimary: Color.FromArgb(118, 14, 30, 52),
            SurfaceElevated: Color.FromArgb(98, 26, 50, 82),
            SurfaceSubtle: Color.FromArgb(46, 178, 224, 255),
            CardBorder: Color.FromArgb(136, 212, 240, 255),
            CardBorderHover: Color.FromArgb(228, 240, 250, 255),
            Divider: Color.FromArgb(72, 198, 232, 255),
            TextPrimary: Color.FromArgb(255, 247, 251, 255),
            TextSecondary: Color.FromArgb(255, 204, 226, 248),
            TextMuted: Color.FromArgb(255, 148, 182, 216),
            Accent: Color.FromArgb(255, 90, 200, 250),
            AccentSubtle: Color.FromArgb(92, 10, 132, 255),
            PrimaryBtnBg: Color.FromArgb(245, 240, 248, 255),
            PrimaryBtnFg: Color.FromArgb(255, 10, 22, 38),
            PrimaryBtnHover: Color.FromArgb(255, 214, 236, 255),
            SuccessDot: Color.FromArgb(255, 48, 209, 88),
            BadgeOfficialBg: Color.FromArgb(68, 48, 209, 88),
            BadgeOfficialFg: Color.FromArgb(255, 242, 255, 247),
            BadgeRegistryBg: Color.FromArgb(84, 10, 132, 255),
            BadgeRegistryFg: Color.FromArgb(255, 235, 246, 255),
            BadgeSimulatedBg: Color.FromArgb(56, 184, 224, 255),
            BadgeSimulatedFg: Color.FromArgb(255, 235, 246, 255)),

        ShellStylePreset.Glass => new HubToneSet(
            RootFallback: Color.FromArgb(255, 226, 240, 255),
            SurfacePrimary: Color.FromArgb(136, 242, 249, 255),
            SurfaceElevated: Color.FromArgb(164, 255, 255, 255),
            SurfaceSubtle: Color.FromArgb(88, 212, 234, 255),
            CardBorder: Color.FromArgb(218, 255, 255, 255),
            CardBorderHover: Color.FromArgb(236, 0, 122, 255),
            Divider: Color.FromArgb(62, 32, 80, 128),
            TextPrimary: Color.FromArgb(255, 13, 22, 34),
            TextSecondary: Color.FromArgb(255, 38, 62, 89),
            TextMuted: Color.FromArgb(255, 82, 106, 132),
            Accent: Color.FromArgb(255, 0, 102, 214),
            AccentSubtle: Color.FromArgb(64, 0, 122, 255),
            PrimaryBtnBg: Color.FromArgb(255, 13, 22, 34),
            PrimaryBtnFg: Color.FromArgb(255, 245, 250, 255),
            PrimaryBtnHover: Color.FromArgb(255, 32, 48, 70),
            SuccessDot: Color.FromArgb(255, 36, 138, 61),
            BadgeOfficialBg: Color.FromArgb(36, 36, 138, 61),
            BadgeOfficialFg: Color.FromArgb(255, 13, 75, 34),
            BadgeRegistryBg: Color.FromArgb(40, 0, 122, 255),
            BadgeRegistryFg: Color.FromArgb(255, 0, 68, 153),
            BadgeSimulatedBg: Color.FromArgb(40, 82, 106, 132),
            BadgeSimulatedFg: Color.FromArgb(255, 29, 50, 72)),

        ShellStylePreset.Nothing when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 6, 6, 8),
            SurfacePrimary: Color.FromArgb(242, 13, 13, 16),
            SurfaceElevated: Color.FromArgb(250, 22, 22, 26),
            SurfaceSubtle: Color.FromArgb(20, 255, 255, 255),
            CardBorder: Color.FromArgb(42, 255, 255, 255),
            CardBorderHover: Color.FromArgb(88, 255, 255, 255),
            Divider: Color.FromArgb(26, 255, 255, 255),
            TextPrimary: Color.FromArgb(255, 248, 248, 250),
            TextSecondary: Color.FromArgb(255, 168, 168, 178),
            TextMuted: Color.FromArgb(255, 110, 110, 120),
            Accent: Color.FromArgb(255, 215, 25, 32),
            AccentSubtle: Color.FromArgb(40, 215, 25, 32),
            PrimaryBtnBg: Color.FromArgb(255, 248, 248, 250),
            PrimaryBtnFg: Color.FromArgb(255, 8, 8, 10),
            PrimaryBtnHover: Color.FromArgb(255, 226, 226, 232),
            SuccessDot: Color.FromArgb(255, 215, 25, 32),
            BadgeOfficialBg: Color.FromArgb(28, 255, 255, 255),
            BadgeOfficialFg: Color.FromArgb(255, 248, 248, 250),
            BadgeRegistryBg: Color.FromArgb(42, 215, 25, 32),
            BadgeRegistryFg: Color.FromArgb(255, 255, 228, 230),
            BadgeSimulatedBg: Color.FromArgb(20, 255, 255, 255),
            BadgeSimulatedFg: Color.FromArgb(255, 184, 184, 194)),

        ShellStylePreset.Nothing => new HubToneSet(
            RootFallback: Color.FromArgb(255, 244, 244, 246),
            SurfacePrimary: Color.FromArgb(248, 255, 255, 255),
            SurfaceElevated: Color.FromArgb(255, 250, 250, 252),
            SurfaceSubtle: Color.FromArgb(14, 0, 0, 0),
            CardBorder: Color.FromArgb(30, 0, 0, 0),
            CardBorderHover: Color.FromArgb(64, 0, 0, 0),
            Divider: Color.FromArgb(22, 0, 0, 0),
            TextPrimary: Color.FromArgb(255, 10, 10, 12),
            TextSecondary: Color.FromArgb(255, 80, 80, 88),
            TextMuted: Color.FromArgb(255, 122, 122, 132),
            Accent: Color.FromArgb(255, 215, 25, 32),
            AccentSubtle: Color.FromArgb(28, 215, 25, 32),
            PrimaryBtnBg: Color.FromArgb(255, 10, 10, 12),
            PrimaryBtnFg: Color.FromArgb(255, 250, 250, 252),
            PrimaryBtnHover: Color.FromArgb(255, 38, 38, 42),
            SuccessDot: Color.FromArgb(255, 215, 25, 32),
            BadgeOfficialBg: Color.FromArgb(18, 0, 0, 0),
            BadgeOfficialFg: Color.FromArgb(255, 10, 10, 12),
            BadgeRegistryBg: Color.FromArgb(28, 215, 25, 32),
            BadgeRegistryFg: Color.FromArgb(255, 158, 17, 23),
            BadgeSimulatedBg: Color.FromArgb(18, 0, 0, 0),
            BadgeSimulatedFg: Color.FromArgb(255, 58, 58, 66)),

        ShellStylePreset.Material when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 18, 23, 16),
            SurfacePrimary: Color.FromArgb(242, 26, 33, 23),
            SurfaceElevated: Color.FromArgb(250, 35, 44, 31),
            SurfaceSubtle: Color.FromArgb(26, 158, 227, 125),
            CardBorder: Color.FromArgb(52, 158, 227, 125),
            CardBorderHover: Color.FromArgb(110, 158, 227, 125),
            Divider: Color.FromArgb(34, 158, 227, 125),
            TextPrimary: Color.FromArgb(255, 240, 245, 236),
            TextSecondary: Color.FromArgb(255, 186, 204, 178),
            TextMuted: Color.FromArgb(255, 130, 150, 122),
            Accent: Color.FromArgb(255, 158, 227, 125),
            AccentSubtle: Color.FromArgb(44, 158, 227, 125),
            PrimaryBtnBg: Color.FromArgb(255, 158, 227, 125),
            PrimaryBtnFg: Color.FromArgb(255, 17, 26, 14),
            PrimaryBtnHover: Color.FromArgb(255, 184, 240, 156),
            SuccessDot: Color.FromArgb(255, 158, 227, 125),
            BadgeOfficialBg: Color.FromArgb(32, 158, 227, 125),
            BadgeOfficialFg: Color.FromArgb(255, 236, 246, 230),
            BadgeRegistryBg: Color.FromArgb(44, 158, 227, 125),
            BadgeRegistryFg: Color.FromArgb(255, 224, 248, 212),
            BadgeSimulatedBg: Color.FromArgb(22, 240, 245, 236),
            BadgeSimulatedFg: Color.FromArgb(255, 186, 204, 178)),

        ShellStylePreset.Material => new HubToneSet(
            RootFallback: Color.FromArgb(255, 234, 239, 229),
            SurfacePrimary: Color.FromArgb(245, 244, 248, 240),
            SurfaceElevated: Color.FromArgb(255, 252, 254, 250),
            SurfaceSubtle: Color.FromArgb(20, 59, 110, 40),
            CardBorder: Color.FromArgb(44, 59, 110, 40),
            CardBorderHover: Color.FromArgb(88, 59, 110, 40),
            Divider: Color.FromArgb(30, 59, 110, 40),
            TextPrimary: Color.FromArgb(255, 27, 36, 24),
            TextSecondary: Color.FromArgb(255, 68, 86, 62),
            TextMuted: Color.FromArgb(255, 108, 126, 100),
            Accent: Color.FromArgb(255, 59, 110, 40),
            AccentSubtle: Color.FromArgb(30, 59, 110, 40),
            PrimaryBtnBg: Color.FromArgb(255, 43, 83, 29),
            PrimaryBtnFg: Color.FromArgb(255, 244, 248, 240),
            PrimaryBtnHover: Color.FromArgb(255, 59, 110, 40),
            SuccessDot: Color.FromArgb(255, 59, 110, 40),
            BadgeOfficialBg: Color.FromArgb(24, 59, 110, 40),
            BadgeOfficialFg: Color.FromArgb(255, 27, 36, 24),
            BadgeRegistryBg: Color.FromArgb(32, 59, 110, 40),
            BadgeRegistryFg: Color.FromArgb(255, 43, 83, 29),
            BadgeSimulatedBg: Color.FromArgb(18, 27, 36, 24),
            BadgeSimulatedFg: Color.FromArgb(255, 68, 86, 62)),

        ShellStylePreset.Arcade when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 13, 17, 25),
            SurfacePrimary: Color.FromArgb(245, 20, 25, 36),
            SurfaceElevated: Color.FromArgb(252, 28, 36, 52),
            SurfaceSubtle: Color.FromArgb(30, 76, 201, 240),
            CardBorder: Color.FromArgb(165, 51, 65, 92),
            CardBorderHover: Color.FromArgb(220, 76, 201, 240),
            Divider: Color.FromArgb(80, 51, 65, 92),
            TextPrimary: Color.FromArgb(255, 248, 250, 252),
            TextSecondary: Color.FromArgb(255, 198, 210, 226),
            TextMuted: Color.FromArgb(255, 140, 156, 180),
            Accent: Color.FromArgb(255, 255, 107, 158),
            AccentSubtle: Color.FromArgb(48, 255, 107, 158),
            PrimaryBtnBg: Color.FromArgb(255, 255, 107, 158),
            PrimaryBtnFg: Color.FromArgb(255, 16, 19, 28),
            PrimaryBtnHover: Color.FromArgb(255, 255, 138, 178),
            SuccessDot: Color.FromArgb(255, 76, 201, 240),
            BadgeOfficialBg: Color.FromArgb(36, 76, 201, 240),
            BadgeOfficialFg: Color.FromArgb(255, 232, 248, 255),
            BadgeRegistryBg: Color.FromArgb(46, 255, 107, 158),
            BadgeRegistryFg: Color.FromArgb(255, 255, 228, 238),
            BadgeSimulatedBg: Color.FromArgb(28, 255, 224, 102),
            BadgeSimulatedFg: Color.FromArgb(255, 255, 244, 200)),

        ShellStylePreset.Arcade => new HubToneSet(
            RootFallback: Color.FromArgb(255, 233, 238, 247),
            SurfacePrimary: Color.FromArgb(248, 245, 248, 253),
            SurfaceElevated: Color.FromArgb(255, 255, 255, 255),
            SurfaceSubtle: Color.FromArgb(24, 51, 65, 92),
            CardBorder: Color.FromArgb(90, 51, 65, 92),
            CardBorderHover: Color.FromArgb(180, 225, 29, 116),
            Divider: Color.FromArgb(44, 51, 65, 92),
            TextPrimary: Color.FromArgb(255, 17, 21, 28),
            TextSecondary: Color.FromArgb(255, 58, 70, 92),
            TextMuted: Color.FromArgb(255, 102, 116, 140),
            Accent: Color.FromArgb(255, 225, 29, 116),
            AccentSubtle: Color.FromArgb(30, 225, 29, 116),
            PrimaryBtnBg: Color.FromArgb(255, 17, 21, 28),
            PrimaryBtnFg: Color.FromArgb(255, 248, 250, 252),
            PrimaryBtnHover: Color.FromArgb(255, 38, 46, 62),
            SuccessDot: Color.FromArgb(255, 14, 165, 233),
            BadgeOfficialBg: Color.FromArgb(24, 14, 165, 233),
            BadgeOfficialFg: Color.FromArgb(255, 12, 74, 110),
            BadgeRegistryBg: Color.FromArgb(30, 225, 29, 116),
            BadgeRegistryFg: Color.FromArgb(255, 157, 23, 77),
            BadgeSimulatedBg: Color.FromArgb(20, 51, 65, 92),
            BadgeSimulatedFg: Color.FromArgb(255, 51, 65, 92)),

        ShellStylePreset.Minecraft when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 20, 24, 18),
            SurfacePrimary: Color.FromArgb(248, 29, 31, 28),
            SurfaceElevated: Color.FromArgb(255, 41, 43, 40),
            SurfaceSubtle: Color.FromArgb(34, 94, 168, 58),
            CardBorder: Color.FromArgb(190, 74, 78, 71),
            CardBorderHover: Color.FromArgb(235, 126, 232, 86),
            Divider: Color.FromArgb(88, 74, 78, 71),
            TextPrimary: Color.FromArgb(255, 244, 246, 238),
            TextSecondary: Color.FromArgb(255, 198, 204, 185),
            TextMuted: Color.FromArgb(255, 141, 148, 129),
            Accent: Color.FromArgb(255, 94, 168, 58),
            AccentSubtle: Color.FromArgb(48, 94, 168, 58),
            PrimaryBtnBg: Color.FromArgb(255, 94, 168, 58),
            PrimaryBtnFg: Color.FromArgb(255, 18, 24, 14),
            PrimaryBtnHover: Color.FromArgb(255, 126, 232, 86),
            SuccessDot: Color.FromArgb(255, 126, 232, 86),
            BadgeOfficialBg: Color.FromArgb(38, 76, 226, 224),
            BadgeOfficialFg: Color.FromArgb(255, 210, 255, 254),
            BadgeRegistryBg: Color.FromArgb(42, 94, 168, 58),
            BadgeRegistryFg: Color.FromArgb(255, 220, 255, 196),
            BadgeSimulatedBg: Color.FromArgb(32, 245, 197, 66),
            BadgeSimulatedFg: Color.FromArgb(255, 255, 240, 185)),

        ShellStylePreset.Minecraft => new HubToneSet(
            RootFallback: Color.FromArgb(255, 230, 239, 224),
            SurfacePrimary: Color.FromArgb(248, 242, 239, 230),
            SurfaceElevated: Color.FromArgb(255, 250, 248, 242),
            SurfaceSubtle: Color.FromArgb(26, 62, 126, 36),
            CardBorder: Color.FromArgb(145, 154, 143, 122),
            CardBorderHover: Color.FromArgb(220, 62, 126, 36),
            Divider: Color.FromArgb(72, 154, 143, 122),
            TextPrimary: Color.FromArgb(255, 27, 31, 24),
            TextSecondary: Color.FromArgb(255, 68, 76, 60),
            TextMuted: Color.FromArgb(255, 110, 116, 100),
            Accent: Color.FromArgb(255, 62, 126, 36),
            AccentSubtle: Color.FromArgb(32, 62, 126, 36),
            PrimaryBtnBg: Color.FromArgb(255, 62, 126, 36),
            PrimaryBtnFg: Color.FromArgb(255, 246, 250, 242),
            PrimaryBtnHover: Color.FromArgb(255, 94, 168, 58),
            SuccessDot: Color.FromArgb(255, 62, 126, 36),
            BadgeOfficialBg: Color.FromArgb(26, 27, 142, 153),
            BadgeOfficialFg: Color.FromArgb(255, 16, 86, 92),
            BadgeRegistryBg: Color.FromArgb(32, 62, 126, 36),
            BadgeRegistryFg: Color.FromArgb(255, 36, 78, 20),
            BadgeSimulatedBg: Color.FromArgb(26, 139, 94, 52),
            BadgeSimulatedFg: Color.FromArgb(255, 96, 64, 34)),

        ShellStylePreset.Neo when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 16, 15, 26),
            SurfacePrimary: Color.FromArgb(244, 24, 22, 38),
            SurfaceElevated: Color.FromArgb(252, 34, 31, 53),
            SurfaceSubtle: Color.FromArgb(28, 184, 179, 255),
            CardBorder: Color.FromArgb(130, 184, 179, 255),
            CardBorderHover: Color.FromArgb(225, 184, 179, 255),
            Divider: Color.FromArgb(52, 184, 179, 255),
            TextPrimary: Color.FromArgb(255, 244, 243, 255),
            TextSecondary: Color.FromArgb(255, 200, 196, 238),
            TextMuted: Color.FromArgb(255, 148, 142, 194),
            Accent: Color.FromArgb(255, 184, 179, 255),
            AccentSubtle: Color.FromArgb(46, 184, 179, 255),
            PrimaryBtnBg: Color.FromArgb(255, 184, 179, 255),
            PrimaryBtnFg: Color.FromArgb(255, 18, 18, 26),
            PrimaryBtnHover: Color.FromArgb(255, 208, 204, 255),
            SuccessDot: Color.FromArgb(255, 118, 226, 174),
            BadgeOfficialBg: Color.FromArgb(34, 118, 226, 174),
            BadgeOfficialFg: Color.FromArgb(255, 228, 255, 242),
            BadgeRegistryBg: Color.FromArgb(42, 184, 179, 255),
            BadgeRegistryFg: Color.FromArgb(255, 240, 238, 255),
            BadgeSimulatedBg: Color.FromArgb(24, 244, 243, 255),
            BadgeSimulatedFg: Color.FromArgb(255, 200, 196, 238)),

        ShellStylePreset.Neo => new HubToneSet(
            RootFallback: Color.FromArgb(255, 236, 234, 253),
            SurfacePrimary: Color.FromArgb(248, 247, 246, 255),
            SurfaceElevated: Color.FromArgb(255, 255, 255, 255),
            SurfaceSubtle: Color.FromArgb(22, 18, 18, 26),
            CardBorder: Color.FromArgb(110, 18, 18, 26),
            CardBorderHover: Color.FromArgb(210, 91, 78, 230),
            Divider: Color.FromArgb(46, 18, 18, 26),
            TextPrimary: Color.FromArgb(255, 18, 18, 26),
            TextSecondary: Color.FromArgb(255, 68, 66, 92),
            TextMuted: Color.FromArgb(255, 112, 110, 138),
            Accent: Color.FromArgb(255, 91, 78, 230),
            AccentSubtle: Color.FromArgb(30, 91, 78, 230),
            PrimaryBtnBg: Color.FromArgb(255, 18, 18, 26),
            PrimaryBtnFg: Color.FromArgb(255, 244, 243, 255),
            PrimaryBtnHover: Color.FromArgb(255, 44, 42, 64),
            SuccessDot: Color.FromArgb(255, 22, 163, 74),
            BadgeOfficialBg: Color.FromArgb(24, 22, 163, 74),
            BadgeOfficialFg: Color.FromArgb(255, 20, 83, 45),
            BadgeRegistryBg: Color.FromArgb(30, 91, 78, 230),
            BadgeRegistryFg: Color.FromArgb(255, 67, 56, 202),
            BadgeSimulatedBg: Color.FromArgb(20, 18, 18, 26),
            BadgeSimulatedFg: Color.FromArgb(255, 68, 66, 92)),

        ShellStylePreset.Windows11 when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 26, 29, 36),
            SurfacePrimary: Color.FromArgb(236, 34, 38, 47),
            SurfaceElevated: Color.FromArgb(248, 43, 48, 59),
            SurfaceSubtle: Color.FromArgb(20, 255, 255, 255),
            CardBorder: Color.FromArgb(36, 255, 255, 255),
            CardBorderHover: Color.FromArgb(72, 96, 205, 255),
            Divider: Color.FromArgb(26, 255, 255, 255),
            TextPrimary: Color.FromArgb(255, 245, 247, 250),
            TextSecondary: Color.FromArgb(255, 180, 188, 200),
            TextMuted: Color.FromArgb(255, 126, 134, 148),
            Accent: Color.FromArgb(255, 96, 205, 255),
            AccentSubtle: Color.FromArgb(40, 96, 205, 255),
            PrimaryBtnBg: Color.FromArgb(255, 96, 205, 255),
            PrimaryBtnFg: Color.FromArgb(255, 13, 21, 32),
            PrimaryBtnHover: Color.FromArgb(255, 132, 218, 255),
            SuccessDot: Color.FromArgb(255, 108, 203, 95),
            BadgeOfficialBg: Color.FromArgb(32, 108, 203, 95),
            BadgeOfficialFg: Color.FromArgb(255, 234, 252, 232),
            BadgeRegistryBg: Color.FromArgb(40, 96, 205, 255),
            BadgeRegistryFg: Color.FromArgb(255, 226, 246, 255),
            BadgeSimulatedBg: Color.FromArgb(22, 255, 255, 255),
            BadgeSimulatedFg: Color.FromArgb(255, 180, 188, 200)),

        ShellStylePreset.Windows11 => new HubToneSet(
            RootFallback: Color.FromArgb(255, 243, 245, 248),
            SurfacePrimary: Color.FromArgb(245, 252, 253, 255),
            SurfaceElevated: Color.FromArgb(255, 255, 255, 255),
            SurfaceSubtle: Color.FromArgb(14, 0, 0, 0),
            CardBorder: Color.FromArgb(28, 0, 0, 0),
            CardBorderHover: Color.FromArgb(64, 0, 103, 192),
            Divider: Color.FromArgb(20, 0, 0, 0),
            TextPrimary: Color.FromArgb(255, 24, 27, 32),
            TextSecondary: Color.FromArgb(255, 86, 92, 102),
            TextMuted: Color.FromArgb(255, 128, 134, 144),
            Accent: Color.FromArgb(255, 0, 103, 192),
            AccentSubtle: Color.FromArgb(28, 0, 103, 192),
            PrimaryBtnBg: Color.FromArgb(255, 0, 103, 192),
            PrimaryBtnFg: Color.FromArgb(255, 255, 255, 255),
            PrimaryBtnHover: Color.FromArgb(255, 16, 118, 208),
            SuccessDot: Color.FromArgb(255, 15, 123, 15),
            BadgeOfficialBg: Color.FromArgb(24, 15, 123, 15),
            BadgeOfficialFg: Color.FromArgb(255, 15, 92, 15),
            BadgeRegistryBg: Color.FromArgb(28, 0, 103, 192),
            BadgeRegistryFg: Color.FromArgb(255, 0, 78, 152),
            BadgeSimulatedBg: Color.FromArgb(18, 0, 0, 0),
            BadgeSimulatedFg: Color.FromArgb(255, 86, 92, 102)),

        ShellStylePreset.WabiSabi when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 24, 21, 18),
            SurfacePrimary: Color.FromArgb(242, 33, 29, 25),
            SurfaceElevated: Color.FromArgb(250, 43, 38, 33),
            SurfaceSubtle: Color.FromArgb(20, 237, 230, 218),
            CardBorder: Color.FromArgb(46, 200, 191, 168),
            CardBorderHover: Color.FromArgb(92, 217, 101, 79),
            Divider: Color.FromArgb(30, 200, 191, 168),
            TextPrimary: Color.FromArgb(255, 237, 230, 218),
            TextSecondary: Color.FromArgb(255, 192, 184, 168),
            TextMuted: Color.FromArgb(255, 142, 134, 120),
            Accent: Color.FromArgb(255, 217, 101, 79),
            AccentSubtle: Color.FromArgb(42, 217, 101, 79),
            PrimaryBtnBg: Color.FromArgb(255, 237, 230, 218),
            PrimaryBtnFg: Color.FromArgb(255, 28, 25, 22),
            PrimaryBtnHover: Color.FromArgb(255, 220, 212, 198),
            SuccessDot: Color.FromArgb(255, 106, 153, 94),
            BadgeOfficialBg: Color.FromArgb(32, 106, 153, 94),
            BadgeOfficialFg: Color.FromArgb(255, 232, 245, 226),
            BadgeRegistryBg: Color.FromArgb(42, 217, 101, 79),
            BadgeRegistryFg: Color.FromArgb(255, 255, 228, 220),
            BadgeSimulatedBg: Color.FromArgb(22, 237, 230, 218),
            BadgeSimulatedFg: Color.FromArgb(255, 192, 184, 168)),

        ShellStylePreset.WabiSabi => new HubToneSet(
            RootFallback: Color.FromArgb(255, 236, 234, 226),
            SurfacePrimary: Color.FromArgb(245, 245, 243, 236),
            SurfaceElevated: Color.FromArgb(255, 251, 249, 243),
            SurfaceSubtle: Color.FromArgb(18, 43, 41, 36),
            CardBorder: Color.FromArgb(40, 43, 41, 36),
            CardBorderHover: Color.FromArgb(88, 199, 75, 55),
            Divider: Color.FromArgb(26, 43, 41, 36),
            TextPrimary: Color.FromArgb(255, 43, 41, 36),
            TextSecondary: Color.FromArgb(255, 84, 80, 72),
            TextMuted: Color.FromArgb(255, 122, 118, 108),
            Accent: Color.FromArgb(255, 199, 75, 55),
            AccentSubtle: Color.FromArgb(30, 199, 75, 55),
            PrimaryBtnBg: Color.FromArgb(255, 43, 41, 36),
            PrimaryBtnFg: Color.FromArgb(255, 245, 243, 236),
            PrimaryBtnHover: Color.FromArgb(255, 68, 64, 56),
            SuccessDot: Color.FromArgb(255, 78, 110, 70),
            BadgeOfficialBg: Color.FromArgb(24, 78, 110, 70),
            BadgeOfficialFg: Color.FromArgb(255, 40, 64, 34),
            BadgeRegistryBg: Color.FromArgb(30, 199, 75, 55),
            BadgeRegistryFg: Color.FromArgb(255, 152, 46, 30),
            BadgeSimulatedBg: Color.FromArgb(18, 43, 41, 36),
            BadgeSimulatedFg: Color.FromArgb(255, 84, 80, 72)),

        ShellStylePreset.ForestAmber when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 9, 37, 28),
            SurfacePrimary: Color.FromArgb(242, 14, 46, 35),
            SurfaceElevated: Color.FromArgb(250, 20, 58, 45),
            SurfaceSubtle: Color.FromArgb(24, 243, 210, 175),
            CardBorder: Color.FromArgb(50, 243, 210, 175),
            CardBorderHover: Color.FromArgb(108, 243, 210, 175),
            Divider: Color.FromArgb(32, 243, 210, 175),
            TextPrimary: Color.FromArgb(255, 248, 234, 220),
            TextSecondary: Color.FromArgb(255, 214, 196, 176),
            TextMuted: Color.FromArgb(255, 154, 156, 140),
            Accent: Color.FromArgb(255, 243, 210, 175),
            AccentSubtle: Color.FromArgb(46, 165, 87, 4),
            PrimaryBtnBg: Color.FromArgb(255, 243, 210, 175),
            PrimaryBtnFg: Color.FromArgb(255, 9, 37, 28),
            PrimaryBtnHover: Color.FromArgb(255, 248, 226, 200),
            SuccessDot: Color.FromArgb(255, 110, 231, 183),
            BadgeOfficialBg: Color.FromArgb(32, 110, 231, 183),
            BadgeOfficialFg: Color.FromArgb(255, 230, 252, 242),
            BadgeRegistryBg: Color.FromArgb(52, 165, 87, 4),
            BadgeRegistryFg: Color.FromArgb(255, 248, 234, 220),
            BadgeSimulatedBg: Color.FromArgb(22, 243, 210, 175),
            BadgeSimulatedFg: Color.FromArgb(255, 214, 196, 176)),

        ShellStylePreset.ForestAmber => new HubToneSet(
            RootFallback: Color.FromArgb(255, 248, 234, 220),
            SurfacePrimary: Color.FromArgb(245, 253, 245, 236),
            SurfaceElevated: Color.FromArgb(255, 255, 251, 245),
            SurfaceSubtle: Color.FromArgb(20, 165, 87, 4),
            CardBorder: Color.FromArgb(46, 165, 87, 4),
            CardBorderHover: Color.FromArgb(96, 165, 87, 4),
            Divider: Color.FromArgb(28, 165, 87, 4),
            TextPrimary: Color.FromArgb(255, 9, 37, 28),
            TextSecondary: Color.FromArgb(255, 68, 76, 62),
            TextMuted: Color.FromArgb(255, 122, 116, 102),
            Accent: Color.FromArgb(255, 165, 87, 4),
            AccentSubtle: Color.FromArgb(30, 165, 87, 4),
            PrimaryBtnBg: Color.FromArgb(255, 9, 37, 28),
            PrimaryBtnFg: Color.FromArgb(255, 248, 234, 220),
            PrimaryBtnHover: Color.FromArgb(255, 18, 58, 44),
            SuccessDot: Color.FromArgb(255, 16, 120, 82),
            BadgeOfficialBg: Color.FromArgb(24, 16, 120, 82),
            BadgeOfficialFg: Color.FromArgb(255, 9, 72, 48),
            BadgeRegistryBg: Color.FromArgb(32, 165, 87, 4),
            BadgeRegistryFg: Color.FromArgb(255, 122, 62, 2),
            BadgeSimulatedBg: Color.FromArgb(18, 9, 37, 28),
            BadgeSimulatedFg: Color.FromArgb(255, 68, 76, 62)),

        // Matte (default Drapeo obsidian-charcoal & warm bone)
        _ when !isLight => new HubToneSet(
            RootFallback: Color.FromArgb(255, 14, 16, 15),
            SurfacePrimary: Color.FromArgb(238, 20, 23, 22),
            SurfaceElevated: Color.FromArgb(245, 27, 31, 30),
            SurfaceSubtle: Color.FromArgb(16, 232, 229, 218),
            CardBorder: Color.FromArgb(28, 232, 229, 218),
            CardBorderHover: Color.FromArgb(60, 232, 229, 218),
            Divider: Color.FromArgb(26, 232, 229, 218),
            TextPrimary: Color.FromArgb(255, 237, 234, 224),
            TextSecondary: Color.FromArgb(255, 166, 166, 158),
            TextMuted: Color.FromArgb(255, 111, 114, 108),
            Accent: Color.FromArgb(255, 224, 109, 83),
            AccentSubtle: Color.FromArgb(36, 224, 109, 83),
            PrimaryBtnBg: Color.FromArgb(255, 237, 234, 224),
            PrimaryBtnFg: Color.FromArgb(255, 18, 21, 20),
            PrimaryBtnHover: Color.FromArgb(255, 222, 219, 208),
            SuccessDot: Color.FromArgb(255, 52, 211, 153),
            BadgeOfficialBg: Color.FromArgb(22, 232, 229, 218),
            BadgeOfficialFg: Color.FromArgb(255, 237, 234, 224),
            BadgeRegistryBg: Color.FromArgb(36, 224, 109, 83),
            BadgeRegistryFg: Color.FromArgb(255, 255, 228, 220),
            BadgeSimulatedBg: Color.FromArgb(18, 232, 229, 218),
            BadgeSimulatedFg: Color.FromArgb(255, 182, 182, 174)),

        _ => new HubToneSet(
            RootFallback: Color.FromArgb(255, 222, 219, 208),
            SurfacePrimary: Color.FromArgb(242, 236, 233, 223),
            SurfaceElevated: Color.FromArgb(255, 245, 242, 232),
            SurfaceSubtle: Color.FromArgb(15, 27, 30, 28),
            CardBorder: Color.FromArgb(30, 27, 30, 28),
            CardBorderHover: Color.FromArgb(60, 27, 30, 28),
            Divider: Color.FromArgb(24, 27, 30, 28),
            TextPrimary: Color.FromArgb(255, 27, 30, 28),
            TextSecondary: Color.FromArgb(255, 79, 83, 79),
            TextMuted: Color.FromArgb(255, 119, 122, 116),
            Accent: Color.FromArgb(255, 199, 82, 58),
            AccentSubtle: Color.FromArgb(30, 199, 82, 58),
            PrimaryBtnBg: Color.FromArgb(255, 27, 30, 28),
            PrimaryBtnFg: Color.FromArgb(255, 237, 234, 224),
            PrimaryBtnHover: Color.FromArgb(255, 45, 50, 47),
            SuccessDot: Color.FromArgb(255, 31, 122, 77),
            BadgeOfficialBg: Color.FromArgb(18, 27, 30, 28),
            BadgeOfficialFg: Color.FromArgb(255, 27, 30, 28),
            BadgeRegistryBg: Color.FromArgb(30, 199, 82, 58),
            BadgeRegistryFg: Color.FromArgb(255, 152, 48, 28),
            BadgeSimulatedBg: Color.FromArgb(18, 27, 30, 28),
            BadgeSimulatedFg: Color.FromArgb(255, 62, 66, 62)),
    };

    private static Color Blend(Color a, Color b, double t) => Color.FromArgb(
        a.A,
        (byte)Math.Clamp(a.R + (b.R - a.R) * t, 0, 255),
        (byte)Math.Clamp(a.G + (b.G - a.G) * t, 0, 255),
        (byte)Math.Clamp(a.B + (b.B - a.B) * t, 0, 255));

    private static double ColorLuminance(Color c) =>
        (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

    private static void SetSolidBrush(ResourceDictionary dict, string key, Color color)
    {
        if (dict.TryGetValue(key, out var value) && value is SolidColorBrush brush)
        {
            brush.Color = color;
        }
        else if (dict.ContainsKey(key))
        {
            dict[key] = new SolidColorBrush(color);
        }
    }

    private static void SetOrCreateSolidBrush(ResourceDictionary dict, string key, Color color)
    {
        if (dict.TryGetValue(key, out var value) && value is SolidColorBrush brush)
        {
            brush.Color = color;
        }
        else
        {
            dict[key] = new SolidColorBrush(color);
        }
    }

    private static void TryMutateBrush(ResourceDictionary dict, string key, Color color)
    {
        if (dict.TryGetValue(key, out var value) && value is SolidColorBrush brush)
        {
            brush.Color = color;
        }
    }

    private void UpdatePanelFallback()
    {
        if (_window is null || _rootElement is not Panel panel)
        {
            return;
        }

        if (_window.SystemBackdrop is null)
        {
            var tone = GetActiveTone();
            panel.Background = new SolidColorBrush(tone.RootFallback);
        }
        else
        {
            panel.Background = new SolidColorBrush(Colors.Transparent);
        }
    }

    public void SyncTitleBarColors()
    {
        if (_window is null || _rootElement is null || !AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        var titleBar = _window.AppWindow.TitleBar;
        var tone = GetActiveTone();

        titleBar.BackgroundColor = Colors.Transparent;
        titleBar.InactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

        titleBar.ButtonForegroundColor = tone.TextPrimary;
        titleBar.ButtonHoverForegroundColor = tone.TextPrimary;
        titleBar.ButtonHoverBackgroundColor = WithAlpha(tone.TextPrimary, (byte)(IsEffectivelyLight() ? 24 : 30));
        titleBar.ButtonPressedForegroundColor = tone.TextPrimary;
        titleBar.ButtonPressedBackgroundColor = tone.AccentSubtle;
        titleBar.ButtonInactiveForegroundColor = tone.TextMuted;
    }
}
