using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Windows Composition spring and keyframe motion primitives for Dynamic Island
/// pop-ins, expand/collapse morphs, tab transitions, and tactile button squishes.
/// </summary>
internal static class IslandMotionHelper
{
    private static readonly ConditionalWeakTable<FrameworkElement, object> AttachedElements = new();
    private static readonly object Marker = new();

    public static bool GlobalReduceMotionOverride { get; set; }

    public static double GetSpeedMultiplier(IslandExpansionSpeed speed) =>
        GlobalReduceMotionOverride || speed == IslandExpansionSpeed.ReducedMotion
            ? 0.0
            : speed switch
            {
                IslandExpansionSpeed.Fast => 0.72,
                IslandExpansionSpeed.Smooth => 1.35,
                _ => 1.0
            };

    public static void PrepareMacWindowOpen(
        UIElement element,
        IslandExpansionSpeed speed,
        double knownWidth = 0,
        double knownHeight = 0,
        double? originX = null,
        double? originY = null,
        float startScale = 0.76f)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        if (GetSpeedMultiplier(speed) <= 0)
        {
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            return;
        }

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        SetExplicitCenterPoint(element, visual, knownWidth, knownHeight, originX, originY, centerTop: originY is 0);
        visual.Opacity = 0f;
        visual.Scale = new Vector3(startScale, startScale, 1f);
    }

    public static void AnimateMacWindowOpen(
        UIElement element,
        IslandExpansionSpeed speed,
        bool fromTop = false,
        bool fromBottom = false,
        double knownWidth = 0,
        double knownHeight = 0,
        double? originX = null,
        double? originY = null)
    {
        var startScale = fromTop || fromBottom ? 0.74f : 0.84f;
        var offsetY = fromTop ? -10f : (fromBottom ? 12f : 10f);
        AnimatePopIn(element, speed, startScale: startScale, offsetY: offsetY, centerTop: fromTop,
            knownWidth: knownWidth, knownHeight: knownHeight, originX: originX, originY: originY);
    }

    public static void AnimateOpacityFadeIn(UIElement element, IslandExpansionSpeed speed, int durationMs = 150)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var mult = GetSpeedMultiplier(speed);
        if (mult <= 0)
        {
            visual.Opacity = 1f;
            return;
        }

        var compositor = visual.Compositor;
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, compositor.CreateCubicBezierEasingFunction(new Vector2(0.22f, 1f), new Vector2(0.36f, 1f)));
        fade.Duration = TimeSpan.FromMilliseconds(Math.Max(60, Math.Round(durationMs * mult)));
        visual.StartAnimation("Opacity", fade);
    }

    public static void AnimatePopIn(
        UIElement element,
        IslandExpansionSpeed speed,
        float startScale = 0.82f,
        float offsetY = -8f,
        bool centerTop = false,
        double knownWidth = 0,
        double knownHeight = 0,
        double? originX = null,
        double? originY = null)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var mult = GetSpeedMultiplier(speed);
        if (mult <= 0)
        {
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            return;
        }

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        SetExplicitCenterPoint(element, visual, knownWidth, knownHeight, originX, originY, centerTop);

        var compositor = visual.Compositor;

        // GPU/DWM Composition animations pace natively to display VSync up to 340Hz+.
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, compositor.CreateCubicBezierEasingFunction(new Vector2(0.20f, 1f), new Vector2(0.34f, 1f)));
        fade.Duration = TimeSpan.FromMilliseconds(Math.Round(180 * mult));
        visual.StartAnimation("Opacity", fade);

        var spring = compositor.CreateSpringVector3Animation();
        spring.InitialValue = new Vector3(startScale, startScale, 1f);
        spring.FinalValue = Vector3.One;
        spring.DampingRatio = 0.92f;
        spring.Period = TimeSpan.FromMilliseconds(Math.Max(50, Math.Round(96 * mult)));
        visual.StartAnimation("Scale", spring);

        if (Math.Abs(offsetY) > 0.1f)
        {
            var slide = compositor.CreateSpringVector3Animation();
            slide.InitialValue = new Vector3(0f, offsetY, 0f);
            slide.FinalValue = Vector3.Zero;
            slide.DampingRatio = 0.92f;
            slide.Period = TimeSpan.FromMilliseconds(Math.Max(50, Math.Round(92 * mult)));
            visual.StartAnimation("Translation", slide);
        }
    }

    public static void AnimateMorphSettle(
        UIElement element,
        IslandExpansionSpeed speed,
        bool expanding,
        bool anchorBottom,
        double knownWidth = 0,
        double knownHeight = 0,
        bool fluidGlassPhysics = false)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var mult = GetSpeedMultiplier(speed);
        if (mult <= 0)
        {
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            return;
        }

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        SetExplicitCenterPoint(element, visual, knownWidth, knownHeight, null, anchorBottom ? knownHeight : 0, centerTop: !anchorBottom);

        var compositor = visual.Compositor;
        var damping = fluidGlassPhysics ? 0.74f : 0.92f;
        var scalePeriod = fluidGlassPhysics ? 108 : 96;
        var slidePeriod = fluidGlassPhysics ? 102 : 92;

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.InitialValue = expanding
            ? (fluidGlassPhysics ? new Vector3(0.82f, 0.68f, 1f) : new Vector3(0.84f, 0.72f, 1f))
            : (fluidGlassPhysics ? new Vector3(1.06f, 1.09f, 1f) : new Vector3(1.04f, 1.06f, 1f));
        scaleSpring.FinalValue = Vector3.One;
        scaleSpring.DampingRatio = damping;
        scaleSpring.Period = TimeSpan.FromMilliseconds(Math.Max(50, Math.Round(scalePeriod * mult)));
        visual.StartAnimation("Scale", scaleSpring);

        var translateSpring = compositor.CreateSpringVector3Animation();
        translateSpring.InitialValue = expanding
            ? new Vector3(0f, anchorBottom ? 7f : -7f, 0f)
            : new Vector3(0f, anchorBottom ? -2.5f : 2.5f, 0f);
        translateSpring.FinalValue = Vector3.Zero;
        translateSpring.DampingRatio = damping;
        translateSpring.Period = TimeSpan.FromMilliseconds(Math.Max(50, Math.Round(slidePeriod * mult)));
        visual.StartAnimation("Translation", translateSpring);
    }

    public static void StartLiquidSheenDrift(UIElement element, bool enabled, float travelX = 88f)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        if (!enabled || GlobalReduceMotionOverride)
        {
            try { visual.StopAnimation("Translation"); } catch { }
            visual.Opacity = 0f;
            return;
        }

        visual.Opacity = 1f;

        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.37f, 0f), new Vector2(0.63f, 1f));
        var drift = compositor.CreateVector3KeyFrameAnimation();
        drift.InsertKeyFrame(0.0f, new Vector3(-travelX, 0f, 0f));
        drift.InsertKeyFrame(0.5f, new Vector3(travelX, 0f, 0f), ease);
        drift.InsertKeyFrame(1.0f, new Vector3(-travelX, 0f, 0f), ease);
        drift.Duration = TimeSpan.FromSeconds(5.8);
        drift.IterationBehavior = AnimationIterationBehavior.Forever;
        visual.StartAnimation("Translation", drift);
    }

    public static void ApplyRoundedClip(UIElement element, double width, double height, double cornerRadius, bool enabled)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        if (!enabled || width <= 2 || height <= 2)
        {
            visual.Clip = null;
            return;
        }

        var compositor = visual.Compositor;
        var geom = compositor.CreateRoundedRectangleGeometry();
        geom.Size = new Vector2((float)width, (float)height);
        geom.CornerRadius = new Vector2((float)Math.Clamp(cornerRadius, 0, Math.Min(width, height) / 2.0));
        visual.Clip = compositor.CreateGeometricClip(geom);
    }

    public static void AnimateLensSwitch(UIElement element, IslandExpansionSpeed speed, bool next = true)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var mult = GetSpeedMultiplier(speed);
        if (mult <= 0)
        {
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            return;
        }

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        UpdateCenterPoint(element, visual, centerTop: false);

        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0.25f);
        fade.InsertKeyFrame(1f, 1f, easing);
        fade.Duration = TimeSpan.FromMilliseconds(Math.Round(130 * mult));
        visual.StartAnimation("Opacity", fade);

        var slide = compositor.CreateSpringVector3Animation();
        slide.InitialValue = new Vector3(next ? 14f : -14f, 0f, 0f);
        slide.FinalValue = Vector3.Zero;
        slide.DampingRatio = 0.72f;
        slide.Period = TimeSpan.FromMilliseconds(Math.Max(26, Math.Round(46 * mult)));
        visual.StartAnimation("Translation", slide);
    }

    public static void AnimateTabReveal(UIElement panel, IslandExpansionSpeed speed)
    {
        var visual = ElementCompositionPreview.GetElementVisual(panel);
        var mult = GetSpeedMultiplier(speed);
        if (mult <= 0)
        {
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            return;
        }

        ElementCompositionPreview.SetIsTranslationEnabled(panel, true);
        UpdateCenterPoint(panel, visual, centerTop: false);

        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, easing);
        fade.Duration = TimeSpan.FromMilliseconds(Math.Round(175 * mult));
        visual.StartAnimation("Opacity", fade);

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.InitialValue = new Vector3(0.95f, 0.95f, 1f);
        scaleSpring.FinalValue = Vector3.One;
        scaleSpring.DampingRatio = 0.68f;
        scaleSpring.Period = TimeSpan.FromMilliseconds(Math.Max(28, Math.Round(58 * mult)));
        visual.StartAnimation("Scale", scaleSpring);

        var slide = compositor.CreateSpringVector3Animation();
        slide.InitialValue = new Vector3(0f, 10f, 0f);
        slide.FinalValue = Vector3.Zero;
        slide.DampingRatio = 0.72f;
        slide.Period = TimeSpan.FromMilliseconds(Math.Max(28, Math.Round(56 * mult)));
        visual.StartAnimation("Translation", slide);
    }

    public static void AnimateSpringScale(UIElement element, Vector3 targetScale, IslandExpansionSpeed speed, float damping = 0.68f, int periodMs = 46)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var mult = GetSpeedMultiplier(speed);
        if (mult <= 0)
        {
            visual.Scale = targetScale;
            return;
        }

        UpdateCenterPoint(element, visual, centerTop: false);
        var spring = visual.Compositor.CreateSpringVector3Animation();
        spring.FinalValue = targetScale;
        spring.DampingRatio = damping;
        spring.Period = TimeSpan.FromMilliseconds(Math.Max(24, Math.Round(periodMs * mult)));
        visual.StartAnimation("Scale", spring);
    }

    public static void AttachTactilePop(
        FrameworkElement element,
        Func<IslandExpansionSpeed> getSpeed,
        float pressScale = 0.93f,
        float hoverScale = 1.03f)
    {
        if (AttachedElements.TryGetValue(element, out _))
        {
            return;
        }

        AttachedElements.Add(element, Marker);

        // Preserve any existing Tag (e.g. timer preset minutes) by tracking via Loaded event or closure state.
        bool isPressed = false;
        bool isHovering = false;

        element.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) =>
        {
            isPressed = true;
            AnimateSpringScale(element, new Vector3(pressScale, pressScale, 1f), getSpeed(), damping: 0.78f, periodMs: 32);
        }), handledEventsToo: true);

        element.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) =>
        {
            if (!isPressed) return;
            isPressed = false;
            var target = isHovering ? new Vector3(hoverScale, hoverScale, 1f) : Vector3.One;
            AnimateSpringScale(element, target, getSpeed(), damping: 0.58f, periodMs: 44);
        }), handledEventsToo: true);

        element.AddHandler(UIElement.PointerEnteredEvent, new PointerEventHandler((_, _) =>
        {
            isHovering = true;
            if (!isPressed)
            {
                AnimateSpringScale(element, new Vector3(hoverScale, hoverScale, 1f), getSpeed(), damping: 0.72f, periodMs: 42);
            }
        }), handledEventsToo: true);

        element.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler((_, _) =>
        {
            isHovering = false;
            isPressed = false;
            AnimateSpringScale(element, Vector3.One, getSpeed(), damping: 0.72f, periodMs: 42);
        }), handledEventsToo: true);

        element.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) =>
        {
            isPressed = false;
            AnimateSpringScale(element, isHovering ? new Vector3(hoverScale, hoverScale, 1f) : Vector3.One, getSpeed(), damping: 0.70f, periodMs: 42);
        }), handledEventsToo: true);
    }

    public static void AttachTactilePopToAllButtons(DependencyObject root, Func<IslandExpansionSpeed> getSpeed)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Button btn)
            {
                var pressScale = btn.ActualWidth > 120 ? 0.97f : 0.92f;
                var hoverScale = btn.ActualWidth > 120 ? 1.015f : 1.04f;
                AttachTactilePop(btn, getSpeed, pressScale, hoverScale);
            }

            AttachTactilePopToAllButtons(child, getSpeed);
        }
    }

    private static void UpdateCenterPoint(UIElement element, Visual visual, bool centerTop, bool centerBottom = false)
    {
        SetExplicitCenterPoint(element, visual, 0, 0, null, null, centerTop, centerBottom);
    }

    private static void SetExplicitCenterPoint(
        UIElement element,
        Visual visual,
        double knownWidth,
        double knownHeight,
        double? originX,
        double? originY,
        bool centerTop,
        bool centerBottom = false)
    {
        var w = element is FrameworkElement fe && fe.ActualWidth > 0 ? fe.ActualWidth : knownWidth;
        var h = element is FrameworkElement fe2 && fe2.ActualHeight > 0 ? fe2.ActualHeight : knownHeight;
        if (w <= 0 || h <= 0) return;

        var cx = originX.HasValue ? (float)Math.Clamp(originX.Value, 0, w) : (float)(w / 2.0);
        var cy = originY.HasValue
            ? (float)Math.Clamp(originY.Value, 0, h)
            : (centerTop ? 0f : (centerBottom ? (float)h : (float)(h / 2.0)));
        visual.CenterPoint = new Vector3(cx, cy, 0f);
    }
}
