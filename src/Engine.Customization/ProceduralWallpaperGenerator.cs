using WinPersonalization.Core;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Customization;

public sealed record StyleWallpaperEntry(
    string Variant,
    string Name,
    ShellStylePreset Preset,
    bool IsLight,
    string Subtitle,
    string PrimaryHex,
    string AccentHex,
    string FileName);

/// <summary>
/// Pure offline 24-bit BMP procedural wallpaper generator matching every Look Style preset
/// (Minecraft Overworld/Daylight, Arcade Pop, Dot Matrix Noir, Liquid Glass, Warm Stone, Matte, Neo, Material, Windows 11, Forest Amber)
/// with zero native GDI/System.Drawing package dependencies.
/// </summary>
public static class ProceduralWallpaperGenerator
{
    public const int StandardWidth = 1920;
    public const int StandardHeight = 1080;

    public static IReadOnlyList<StyleWallpaperEntry> Entries { get; } =
    [
        new("minecraft-dark", "Minecraft Overworld", ShellStylePreset.Minecraft, false, "Starlit voxel night sky, square moon, grass ridge, and glowing ore veins", "#0C1222", "#5EA83A", "style-minecraft-dark.bmp"),
        new("minecraft-light", "Minecraft Daylight", ShellStylePreset.Minecraft, true, "Bright Overworld sky, square sun, puffy clouds, and stepped ore strata", "#6AAEF2", "#76C644", "style-minecraft-light.bmp"),
        new("arcade-dark", "Arcade Pop", ShellStylePreset.Arcade, false, "Retro pixel-stepped sunset horizon with dark cityscape skyline", "#6C448A", "#F5A698", "style-arcade-dark.bmp"),
        new("nothing-dark", "Dot Matrix Noir", ShellStylePreset.Nothing, false, "OLED black hairline dot grid punctuated by Signal Red dots", "#070707", "#D71921", "style-nothing-dark.bmp"),
        new("liquid-glass-dark", "iOS Liquid Glass Dark", ShellStylePreset.Glass, false, "Sapphire, cyan, and iris caustic ribbons with specular sheen", "#061026", "#3DA4E0", "style-liquid-glass-dark.bmp"),
        new("liquid-glass-light", "iOS Liquid Glass Light", ShellStylePreset.Glass, true, "Luminous aqua, sky, and pearl frosted glass waves", "#D4E6F8", "#9AD0F5", "style-liquid-glass-light.bmp"),
        new("wabisabi-dark", "Warm Stone Earth", ShellStylePreset.WabiSabi, false, "Smoked charcoal stoneware waves with subtle bronze glow", "#151411", "#383027", "style-wabisabi-dark.bmp"),
        new("wabisabi-light", "Warm Stone Paper", ShellStylePreset.WabiSabi, true, "Warm sand dune curves with gentle architectural shadow ridges", "#BAB6AA", "#F0EDE5", "style-wabisabi-light.bmp"),
        new("matte-dark", "Matte Obsidian", ShellStylePreset.Matte, false, "Low-glare concentric matte charcoal satin arcs", "#0C0D0F", "#32343A", "style-matte-dark.bmp"),
        new("neo-dark", "Neo Lavender", ShellStylePreset.Neo, false, "Ink-violet gradient with soft periwinkle corner glow", "#12111B", "#4A4480", "style-neo-dark.bmp"),
        new("material-dark", "Material Sage", ShellStylePreset.Material, false, "Botanical dark sage soft wave bands with subtle warmth", "#161E12", "#384E2C", "style-material-dark.bmp"),
        new("material-light", "Material Meadow", ShellStylePreset.Material, true, "Sunlit pastel sage paper with gentle layered curves", "#D2E2C8", "#F2F8EE", "style-material-light.bmp"),
        new("win11-dark", "Windows 11 Fluent", ShellStylePreset.Windows11, false, "Deep slate gradient with soft centered Fluent Azure bloom", "#101A2C", "#307DD2", "style-win11-dark.bmp"),
        new("forest-amber", "Forest Amber", ShellStylePreset.ForestAmber, false, "Signature deep emerald bloom with warm bronze rim light", "#09251C", "#B86A28", "style-forest-amber.bmp"),
        new("ivory-botanical", "Ivory Botanical", ShellStylePreset.ForestAmber, true, "Warm parchment waves with soft cream-sand botanical tones", "#ECD4BA", "#F8EADC", "style-ivory-botanical.bmp")
    ];

    public static string ResolveDefaultDirectory()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppMetadata.LocalDataFolderName,
            "wallpapers");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetExpectedFilePath(StyleWallpaperEntry entry, string? wallpapersDir = null)
    {
        var dir = string.IsNullOrWhiteSpace(wallpapersDir) ? ResolveDefaultDirectory() : wallpapersDir;
        return Path.Combine(dir, entry.FileName);
    }

    public static string EnsureStyleWallpaperGenerated(ShellStylePreset preset, bool isLight = false, string? wallpapersDir = null)
    {
        var dir = string.IsNullOrWhiteSpace(wallpapersDir) ? ResolveDefaultDirectory() : wallpapersDir;
        Directory.CreateDirectory(dir);

        var variant = preset switch
        {
            ShellStylePreset.WabiSabi => isLight ? "wabisabi-light" : "wabisabi-dark",
            ShellStylePreset.Matte => "matte-dark",
            ShellStylePreset.Glass => isLight ? "liquid-glass-light" : "liquid-glass-dark",
            ShellStylePreset.Nothing => "nothing-dark",
            ShellStylePreset.Neo => "neo-dark",
            ShellStylePreset.Arcade => "arcade-dark",
            ShellStylePreset.Material => isLight ? "material-light" : "material-dark",
            ShellStylePreset.Minecraft => isLight ? "minecraft-light" : "minecraft-dark",
            ShellStylePreset.Windows11 => "win11-dark",
            _ => isLight ? "ivory-botanical" : "forest-amber"
        };

        var filePath = Path.Combine(dir, $"style-{variant}.bmp");
        if (HasValidBmpResolution(filePath, StandardWidth, StandardHeight))
        {
            return filePath;
        }

        WriteBmp24(filePath, StandardWidth, StandardHeight, preset, isLight);
        return filePath;
    }

    public static Task<string> EnsureStyleWallpaperAsync(
        StyleWallpaperEntry entry,
        string? wallpapersDir = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return EnsureStyleWallpaperGenerated(entry.Preset, entry.IsLight, wallpapersDir);
        }, cancellationToken);
    }

    public static async Task<IReadOnlyList<string>> EnsureAllStyleWallpapersAsync(
        string? wallpapersDir = null,
        IProgress<(int Completed, int Total, string CurrentName)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var dir = string.IsNullOrWhiteSpace(wallpapersDir) ? ResolveDefaultDirectory() : wallpapersDir;
        Directory.CreateDirectory(dir);
        var paths = new List<string>(Entries.Count);

        for (var i = 0; i < Entries.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = Entries[i];
            progress?.Report((i, Entries.Count, entry.Name));
            paths.Add(await EnsureStyleWallpaperAsync(entry, dir, cancellationToken));
        }

        progress?.Report((Entries.Count, Entries.Count, "Complete"));
        return paths;
    }

    public static bool HasValidBmpResolution(string path, int minWidth, int minHeight)
    {
        if (!File.Exists(path)) return false;
        var info = new FileInfo(path);
        if (info.Length < 54 + (minWidth * 3 * minHeight)) return false;
        try
        {
            Span<byte> header = stackalloc byte[26];
            using var fs = File.OpenRead(path);
            if (fs.Read(header) < 26) return false;
            return header[0] == (byte)'B'
                && header[1] == (byte)'M'
                && BitConverter.ToInt32(header.Slice(18, 4)) >= minWidth
                && BitConverter.ToInt32(header.Slice(22, 4)) >= minHeight;
        }
        catch
        {
            return false;
        }
    }

    private static void WriteBmp24(string path, int width, int height, ShellStylePreset preset, bool isLight)
    {
        var rowStride = (width * 3 + 3) & ~3;
        var pixelBytes = rowStride * height;
        var fileSize = 54 + pixelBytes;

        var header = new byte[54];
        // BITMAPFILEHEADER (14 bytes)
        header[0] = (byte)'B';
        header[1] = (byte)'M';
        BitConverter.TryWriteBytes(header.AsSpan(2, 4), fileSize);
        BitConverter.TryWriteBytes(header.AsSpan(10, 4), 54);
        // BITMAPINFOHEADER (40 bytes)
        BitConverter.TryWriteBytes(header.AsSpan(14, 4), 40);
        BitConverter.TryWriteBytes(header.AsSpan(18, 4), width);
        BitConverter.TryWriteBytes(header.AsSpan(22, 4), height);
        BitConverter.TryWriteBytes(header.AsSpan(26, 2), (short)1);
        BitConverter.TryWriteBytes(header.AsSpan(28, 2), (short)24);
        BitConverter.TryWriteBytes(header.AsSpan(34, 4), pixelBytes);

        // Stream row-by-row with a tiny Gen0 buffer (~3.8 KB) and swap atomically.
        var tempPath = path + ".tmp";
        var rowBuffer = new byte[rowStride];
        using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 8192))
        {
            fs.Write(header, 0, header.Length);

            for (var y = 0; y < height; y++)
            {
                // BMP stores rows bottom-up
                var ny = 1.0 - (double)y / (height - 1);
                for (var x = 0; x < width; x++)
                {
                    var nx = (double)x / (width - 1);
                    var (r, g, b) = SamplePixel(nx, ny, x, y, preset, isLight);
                    var p = x * 3;
                    rowBuffer[p] = b;
                    rowBuffer[p + 1] = g;
                    rowBuffer[p + 2] = r;
                }

                fs.Write(rowBuffer, 0, rowStride);
            }
        }

        File.Move(tempPath, path, overwrite: true);
    }

    private static (byte R, byte G, byte B) SamplePixel(double nx, double ny, int px, int py, ShellStylePreset preset, bool isLight)
    {
        switch (preset)
        {
            case ShellStylePreset.WabiSabi when isLight:
            {
                // Warm sand dunes with gentle curved shadow ridges (matches screenshot #14)
                var wave1 = Math.Sin(nx * 5.2 + ny * 2.1) * 0.5 + 0.5;
                var wave2 = Math.Sin(nx * 9.0 - ny * 4.8 + 1.1) * 0.5 + 0.5;
                var ridge = Math.Clamp(0.45 * wave1 + 0.35 * wave2 + 0.2 * (1.0 - ny), 0, 1);
                return LerpRgb(186, 182, 170, 240, 237, 229, ridge);
            }
            case ShellStylePreset.WabiSabi:
            {
                var wave = Math.Sin(nx * 4.5 + ny * 3.0) * 0.5 + 0.5;
                var glow = Math.Max(0, 1.0 - Hypot(nx - 0.65, ny - 0.35) * 1.4);
                var t = Math.Clamp(wave * 0.55 + glow * 0.3, 0, 1);
                return LerpRgb(21, 20, 17, 56, 48, 39, t);
            }
            case ShellStylePreset.Matte:
            {
                // Sleek concentric dark satin arcs (matches screenshot #3)
                var d = Hypot(nx - 0.72, ny - 0.58) * 11.0;
                var band = Math.Abs(Math.Sin(d * Math.PI));
                var shade = Math.Pow(band, 1.7) * 0.7 + (1.0 - Math.Min(1.0, Hypot(nx - 0.5, ny - 0.5))) * 0.3;
                return LerpRgb(12, 13, 15, 50, 52, 58, Math.Clamp(shade, 0, 1));
            }
            case ShellStylePreset.Glass when isLight:
            {
                // iOS 26 Light Liquid Glass luminous aqua + sky + pearl caustic waves
                var ribbon1 = Math.Exp(-Math.Pow((ny - (0.58 + 0.16 * Math.Sin(nx * 3.8 + 0.6))) * 5.2, 2));
                var ribbon2 = Math.Exp(-Math.Pow((ny - (0.36 + 0.14 * Math.Cos(nx * 4.2 - 0.5))) * 6.0, 2));
                var dome = Math.Max(0, 1.0 - Hypot(nx - 0.32, ny - 0.28) * 1.15);
                var r = (byte)Math.Clamp(212 + ribbon2 * 30 - ribbon1 * 48 + dome * 28, 0, 255);
                var g = (byte)Math.Clamp(230 + ribbon1 * 18 + ribbon2 * 12 + dome * 18, 0, 255);
                var b = (byte)Math.Clamp(248 + ribbon1 * 7 + dome * 7, 0, 255);
                return (r, g, b);
            }
            case ShellStylePreset.Glass:
            {
                // iOS 26 Dark Liquid Glass flowing cyan, sapphire & soft iris caustic ribbons
                var wave1 = 0.55 + 0.18 * Math.Sin(nx * 3.4 + 0.3) - 0.08 * nx;
                var wave2 = 0.34 + 0.16 * Math.Cos(nx * 4.1 - 0.8);
                var crest1 = Math.Exp(-Math.Pow((ny - wave1) * 5.6, 2));
                var crest2 = Math.Exp(-Math.Pow((ny - wave2) * 6.4, 2));
                var specular = Math.Exp(-Math.Abs(ny - (wave1 + 0.03)) * 52.0);
                var bloom = Math.Max(0, 1.0 - Hypot(nx - 0.55, ny - 0.52) * 1.2);
                var r = (byte)Math.Clamp(6 + crest2 * 52 + crest1 * 24 + specular * 115 + bloom * 14, 0, 255);
                var g = (byte)Math.Clamp(16 + crest1 * 108 + crest2 * 64 + specular * 170 + bloom * 48, 0, 255);
                var b = (byte)Math.Clamp(38 + crest1 * 165 + crest2 * 150 + specular * 210 + bloom * 92, 0, 255);
                return (r, g, b);
            }
            case ShellStylePreset.Nothing:
            {
                // Minimal OLED black + crisp hairline diagonal dot grid
                var gx = px % 26;
                var gy = py % 26;
                var isDot = (gx - 13) * (gx - 13) + (gy - 13) * (gy - 13) <= 2;
                if (isDot && nx > 0.62 && ny > 0.25 && ny < 0.75)
                {
                    return (215, 25, 33); // Iconic Nothing Red dot cluster
                }
                return isDot ? ((byte)38, (byte)38, (byte)38) : ((byte)7, (byte)7, (byte)7);
            }
            case ShellStylePreset.Arcade:
            {
                // Retro pixel-stepped sunset horizon + dark cityscape blocks
                var qx = Math.Floor(nx * 48.0) / 48.0;
                var qy = Math.Floor(ny * 27.0) / 27.0;
                var sky = LerpRgb(108, 68, 138, 245, 166, 152, Math.Clamp(qy * 1.3, 0, 1));
                var skylineH = 0.72 + 0.10 * Math.Sin(qx * 24.0) + 0.07 * Math.Cos(qx * 53.0);
                return qy > skylineH ? ((byte)20, (byte)24, (byte)34) : sky;
            }
            case ShellStylePreset.Material when isLight:
            {
                var wave = Math.Sin(nx * 4.2 + ny * 2.6) * 0.5 + 0.5;
                return LerpRgb(210, 226, 200, 242, 248, 238, wave);
            }
            case ShellStylePreset.Material:
            {
                var wave = Math.Sin(nx * 4.0 + ny * 2.5) * 0.5 + 0.5;
                var glow = Math.Max(0, 1.0 - Hypot(nx - 0.62, ny - 0.42) * 1.35);
                return LerpRgb(22, 30, 18, 56, 78, 44, Math.Clamp(wave * 0.55 + glow * 0.35, 0, 1));
            }
            case ShellStylePreset.Neo:
            {
                var diag = Math.Clamp((nx * 0.5 + (1.0 - ny) * 0.5), 0, 1);
                var glow = Math.Max(0, 1.0 - Hypot(nx - 0.7, ny - 0.3) * 1.6);
                return LerpRgb(18, 17, 27, 74, 68, 128, Math.Clamp(diag * 0.5 + glow * 0.65, 0, 1));
            }
            case ShellStylePreset.Windows11:
            {
                var bloom = Math.Max(0, 1.0 - Hypot((nx - 0.5) * 1.2, (ny - 0.52) * 1.4));
                return LerpRgb(16, 26, 44, 48, 125, 210, Math.Pow(bloom, 1.3));
            }
            case ShellStylePreset.Minecraft:
            {
                // Pixel-stepped voxel Overworld landscape (64x36 chunky blocks, ny=0 top, ny=1 bottom)
                var bx = (int)(nx * 64.0);
                var by = (int)(ny * 36.0);
                var hash = unchecked((bx * 73856093) ^ (by * 19349663));
                var jitter = (hash & 0xFF) / 255.0;

                // Stepped voxel terrain height
                var terrainY = 21 + (int)Math.Round(Math.Sin(bx * 0.14) * 2.3 + Math.Cos(bx * 0.31) * 1.2);
                var stoneY = terrainY + 4 + ((bx * 7) % 2);

                if (by < terrainY)
                {
                    if (isLight)
                    {
                        // Bright Overworld sky + square sun + puffy voxel clouds
                        if (bx >= 48 && bx <= 53 && by >= 4 && by <= 9) return (255, 232, 118);
                        if (((bx >= 8 && bx <= 17 && by >= 5 && by <= 7) || (bx >= 11 && bx <= 14 && by == 4)) ||
                            ((bx >= 28 && bx <= 36 && by >= 7 && by <= 9) || (bx >= 30 && bx <= 34 && by == 6)) ||
                            ((bx >= 54 && bx <= 61 && by >= 11 && by <= 13)))
                            return (245, 248, 244);
                        return LerpRgb(106, 174, 242, 184, 224, 252, Math.Clamp(by / 24.0, 0, 1));
                    }
                    else
                    {
                        // Starlit Overworld night sky + square moon + faint twilight clouds
                        if (bx >= 48 && bx <= 52 && by >= 4 && by <= 8)
                            return (jitter > 0.65) ? ((byte)222, (byte)228, (byte)242) : ((byte)240, (byte)244, (byte)255);
                        if ((hash & 0x1F) == 0 && by < 16)
                            return (220, 232, 255);
                        if ((bx >= 10 && bx <= 20 && by >= 7 && by <= 8) || (bx >= 33 && bx <= 41 && by >= 10 && by <= 11))
                            return (36, 48, 72);
                        return LerpRgb(12, 18, 34, 26, 42, 68, Math.Clamp(by / 22.0, 0, 1));
                    }
                }

                // Grass top layer (bright emerald/lime stepped pixels)
                if (by == terrainY || (by == terrainY + 1 && (bx * 13 % 3 == 0)))
                {
                    if (isLight)
                        return LerpRgb(78, 152, 48, 118, 198, 68, jitter);
                    return LerpRgb(52, 108, 36, 94, 168, 58, jitter);
                }

                // Dirt stratum
                if (by < stoneY)
                {
                    if (isLight)
                        return LerpRgb(118, 82, 52, 152, 108, 68, jitter);
                    return LerpRgb(72, 48, 32, 108, 74, 46, jitter);
                }

                // Deep stone + glowing ore veins (diamond cyan, emerald green, gold, redstone)
                var ore = Math.Abs(hash) % 97;
                if (by >= stoneY + 2 && ore == 0) return (76, 226, 224);   // Diamond ore
                if (by >= stoneY + 3 && ore == 1) return (94, 214, 98);    // Emerald ore
                if (by >= stoneY + 2 && ore == 2) return (245, 197, 66);   // Gold ore
                if (by >= stoneY + 4 && ore == 3) return (224, 70, 62);    // Redstone ore

                if (isLight)
                    return LerpRgb(106, 110, 104, 146, 150, 142, jitter);
                return LerpRgb(42, 45, 42, 68, 72, 66, jitter);
            }
            default:
            {
                // Forest Amber / Ivory Botanical signature
                if (isLight)
                {
                    var t = Math.Clamp(Math.Sin(nx * 4.0 + ny * 2.5) * 0.35 + 0.65, 0, 1);
                    return LerpRgb(236, 212, 186, 248, 234, 220, t);
                }

                var emeraldBloom = Math.Max(0, 1.0 - Hypot(nx - 0.45, ny - 0.45) * 1.3);
                var bronzeRim = Math.Max(0, 1.0 - Hypot(nx - 0.78, ny - 0.22) * 2.1);
                var (er, eg, eb) = LerpRgb(9, 37, 28, 24, 82, 62, emeraldBloom);
                var r = (byte)Math.Clamp(er + bronzeRim * 110, 0, 255);
                var g = (byte)Math.Clamp(eg + bronzeRim * 52, 0, 255);
                var b = (byte)Math.Clamp(eb + bronzeRim * 12, 0, 255);
                return (r, g, b);
            }
        }
    }

    private static double Hypot(double x, double y) => Math.Sqrt((x * x) + (y * y));

    private static (byte R, byte G, byte B) LerpRgb(int r1, int g1, int b1, int r2, int g2, int b2, double t) => (
        (byte)Math.Clamp((int)Math.Round(r1 + (r2 - r1) * t), 0, 255),
        (byte)Math.Clamp((int)Math.Round(g1 + (g2 - g1) * t), 0, 255),
        (byte)Math.Clamp((int)Math.Round(b1 + (b2 - b1) * t), 0, 255));
}
