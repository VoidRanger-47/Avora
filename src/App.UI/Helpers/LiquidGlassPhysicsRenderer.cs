using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage;
using WinPersonalization.Platform.Windowing;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Shared, screenshot-safe optical physics renderer for iOS 26-style Liquid Glass.
/// NEVER calls WDA_EXCLUDEFROMCAPTURE (the Island &amp; droplets always appear in screenshots!)
/// and NEVER calls SetWindowRgn (zero boxy borders, pure sub-pixel SDF anti-aliasing!).
///
/// Samples the user's real desktop wallpaper at the window's exact monitor coordinates,
/// then applies creamy dual-pass Gaussian frosting, convex bezel Snell's-law RGB chromatic
/// dispersion refraction (IOR 1.46 / 1.52 / 1.59), Schlick Fresnel edge reflection, and
/// dual-lobe Blinn-Phong specular highlights (cursor-tracking primary + opposite bounce rim).
/// </summary>
internal sealed class LiquidGlassPhysicsRenderer
{
    private static readonly object WallpaperLock = new();
    private static string? s_cachedPath;
    private static DateTime s_cachedWriteUtc;
    private static int s_cachedW;
    private static int s_cachedH;
    private static byte[]? s_cachedBgra;
    private static bool s_loadingWallpaper;

    private byte[] _downBuf = [];
    private byte[] _blurTemp = [];
    private byte[] _blurBuf = [];
    private byte[] _outBuf = [];
    private byte[] _liveCapBuf = [];
    private int _lastCapX;
    private int _lastCapY;
    private int _lastCapW;
    private int _lastCapH;
    private bool _lastCapHasWindows;
    private DateTimeOffset _lastLiveCapUtc;
    private int _outW;
    private int _outH;
    private int _blurW;
    private int _blurH;
    private bool _hasBackdrop;
    private WriteableBitmap? _bitmap;

    public WriteableBitmap? Bitmap => _bitmap;
    public (byte R, byte G, byte B) LastAverageColor { get; private set; } = (18, 24, 38);
    public float LastAverageLuma { get; private set; } = 30f;
    public bool PreferDarkInk => LastAverageLuma >= 152f;

    /// <summary>
    /// Preloads/refreshes the user's current Windows wallpaper asynchronously into the shared cache.
    /// Zero UI hitch, zero screen-capture feedback, 100% screenshot-safe.
    /// </summary>
    public static void EnsureWallpaperCacheLoadedAsync(Action? onLoaded = null)
    {
        var path = FloatingWindowHelper.TryGetCurrentWallpaperPath();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        DateTime writeUtc;
        try { writeUtc = File.GetLastWriteTimeUtc(path); }
        catch { return; }

        lock (WallpaperLock)
        {
            if (s_loadingWallpaper) return;
            if (s_cachedBgra is not null &&
                string.Equals(s_cachedPath, path, StringComparison.OrdinalIgnoreCase) &&
                s_cachedWriteUtc == writeUtc)
            {
                return;
            }
            s_loadingWallpaper = true;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var file = await StorageFile.GetFileFromPathAsync(path);
                using var stream = await file.OpenReadAsync();
                var decoder = await BitmapDecoder.CreateAsync(stream);

                // Cap cached wallpaper at 1280px wide for tiny ~2.8MB footprint and instant cropping.
                var srcW = decoder.PixelWidth;
                var srcH = decoder.PixelHeight;
                var targetW = Math.Min(srcW, 1280u);
                var targetH = Math.Max(1u, (uint)Math.Round(srcH * (targetW / (double)srcW)));

                var transform = new BitmapTransform
                {
                    ScaledWidth = targetW,
                    ScaledHeight = targetH,
                    InterpolationMode = BitmapInterpolationMode.Linear
                };

                var pixelData = await decoder.GetPixelDataAsync(
                    BitmapPixelFormat.Bgra8,
                    BitmapAlphaMode.Premultiplied,
                    transform,
                    ExifOrientationMode.RespectExifOrientation,
                    ColorManagementMode.DoNotColorManage);

                var bytes = pixelData.DetachPixelData();
                lock (WallpaperLock)
                {
                    s_cachedPath = path;
                    s_cachedWriteUtc = writeUtc;
                    s_cachedW = (int)targetW;
                    s_cachedH = (int)targetH;
                    s_cachedBgra = bytes;
                }

                onLoaded?.Invoke();
            }
            catch
            {
                // Leave fallback synthetic crystal sheen active if wallpaper format cannot be decoded.
            }
            finally
            {
                lock (WallpaperLock)
                {
                    s_loadingWallpaper = false;
                }
            }
        });
    }

    /// <summary>
    /// Renders real optical Liquid Glass over the exact patch of the user's real wallpaper
    /// behind the given monitor-relative rectangle.
    /// </summary>
    public bool RenderFromWallpaperRegion(
        double normX,
        double normY,
        double normW,
        double normH,
        int renderW,
        int renderH,
        float cornerRadiusPx,
        bool isLight,
        float lightNx,
        float lightNy,
        float refractionStrength = 1.15f,
        int blurRadius = 4,
        int screenX = 0,
        int screenY = 0,
        int screenW = 0,
        int screenH = 0,
        bool autoAdaptInk = false)
    {
        if (renderW < 8 || renderH < 8) return false;

        byte[]? wall;
        int wallW, wallH;
        lock (WallpaperLock)
        {
            wall = s_cachedBgra;
            wallW = s_cachedW;
            wallH = s_cachedH;
        }

        var needed = renderW * renderH * 4;
        if (_downBuf.Length != needed) _downBuf = new byte[needed];
        if (_blurTemp.Length != needed) _blurTemp = new byte[needed];
        if (_blurBuf.Length != needed) _blurBuf = new byte[needed];

        if (wall is not null && wallW >= 8 && wallH >= 8)
        {
            CropWallpaperToDownBuf(wall, wallW, wallH, normX, normY, normW, normH, renderW, renderH);
        }
        else
        {
            FillBaseToneDownBuf(renderW, renderH, isLight);
        }

        // Composite any live desktop app windows above the wallpaper behind this glass region.
        if (screenW >= 8 && screenH >= 8)
        {
            TryOverlayLiveWindowsToDownBuf(screenX, screenY, screenW, screenH, renderW, renderH);
        }

        _blurW = renderW;
        _blurH = renderH;
        var isLarge = Math.Min(renderW, renderH) >= 120;
        if (blurRadius > 0)
        {
            var r = Math.Clamp(blurRadius, 1, 16);
            var r2 = Math.Max(1, (int)Math.Round(r * 0.85));
            BoxBlurH(_downBuf, _blurTemp, renderW, renderH, r);
            BoxBlurV(_blurTemp, _blurBuf, renderW, renderH, r);
            BoxBlurH(_blurBuf, _blurTemp, renderW, renderH, r2);
            BoxBlurV(_blurTemp, _blurBuf, renderW, renderH, r2);
            if (isLarge)
            {
                var r3 = Math.Max(1, (int)Math.Round(r * 0.72));
                BoxBlurH(_blurBuf, _blurTemp, renderW, renderH, r3);
                BoxBlurV(_blurTemp, _blurBuf, renderW, renderH, r3);
            }
        }
        else
        {
            Buffer.BlockCopy(_downBuf, 0, _blurBuf, 0, needed);
        }

        _hasBackdrop = true;
        UpdateAverageColor(_blurBuf, renderW, renderH);
        var effectiveLight = autoAdaptInk ? PreferDarkInk : isLight;
        RenderOpticalPass(renderW, renderH, cornerRadiusPx, effectiveLight, lightNx, lightNy, refractionStrength);
        return true;
    }

    private void UpdateAverageColor(byte[] bgra, int w, int h)
    {
        if (w <= 0 || h <= 0) return;
        var stepX = Math.Max(1, w / 16);
        var stepY = Math.Max(1, h / 8);
        long sr = 0, sg = 0, sb = 0, count = 0;
        for (var y = 0; y < h; y += stepY)
        {
            var row = y * w * 4;
            for (var x = 0; x < w; x += stepX)
            {
                var i = row + x * 4;
                sb += bgra[i];
                sg += bgra[i + 1];
                sr += bgra[i + 2];
                count++;
            }
        }
        if (count > 0)
        {
            var r = (byte)(sr / count);
            var g = (byte)(sg / count);
            var b = (byte)(sb / count);
            LastAverageColor = (r, g, b);
            LastAverageLuma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
        }
    }

    private void TryOverlayLiveWindowsToDownBuf(int screenX, int screenY, int screenW, int screenH, int dstW, int dstH)
    {
        var capW = Math.Clamp(screenW, 8, 960);
        var capH = Math.Clamp(screenH, 8, 720);
        var capBytes = capW * capH * 4;
        if (_liveCapBuf.Length != capBytes)
        {
            _liveCapBuf = new byte[capBytes];
        }

        var now = DateTimeOffset.UtcNow;
        var rectChanged = screenX != _lastCapX || screenY != _lastCapY || capW != _lastCapW || capH != _lastCapH;
        if (rectChanged || (now - _lastLiveCapUtc).TotalMilliseconds >= 120)
        {
            // Seed capture buffer with upscaled wallpaper/base pixels so non-window margins stay seamless.
            ResampleBgra(_downBuf, dstW, dstH, _liveCapBuf, capW, capH);
            _lastCapHasWindows = DesktopWindowBackdropSampler.CompositeVisibleWindowsIntoBgra(
                screenX, screenY, capW, capH, _liveCapBuf);
            _lastCapX = screenX;
            _lastCapY = screenY;
            _lastCapW = capW;
            _lastCapH = capH;
            _lastLiveCapUtc = now;
        }

        if (_lastCapHasWindows)
        {
            ResampleBgra(_liveCapBuf, capW, capH, _downBuf, dstW, dstH);
        }
    }

    private void FillBaseToneDownBuf(int dstW, int dstH, bool isLight)
    {
        byte r = isLight ? (byte)222 : (byte)26;
        byte g = isLight ? (byte)234 : (byte)34;
        byte b = isLight ? (byte)248 : (byte)48;
        var total = dstW * dstH * 4;
        for (var i = 0; i < total; i += 4)
        {
            _downBuf[i] = b;
            _downBuf[i + 1] = g;
            _downBuf[i + 2] = r;
            _downBuf[i + 3] = 255;
        }
    }

    private static void ResampleBgra(byte[] src, int srcW, int srcH, byte[] dst, int dstW, int dstH)
    {
        var scaleX = (float)srcW / dstW;
        var scaleY = (float)srcH / dstH;
        for (var y = 0; y < dstH; y++)
        {
            var sy = (y + 0.5f) * scaleY - 0.5f;
            var y0 = Math.Clamp((int)MathF.Floor(sy), 0, srcH - 1);
            var y1 = Math.Clamp(y0 + 1, 0, srcH - 1);
            var fy = sy - MathF.Floor(sy);
            for (var x = 0; x < dstW; x++)
            {
                var sx = (x + 0.5f) * scaleX - 0.5f;
                var x0 = Math.Clamp((int)MathF.Floor(sx), 0, srcW - 1);
                var x1 = Math.Clamp(x0 + 1, 0, srcW - 1);
                var fx = sx - MathF.Floor(sx);

                var i00 = (y0 * srcW + x0) * 4;
                var i10 = (y0 * srcW + x1) * 4;
                var i01 = (y1 * srcW + x0) * 4;
                var i11 = (y1 * srcW + x1) * 4;
                var di = (y * dstW + x) * 4;

                for (var ch = 0; ch < 3; ch++)
                {
                    var top = src[i00 + ch] + (src[i10 + ch] - src[i00 + ch]) * fx;
                    var bot = src[i01 + ch] + (src[i11 + ch] - src[i01 + ch]) * fx;
                    dst[di + ch] = (byte)Math.Clamp(top + (bot - top) * fy, 0, 255);
                }
                dst[di + 3] = 255;
            }
        }
    }

    /// <summary>
    /// Generates a vibrant iOS 26 mesh gradient backdrop and runs the exact same
    /// optical Snell's-law refraction + Fresnel reflection shader over it (used in Studio preview).
    /// </summary>
    public WriteableBitmap RenderOverSyntheticBackdrop(
        int renderW,
        int renderH,
        float cornerRadiusPx,
        bool isLight,
        float lightNx,
        float lightNy,
        float phase = 0f,
        float refractionStrength = 1.2f)
    {
        EnsureOutputSize(renderW, renderH);
        _blurW = renderW;
        _blurH = renderH;
        var needed = _blurW * _blurH * 4;
        if (_blurBuf.Length != needed) _blurBuf = new byte[needed];

        var s = MathF.Sin(phase) * 0.08f;
        var c = MathF.Cos(phase) * 0.08f;
        for (var y = 0; y < _blurH; y++)
        {
            var ny = (float)y / Math.Max(1, _blurH - 1);
            for (var x = 0; x < _blurW; x++)
            {
                var nx = (float)x / Math.Max(1, _blurW - 1);
                var diag = MathF.Sin((nx * 6.5f + ny * 3.2f + phase) * 0.9f) * 0.5f + 0.5f;
                var blob = Math.Clamp(1.0f - MathF.Sqrt((nx - (0.30f + s)) * (nx - (0.30f + s)) + (ny - (0.55f + c)) * (ny - (0.55f + c))) * 1.45f, 0f, 1f);
                var ridge = Math.Clamp(1.0f - MathF.Abs((nx * 0.85f - ny * 0.65f) - 0.12f) * 14f, 0f, 1f);

                float r, g, b;
                if (isLight)
                {
                    r = 192 + 56 * diag + 28 * ridge - 32 * blob;
                    g = 158 + 52 * diag + 42 * ridge - 16 * blob;
                    b = 232 + 22 * (1 - diag) + 20 * ridge;
                }
                else
                {
                    r = 134 + 84 * diag + 48 * ridge - 82 * blob;
                    g = 56 + 48 * diag + 62 * ridge + 20 * blob;
                    b = 166 + 74 * blob + 38 * ridge;
                }

                var idx = (y * _blurW + x) * 4;
                _blurBuf[idx] = (byte)Math.Clamp(b, 0, 255);
                _blurBuf[idx + 1] = (byte)Math.Clamp(g, 0, 255);
                _blurBuf[idx + 2] = (byte)Math.Clamp(r, 0, 255);
                _blurBuf[idx + 3] = 255;
            }
        }

        _hasBackdrop = true;
        RenderOpticalPass(renderW, renderH, cornerRadiusPx, isLight, lightNx, lightNy, refractionStrength);
        return _bitmap!;
    }

    /// <summary>
    /// Fast reflection-only update reusing the cached blurred wallpaper patch (smooth cursor tracking!).
    /// </summary>
    public bool UpdateLightingOnly(
        int renderW,
        int renderH,
        float cornerRadiusPx,
        bool isLight,
        float lightNx,
        float lightNy,
        float refractionStrength = 1.15f)
    {
        if (!_hasBackdrop || renderW != _blurW || renderH != _blurH)
        {
            return false;
        }

        RenderOpticalPass(renderW, renderH, cornerRadiusPx, isLight, lightNx, lightNy, refractionStrength);
        return true;
    }

    private void CropWallpaperToDownBuf(
        byte[] wall,
        int wallW,
        int wallH,
        double normX,
        double normY,
        double normW,
        double normH,
        int dstW,
        int dstH)
    {

        var xStart = normX * wallW;
        var yStart = normY * wallH;
        var cropW = Math.Max(4.0, normW * wallW);
        var cropH = Math.Max(4.0, normH * wallH);
        var scaleX = (float)(cropW / dstW);
        var scaleY = (float)(cropH / dstH);

        for (var y = 0; y < dstH; y++)
        {
            var sy = (float)(yStart + (y + 0.5) * scaleY - 0.5);
            var y0 = Math.Clamp((int)MathF.Floor(sy), 0, wallH - 1);
            var y1 = Math.Clamp(y0 + 1, 0, wallH - 1);
            var fy = sy - MathF.Floor(sy);
            for (var x = 0; x < dstW; x++)
            {
                var sx = (float)(xStart + (x + 0.5) * scaleX - 0.5);
                var x0 = Math.Clamp((int)MathF.Floor(sx), 0, wallW - 1);
                var x1 = Math.Clamp(x0 + 1, 0, wallW - 1);
                var fx = sx - MathF.Floor(sx);

                var i00 = (y0 * wallW + x0) * 4;
                var i10 = (y0 * wallW + x1) * 4;
                var i01 = (y1 * wallW + x0) * 4;
                var i11 = (y1 * wallW + x1) * 4;
                var di = (y * dstW + x) * 4;

                for (var ch = 0; ch < 3; ch++)
                {
                    var top = wall[i00 + ch] + (wall[i10 + ch] - wall[i00 + ch]) * fx;
                    var bot = wall[i01 + ch] + (wall[i11 + ch] - wall[i01 + ch]) * fx;
                    _downBuf[di + ch] = (byte)Math.Clamp(top + (bot - top) * fy, 0, 255);
                }
                _downBuf[di + 3] = 255;
            }
        }
    }

    private void RenderOpticalPass(
        int w,
        int h,
        float cornerRadius,
        bool isLight,
        float lightNx,
        float lightNy,
        float refractionStrength)
    {
        EnsureOutputSize(w, h);

        // Inset SDF by 0.75px so anti-aliased edge fades to 0 strictly BEFORE the bitmap border
        // (100% impossible to clip or show a boxy outer edge!).
        var hw = w * 0.5f;
        var hh = h * 0.5f;
        var pad = 0.75f;
        var r = Math.Clamp(cornerRadius, 2f, Math.Min(hw - pad, hh - pad));
        var bx = Math.Max(0f, hw - pad - r);
        var by = Math.Max(0f, hh - pad - r);

        // Convex liquid meniscus bezel thickness
        var bezel = Math.Clamp(Math.Min(hw, hh) * 0.58f, 7f, 28f);

        // Primary light (cursor-reactive) + opposite bounce light (iconic iOS 26 double-sided rim!)
        var l1Len = MathF.Sqrt(lightNx * lightNx + lightNy * lightNy + 0.52f * 0.52f);
        var l1x = lightNx / l1Len;
        var l1y = lightNy / l1Len;
        var l1z = 0.52f / l1Len;

        var l2x = -l1x * 0.92f;
        var l2y = -l1y * 0.92f;
        var l2z = 0.44f;

        // Half-vectors with view V = (0, 0, 1)
        var h1x = l1x; var h1y = l1y; var h1z = l1z + 1f;
        var h1Len = MathF.Sqrt(h1x * h1x + h1y * h1y + h1z * h1z);
        h1x /= h1Len; h1y /= h1Len; h1z /= h1Len;

        var h2x = l2x; var h2y = l2y; var h2z = l2z + 1f;
        var h2Len = MathF.Sqrt(h2x * h2x + h2y * h2y + h2z * h2z);
        h2x /= h2Len; h2y /= h2Len; h2z /= h2Len;

        var isLargeSurface = Math.Min(w, h) >= 120;
        var dispScale = bezel * (isLargeSurface ? 0.34f : 0.44f) * refractionStrength;
        var src = _blurBuf;
        var sw = _blurW;
        var sh = _blurH;
        var dst = _outBuf;

        // Unified Avora sapphire-obsidian dark / glacier-porcelain light optical absorption.
        // Eliminates ghosted text bleed-through and flat grey fog while keeping live colour warmth.
        var veil = isLight
            ? (isLargeSurface ? 0.64f : 0.34f)
            : (isLargeSurface ? 0.62f : 0.30f);
        var veilR = isLight ? 246f : 13f;
        var veilG = isLight ? 249f : 18f;
        var veilB = isLight ? 255f : 30f;

        for (var y = 0; y < h; y++)
        {
            var py = y + 0.5f - hh;
            var nyNorm = y / Math.Max(1f, h - 1f);
            var domeShade = 1.0f + (0.5f - nyNorm) * (isLight ? 0.07f : 0.13f);
            for (var x = 0; x < w; x++)
            {
                var px = x + 0.5f - hw;
                var oIdx = (y * w + x) * 4;

                // Rounded-rectangle Signed Distance Field (exact, silky smooth)
                var qx = MathF.Abs(px) - bx;
                var qy = MathF.Abs(py) - by;
                var ox = MathF.Max(qx, 0f);
                var oy = MathF.Max(qy, 0f);
                var outDist = MathF.Sqrt(ox * ox + oy * oy);
                var inDist = MathF.Min(MathF.Max(qx, qy), 0f);
                var d = outDist + inDist - r;

                // Smooth 1.25px sub-pixel anti-aliased edge
                var coverage = Math.Clamp(0.5f - d * 1.05f, 0f, 1f);
                if (coverage <= 0.004f)
                {
                    dst[oIdx] = 0;
                    dst[oIdx + 1] = 0;
                    dst[oIdx + 2] = 0;
                    dst[oIdx + 3] = 0;
                    continue;
                }

                // Exact analytic outward normal direction
                float gx, gy;
                if (outDist > 0.0001f)
                {
                    gx = (px >= 0f ? ox : -ox) / outDist;
                    gy = (py >= 0f ? oy : -oy) / outDist;
                }
                else if (qx > qy)
                {
                    gx = px >= 0f ? 1f : -1f;
                    gy = 0f;
                }
                else
                {
                    gx = 0f;
                    gy = py >= 0f ? 1f : -1f;
                }

                // Convex quarter-circle liquid lens profile
                var depth = Math.Clamp(-d, 0f, bezel);
                var u = 1f - depth / bezel;
                var slope = u * u * (2.2f - 1.2f * u);
                var nx = gx * slope * 0.86f;
                var ny = gy * slope * 0.86f;
                var nz = MathF.Sqrt(MathF.Max(0.06f, 1f - nx * nx - ny * ny));

                // Subtle Snell's-law refraction + restrained RGB chromatic dispersion
                var mag = 1f - (isLargeSurface ? 0.016f : 0.042f) * (1f - u);
                var magX = px * mag + hw;
                var magY = py * mag + hh;
                var refractMag = slope * dispScale;

                var refR = SampleChannel(src, sw, sh, magX - gx * refractMag * 0.84f, magY - gy * refractMag * 0.84f, 2);
                var refG = SampleChannel(src, sw, sh, magX - gx * refractMag * 1.00f, magY - gy * refractMag * 1.00f, 1);
                var refB = SampleChannel(src, sw, sh, magX - gx * refractMag * 1.18f, magY - gy * refractMag * 1.18f, 0);

                // Controlled vibrancy boost so coloured apps/wallpapers breathe softly beneath glass
                var luma = 0.2126f * refR + 0.7152f * refG + 0.0722f * refB;
                var sat = isLargeSurface ? 1.18f : 1.32f;
                refR = Math.Clamp(luma + (refR - luma) * sat, 0f, 255f);
                refG = Math.Clamp(luma + (refG - luma) * sat, 0f, 255f);
                refB = Math.Clamp(luma + (refB - luma) * sat, 0f, 255f);

                // Adaptive optical absorption veil (preserves contrast on both bright & dark desktops)
                var cr = (refR * (1f - veil) + veilR * veil) * domeShade;
                var cg = (refG * (1f - veil) + veilG * veil) * domeShade;
                var cb = (refB * (1f - veil) + veilB * veil) * domeShade;

                // Schlick Fresnel grazing-angle reflection + bevel-masked Blinn-Phong highlights
                var fresnel = 0.02f + 0.98f * MathF.Pow(1f - nz, 4.6f);
                var bevelMask = Math.Clamp(u * u * 1.25f, 0f, 1f);
                var nDotH1 = MathF.Max(0f, nx * h1x + ny * h1y + nz * h1z);
                var nDotH2 = MathF.Max(0f, nx * h2x + ny * h2y + nz * h2z);
                var spec1 = (MathF.Pow(nDotH1, 40f) * 0.24f + MathF.Pow(nDotH1, 12f) * 0.04f) * bevelMask;
                var spec2 = MathF.Pow(nDotH2, 28f) * 0.14f * bevelMask;

                // Whisper-thin double-sided Fresnel edge glint (never thick opaque white rings!)
                var rimDist = d + 0.85f;
                var rimBand = MathF.Exp(-(rimDist * rimDist) * 2.9f);
                var rimDir1 = MathF.Max(0f, gx * l1x + gy * l1y);
                var rimDir2 = MathF.Max(0f, gx * l2x + gy * l2y);
                var rimGlow = rimBand * (0.14f + 0.72f * (rimDir1 * 1.05f + rimDir2 * 0.72f));

                var innerBevel = MathF.Exp(-((d + 2.0f) * (d + 2.0f)) * 0.78f) * (isLargeSurface ? 0.045f : 0.075f);
                var rimStrength = isLight ? 0.62f : 0.56f;

                var whiteAdd = (fresnel * 0.13f + spec1 + spec2 + rimGlow * rimStrength) * 255f;
                cr += whiteAdd + innerBevel * 190f;
                cg += whiteAdd + innerBevel * 218f;
                cb += whiteAdd + innerBevel * 252f;

                // Subtle top curved meniscus sheen
                var topNorm = (y + 0.5f) / Math.Max(3f, h * 0.14f);
                var topArc = MathF.Exp(-(topNorm * topNorm)) * (1f - u * 0.40f) * (isLight ? 0.055f : 0.038f);
                cr += topArc * 255f;
                cg += topArc * 255f;
                cb += topArc * 255f;

                // Hard interior contrast guard for Dark glass over bright browser/app windows
                if (!isLight && rimBand < 0.22f)
                {
                    var lumOut = 0.2126f * cr + 0.7152f * cg + 0.0722f * cb;
                    if (lumOut > 128f)
                    {
                        var cap = 128f / lumOut;
                        cr *= cap;
                        cg *= cap;
                        cb *= cap;
                    }
                }

                var baseAlpha = isLargeSurface
                    ? (isLight ? 0.96f : 0.95f)
                    : (isLight ? 0.88f : 0.86f);
                var glassAlpha = Math.Clamp(coverage * baseAlpha + rimBand * coverage * 0.16f, 0f, 1f);
                dst[oIdx] = (byte)Math.Clamp(cb * glassAlpha, 0f, 255f);
                dst[oIdx + 1] = (byte)Math.Clamp(cg * glassAlpha, 0f, 255f);
                dst[oIdx + 2] = (byte)Math.Clamp(cr * glassAlpha, 0f, 255f);
                dst[oIdx + 3] = (byte)Math.Clamp(glassAlpha * 255f, 0f, 255f);
            }
        }

        using var stream = _bitmap!.PixelBuffer.AsStream();
        stream.Position = 0;
        stream.Write(dst, 0, dst.Length);
        _bitmap.Invalidate();
    }

    private void EnsureOutputSize(int w, int h)
    {
        var needed = w * h * 4;
        if (_outBuf.Length != needed) _outBuf = new byte[needed];
        if (_bitmap is null || _outW != w || _outH != h)
        {
            _outW = w;
            _outH = h;
            _bitmap = new WriteableBitmap(w, h);
        }
    }

    private static float SampleChannel(byte[] src, int w, int h, float fx, float fy, int ch)
    {
        var cx = Math.Clamp(fx, 0f, w - 1.001f);
        var cy = Math.Clamp(fy, 0f, h - 1.001f);
        var x0 = (int)cx;
        var y0 = (int)cy;
        var x1 = Math.Min(x0 + 1, w - 1);
        var y1 = Math.Min(y0 + 1, h - 1);
        var tx = cx - x0;
        var ty = cy - y0;

        var top = src[(y0 * w + x0) * 4 + ch] + (src[(y0 * w + x1) * 4 + ch] - src[(y0 * w + x0) * 4 + ch]) * tx;
        var bot = src[(y1 * w + x0) * 4 + ch] + (src[(y1 * w + x1) * 4 + ch] - src[(y1 * w + x0) * 4 + ch]) * tx;
        return top + (bot - top) * ty;
    }

    private static void BoxBlurH(byte[] src, byte[] dst, int w, int h, int radius)
    {
        var inv = 1f / (radius * 2 + 1);
        for (var y = 0; y < h; y++)
        {
            var row = y * w;
            float sr = 0, sg = 0, sb = 0;
            for (var k = -radius; k <= radius; k++)
            {
                var idx = (row + Math.Clamp(k, 0, w - 1)) * 4;
                sb += src[idx]; sg += src[idx + 1]; sr += src[idx + 2];
            }
            for (var x = 0; x < w; x++)
            {
                var oi = (row + x) * 4;
                dst[oi] = (byte)(sb * inv);
                dst[oi + 1] = (byte)(sg * inv);
                dst[oi + 2] = (byte)(sr * inv);
                dst[oi + 3] = 255;

                var addIdx = (row + Math.Clamp(x + radius + 1, 0, w - 1)) * 4;
                var remIdx = (row + Math.Clamp(x - radius, 0, w - 1)) * 4;
                sb += src[addIdx] - src[remIdx];
                sg += src[addIdx + 1] - src[remIdx + 1];
                sr += src[addIdx + 2] - src[remIdx + 2];
            }
        }
    }

    private static void BoxBlurV(byte[] src, byte[] dst, int w, int h, int radius)
    {
        var inv = 1f / (radius * 2 + 1);
        for (var x = 0; x < w; x++)
        {
            float sr = 0, sg = 0, sb = 0;
            for (var k = -radius; k <= radius; k++)
            {
                var idx = (Math.Clamp(k, 0, h - 1) * w + x) * 4;
                sb += src[idx]; sg += src[idx + 1]; sr += src[idx + 2];
            }
            for (var y = 0; y < h; y++)
            {
                var oi = (y * w + x) * 4;
                dst[oi] = (byte)(sb * inv);
                dst[oi + 1] = (byte)(sg * inv);
                dst[oi + 2] = (byte)(sr * inv);
                dst[oi + 3] = 255;

                var addIdx = (Math.Clamp(y + radius + 1, 0, h - 1) * w + x) * 4;
                var remIdx = (Math.Clamp(y - radius, 0, h - 1) * w + x) * 4;
                sb += src[addIdx] - src[remIdx];
                sg += src[addIdx + 1] - src[remIdx + 1];
                sr += src[addIdx + 2] - src[remIdx + 2];
            }
        }
    }
}
