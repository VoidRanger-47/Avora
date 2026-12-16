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
/// Curated multi-genre 4K UHD (3840x2160) procedural wallpaper studio collection.
/// Renders lossless banded-dithered RGB24 PNG assets via pure .NET 8 parallel scanlines.
/// </summary>
public static class WallpaperCollectionCatalog
{
    public const int Standard4kWidth = 3840;
    public const int Standard4kHeight = 2160;

    public static IReadOnlyList<CuratedWallpaperEntry> Entries { get; } =
    [
        new("liquid-glass-azure", "iOS Liquid Glass Azure", "Liquid Glass", "Translucent sapphire caustic ribbons & specular crystal rims", "#061630", "#38B6FF", "01-liquid-glass-azure-4k.png"),
        new("liquid-glass-pearl", "Liquid Glass Pearl", "Liquid Glass", "Daylight frosted ice, pearl glow, and sky refraction arcs", "#DCEEFF", "#007AFF", "02-liquid-glass-pearl-4k.png"),
        new("solaris-horizon", "Solaris Horizon", "Space & Cosmos", "Eclipse crescent rim over cyan atmosphere and starlight", "#030712", "#FFB347", "03-solaris-horizon-4k.png"),
        new("andromeda-nebula", "Andromeda Nebula", "Space & Cosmos", "Layered FBM violet cosmic dust clouds and pinpoint starfield", "#080618", "#C084FC", "04-andromeda-nebula-4k.png"),
        new("boreal-aurora", "Boreal Aurora", "Nature & Landscapes", "Vertical shimmering emerald aurora curtains over alpine peaks", "#04141C", "#34D399", "05-boreal-aurora-4k.png"),
        new("alpine-dawn-mist", "Alpine Dawn Mist", "Nature & Landscapes", "Five atmospheric mountain ridgelines bathed in warm peach sunrise", "#1E2238", "#FF9E7D", "06-alpine-dawn-mist-4k.png"),
        new("midnight-ocean", "Midnight Ocean Swell", "Nature & Landscapes", "Moonlit deep teal ocean swells with silver water shimmer", "#03161E", "#67E8F9", "07-midnight-ocean-4k.png"),
        new("tokyo-cyber-neon", "Tokyo Cyber Neon", "Cyberpunk & Neon", "Perspective synth grid, neon magenta horizon sun & monoliths", "#0D051F", "#FF2A85", "08-tokyo-cyber-neon-4k.png"),
        new("synthwave-outrun", "Synthwave Outrun", "Cyberpunk & Neon", "Sunset tangerine wireframe sun over chrome twilight peaks", "#160726", "#FF7B29", "09-synthwave-outrun-4k.png"),
        new("wabi-sabi-sand", "Wabi-Sabi Sand", "Minimal & Architectural", "Sculpted warm Zen stone ripples with soft raking sunlight", "#DFDBD0", "#C74B37", "10-wabi-sabi-sand-4k.png"),
        new("swiss-monolith", "Swiss Geometric Sun", "Minimal & Architectural", "Clean asymmetric Bauhaus planes with terracotta solar disc", "#1A1C20", "#E06D53", "11-swiss-monolith-4k.png"),
        new("oled-obsidian-rings", "OLED Obsidian Rings", "Dark & AMOLED", "True OLED black canvas with fine satin metallic concentric arcs", "#040406", "#F59E0B", "12-oled-obsidian-rings-4k.png"),
        new("bioluminescent-deep", "Bioluminescent Silk", "Abstract Fluid", "Organic glowing cobalt and seafoam silk waves in deep water", "#050D22", "#22D3EE", "13-bioluminescent-silk-4k.png"),
        new("molten-amber-jade", "Molten Amber & Jade", "Abstract Fluid", "Signature emerald #09251C & warm amber #A55704 marble folds", "#09251C", "#F3D2AF", "14-molten-amber-jade-4k.png"),
        new("prismatic-bokeh", "Prismatic Bokeh Bloom", "Abstract Fluid", "Optical out-of-focus glass light orbs across plum twilight", "#170C24", "#F472B6", "15-prismatic-bokeh-4k.png"),
        new("crystal-facets", "Isometric Crystal Shards", "Geometric & Tech", "Lit low-poly faceted emerald & teal crystalline planes", "#071B20", "#2DD4BF", "16-crystal-facets-4k.png"),
        new("nordic-topo-map", "Nordic Topographic Map", "Geometric & Tech", "High-precision elevation contour isolines with copper ridges", "#0C181C", "#D97706", "17-nordic-topo-map-4k.png"),
        new("botanical-fronds", "Botanical Dawn Mist", "Minimal & Architectural", "Ivory parchment backdrop with layered sage silhouettes & gold rim", "#F4EAD8", "#2B5B48", "18-botanical-fronds-4k.png")
    ];

    public static IReadOnlyList<string> Genres { get; } =
        ["All", .. Entries.Select(e => e.Genre).Distinct(StringComparer.Ordinal).OrderBy(g => g)];

    public static string ResolveDefaultDirectory()
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "wallpapers");
        if (Directory.Exists(bundled) && Directory.EnumerateFiles(bundled, "*-4k.png").Any())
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
            if (Png24Encoder.HasValidPngResolution(path, width, height))
            {
                return path;
            }

            Png24Encoder.WriteRgb24Png(path, width, height, (x, y, w, h) => SampleWallpaperPixel(entry.Id, x, y, w, h));
            return path;
        }, cancellationToken);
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
        // Triangular micro-dithering (+/- 0.75 LSB) prevents 8-bit contour banding across 4K smooth skies
        var dither = (Hash01(px, py) + Hash01(px + 13, py + 29) - 1.0) * 0.72;

        double r = 0, g = 0, b = 0;
        switch (id)
        {
            case "liquid-glass-azure":
            {
                var w1 = 0.56 + 0.17 * Math.Sin(nx * 3.6 + 0.4) - 0.06 * nx;
                var w2 = 0.36 + 0.14 * Math.Cos(nx * 4.4 - 0.7);
                var w3 = 0.74 + 0.11 * Math.Sin(nx * 2.8 + 1.9);
                var c1 = Math.Exp(-Math.Pow((ny - w1) * 5.2, 2));
                var c2 = Math.Exp(-Math.Pow((ny - w2) * 6.0, 2));
                var c3 = Math.Exp(-Math.Pow((ny - w3) * 4.6, 2));
                var rim1 = Math.Exp(-Math.Abs(ny - (w1 + 0.015)) * 85.0);
                var rim2 = Math.Exp(-Math.Abs(ny - (w2 - 0.012)) * 95.0);
                var bloom = Math.Max(0, 1.0 - Math.Sqrt(cx * cx + cy * cy) * 0.95);
                r = 6 + c2 * 48 + c1 * 24 + c3 * 16 + rim1 * 125 + rim2 * 95 + bloom * 16;
                g = 16 + c1 * 116 + c2 * 64 + c3 * 72 + rim1 * 185 + rim2 * 155 + bloom * 46;
                b = 42 + c1 * 172 + c2 * 155 + c3 * 135 + rim1 * 210 + rim2 * 195 + bloom * 96;
                break;
            }
            case "liquid-glass-pearl":
            {
                var w1 = 0.58 + 0.15 * Math.Sin(nx * 3.8 + 0.6);
                var w2 = 0.34 + 0.13 * Math.Cos(nx * 4.5 - 0.5);
                var c1 = Math.Exp(-Math.Pow((ny - w1) * 4.8, 2));
                var c2 = Math.Exp(-Math.Pow((ny - w2) * 5.5, 2));
                var rim = Math.Exp(-Math.Abs(ny - w1) * 70.0);
                var dome = Math.Max(0, 1.0 - Math.Sqrt((nx - 0.3) * (nx - 0.3) + (ny - 0.25) * (ny - 0.25)) * 1.1);
                r = 210 + c2 * 28 - c1 * 44 + dome * 28 + rim * 24;
                g = 230 + c1 * 16 + c2 * 14 + dome * 18 + rim * 20;
                b = 247 + c1 * 6 + dome * 7 + rim * 8;
                break;
            }
            case "solaris-horizon":
            {
                // Deep space backdrop + starfield
                var stars = Starfield(px, py, density: 0.9972);
                r = 4 + ny * 8 + stars * 210;
                g = 7 + ny * 16 + stars * 225;
                b = 18 + ny * 34 + stars * 250;

                // Dark planet sphere obscuring lower arc + cyan/amber horizon limb
                var pd = Math.Sqrt(cx * cx + (ny - 1.12) * (ny - 1.12));
                var planetRadius = 0.88;
                if (pd < planetRadius)
                {
                    var shade = Smoothstep(planetRadius - 0.025, planetRadius, pd);
                    r = Lerp(2, 18, shade);
                    g = Lerp(4, 34, shade);
                    b = Lerp(10, 58, shade);
                }
                else
                {
                    var atmo = Math.Exp(-(pd - planetRadius) * 24.0);
                    var wideGlow = Math.Exp(-(pd - planetRadius) * 6.5);
                    var sunSide = Smoothstep(-0.35, 0.45, cx);
                    r += atmo * Lerp(40, 255, sunSide) + wideGlow * Lerp(12, 85, sunSide);
                    g += atmo * Lerp(190, 185, sunSide) + wideGlow * Lerp(70, 55, sunSide);
                    b += atmo * Lerp(255, 110, sunSide) + wideGlow * Lerp(135, 42, sunSide);
                }
                break;
            }
            case "andromeda-nebula":
            {
                var f1 = Fbm(nx * 4.2 + 1.3, ny * 2.4 + 0.7);
                var f2 = Fbm(nx * 8.5 - 2.1, ny * 5.0 + 3.4);
                var band = Math.Exp(-Math.Pow((ny - (0.52 - 0.22 * (nx - 0.5) + (f1 - 0.5) * 0.28)) * 4.2, 2));
                var core = Math.Exp(-Math.Pow(Math.Sqrt(cx * cx + cy * cy) * 2.6, 2));
                var stars = Starfield(px, py, density: 0.9964);
                r = 7 + band * (88 + f2 * 120) + core * 135 + stars * 235;
                g = 6 + band * (34 + f2 * 56) + core * 95 + stars * 230;
                b = 20 + band * (138 + f1 * 90) + core * 185 + stars * 255;
                break;
            }
            case "boreal-aurora":
            {
                var stars = Starfield(px, py, density: 0.9978);
                r = 4 + (1.0 - ny) * 6 + stars * 195;
                g = 12 + ny * 18 + stars * 220;
                b = 24 + ny * 28 + stars * 245;

                // Vertical aurora curtains
                var curtainCurve = 0.36 + 0.11 * Math.Sin(nx * 5.5 + 0.4) + 0.06 * Math.Cos(nx * 11.2);
                var rayNoise = ValueNoise(nx * 42.0, ny * 2.5);
                var distFromCurtain = ny - curtainCurve;
                if (distFromCurtain > -0.26 && distFromCurtain < 0.22)
                {
                    var vEnv = Math.Exp(-Math.Pow((distFromCurtain + 0.05) * 8.5, 2));
                    var rays = 0.55 + 0.45 * Math.Sin(nx * 58.0 + rayNoise * 6.0);
                    var intensity = vEnv * rays;
                    var violetTop = Smoothstep(0.05, -0.20, distFromCurtain);
                    r += intensity * Lerp(22, 130, violetTop);
                    g += intensity * Lerp(230, 88, violetTop);
                    b += intensity * Lerp(155, 210, violetTop);
                }

                // Layered alpine silhouette in foreground
                var ridge = 0.80 - 0.09 * Math.Abs(Math.Sin(nx * 7.8 + 0.2)) - 0.04 * ValueNoise(nx * 24.0, 2.5);
                if (ny > ridge)
                {
                    r = 5;
                    g = 11;
                    b = 17;
                }
                break;
            }
            case "alpine-dawn-mist":
            {
                // Peach / lavender sunrise sky
                var sunD = Math.Sqrt((nx - 0.68) * (nx - 0.68) * aspect * aspect + (ny - 0.28) * (ny - 0.28));
                var sunGlow = Math.Exp(-sunD * 3.8);
                r = Lerp(46, 248, ny * 0.72) + sunGlow * 95;
                g = Lerp(56, 178, ny * 0.76) + sunGlow * 75;
                b = Lerp(94, 152, ny * 0.55) + sunGlow * 35;

                // Five atmospheric depth mountain layers
                for (var layer = 0; layer < 5; layer++)
                {
                    var t = layer / 4.0;
                    var baseH = 0.46 + layer * 0.095;
                    var freq = 4.2 + layer * 1.9;
                    var hRidge = baseH - 0.085 * ValueNoise(nx * freq + layer * 7.3, layer * 3.1)
                                       - 0.04 * Math.Sin(nx * (freq * 1.7) + layer * 1.4);
                    if (ny > hRidge)
                    {
                        var mist = Math.Exp(-(ny - hRidge) * (16.0 - layer * 2.0));
                        var lr = Lerp(96, 18, t) + mist * 58;
                        var lg = Lerp(84, 24, t) + mist * 44;
                        var lb = Lerp(116, 40, t) + mist * 50;
                        r = lr;
                        g = lg;
                        b = lb;
                    }
                }
                break;
            }
            case "midnight-ocean":
            {
                // Moon & sky
                var horizon = 0.44;
                if (ny < horizon)
                {
                    var skyT = ny / horizon;
                    r = Lerp(5, 16, skyT);
                    g = Lerp(18, 48, skyT);
                    b = Lerp(32, 72, skyT);
                    var moonD = Math.Sqrt((nx - 0.52) * (nx - 0.52) * aspect * aspect + (ny - 0.24) * (ny - 0.24));
                    var moonHalo = Math.Exp(-moonD * 7.0);
                    var moonDisc = 1.0 - Smoothstep(0.055, 0.062, moonD);
                    r += moonHalo * 45 + moonDisc * 210;
                    g += moonHalo * 95 + moonDisc * 225;
                    b += moonHalo * 120 + moonDisc * 235;
                }
                else
                {
                    var wt = (ny - horizon) / (1.0 - horizon);
                    var swell = Math.Sin(ny * 62.0 / (0.25 + wt) + Math.Sin(nx * 9.0) * 1.6);
                    var ripple = ValueNoise(nx * 28.0, ny * 46.0);
                    var moonColumn = Math.Exp(-Math.Pow((nx - 0.52) * (11.5 - wt * 7.0), 2));
                    var crest = Math.Pow(Math.Max(0, swell * 0.5 + 0.5), 3.0) * (0.35 + 0.65 * ripple);
                    r = 4 + wt * 6 + moonColumn * crest * 175 + crest * 12;
                    g = 22 + wt * 28 + moonColumn * crest * 205 + crest * 46;
                    b = 38 + wt * 36 + moonColumn * crest * 220 + crest * 64;
                }
                break;
            }
            case "tokyo-cyber-neon":
            {
                var horizon = 0.56;
                if (ny < horizon)
                {
                    // Dusk violet sky + retro scan-cut synth sun
                    var st = ny / horizon;
                    r = Lerp(11, 58, st);
                    g = Lerp(6, 14, st);
                    b = Lerp(32, 86, st);

                    var sunD = Math.Sqrt((nx - 0.5) * (nx - 0.5) * aspect * aspect + (ny - 0.42) * (ny - 0.42));
                    var sunGlow = Math.Exp(-sunD * 5.2);
                    r += sunGlow * 145;
                    g += sunGlow * 38;
                    b += sunGlow * 95;

                    if (sunD < 0.20)
                    {
                        var scan = ny > 0.37 ? Math.Sin(ny * 260.0) : 1.0;
                        if (scan > -0.25)
                        {
                            var sunT = Math.Clamp((ny - 0.22) / 0.34, 0, 1);
                            r = Lerp(255, 255, sunT);
                            g = Lerp(214, 42, sunT);
                            b = Lerp(84, 142, sunT);
                        }
                    }

                    // Skyline monolith silhouettes
                    var col = (int)(nx * 36.0);
                    var bldgHeight = horizon - (0.04 + 0.14 * Hash01(col, 7));
                    if (ny > bldgHeight)
                    {
                        r = 9;
                        g = 7;
                        b = 18;
                    }
                }
                else
                {
                    // Perspective neon laser grid
                    var z = 1.0 / Math.Max(0.015, ny - horizon);
                    var gx = (nx - 0.5) * z * 2.4;
                    var lineX = Math.Abs(gx - Math.Round(gx));
                    var lineZ = Math.Abs(z * 0.45 - Math.Round(z * 0.45));
                    var grid = Math.Max(Math.Exp(-lineX * 26.0), Math.Exp(-lineZ * 18.0)) * Smoothstep(0.0, 0.16, ny - horizon);
                    var horizonGlow = Math.Exp(-(ny - horizon) * 18.0);
                    r = 8 + grid * 65 + horizonGlow * 140;
                    g = 5 + grid * 225 + horizonGlow * 32;
                    b = 20 + grid * 255 + horizonGlow * 150;
                }
                break;
            }
            case "synthwave-outrun":
            {
                var horizon = 0.58;
                var st = Math.Clamp(ny / horizon, 0, 1);
                r = Lerp(20, 128, st);
                g = Lerp(8, 34, st);
                b = Lerp(42, 92, st);
                var sunD = Math.Sqrt((nx - 0.5) * (nx - 0.5) * aspect * aspect + (ny - 0.40) * (ny - 0.40));
                if (sunD < 0.22 && ny < horizon)
                {
                    r = 255;
                    g = Lerp(195, 76, Math.Clamp((ny - 0.18) / 0.36, 0, 1));
                    b = Lerp(65, 118, Math.Clamp((ny - 0.18) / 0.36, 0, 1));
                }
                else
                {
                    r += Math.Exp(-sunD * 5.0) * 120;
                    g += Math.Exp(-sunD * 5.0) * 42;
                }

                // Twin desert twilight peaks
                var peakH = horizon - Math.Max(0, 0.18 - Math.Abs(nx - 0.22) * 0.72) - Math.Max(0, 0.21 - Math.Abs(nx - 0.78) * 0.68);
                if (ny >= peakH && ny < horizon)
                {
                    r = 16;
                    g = 9;
                    b = 28;
                }
                else if (ny >= horizon)
                {
                    var z = 1.0 / Math.Max(0.015, ny - horizon);
                    var gx = (nx - 0.5) * z * 2.2;
                    var grid = Math.Max(Math.Exp(-Math.Abs(gx - Math.Round(gx)) * 24.0), Math.Exp(-Math.Abs(z * 0.45 - Math.Round(z * 0.45)) * 18.0));
                    r = 14 + grid * 235;
                    g = 7 + grid * 95;
                    b = 30 + grid * 165;
                }
                break;
            }
            case "wabi-sabi-sand":
            {
                var grain = (Hash01(px, py) - 0.5) * 6.0;
                var w1 = Math.Sin(nx * 5.4 + ny * 2.2 + Math.Sin(ny * 4.0) * 0.45);
                var w2 = Math.Sin(nx * 10.5 - ny * 4.2 + 1.1);
                var ridge = Math.Clamp(0.5 + 0.28 * w1 + 0.16 * w2 + 0.12 * (1.0 - nx), 0, 1);
                r = Lerp(178, 240, ridge) + grain;
                g = Lerp(173, 236, ridge) + grain;
                b = Lerp(160, 226, ridge) + grain;
                break;
            }
            case "swiss-monolith":
            {
                // Matte slate stone canvas + warm terracotta sun disc + Bauhaus architectural shadow
                r = Lerp(28, 19, ny);
                g = Lerp(30, 21, ny);
                b = Lerp(35, 25, ny);
                var dSun = Math.Sqrt((nx - 0.64) * (nx - 0.64) * aspect * aspect + (ny - 0.36) * (ny - 0.36));
                if (dSun < 0.19)
                {
                    var grad = Math.Clamp((ny - 0.17) / 0.38, 0, 1);
                    r = Lerp(235, 196, grad);
                    g = Lerp(122, 74, grad);
                    b = Lerp(86, 52, grad);
                }
                // Crisp slanted architectural monolith on left
                if (nx > 0.14 && nx < 0.44 && ny > 0.18 + (nx - 0.14) * 0.22 && ny < 0.88)
                {
                    var shade = Math.Clamp((nx - 0.14) / 0.30, 0, 1);
                    r = Lerp(56, 38, shade);
                    g = Lerp(59, 41, shade);
                    b = Lerp(66, 47, shade);
                }
                break;
            }
            case "oled-obsidian-rings":
            {
                var d = Math.Sqrt((nx - 0.72) * (nx - 0.72) * aspect * aspect + (ny - 0.56) * (ny - 0.56));
                var band = Math.Abs(Math.Sin(d * 26.0));
                var metallic = Math.Pow(band, 4.0) * 0.55 + Math.Exp(-d * 2.8) * 0.45;
                var goldRim = Math.Exp(-Math.Abs(d - 0.42) * 140.0);
                r = 3 + metallic * 32 + goldRim * 225;
                g = 3 + metallic * 33 + goldRim * 155;
                b = 5 + metallic * 38 + goldRim * 64;
                break;
            }
            case "bioluminescent-deep":
            {
                var n = Fbm(nx * 4.5, ny * 3.8);
                var rib = Math.Exp(-Math.Pow((ny - (0.5 + 0.22 * Math.Sin(nx * 4.8 + n * 4.2))) * 6.5, 2));
                var rib2 = Math.Exp(-Math.Pow((ny - (0.45 + 0.20 * Math.Cos(nx * 3.7 - n * 3.5))) * 7.5, 2));
                r = 5 + rib * 18 + rib2 * 38;
                g = 13 + rib * 195 + rib2 * 115 + n * 14;
                b = 34 + rib * 215 + rib2 * 220 + n * 28;
                break;
            }
            case "molten-amber-jade":
            {
                var n = Fbm(nx * 3.6 + 0.5, ny * 2.8 + 1.2);
                var fold = Math.Sin((nx * 3.8 + ny * 2.2 + n * 2.6) * Math.PI);
                var seam = Math.Exp(-Math.Abs(fold) * 14.0);
                var silk = Math.Clamp(fold * 0.5 + 0.5, 0, 1);
                // Signature project colors: #09251C (9,37,28), #A55704 (165,87,4), #F3D2AF (243,210,175)
                r = Lerp(9, 28, silk) + seam * 195;
                g = Lerp(37, 68, silk) + seam * 124;
                b = Lerp(28, 52, silk) + seam * 54;
                break;
            }
            case "prismatic-bokeh":
            {
                r = Lerp(20, 44, ny);
                g = Lerp(11, 18, ny);
                b = Lerp(36, 56, ny);
                // Layered optical glass bokeh discs
                for (var i = 0; i < 16; i++)
                {
                    var bx = (Hash01(i * 17, 3) - 0.5) * aspect * 0.92;
                    var by = (Hash01(i * 31, 9) - 0.5) * 0.86;
                    var rad = 0.06 + Hash01(i * 11, 5) * 0.14;
                    var dist = Math.Sqrt((cx - bx) * (cx - bx) + (cy - by) * (cy - by));
                    if (dist < rad)
                    {
                        var edge = Smoothstep(rad * 0.72, rad, dist);
                        var fill = (0.14 + 0.24 * edge) * (1.0 - Smoothstep(rad * 0.96, rad, dist));
                        var hueShift = i % 3;
                        r += fill * (hueShift == 0 ? 245 : hueShift == 1 ? 195 : 95);
                        g += fill * (hueShift == 0 ? 115 : hueShift == 1 ? 165 : 195);
                        b += fill * (hueShift == 0 ? 185 : hueShift == 1 ? 255 : 255);
                    }
                }
                break;
            }
            case "crystal-facets":
            {
                var sx = nx * 8.0;
                var sy = ny * 4.5;
                var ix = (int)Math.Floor(sx);
                var iy = (int)Math.Floor(sy);
                var fx = sx - ix;
                var fy = sy - iy;
                var upper = (fx + fy) < 1.0 ? 1 : 0;
                var hVal = Hash01(ix * 2 + upper, iy * 3 + upper);
                var shade = Math.Clamp(hVal * 0.65 + (1.0 - ny) * 0.35, 0, 1);
                var edge = Math.Exp(-Math.Min(Math.Min(fx, 1 - fx), Math.Min(fy, 1 - fy)) * 42.0);
                r = Lerp(7, 34, shade) + edge * 28;
                g = Lerp(26, 138, shade) + edge * 75;
                b = Lerp(32, 148, shade) + edge * 80;
                break;
            }
            case "nordic-topo-map":
            {
                var elev = Fbm(nx * 3.4 + 2.1, ny * 2.2 + 0.8) * 0.8 + (1.0 - ny) * 0.2;
                var contourPhase = Math.Abs((elev * 18.0) - Math.Round(elev * 18.0));
                var contourLine = Math.Exp(-contourPhase * 34.0);
                var majorLine = Math.Exp(-Math.Abs((elev * 4.5) - Math.Round(elev * 4.5)) * 42.0);
                r = Lerp(10, 22, elev) + contourLine * 58 + majorLine * 165;
                g = Lerp(22, 38, elev) + contourLine * 72 + majorLine * 102;
                b = Lerp(26, 44, elev) + contourLine * 68 + majorLine * 28;
                break;
            }
            case "botanical-fronds":
            default:
            {
                // Warm ivory parchment dawn (#F8EADC -> #E6D8C5) with subtle fine paper grain
                var grain = (Hash01(px, py) - 0.5) * 4.5;
                var glow = Math.Max(0, 1.0 - Math.Sqrt((nx - 0.72) * (nx - 0.72) + (ny - 0.25) * (ny - 0.25)) * 1.1);
                r = Lerp(232, 248, ny * 0.35 + glow * 0.65) + grain;
                g = Lerp(220, 236, ny * 0.35 + glow * 0.65) + grain;
                b = Lerp(204, 222, ny * 0.35 + glow * 0.65) + grain;

                // Minimal translucent overlapping botanical arch leaves (two graceful arches on right & left bottom)
                var leaf1 = Math.Pow((nx - 0.16) / 0.20, 2) * 0.7 + Math.Pow((ny - (0.98 - (nx - 0.05) * 1.1)) / 0.48, 2);
                var leaf2 = Math.Pow((nx - 0.30) / 0.24, 2) + Math.Pow((ny - (0.92 - (nx - 0.18) * 0.65)) / 0.34, 2);
                var archRim = Math.Exp(-Math.Sqrt((cx - 0.26) * (cx - 0.26) + (cy - 0.08) * (cy - 0.08)) * 5.0);

                // Warm amber morning sun sphere behind minimal arch
                var sunDist = Math.Sqrt((nx - 0.68) * (nx - 0.68) * aspect * aspect + (ny - 0.30) * (ny - 0.30));
                if (sunDist < 0.14)
                {
                    var s = 1.0 - Smoothstep(0.132, 0.14, sunDist);
                    r = Lerp(r, 212, s * 0.85);
                    g = Lerp(g, 138, s * 0.85);
                    b = Lerp(b, 64, s * 0.85);
                }

                // Graceful translucent eucalyptus-olive curve blades
                if (leaf1 < 1.0)
                {
                    var shade = Smoothstep(0.0, 1.0, leaf1);
                    r = Lerp(16, 48, shade) * 0.86 + r * 0.14;
                    g = Lerp(56, 98, shade) * 0.86 + g * 0.14;
                    b = Lerp(42, 74, shade) * 0.86 + b * 0.14;
                }
                if (leaf2 < 1.0)
                {
                    var blend = (1.0 - Smoothstep(0.85, 1.0, leaf2)) * 0.72;
                    r = Lerp(r, 78, blend);
                    g = Lerp(g, 126, blend);
                    b = Lerp(b, 96, blend);
                }
                r += archRim * 14;
                g += archRim * 8;
                break;
            }
        }

        return (
            (byte)Math.Clamp((int)Math.Round(r + dither), 0, 255),
            (byte)Math.Clamp((int)Math.Round(g + dither), 0, 255),
            (byte)Math.Clamp((int)Math.Round(b + dither), 0, 255));
    }

    private static double Starfield(int px, int py, double density)
    {
        var h = Hash01(px, py);
        if (h < density) return 0;
        var norm = (h - density) / (1.0 - density);
        return Math.Pow(norm, 1.8);
    }

    private static double Fbm(double x, double y)
    {
        var sum = 0.0;
        var amp = 0.5;
        var freq = 1.0;
        for (var i = 0; i < 4; i++)
        {
            sum += amp * ValueNoise(x * freq, y * freq);
            freq *= 2.04;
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
