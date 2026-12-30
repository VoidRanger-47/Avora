using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
#if AVORA_HOSTED
using WinPersonalization.Platform.Windowing;
#endif

namespace AvoraIslandLite
{
    /// <summary>
    /// Real-time optical physics engine for Apple iOS 26-inspired Liquid Glass in Avora Island.
    /// Samples the live desktop wallpaper + app windows directly behind the Island, applies
    /// creamy dual-pass Gaussian-approximated blur, convex Snell's-law refraction with RGB
    /// chromatic dispersion, Schlick Fresnel edge reflections, dual-lobe cursor-reactive
    /// Blinn-Phong specular highlights, and adaptive luminance/color tinting.
    /// </summary>
    internal sealed class IslandLiquidGlassEngine
    {
        private const int SPI_GETDESKWALLPAPER = 0x0073;
        private const int MaxCapW = 680;
        private const int MaxCapH = 420;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SystemParametersInfoW(int uiAction, int uiParam, StringBuilder pvParam, int fWinIni);

        private static readonly object WallLock = new object();
        private static string s_wallPath;
        private static DateTime s_wallWriteUtc;
        private static int s_wallW, s_wallH;
        private static byte[] s_wallBgra;

        private byte[] _capBuf = new byte[0];
        private byte[] _downBuf = new byte[0];
        private byte[] _blurTemp = new byte[0];
        private byte[] _blurBuf = new byte[0];
        private byte[] _outBuf = new byte[0];
        private int _blurW, _blurH;
        private int _outW, _outH;
        private Bitmap _outBmp;
        private bool _hasBackdrop;

        private int _lastX = int.MinValue, _lastY = int.MinValue, _lastW, _lastH;
        private long _lastSampleQpc;
        private long _qpcFreq;

        // Smoothly adapted backdrop luminance & chromaticity for adaptive light/dark glass legibility.
        public float TargetLuma { get; private set; } = 36f;
        public float SmoothLuma { get; private set; } = 36f;
        public float SmoothR { get; private set; } = 36f;
        public float SmoothG { get; private set; } = 42f;
        public float SmoothB { get; private set; } = 60f;
        public float TargetR { get; private set; } = 36f;
        public float TargetG { get; private set; } = 42f;
        public float TargetB { get; private set; } = 60f;

        /// <summary>True when the adapted backdrop directly behind the glass is bright enough for dark ink.</summary>
        public bool PreferDarkInk { get { return SmoothLuma >= 158f; } }

        public IslandLiquidGlassEngine()
        {
            Native.QueryPerformanceFrequency(out _qpcFreq);
        }

        public static void RegisterExcludedWindow(IntPtr hwnd)
        {
#if AVORA_HOSTED
            if (hwnd != IntPtr.Zero) DesktopWindowBackdropSampler.RegisterExcludedWindow(hwnd);
#endif
        }

        public static void UnregisterExcludedWindow(IntPtr hwnd)
        {
#if AVORA_HOSTED
            if (hwnd != IntPtr.Zero) DesktopWindowBackdropSampler.UnregisterExcludedWindow(hwnd);
#endif
        }

        public bool StepAdaptation(float dt)
        {
            float alpha = Math.Min(1f, dt * 11f);
            float dl = Math.Abs(TargetLuma - SmoothLuma);
            float dr = Math.Abs(TargetR - SmoothR);
            float dg = Math.Abs(TargetG - SmoothG);
            float db = Math.Abs(TargetB - SmoothB);
            SmoothLuma += (TargetLuma - SmoothLuma) * alpha;
            SmoothR += (TargetR - SmoothR) * alpha;
            SmoothG += (TargetG - SmoothG) * alpha;
            SmoothB += (TargetB - SmoothB) * alpha;
            return dl > 0.6f || dr > 0.8f || dg > 0.8f || db > 0.8f;
        }

        /// <summary>
        /// Renders the refracted Liquid Glass pill directly onto <paramref name="g"/> at <paramref name="pillRectDip"/>.
        /// </summary>
        public void DrawLiquidGlassPill(
            Graphics g,
            RectangleF pillRectDip,
            float radiusDip,
            int screenX,
            int screenY,
            int screenW,
            int screenH,
            float lightNx,
            float lightNy,
            float opacityFactor,
            bool isExpanded,
            bool hovering)
        {
            if (screenW < 12 || screenH < 12) return;

            // Render optical pass at crisp ~0.60x resolution on expanded (fast <2ms) and ~0.85x on compact pill.
            float scale = isExpanded ? 0.56f : 0.82f;
            int rw = Math.Max(32, Math.Min(460, (int)Math.Round(screenW * scale)));
            int rh = Math.Max(18, Math.Min(230, (int)Math.Round(screenH * scale)));
            float radiusPx = Math.Max(2f, radiusDip * (rw / Math.Max(1f, pillRectDip.Width)));

            long nowQpc;
            Native.QueryPerformanceCounter(out nowQpc);
            bool rectChanged = screenX != _lastX || screenY != _lastY || screenW != _lastW || screenH != _lastH;
            long minInterval = _qpcFreq * (isExpanded ? 240 : 190) / 1000;
            bool shouldResample = !_hasBackdrop || rectChanged || _blurW != rw || _blurH != rh || (nowQpc - _lastSampleQpc) >= minInterval;

            if (shouldResample)
            {
                SampleAndBlurBackdrop(screenX, screenY, screenW, screenH, rw, rh, isExpanded);
                _lastX = screenX;
                _lastY = screenY;
                _lastW = screenW;
                _lastH = screenH;
                _lastSampleQpc = nowQpc;
            }

            float refraction = isExpanded ? 0.92f : 1.32f;
            float bezelDip = isExpanded ? 19f : 13f;
            float bezelPx = bezelDip * (rw / Math.Max(1f, pillRectDip.Width));
            RenderOpticalSurface(rw, rh, radiusPx, bezelPx, lightNx, lightNy, refraction, opacityFactor, isExpanded, hovering);

            if (_outBmp != null)
            {
                var prevInterp = g.InterpolationMode;
                var prevOffset = g.PixelOffsetMode;
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                // Align cleanly over pillRectDip (1px outset compensates the 0.75px SDF inset so outer glow never clips).
                g.DrawImage(_outBmp, pillRectDip.X - 0.6f, pillRectDip.Y - 0.6f, pillRectDip.Width + 1.2f, pillRectDip.Height + 1.2f);
                g.InterpolationMode = prevInterp;
                g.PixelOffsetMode = prevOffset;
            }
        }

        private void SampleAndBlurBackdrop(int screenX, int screenY, int screenW, int screenH, int dstW, int dstH, bool isExpanded)
        {
            int needed = dstW * dstH * 4;
            if (_downBuf.Length != needed) _downBuf = new byte[needed];
            if (_blurTemp.Length != needed) _blurTemp = new byte[needed];
            if (_blurBuf.Length != needed) _blurBuf = new byte[needed];

            EnsureWallpaperLoaded();

            byte[] wall;
            int wallW, wallH;
            lock (WallLock)
            {
                wall = s_wallBgra;
                wallW = s_wallW;
                wallH = s_wallH;
            }

            int monW = Math.Max(1, Native.GetSystemMetrics(Native.SM_CXSCREEN));
            int monH = Math.Max(1, Native.GetSystemMetrics(Native.SM_CYSCREEN));
            if (wall != null && wallW >= 8 && wallH >= 8)
            {
                double nx = Math.Max(0.0, Math.Min(0.99, screenX / (double)monW));
                double ny = Math.Max(0.0, Math.Min(0.99, screenY / (double)monH));
                double nw = Math.Max(0.01, Math.Min(1.0 - nx, screenW / (double)monW));
                double nh = Math.Max(0.01, Math.Min(1.0 - ny, screenH / (double)monH));
                CropBilinear(wall, wallW, wallH, nx, ny, nw, nh, _downBuf, dstW, dstH);
            }
            else
            {
                FillFallbackGradient(_downBuf, dstW, dstH);
            }

#if AVORA_HOSTED
            int capW = Math.Max(8, Math.Min(MaxCapW, screenW));
            int capH = Math.Max(8, Math.Min(MaxCapH, screenH));
            int capBytes = capW * capH * 4;
            if (_capBuf.Length != capBytes) _capBuf = new byte[capBytes];
            ResampleBilinear(_downBuf, dstW, dstH, _capBuf, capW, capH);
            if (DesktopWindowBackdropSampler.CompositeVisibleWindowsIntoBgra(screenX, screenY, capW, capH, _capBuf))
            {
                ResampleBilinear(_capBuf, capW, capH, _downBuf, dstW, dstH);
            }
#endif

            _blurW = dstW;
            _blurH = dstH;
            // Creamy multi-pass separable box blur approximating a true wide optical Gaussian PSF.
            int r1 = isExpanded ? 14 : 6;
            int r2 = isExpanded ? 12 : 5;
            BoxBlurH(_downBuf, _blurTemp, dstW, dstH, r1);
            BoxBlurV(_blurTemp, _blurBuf, dstW, dstH, r1);
            BoxBlurH(_blurBuf, _blurTemp, dstW, dstH, r2);
            BoxBlurV(_blurTemp, _blurBuf, dstW, dstH, r2);
            if (isExpanded)
            {
                int r3 = 10;
                BoxBlurH(_blurBuf, _blurTemp, dstW, dstH, r3);
                BoxBlurV(_blurTemp, _blurBuf, dstW, dstH, r3);
            }

            _hasBackdrop = true;
            ComputeAdaptiveStats(_blurBuf, dstW, dstH);
        }

        private void ComputeAdaptiveStats(byte[] bgra, int w, int h)
        {
            long sr = 0, sg = 0, sb = 0, count = 0;
            int sx = Math.Max(1, w / 16);
            int sy = Math.Max(1, h / 8);
            for (int y = 0; y < h; y += sy)
            {
                int row = y * w * 4;
                for (int x = 0; x < w; x += sx)
                {
                    int i = row + x * 4;
                    sb += bgra[i];
                    sg += bgra[i + 1];
                    sr += bgra[i + 2];
                    count++;
                }
            }
            if (count > 0)
            {
                float r = sr / (float)count;
                float g = sg / (float)count;
                float b = sb / (float)count;
                TargetR = r;
                TargetG = g;
                TargetB = b;
                TargetLuma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                if (SmoothLuma == 36f && _lastX == int.MinValue)
                {
                    SmoothLuma = TargetLuma;
                    SmoothR = r; SmoothG = g; SmoothB = b;
                }
            }
        }

        private void RenderOpticalSurface(
            int w,
            int h,
            float cornerRadius,
            float bezelPx,
            float lightNx,
            float lightNy,
            float refractionStrength,
            float opacityFactor,
            bool isExpanded,
            bool hovering)
        {
            EnsureOutputBitmap(w, h);

            float hw = w * 0.5f;
            float hh = h * 0.5f;
            float pad = 0.85f;
            float r = Math.Max(2f, Math.Min(Math.Min(hw - pad, hh - pad), cornerRadius));
            float bx = Math.Max(0f, hw - pad - r);
            float by = Math.Max(0f, hh - pad - r);
            float bezel = Math.Max(6f, Math.Min(Math.Min(hw, hh) * 0.65f, bezelPx));

            // Normalize cursor-reactive key light + opposite internal bounce light.
            float l1Len = (float)Math.Sqrt(lightNx * lightNx + lightNy * lightNy + 0.56f * 0.56f);
            float l1x = lightNx / l1Len;
            float l1y = lightNy / l1Len;
            float l1z = 0.56f / l1Len;
            float l2x = -l1x * 0.90f;
            float l2y = -l1y * 0.90f;
            float l2z = 0.48f;

            float h1x = l1x, h1y = l1y, h1z = l1z + 1f;
            float h1Len = (float)Math.Sqrt(h1x * h1x + h1y * h1y + h1z * h1z);
            h1x /= h1Len; h1y /= h1Len; h1z /= h1Len;

            float h2x = l2x, h2y = l2y, h2z = l2z + 1f;
            float h2Len = (float)Math.Sqrt(h2x * h2x + h2y * h2y + h2z * h2z);
            h2x /= h2Len; h2y /= h2Len; h2z /= h2Len;

            bool isLightBg = PreferDarkInk;
            float dispScale = bezel * 0.44f * refractionStrength;
            byte[] src = _blurBuf;
            int sw = _blurW, sh = _blurH;
            byte[] dst = _outBuf;

            // Unified Avora sapphire-obsidian dark / glacier-porcelain light absorption veil.
            float veil = isLightBg
                ? (isExpanded ? 0.58f : 0.36f)
                : (isExpanded ? 0.56f : 0.34f);
            float veilR = isLightBg ? 246f : 13f;
            float veilG = isLightBg ? 249f : 18f;
            float veilB = isLightBg ? 255f : 30f;
            float hoverLift = hovering ? 10f : 0f;
            float baseAlphaScale = Math.Max(0.68f, Math.Min(1.0f, opacityFactor));

            for (int y = 0; y < h; y++)
            {
                float py = y + 0.5f - hh;
                float nyNorm = y / Math.Max(1f, h - 1f);
                // Top-to-bottom internal optical falloff (subtle lit dome above, grounded base below).
                float domeShade = 1.0f + (0.5f - nyNorm) * (isLightBg ? 0.08f : 0.14f);

                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f - hw;
                    int oi = (y * w + x) * 4;

                    float qx = Math.Abs(px) - bx;
                    float qy = Math.Abs(py) - by;
                    float ox = Math.Max(qx, 0f);
                    float oy = Math.Max(qy, 0f);
                    float outDist = (float)Math.Sqrt(ox * ox + oy * oy);
                    float inDist = Math.Min(Math.Max(qx, qy), 0f);
                    float d = outDist + inDist - r;

                    float coverage = Clamp01(0.5f - d * 1.05f);
                    if (coverage <= 0.004f)
                    {
                        dst[oi] = 0; dst[oi + 1] = 0; dst[oi + 2] = 0; dst[oi + 3] = 0;
                        continue;
                    }

                    // Analytic outward SDF normal.
                    float gx, gy;
                    if (outDist > 0.0001f)
                    {
                        gx = (px >= 0f ? ox : -ox) / outDist;
                        gy = (py >= 0f ? oy : -oy) / outDist;
                    }
                    else if (qx > qy)
                    {
                        gx = px >= 0f ? 1f : -1f; gy = 0f;
                    }
                    else
                    {
                        gx = 0f; gy = py >= 0f ? 1f : -1f;
                    }

                    // Smooth convex liquid-meniscus bezel profile.
                    float depth = Math.Max(0f, Math.Min(bezel, -d));
                    float u = 1f - depth / bezel;
                    float slope = u * u * (2.25f - 1.25f * u);
                    float nx = gx * slope * 0.88f;
                    float ny = gy * slope * 0.88f;
                    float nz = (float)Math.Sqrt(Math.Max(0.06f, 1f - nx * nx - ny * ny));

                    // Snell's-law RGB chromatic dispersion refraction + delicate center magnification.
                    float mag = 1f - (isExpanded ? 0.018f : 0.048f) * (1f - u);
                    float magX = px * mag + hw;
                    float magY = py * mag + hh;
                    float rMag = slope * dispScale;

                    float cr = SampleBilinearChannel(src, sw, sh, magX - gx * rMag * 0.76f, magY - gy * rMag * 0.76f, 2);
                    float cg = SampleBilinearChannel(src, sw, sh, magX - gx * rMag * 1.00f, magY - gy * rMag * 1.00f, 1);
                    float cb = SampleBilinearChannel(src, sw, sh, magX - gx * rMag * 1.28f, magY - gy * rMag * 1.28f, 0);

                    // Luminous optical color transmission boost (vibrant glass, never muddy gray).
                    float lum = 0.2126f * cr + 0.7152f * cg + 0.0722f * cb;
                    float sat = isExpanded ? 1.28f : 1.46f;
                    cr = Clamp255(lum + (cr - lum) * sat);
                    cg = Clamp255(lum + (cg - lum) * sat);
                    cb = Clamp255(lum + (cb - lum) * sat);

                    // Blend delicate absorption/scatter veil + directional dome light.
                    cr = (cr * (1f - veil) + veilR * veil) * domeShade + hoverLift;
                    cg = (cg * (1f - veil) + veilG * veil) * domeShade + hoverLift;
                    cb = (cb * (1f - veil) + veilB * veil) * domeShade + hoverLift;

                    // Schlick Fresnel grazing reflection.
                    float oneMinusNz = 1f - nz;
                    float om2 = oneMinusNz * oneMinusNz;
                    float fresnel = 0.03f + 0.97f * (om2 * om2 * oneMinusNz);

                    // Dual-lobe Blinn-Phong specular reflection strictly masked to the curved bevel
                    // so moving across the reading center never washes out text/icons!
                    float bevelMask = Clamp01(u * u * 1.35f);
                    float nh1 = Math.Max(0f, nx * h1x + ny * h1y + nz * h1z);
                    float nh2 = Math.Max(0f, nx * h2x + ny * h2y + nz * h2z);
                    float spec1 = ((float)Math.Pow(nh1, 34.0) * 0.36f + (float)Math.Pow(nh1, 9.0) * 0.06f) * bevelMask;
                    float spec2 = (float)Math.Pow(nh2, 22.0) * 0.20f * bevelMask;

                    // Crisp double-sided specular edge rim hugging the SDF boundary.
                    float rd = d + 0.85f;
                    float rimBand = (float)Math.Exp(-(rd * rd) * 2.15f);
                    float rimDir1 = Math.Max(0f, gx * l1x + gy * l1y);
                    float rimDir2 = Math.Max(0f, gx * l2x + gy * l2y);
                    float rimStrength = rimBand * (0.24f + 0.76f * (rimDir1 * 1.15f + rimDir2 * 0.85f));

                    // Chromatic iridescent dispersion edge shimmer (cool cyan-blue + warm soft rose).
                    float idist = d + 2.1f;
                    float innerBand = (float)Math.Exp(-(idist * idist) * 0.58f);
                    float iridShift = 0.5f + 0.5f * (gx * 0.7f - gy * 0.7f);
                    float iridR = innerBand * (0.04f + 0.08f * (1f - iridShift));
                    float iridG = innerBand * 0.08f;
                    float iridB = innerBand * (0.06f + 0.10f * iridShift);

                    // Top curved liquid meniscus light lip + grounded bottom thickness shade.
                    float topT = (y + 0.5f) / Math.Max(3f, h * (isExpanded ? 0.12f : 0.32f));
                    float topLip = (float)Math.Exp(-(topT * topT)) * (1f - u * 0.30f) * (isLightBg ? 0.12f : 0.08f);
                    float botT = (h - (y + 0.5f)) / Math.Max(3f, h * (isExpanded ? 0.08f : 0.20f));
                    float botShade = (float)Math.Exp(-(botT * botT)) * (isLightBg ? 0.08f : 0.16f);

                    float addWhite = (fresnel * 0.22f + spec1 + spec2 + rimStrength * 0.88f + topLip) * 255f;
                    cr = cr * (1f - botShade) + addWhite + iridR * 255f;
                    cg = cg * (1f - botShade) + addWhite + iridG * 255f;
                    cb = cb * (1f - botShade) + addWhite + iridB * 255f;

                    float glassAlpha = Clamp01(coverage * ((isExpanded ? 0.86f : 0.78f) * baseAlphaScale) + rimBand * coverage * 0.20f);
                    dst[oi] = (byte)Clamp255(Clamp255(cb) * glassAlpha);
                    dst[oi + 1] = (byte)Clamp255(Clamp255(cg) * glassAlpha);
                    dst[oi + 2] = (byte)Clamp255(Clamp255(cr) * glassAlpha);
                    dst[oi + 3] = (byte)Clamp255(glassAlpha * 255f);
                }
            }

            var bmpData = _outBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                if (bmpData.Stride == w * 4)
                {
                    Marshal.Copy(dst, 0, bmpData.Scan0, dst.Length);
                }
                else
                {
                    for (int y = 0; y < h; y++)
                        Marshal.Copy(dst, y * w * 4, bmpData.Scan0 + y * bmpData.Stride, w * 4);
                }
            }
            finally
            {
                _outBmp.UnlockBits(bmpData);
            }
        }

        private void EnsureOutputBitmap(int w, int h)
        {
            int needed = w * h * 4;
            if (_outBuf.Length != needed) _outBuf = new byte[needed];
            if (_outBmp == null || _outW != w || _outH != h)
            {
                if (_outBmp != null) _outBmp.Dispose();
                _outW = w;
                _outH = h;
                _outBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            }
        }

        private static void EnsureWallpaperLoaded()
        {
            try
            {
                var sb = new StringBuilder(520);
                if (!SystemParametersInfoW(SPI_GETDESKWALLPAPER, sb.Capacity, sb, 0)) return;
                string path = sb.ToString().Trim();
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                DateTime mtime = File.GetLastWriteTimeUtc(path);

                lock (WallLock)
                {
                    if (s_wallBgra != null && string.Equals(s_wallPath, path, StringComparison.OrdinalIgnoreCase) && s_wallWriteUtc == mtime)
                        return;
                }

                using (var srcBmp = new Bitmap(path))
                {
                    int tw = Math.Min(640, Math.Max(64, srcBmp.Width));
                    int th = Math.Max(36, (int)Math.Round(srcBmp.Height * (tw / (double)Math.Max(1, srcBmp.Width))));
                    using (var small = new Bitmap(tw, th, PixelFormat.Format32bppPArgb))
                    {
                        using (var g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = InterpolationMode.Bilinear;
                            g.DrawImage(srcBmp, 0, 0, tw, th);
                        }
                        var buf = new byte[tw * th * 4];
                        var data = small.LockBits(new Rectangle(0, 0, tw, th), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                        try
                        {
                            for (int y = 0; y < th; y++)
                                Marshal.Copy(data.Scan0 + y * data.Stride, buf, y * tw * 4, tw * 4);
                        }
                        finally { small.UnlockBits(data); }

                        lock (WallLock)
                        {
                            s_wallPath = path;
                            s_wallWriteUtc = mtime;
                            s_wallW = tw;
                            s_wallH = th;
                            s_wallBgra = buf;
                        }
                    }
                }
            }
            catch { }
        }

        private static void FillFallbackGradient(byte[] dst, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                float ny = y / Math.Max(1f, h - 1f);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / Math.Max(1f, w - 1f);
                    float diag = 0.5f + 0.5f * (float)Math.Sin((nx * 4.2f + ny * 2.5f));
                    int i = (y * w + x) * 4;
                    dst[i] = (byte)(64 + diag * 44);
                    dst[i + 1] = (byte)(40 + diag * 32);
                    dst[i + 2] = (byte)(36 + (1f - diag) * 40);
                    dst[i + 3] = 255;
                }
            }
        }

        private static void CropBilinear(byte[] src, int sw, int sh, double nx, double ny, double nw, double nh, byte[] dst, int dw, int dh)
        {
            double x0d = nx * sw, y0d = ny * sh;
            double sx = Math.Max(1.0, nw * sw) / dw;
            double sy = Math.Max(1.0, nh * sh) / dh;
            for (int y = 0; y < dh; y++)
            {
                float fy = (float)(y0d + (y + 0.5) * sy - 0.5);
                for (int x = 0; x < dw; x++)
                {
                    float fx = (float)(x0d + (x + 0.5) * sx - 0.5);
                    int i = (y * dw + x) * 4;
                    dst[i] = (byte)SampleBilinearChannel(src, sw, sh, fx, fy, 0);
                    dst[i + 1] = (byte)SampleBilinearChannel(src, sw, sh, fx, fy, 1);
                    dst[i + 2] = (byte)SampleBilinearChannel(src, sw, sh, fx, fy, 2);
                    dst[i + 3] = 255;
                }
            }
        }

        private static void ResampleBilinear(byte[] src, int sw, int sh, byte[] dst, int dw, int dh)
        {
            CropBilinear(src, sw, sh, 0.0, 0.0, 1.0, 1.0, dst, dw, dh);
        }

        private static float SampleBilinearChannel(byte[] src, int w, int h, float fx, float fy, int ch)
        {
            if (fx < 0f) fx = 0f; else if (fx > w - 1.001f) fx = w - 1.001f;
            if (fy < 0f) fy = 0f; else if (fy > h - 1.001f) fy = h - 1.001f;
            int x0 = (int)fx, y0 = (int)fy;
            int x1 = x0 + 1 < w ? x0 + 1 : x0;
            int y1 = y0 + 1 < h ? y0 + 1 : y0;
            float tx = fx - x0, ty = fy - y0;
            float top = src[(y0 * w + x0) * 4 + ch] + (src[(y0 * w + x1) * 4 + ch] - src[(y0 * w + x0) * 4 + ch]) * tx;
            float bot = src[(y1 * w + x0) * 4 + ch] + (src[(y1 * w + x1) * 4 + ch] - src[(y1 * w + x0) * 4 + ch]) * tx;
            return top + (bot - top) * ty;
        }

        private static void BoxBlurH(byte[] src, byte[] dst, int w, int h, int radius)
        {
            float inv = 1f / (radius * 2 + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float sr = 0, sg = 0, sb = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int cx = k < 0 ? 0 : (k >= w ? w - 1 : k);
                    int i = (row + cx) * 4;
                    sb += src[i]; sg += src[i + 1]; sr += src[i + 2];
                }
                for (int x = 0; x < w; x++)
                {
                    int oi = (row + x) * 4;
                    dst[oi] = (byte)(sb * inv);
                    dst[oi + 1] = (byte)(sg * inv);
                    dst[oi + 2] = (byte)(sr * inv);
                    dst[oi + 3] = 255;

                    int ax = x + radius + 1; if (ax >= w) ax = w - 1;
                    int rx = x - radius; if (rx < 0) rx = 0;
                    int ai = (row + ax) * 4;
                    int ri = (row + rx) * 4;
                    sb += src[ai] - src[ri];
                    sg += src[ai + 1] - src[ri + 1];
                    sr += src[ai + 2] - src[ri + 2];
                }
            }
        }

        private static void BoxBlurV(byte[] src, byte[] dst, int w, int h, int radius)
        {
            float inv = 1f / (radius * 2 + 1);
            for (int x = 0; x < w; x++)
            {
                float sr = 0, sg = 0, sb = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int cy = k < 0 ? 0 : (k >= h ? h - 1 : k);
                    int i = (cy * w + x) * 4;
                    sb += src[i]; sg += src[i + 1]; sr += src[i + 2];
                }
                for (int y = 0; y < h; y++)
                {
                    int oi = (y * w + x) * 4;
                    dst[oi] = (byte)(sb * inv);
                    dst[oi + 1] = (byte)(sg * inv);
                    dst[oi + 2] = (byte)(sr * inv);
                    dst[oi + 3] = 255;

                    int ay = y + radius + 1; if (ay >= h) ay = h - 1;
                    int ry = y - radius; if (ry < 0) ry = 0;
                    int ai = (ay * w + x) * 4;
                    int ri = (ry * w + x) * 4;
                    sb += src[ai] - src[ri];
                    sg += src[ai + 1] - src[ri + 1];
                    sr += src[ai + 2] - src[ri + 2];
                }
            }
        }

        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        private static float Clamp255(float v) { return v < 0f ? 0f : (v > 255f ? 255f : v); }

        public void Dispose()
        {
            if (_outBmp != null) { _outBmp.Dispose(); _outBmp = null; }
            _hasBackdrop = false;
        }
    }
}
