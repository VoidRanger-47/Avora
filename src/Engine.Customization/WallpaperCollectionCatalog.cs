using WinPersonalization.Core;

namespace WinPersonalization.Customization;

public sealed record CuratedWallpaperEntry(
    string Id,
    string Name,
    string Genre,
    string Subtitle,
    string PrimaryHex,
    string AccentHex,
    string FileName);

/// <summary>
/// Curated classic minimal 4K UHD (3840x2160) desktop wallpaper collection.
/// Uses pre-rendered bundled studio JPGs in wallpapers/ when present, and falls back
/// to refined soft-mesh band-dithered RGB24 PNG rendering when generating on demand.
/// </summary>
public static class WallpaperCollectionCatalog
{
    public const int Standard4kWidth = 3840;
    public const int Standard4kHeight = 2160;

    public static IReadOnlyList<CuratedWallpaperEntry> Entries { get; } =
    [
        new("liquid-glass-azure", "Nordic Azure", "Abstract Silk", "Deep sapphire matte glass with sweeping cobalt folds", "#0A1B36", "#5E8CC9", "01-liquid-glass-azure-4k.jpg"),
        new("liquid-glass-pearl", "Porcelain Frost", "Minimal Light", "Sunlit alabaster and pale mist sculpted frosted glass waves", "#F1F5F8", "#B8CADB", "02-liquid-glass-pearl-4k.jpg"),
        new("solaris-horizon", "Solaris Eclipse", "Minimal Dark", "True OLED obsidian horizon with warm champagne rim light", "#030305", "#E6C79C", "03-solaris-horizon-4k.jpg"),
        new("alpine-mist", "Alpine Mist", "Alpine & Nature", "Layered mountain ridges fading into cool silver morning fog", "#2F3946", "#BCC5CE", "04-alpine-mist-4k.jpg"),
        new("desert-linen", "Desert Linen", "Alpine & Nature", "Single sweeping travertine sand dune ridge under pale sky", "#DDDCD6", "#A48B73", "05-desert-linen-4k.jpg"),
        new("still-horizon", "Still Horizon", "Alpine & Nature", "Long-exposure glassy slate seascape at quiet twilight", "#7E94A2", "#CBD2D8", "06-still-horizon-4k.jpg"),
        new("gallery-light", "Gallery Light", "Architectural", "Warm plaster wall washed in soft diagonal morning sunlight", "#D5CCC0", "#F4EFE6", "07-gallery-light-4k.jpg"),
        new("obsidian-arch", "Obsidian Veil", "Architectural", "Charcoal architectural curve lit by subtle alabaster edge light", "#0E1116", "#D6CFC3", "08-obsidian-arch-4k.jpg"),
        new("obsidian-silk", "Obsidian Silk", "Minimal Dark", "Matte graphite satin folds catching cool silver sheen", "#07080B", "#9AA5B4", "09-obsidian-silk-4k.jpg"),
        new("warm-alabaster", "Warm Alabaster", "Minimal Light", "Cream-ivory sculpted matte curves with soft linen shadows", "#ECE6DC", "#C8BAA6", "10-warm-alabaster-4k.jpg"),
        new("deep-forest", "Deep Pine Silk", "Abstract Silk", "Rich dark pine-emerald folds with muted champagne sheen", "#071814", "#C9B48A", "11-deep-forest-4k.jpg"),
        new("midnight-slate", "Midnight Slate", "Abstract Silk", "Deep indigo matte glass curve with soft diffused backlight", "#0A0F1D", "#6F86B8", "12-midnight-slate-4k.jpg")
    ];

    public static IReadOnlyList<string> Genres { get; } =
        ["All", .. Entries.Select(e => e.Genre).Distinct(StringComparer.Ordinal).OrderBy(g => g)];

    public static string ResolveDefaultDirectory()
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "wallpapers");
        if (Directory.Exists(bundled) &&
            (Directory.EnumerateFiles(bundled, "*-4k.jpg").Any() || Directory.EnumerateFiles(bundled, "*-4k.png").Any()))
        {
            return bundled;
        }

        var local = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppMetadata.LocalDataFolderName,
            "wallpapers",
            "4k");
        Directory.CreateDirectory(local);
        return local;
    }

    public static string GetExpectedFilePath(CuratedWallpaperEntry entry, string? directory = null)
    {
        var dir = string.IsNullOrWhiteSpace(directory) ? ResolveDefaultDirectory() : directory;
        return Path.Combine(dir, entry.FileName);
    }

    public static Task<string> EnsureWallpaperAsync(
        CuratedWallpaperEntry entry,
        string? directory = null,
        int width = Standard4kWidth,
        int height = Standard4kHeight,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = GetExpectedFilePath(entry, directory);
            if ((path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)) &&
                HasValidJpegResolution(path, width, height))
            {
                return path;
            }

            var pngPath = Path.ChangeExtension(path, ".png");
            if (Png24Encoder.HasValidPngResolution(pngPath, width, height))
            {
                return pngPath;
            }

            Png24Encoder.WriteRgb24Png(pngPath, width, height, (x, y, w, h) => SampleWallpaperPixel(entry.Id, x, y, w, h));
            return pngPath;
        }, cancellationToken);
    }

    private static bool HasValidJpegResolution(string path, int expectedWidth, int expectedHeight)
    {
        try
        {
            if (!File.Exists(path)) return false;
            using var fs = File.OpenRead(path);
            if (fs.ReadByte() != 0xFF || fs.ReadByte() != 0xD8) return false;

            while (fs.Position < fs.Length)
            {
                var markerPrefix = fs.ReadByte();
                while (markerPrefix == 0xFF) markerPrefix = fs.ReadByte();
                if (markerPrefix < 0) return false;

                var marker = markerPrefix;
                if (marker is 0xD8 or 0xD9 or >= 0xD0 and <= 0xD7) continue;

                var lenHi = fs.ReadByte();
                var lenLo = fs.ReadByte();
                if (lenHi < 0 || lenLo < 0) return false;
                var segLen = (lenHi << 8) | lenLo;
                if (segLen < 2) return false;

                if (marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or 0xC5 or 0xC6 or 0xC7 or 0xC9 or 0xCA or 0xCB or 0xCD or 0xCE or 0xCF)
                {
                    _ = fs.ReadByte(); // precision
                    var hHi = fs.ReadByte();
                    var hLo = fs.ReadByte();
                    var wHi = fs.ReadByte();
                    var wLo = fs.ReadByte();
                    if (wLo < 0) return false;
                    var h = (hHi << 8) | hLo;
                    var w = (wHi << 8) | wLo;
                    return w == expectedWidth && h == expectedHeight;
                }

                fs.Seek(segLen - 2, SeekOrigin.Current);
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<IReadOnlyList<string>> EnsureAllWallpapersAsync(
        string? directory = null,
        int width = Standard4kWidth,
        int height = Standard4kHeight,
        IProgress<(int Completed, int Total, string CurrentName)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var dir = string.IsNullOrWhiteSpace(directory) ? ResolveDefaultDirectory() : directory;
        Directory.CreateDirectory(dir);
        var paths = new List<string>(Entries.Count);

        for (var i = 0; i < Entries.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = Entries[i];
            progress?.Report((i, Entries.Count, entry.Name));
            var path = await EnsureWallpaperAsync(entry, dir, width, height, cancellationToken);
            paths.Add(path);
        }

        progress?.Report((Entries.Count, Entries.Count, "Complete"));
        return paths;
    }

    public static (byte R, byte G, byte B) SampleWallpaperPixel(string id, int px, int py, int w, int h)
    {
        var nx = (double)px / Math.Max(1, w - 1);
        var ny = (double)py / Math.Max(1, h - 1);
        var aspect = (double)w / Math.Max(1, h);
        var cx = (nx - 0.5) * aspect;
        var cy = ny - 0.5;
        // Triangular micro-dithering + subtle analog film grain eliminates 8-bit banding on 4K displays
        var dither = (Hash01(px, py) + Hash01(px + 13, py + 29) - 1.0) * 0.9;
        var grain = (Hash01(px + 71, py + 113) - 0.5) * 2.2;

        double r, g, b;
        switch (id)
        {
            case "liquid-glass-azure":
            {
                var baseT = Math.Clamp(nx * 0.35 + (1.0 - ny) * 0.65, 0, 1);
                r = Lerp(7, 26, baseT);
                g = Lerp(19, 54, baseT);
                b = Lerp(42, 102, baseT);

                var c1 = SoftFold(nx, ny, 0.58 - 0.44 * nx + 0.14 * Math.Sin(nx * 2.6 + 0.4), 0.19, 0.016);
                var c2 = SoftFold(nx, ny, 0.86 - 0.58 * nx + 0.12 * Math.Cos(nx * 2.4 - 0.3), 0.24, 0.014);
                r += c1.Body * 32 + c1.Rim * 62 + c2.Body * 44 + c2.Rim * 78;
                g += c1.Body * 58 + c1.Rim * 88 + c2.Body * 78 + c2.Rim * 112;
                b += c1.Body * 98 + c1.Rim * 118 + c2.Body * 118 + c2.Rim * 138;
                break;
            }
            case "liquid-glass-pearl":
            {
                var t = Math.Clamp(ny * 0.72 + nx * 0.28, 0, 1);
                r = Lerp(248, 224, t);
                g = Lerp(250, 233, t);
                b = Lerp(252, 241, t);

                var w1 = 0.46 + 0.12 * Math.Sin(nx * 4.4 + 0.5);
                var w2 = 0.54 + 0.11 * Math.Cos(nx * 3.9 - 0.4);
                var f1 = SoftFold(nx, ny, w1, 0.22, 0.011);
                var f2 = SoftFold(nx, ny, w2, 0.24, 0.010);
                r -= f1.Shade * 28 + f2.Shade * 22;
                g -= f1.Shade * 20 + f2.Shade * 16;
                b -= f1.Shade * 12 + f2.Shade * 9;
                r += f1.Rim * 18 + f2.Rim * 14;
                g += f1.Rim * 18 + f2.Rim * 14;
                b += f1.Rim * 16 + f2.Rim * 12;
                break;
            }
            case "solaris-horizon":
            {
                r = 2 + ny * 4;
                g = 3 + ny * 5;
                b = 5 + ny * 7;

                var pd = Math.Sqrt(cx * cx + (ny - 1.66) * (ny - 1.66));
                var rad = 1.15;
                if (pd >= rad)
                {
                    var rim = Math.Exp(-(pd - rad) * 48.0);
                    var halo = Math.Exp(-(pd - rad) * 14.0);
                    var centerBias = Math.Exp(-cx * cx * 2.6);
                    r += rim * (145 + 105 * centerBias) + halo * (28 + 38 * centerBias);
                    g += rim * (135 + 82 * centerBias) + halo * (28 + 26 * centerBias);
                    b += rim * (140 + 42 * centerBias) + halo * (34 + 14 * centerBias);
                }
                else
                {
                    var limb = Smoothstep(rad - 0.04, rad, pd);
                    r = Lerp(2, 18, limb * limb);
                    g = Lerp(2, 17, limb * limb);
                    b = Lerp(3, 20, limb * limb);
                }
                break;
            }
            case "alpine-mist":
            {
                r = Lerp(196, 224, ny);
                g = Lerp(202, 226, ny);
                b = Lerp(209, 229, ny);
                for (var layer = 0; layer < 4; layer++)
                {
                    var lt = layer / 3.0;
                    var ridge = 0.56 + layer * 0.08 - 0.09 * Fbm(nx * (2.6 + layer * 0.9) + layer * 4.2, layer * 2.1);
                    if (ny > ridge)
                    {
                        var mist = Math.Exp(-(ny - ridge) * (12.0 - layer * 2.0));
                        r = Lerp(116, 48, lt) + mist * 56;
                        g = Lerp(126, 54, lt) + mist * 58;
                        b = Lerp(138, 64, lt) + mist * 62;
                    }
                }
                break;
            }
            case "desert-linen":
            {
                var ridge = 0.52 - 0.24 * Math.Sin((nx - 0.1) * 1.45) + 0.02 * Math.Sin(nx * 5.0);
                if (ny < ridge)
                {
                    r = Lerp(236, 226, ny);
                    g = Lerp(235, 223, ny);
                    b = Lerp(230, 214, ny);
                }
                else
                {
                    var shadeSplit = 0.48 - 0.26 * Math.Sin((nx - 0.15) * 1.8) + 0.18 * (nx - 0.5);
                    if (ny < ridge + 0.14 && nx < 0.72 + (ny - ridge) * 0.8)
                    {
                        var lit = Math.Clamp((ny - ridge) / 0.18, 0, 1);
                        r = Lerp(218, 198, lit);
                        g = Lerp(196, 174, lit);
                        b = Lerp(170, 146, lit);
                    }
                    else
                    {
                        var sh = Math.Clamp((ny - shadeSplit) * 1.6, 0, 1);
                        r = Lerp(92, 68, sh);
                        g = Lerp(84, 62, sh);
                        b = Lerp(78, 58, sh);
                    }
                }
                break;
            }
            case "still-horizon":
            {
                var hLine = 0.62;
                if (ny < hLine)
                {
                    var st = ny / hLine;
                    r = Lerp(212, 184, st);
                    g = Lerp(218, 196, st);
                    b = Lerp(222, 206, st);
                }
                else
                {
                    var wt = (ny - hLine) / (1.0 - hLine);
                    r = Lerp(136, 108, wt);
                    g = Lerp(154, 128, wt);
                    b = Lerp(166, 140, wt);
                }
                var seam = Math.Exp(-Math.Abs(ny - hLine) * 110.0);
                r = Lerp(r, 148, seam * 0.35);
                g = Lerp(g, 164, seam * 0.35);
                b = Lerp(b, 174, seam * 0.35);
                break;
            }
            case "gallery-light":
            {
                // Warm architectural plaster wall bathed in soft diagonal morning window light
                var plaster = (Fbm(nx * 5.0 + 1.1, ny * 3.8 + 0.4) - 0.5) * 9.0;
                var baseGrad = Math.Clamp(nx * 0.35 + ny * 0.65, 0, 1);
                r = Lerp(236, 198, baseGrad) + plaster;
                g = Lerp(230, 189, baseGrad) + plaster;
                b = Lerp(220, 176, baseGrad) + plaster;

                // Two soft window-pane sunlight diagonals with feathered penumbra
                var diag = (nx * 0.78 + ny * 0.62);
                var beam1 = Smoothstep(0.32, 0.44, diag) * (1.0 - Smoothstep(0.68, 0.84, diag));
                var mullion = 1.0 - 0.62 * Math.Exp(-Math.Pow((nx * 0.92 - ny * 0.38 - 0.24) * 28.0, 2));
                var edgeFade = 1.0 - Smoothstep(0.56, 0.94, ny);
                var light = beam1 * mullion * (0.45 + 0.55 * edgeFade);
                r += light * 26;
                g += light * 23;
                b += light * 16;

                // Subtle deep architectural shadow corner on bottom-left
                var vig = Math.Pow(Math.Max(0, (1.0 - nx) * 0.55 + ny * 0.55 - 0.22), 1.8);
                r -= vig * 24;
                g -= vig * 23;
                b -= vig * 22;
                break;
            }
            case "obsidian-arch":
            {
                // Minimal curved dark stone arch with soft alabaster rim light
                var tone = Math.Clamp(0.25 + (1.0 - ny) * 0.35 + Math.Abs(cx) * 0.2, 0, 1);
                r = Lerp(12, 24, tone);
                g = Lerp(14, 27, tone);
                b = Lerp(18, 33, tone);

                // Outer curved arch frame centered slightly right
                var adx = (nx - 0.54) * aspect;
                var ady = (ny - 0.64) * 1.05;
                var ad = Math.Sqrt(adx * adx + ady * ady);
                var archR = 0.56;
                if (ad < archR)
                {
                    var depth = Smoothstep(archR, archR * 0.52, ad);
                    r = Lerp(22, 8, depth);
                    g = Lerp(24, 9, depth);
                    b = Lerp(29, 12, depth);

                    // Secondary receding inner arch step
                    var ad2 = Math.Sqrt((adx + 0.05) * (adx + 0.05) + (ady + 0.02) * (ady + 0.02));
                    var innerRim = Math.Exp(-Math.Abs(ad2 - 0.37) * 90.0) * Smoothstep(0.25, -0.35, ady) * Smoothstep(-0.4, 0.55, adx);
                    r += innerRim * 92;
                    g += innerRim * 86;
                    b += innerRim * 76;
                }
                var rim = Math.Exp(-Math.Abs(ad - archR) * 68.0) * Smoothstep(0.32, -0.38, ady) * (0.28 + 0.72 * Smoothstep(-0.45, 0.45, adx));
                var bounce = Math.Exp(-Math.Abs(ad - archR) * 11.0) * Smoothstep(0.4, -0.3, ady) * 0.45;
                r += rim * 204 + bounce * 38;
                g += rim * 194 + bounce * 35;
                b += rim * 178 + bounce * 32;
                break;
            }
            case "obsidian-silk":
            {
                // Matte obsidian-graphite overlapping sculpted satin planes with crisp silver rim edges
                var baseGrad = Math.Clamp((1.0 - ny) * 0.55 + (1.0 - nx) * 0.25, 0, 1);
                r = Lerp(5, 16, baseGrad);
                g = Lerp(6, 18, baseGrad);
                b = Lerp(9, 24, baseGrad);

                var c1 = 0.28 + 0.16 * nx + 0.08 * Math.Sin(nx * 3.1 - 0.5);
                var c2 = 0.56 - 0.12 * nx + 0.09 * Math.Sin(nx * 2.6 + 0.7);
                var c3 = 0.80 - 0.24 * nx + 0.06 * Math.Cos(nx * 3.3 - 0.3);

                double[] curves = [c1, c2, c3];
                double[] depthLift = [0.65, 1.0, 0.85];
                double[] edgeStrength = [0.55, 1.0, 0.72];

                for (var i = 0; i < curves.Length; i++)
                {
                    var d = ny - curves[i];
                    var mask = Smoothstep(-0.008, 0.012, d);
                    var falloff = Math.Exp(-Math.Max(0, d) * 3.4);
                    var shadowAbove = Math.Exp(-Math.Pow(Math.Min(0, d) * 14.0, 2)) * (d < 0 ? 1.0 : 0.0);
                    var rim = Math.Exp(-Math.Abs(d) * 92.0) * (0.35 + 0.65 * Smoothstep(0.05, 0.78, i == 0 ? 1.0 - nx : nx));

                    // Ambient occlusion right behind each fold edge
                    r *= 1.0 - shadowAbove * 0.42;
                    g *= 1.0 - shadowAbove * 0.42;
                    b *= 1.0 - shadowAbove * 0.40;

                    var sr = (9 + falloff * 24) * depthLift[i];
                    var sg = (11 + falloff * 27) * depthLift[i];
                    var sb = (15 + falloff * 34) * depthLift[i];
                    r = Lerp(r, sr, mask * 0.88);
                    g = Lerp(g, sg, mask * 0.88);
                    b = Lerp(b, sb, mask * 0.88);

                    r += rim * 76 * edgeStrength[i];
                    g += rim * 82 * edgeStrength[i];
                    b += rim * 96 * edgeStrength[i];
                }

                // Soft studio vignette for quiet desktop balance
                var vig = Math.Clamp((cx * cx * 0.36 + cy * cy * 0.85), 0, 1);
                r *= 1.0 - vig * 0.28;
                g *= 1.0 - vig * 0.28;
                b *= 1.0 - vig * 0.24;
                break;
            }
            case "warm-alabaster":
            {
                // Cream-ivory sculpted matte ceramic wave folds
                var t = Math.Clamp(ny * 0.65 + nx * 0.35, 0, 1);
                r = Lerp(245, 224, t);
                g = Lerp(240, 214, t);
                b = Lerp(231, 199, t);

                var c1 = 0.36 + 0.11 * Math.Sin(nx * 3.4 + 0.25);
                var c2 = 0.66 - 0.09 * Math.Cos(nx * 2.9 - 0.5);
                var d1 = ny - c1;
                var d2 = ny - c2;
                // Soft upper-left lit crests + velvety sandstone shadow troughs
                var s1 = Math.Exp(-d1 * d1 * 32.0) * (d1 > 0 ? 1.0 : -0.65);
                var s2 = Math.Exp(-d2 * d2 * 28.0) * (d2 > 0 ? 1.0 : -0.6);
                var crest1 = Math.Exp(-Math.Pow(d1 * 26.0, 2));
                var crest2 = Math.Exp(-Math.Pow(d2 * 24.0, 2));
                r += -s1 * 26 - s2 * 20 + crest1 * 12 + crest2 * 10;
                g += -s1 * 27 - s2 * 21 + crest1 * 11 + crest2 * 9;
                b += -s1 * 28 - s2 * 22 + crest1 * 9 + crest2 * 7;
                break;
            }
            case "deep-forest":
            {
                // Deep pine-emerald architectural glass curves with subtle champagne edge light
                var glow = Math.Exp(-Math.Pow(Math.Sqrt((nx - 0.68) * (nx - 0.68) * aspect * aspect + (ny - 0.34) * (ny - 0.34)) * 1.4, 2));
                var corner = Math.Exp(-Math.Pow(Math.Sqrt((nx - 0.22) * (nx - 0.22) * aspect * aspect + (ny - 0.78) * (ny - 0.78)) * 1.6, 2));
                r = 4 + glow * 14 + corner * 6;
                g = 15 + glow * 34 + corner * 18;
                b = 12 + glow * 26 + corner * 14;

                var c1 = 0.74 - 0.38 * nx + 0.09 * Math.Sin(nx * 3.2 - 0.4);
                var c2 = 0.90 - 0.30 * nx - 0.07 * Math.Cos(nx * 2.8 + 0.5);

                var d1 = ny - c1;
                var m1 = Smoothstep(-0.008, 0.014, d1);
                var body1 = Math.Exp(-Math.Max(0, d1) * 3.2);
                var rim1 = Math.Exp(-Math.Abs(d1) * 86.0) * (0.28 + 0.72 * Smoothstep(0.08, 0.82, nx));
                var ao1 = Math.Exp(-Math.Pow(Math.Min(0, d1) * 16.0, 2)) * (d1 < 0 ? 1.0 : 0.0);
                r *= 1.0 - ao1 * 0.36;
                g *= 1.0 - ao1 * 0.36;
                b *= 1.0 - ao1 * 0.32;
                r = Lerp(r, 7 + body1 * 18, m1 * 0.90);
                g = Lerp(g, 20 + body1 * 42, m1 * 0.90);
                b = Lerp(b, 16 + body1 * 32, m1 * 0.90);
                r += rim1 * 102;
                g += rim1 * 110;
                b += rim1 * 86;

                var d2 = ny - c2;
                var m2 = Smoothstep(-0.010, 0.016, d2);
                var body2 = Math.Exp(-Math.Max(0, d2) * 4.0);
                var rim2 = Math.Exp(-Math.Abs(d2) * 76.0) * (0.20 + 0.80 * Smoothstep(0.15, 0.9, nx));
                var ao2 = Math.Exp(-Math.Pow(Math.Min(0, d2) * 15.0, 2)) * (d2 < 0 ? 1.0 : 0.0);
                r *= 1.0 - ao2 * 0.38;
                g *= 1.0 - ao2 * 0.38;
                b *= 1.0 - ao2 * 0.34;
                r = Lerp(r, 5 + body2 * 13, m2 * 0.92);
                g = Lerp(g, 16 + body2 * 30, m2 * 0.92);
                b = Lerp(b, 13 + body2 * 23, m2 * 0.92);
                r += rim2 * 64;
                g += rim2 * 76;
                b += rim2 * 62;
                break;
            }
            case "midnight-slate":
            default:
            {
                // Quiet deep midnight-indigo and muted periwinkle soft matte glass curve
                var g1 = Math.Exp(-Math.Pow(Math.Sqrt((nx - 0.76) * (nx - 0.76) * aspect * aspect + (ny - 0.68) * (ny - 0.68)) * 1.45, 2));
                var g2 = Math.Exp(-Math.Pow(Math.Sqrt((nx - 0.24) * (nx - 0.24) * aspect * aspect + (ny - 0.28) * (ny - 0.28)) * 1.65, 2));
                r = 9 + g1 * 38 + g2 * 18;
                g = 14 + g1 * 52 + g2 * 28;
                b = 27 + g1 * 96 + g2 * 56;

                var curve = 0.64 - 0.28 * nx + 0.10 * Math.Sin(nx * 3.5 + 0.3);
                var glass = Smoothstep(-0.02, 0.06, ny - curve);
                var rim = Math.Exp(-Math.Abs(ny - curve) * 72.0) * Smoothstep(0.0, 0.65, nx);
                r += glass * 14 + rim * 64;
                g += glass * 20 + rim * 76;
                b += glass * 36 + rim * 108;
                break;
            }
        }

        return (
            (byte)Math.Clamp((int)Math.Round(r + grain + dither), 0, 255),
            (byte)Math.Clamp((int)Math.Round(g + grain + dither), 0, 255),
            (byte)Math.Clamp((int)Math.Round(b + grain + dither), 0, 255));
    }

    private readonly record struct FoldSample(double Body, double Shade, double Rim);

    private static FoldSample SoftFold(double nx, double ny, double curveY, double width, double rimWidth)
    {
        var d = ny - curveY;
        var body = d >= 0 ? Math.Exp(-d / width) : Math.Exp(-d * d / (0.008));
        var shade = Math.Exp(-d * d / (width * width * 0.65));
        var rim = Math.Exp(-Math.Abs(d) / rimWidth) * (0.45 + 0.55 * Smoothstep(0.0, 0.85, nx));
        return new FoldSample(body, shade, rim);
    }

    private static double Fbm(double x, double y)
    {
        var sum = 0.0;
        var amp = 0.5;
        var freq = 1.0;
        for (var i = 0; i < 4; i++)
        {
            sum += amp * ValueNoise(x * freq, y * freq);
            freq *= 2.02;
            amp *= 0.5;
        }
        return sum;
    }

    private static double ValueNoise(double x, double y)
    {
        var ix = (int)Math.Floor(x);
        var iy = (int)Math.Floor(y);
        var fx = x - ix;
        var fy = y - iy;
        var ux = fx * fx * (3.0 - 2.0 * fx);
        var uy = fy * fy * (3.0 - 2.0 * fy);

        var a = Hash01(ix, iy);
        var b = Hash01(ix + 1, iy);
        var c = Hash01(ix, iy + 1);
        var d = Hash01(ix + 1, iy + 1);
        return Lerp(Lerp(a, b, ux), Lerp(c, d, ux), uy);
    }

    private static double Hash01(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (double)uint.MaxValue;
        }
    }

    private static double Smoothstep(double edge0, double edge1, double x)
    {
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * Math.Clamp(t, 0.0, 1.0);
}
