using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
#if !AVORA_HOSTED
using System.Web.Script.Serialization;
#else
using System.Text.Json;
#endif

namespace AvoraIslandLite
{
#if AVORA_HOSTED
    internal sealed class JavaScriptSerializer
    {
        public object DeserializeObject(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            using (var doc = JsonDocument.Parse(json))
            {
                return ConvertElement(doc.RootElement);
            }
        }

        private static object ConvertElement(JsonElement el)
        {
            switch (el.ValueKind)
            {
                case JsonValueKind.Object:
                    var d = new Dictionary<string, object>();
                    foreach (var p in el.EnumerateObject())
                        d[p.Name] = ConvertElement(p.Value);
                    return d;
                case JsonValueKind.Array:
                    var list = new List<object>();
                    foreach (var item in el.EnumerateArray())
                        list.Add(ConvertElement(item));
                    return list.ToArray();
                case JsonValueKind.String:
                    return el.GetString();
                case JsonValueKind.Number:
                    if (el.TryGetInt64(out long l)) return l;
                    return el.GetDouble();
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                default:
                    return null;
            }
        }
    }
#endif
    internal enum IslandThemeId
    {
        Obsidian,
        Graphite,
        Slate,
        Nord,
        Evergreen,
        Espresso,
        Plum,
        Porcelain
    }

    internal enum ClockCharacter
    {
        Minimal,
        SkyCat,
        AuroraPlanet,
        Astronaut,
        BlackHole
    }

    internal enum IslandPosition
    {
        TopCenter,
        TopLeft,
        TopRight,
        BottomCenter
    }

    internal enum BackdropMaterial
    {
        Solid,
        Translucent,
        Acrylic
    }

    internal enum SpectrumStyle
    {
        Bars,
        Mirror,
        Wave,
        Dots
    }

    internal enum ProgressBarStyle
    {
        Pill,
        Glow,
        Minimal
    }

    internal enum AnimStyle
    {
        Smooth,
        Default,
        Bouncy,
        Snappy
    }

    internal enum AqiScale
    {
        US,
        EU,
        India
    }

    internal enum DrapeoLook
    {
        None = 0,
        Material = 1,
        Arcade = 2,
        Windows11 = 3,
        Neo = 4,
        Monochrome = 5,
        Matte = 6,
        LiquidGlass = 7,
        Minecraft = 8
    }

    internal enum TaskbarThemeId
    {
        DockLike = 0,
        TranslucentTaskbar = 1,
        LiquidGlass2 = 2,
        RosePine = 3,
        Matter = 4,
        MacOS = 5,
        Bubbles = 6,
        Pills = 7,
        Squircle = 8,
        WinXP = 9,
        WinVista = 10,
        CleanSlate = 11,
        Plasma = 12,
        FrostedAcrylic = 13,
        WindowGlass = 14,
        Minecraft = 15
    }

    internal enum MinimizeAnimMode
    {
        Genie = 0,
        Scale = 1,
        Off = 2
    }

    internal enum RunningIndicatorStyle
    {
        Dot = 0,
        Pill = 1,
        Underline = 2,
        Box = 3
    }

    internal enum IslandTab
    {
        Dash = 0,
        Media = 1,
        Lyrics = 2,
        Vitals = 3,
        Weather = 4,
        Sky = 5,
        Aqi = 6,
        Calendar = 7,
        Tasks = 8,
        Mixer = 9,
        Taskbar = 10,
        Files = 11,
        Clipboard = 12,
        Bluetooth = 13,
        Transfers = 14
    }

    internal sealed class TaskEntry
    {
        public string Text;
        public bool Done;
    }

    // Exact visual specification derived directly from https://drapeo.kaizky.workers.dev/ screenshots
    internal sealed class DrapeoStyleSpec
    {
        public DrapeoLook Look;
        public string Name;
        public float OuterRadius;
        public float CardRadius;
        public float BorderWidth;
        public float ShadowOffset; // >0 draws hard brutalist/pixel offset shadow (Arcade & Neo)
        public bool UseMono;
        public bool UseSegmentedMeters;
        public bool GlassRim;
        public Color OuterBg;
        public Color CardBg;
        public Color Border;
        public Color Accent;
        public Color Accent2;
        public Color Accent3;
        public Color Accent4;
        public Color TextPrimary;
        public Color TextSecondary;
        public Color TextMuted;
        public int Alpha;

        public static DrapeoStyleSpec Get(DrapeoLook look)
        {
            switch (look)
            {
                case DrapeoLook.Material:
                    return new DrapeoStyleSpec {
                        Look = look, Name = "Material",
                        OuterRadius = 24f, CardRadius = 16f, BorderWidth = 1.0f, ShadowOffset = 0f,
                        UseMono = false, UseSegmentedMeters = false, GlassRim = false,
                        OuterBg = C(0x1B2018), CardBg = C(0x252C20), Border = C(0x36442E),
                        Accent = C(0xC8E6B0), Accent2 = C(0x7BB292), Accent3 = C(0xE8B8C0), Accent4 = C(0x98C6D8),
                        TextPrimary = C(0xEDF2E8), TextSecondary = C(0xB4C2AB), TextMuted = C(0x7F8F76), Alpha = 248
                    };
                case DrapeoLook.Arcade:
                    return new DrapeoStyleSpec {
                        Look = look, Name = "Arcade",
                        OuterRadius = 6f, CardRadius = 5f, BorderWidth = 2.0f, ShadowOffset = 3f,
                        UseMono = true, UseSegmentedMeters = true, GlassRim = false,
                        OuterBg = C(0x131822), CardBg = C(0x1B2230), Border = C(0x050608),
                        Accent = C(0xFF6FA8), Accent2 = C(0x4CC9F0), Accent3 = C(0xFDE047), Accent4 = C(0xA78BFA),
                        TextPrimary = C(0xF8FAFC), TextSecondary = C(0xCBD5E1), TextMuted = C(0x8A9BB5), Alpha = 252
                    };
                case DrapeoLook.Windows11:
                    return new DrapeoStyleSpec {
                        Look = look, Name = "Mica Quiet",
                        OuterRadius = 12f, CardRadius = 9f, BorderWidth = 1.0f, ShadowOffset = 0f,
                        UseMono = false, UseSegmentedMeters = false, GlassRim = false,
                        OuterBg = C(0x202124), CardBg = C(0x2C2D31), Border = C(0x3E4046),
                        Accent = C(0x9DB2CE), Accent2 = C(0xE5B567), Accent3 = C(0xD86C6C), Accent4 = C(0x7EB8A0),
                        TextPrimary = C(0xF4F5F7), TextSecondary = C(0xC0C4CC), TextMuted = C(0x8C929E), Alpha = 244
                    };
                case DrapeoLook.Neo:
                    return new DrapeoStyleSpec {
                        Look = look, Name = "Neo",
                        OuterRadius = 10f, CardRadius = 8f, BorderWidth = 2.0f, ShadowOffset = 3f,
                        UseMono = true, UseSegmentedMeters = true, GlassRim = false,
                        OuterBg = C(0x161622), CardBg = C(0x1F2032), Border = C(0x050508),
                        Accent = C(0x76A9FF), Accent2 = C(0xB4A7FF), Accent3 = C(0xF7C948), Accent4 = C(0xFF7878),
                        TextPrimary = C(0xF4F4FF), TextSecondary = C(0xC6C4E8), TextMuted = C(0x8E8CB6), Alpha = 252
                    };
                case DrapeoLook.Monochrome:
                    return new DrapeoStyleSpec {
                        Look = look, Name = "Monochrome",
                        OuterRadius = 18f, CardRadius = 12f, BorderWidth = 1.0f, ShadowOffset = 0f,
                        UseMono = true, UseSegmentedMeters = false, GlassRim = false,
                        OuterBg = C(0x060608), CardBg = C(0x121215), Border = C(0x2A2A2E),
                        Accent = C(0xD71921), Accent2 = C(0xF5F5F7), Accent3 = C(0xD71921), Accent4 = C(0xA4A4AE),
                        TextPrimary = C(0xF5F5F7), TextSecondary = C(0xB8B8C0), TextMuted = C(0x787882), Alpha = 252
                    };
                case DrapeoLook.Matte:
                    return new DrapeoStyleSpec {
                        Look = look, Name = "Matte",
                        OuterRadius = 16f, CardRadius = 12f, BorderWidth = 1.0f, ShadowOffset = 0f,
                        UseMono = false, UseSegmentedMeters = false, GlassRim = false,
                        OuterBg = C(0x1B1C20), CardBg = C(0x25272C), Border = C(0x34363E),
                        Accent = C(0x7FA6FF), Accent2 = C(0xE6BE73), Accent3 = C(0x7AC7A0), Accent4 = C(0xD87D7D),
                        TextPrimary = C(0xECEEF2), TextSecondary = C(0xB5BAC6), TextMuted = C(0x808694), Alpha = 250
                    };
                case DrapeoLook.LiquidGlass:
                    return new DrapeoStyleSpec {
                        Look = look, Name = "Liquid Glass",
                        OuterRadius = 22f, CardRadius = 15f, BorderWidth = 1.3f, ShadowOffset = 0f,
                        UseMono = false, UseSegmentedMeters = false, GlassRim = true,
                        OuterBg = C(0x222634), CardBg = C(0x383E52), Border = C(0xFFFFFF),
                        Accent = C(0xFFFFFF), Accent2 = C(0xA8D8FF), Accent3 = C(0xFF9EB4), Accent4 = C(0xB4F0CC),
                        TextPrimary = C(0xFFFFFF), TextSecondary = C(0xE6E9F2), TextMuted = C(0xBAC2D8), Alpha = 152
                    };
                case DrapeoLook.Minecraft:
                    return new DrapeoStyleSpec {
                        Look = look, Name = "Minecraft",
                        OuterRadius = 2f, CardRadius = 0f, BorderWidth = 2.0f, ShadowOffset = 2f,
                        UseMono = true, UseSegmentedMeters = true, GlassRim = false,
                        OuterBg = C(0x1D1F1C), CardBg = C(0x2D302B), Border = C(0x0B0C0A),
                        Accent = C(0x5EA83A), Accent2 = C(0x4CE2E0), Accent3 = C(0xF5C542), Accent4 = C(0xE0463E),
                        TextPrimary = C(0xF4F6EE), TextSecondary = C(0xC6CCB9), TextMuted = C(0x8D9481), Alpha = 252
                    };
                default:
                    return null;
            }
        }

        private static Color C(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }
    }

    // Windhawk clean flat material: soft downward depth shading, drop shadow, subtle live accent wash, ZERO rim line
    internal sealed class ThemePalette
    {
        public string Name;
        public bool IsLight;
        public Color TopBg;
        public Color BottomBg;
        public Color CardBg;
        public Color Accent;
        public Color AccentSoft;
        public Color TextPrimary;
        public Color TextSecondary;
        public Color TextMuted;
        public Color Shadow;

        public static ThemePalette Get(IslandThemeId id)
        {
            switch (id)
            {
                case IslandThemeId.Graphite:
                    return Make("Graphite", false, 0x222326, 0x16171A, 0x2C2F36, 0x8AB4F8, 0xF3F4F6, 0xB8BCC6, 0x7E8492);
                case IslandThemeId.Slate:
                    return Make("Slate", false, 0x1D2532, 0x121822, 0x273243, 0x60A5FA, 0xEEF4FF, 0xB2C2DA, 0x7487A5);
                case IslandThemeId.Nord:
                    return Make("Nord", false, 0x2E3440, 0x232831, 0x3B4252, 0x88C0D0, 0xECEFF4, 0xC4CCD9, 0x8C96A8);
                case IslandThemeId.Evergreen:
                    return Make("Evergreen", false, 0x15261F, 0x0E1915, 0x1E342B, 0x52C992, 0xECF7F1, 0xAAC6B8, 0x6F8E7F);
                case IslandThemeId.Espresso:
                    return Make("Espresso", false, 0x261E19, 0x18120F, 0x332822, 0xE29E63, 0xF7EFE7, 0xC9B5A4, 0x8F7C6C);
                case IslandThemeId.Plum:
                    return Make("Plum", false, 0x251C2B, 0x18111D, 0x32263B, 0xC896F2, 0xF5EFF9, 0xC4B4D1, 0x8B799B);
                case IslandThemeId.Porcelain:
                    return Make("Porcelain", true, 0xF7F7FA, 0xECECF2, 0xE0E0EA, 0x0A66D9, 0x141519, 0x454954, 0x707582);
                default:
                    return Make("Obsidian", false, 0x141418, 0x09090C, 0x1E1E25, 0xFF6B5E, 0xF5F5F7, 0xADADB8, 0x71717E);
            }
        }

        private static ThemePalette Make(string name, bool light, int top, int bot, int card, int accent, int t1, int t2, int t3)
        {
            var a = FromHex(accent);
            return new ThemePalette
            {
                Name = name,
                IsLight = light,
                TopBg = FromHex(top),
                BottomBg = FromHex(bot),
                CardBg = FromHex(card),
                Accent = a,
                AccentSoft = Color.FromArgb(light ? 30 : 38, a.R, a.G, a.B),
                TextPrimary = FromHex(t1),
                TextSecondary = FromHex(t2),
                TextMuted = FromHex(t3),
                Shadow = Color.FromArgb(light ? 65 : 140, 0, 0, 0)
            };
        }

        public static Color DeriveTrackAccent(string title, Color fallback)
        {
            if (string.IsNullOrEmpty(title)) return fallback;
            // Deterministic tasteful hue wash per track so pill reacts live like album art tinting
            int h = 0;
            for (int i = 0; i < title.Length; i++) h = (h * 31 + title[i]) & 0x7FFFFFFF;
            float hue = (h % 360) / 360f;
            return HslToRgb(hue, 0.72f, 0.64f);
        }

        private static Color HslToRgb(float h, float s, float l)
        {
            float q = l < 0.5f ? l * (1f + s) : l + s - l * s;
            float p = 2f * l - q;
            return Color.FromArgb(255,
                (int)(Hue2Rgb(p, q, h + 1f / 3f) * 255f),
                (int)(Hue2Rgb(p, q, h) * 255f),
                (int)(Hue2Rgb(p, q, h - 1f / 3f) * 255f));
        }

        private static float Hue2Rgb(float p, float q, float t)
        {
            if (t < 0f) t += 1f;
            if (t > 1f) t -= 1f;
            if (t < 1f / 6f) return p + (q - p) * 6f * t;
            if (t < 0.5f) return q;
            if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
            return p;
        }

        private static Color FromHex(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }
    }

    internal sealed class IslandSettings
    {
        public IslandThemeId Theme = IslandThemeId.Obsidian;
        public DrapeoLook Look = DrapeoLook.None;
        public ClockCharacter Character = ClockCharacter.SkyCat;
        public IslandPosition Position = IslandPosition.TopCenter;
        public BackdropMaterial Material = BackdropMaterial.Solid;
        public SpectrumStyle Spectrum = SpectrumStyle.Bars;
        public ProgressBarStyle ProgressStyle = ProgressBarStyle.Glow;
        public AnimStyle Animation = AnimStyle.Default;
        public AqiScale AqiUnit = AqiScale.US;
        public bool PinExpanded = false;
        public bool ShowWeather = true;
        public bool ShowPrivacyDots = true;
        public bool ShowSpectrum = true;
        public bool ShowCollapsedLyrics = false;
        public bool ShowTransferRings = true;
        public bool ShowSeconds = false;
        public bool Use12Hour = false;
        public bool WeekStartsMonday = false;
        public bool FollowMouseMonitor = false;
        public bool ReactToClock = true;
        public bool EnableAirQuality = true;
        public bool LiveTrackTint = true;
        public int OpacityPercent = 96;
        public int ScalePercent = 100;
        public int LyricsOffsetMs = 0;
        public double LastLat = double.NaN;
        public double LastLon = double.NaN;
        public int FocusSessionsDone = 0;
        public bool EnableStyledTaskbar = false;
        public bool HideRealTaskbar = true;
        public bool AutoHideNativeTaskbar = false;
        public bool DockHoverZoom = true;
        public bool TaskbarTopEdge = false;
        public int TaskbarHeight = 46;
        public TaskbarThemeId TaskbarTheme = TaskbarThemeId.MacOS;
        public MinimizeAnimMode MinimizeMode = MinimizeAnimMode.Genie;
        public int GenieDurationMs = 500;
        public bool EnableAltTabAnim = true;
        public bool EnableDesktopAnim = true;
        public int SwitcherDurationMs = 260;
        public bool EmbeddedIslandMode = false;
        public bool AutoHideTopEdge = false;
        public List<TaskEntry> Tasks = new List<TaskEntry>();
        public List<string> FileTray = new List<string>();

        public static string DataDir
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AvoraIslandLite");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static string SettingsPath { get { return Path.Combine(DataDir, "settings.ini"); } }

        public static IslandSettings Load()
        {
            var s = new IslandSettings();
            try
            {
                string path = SettingsPath;
                if (!File.Exists(path)) return s;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim();
                    string v = raw.Substring(eq + 1).Trim();
                    switch (k)
                    {
                        case "theme": Enum.TryParse(v, true, out s.Theme); break;
                        case "look": Enum.TryParse(v, true, out s.Look); break;
                        case "character": Enum.TryParse(v, true, out s.Character); break;
                        case "position": Enum.TryParse(v, true, out s.Position); break;
                        case "material": Enum.TryParse(v, true, out s.Material); break;
                        case "spectrum_style": Enum.TryParse(v, true, out s.Spectrum); break;
                        case "progress_style": Enum.TryParse(v, true, out s.ProgressStyle); break;
                        case "anim": Enum.TryParse(v, true, out s.Animation); break;
                        case "aqi_scale": Enum.TryParse(v, true, out s.AqiUnit); break;
                        case "pin": s.PinExpanded = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                        case "weather": s.ShowWeather = v != "0"; break;
                        case "privacy": s.ShowPrivacyDots = v != "0"; break;
                        case "spectrum": s.ShowSpectrum = v != "0"; break;
                        case "pill_lyrics": s.ShowCollapsedLyrics = v == "1"; break;
                        case "rings": s.ShowTransferRings = v != "0"; break;
                        case "seconds": s.ShowSeconds = v == "1"; break;
                        case "12h": s.Use12Hour = v == "1"; break;
                        case "week_mon": s.WeekStartsMonday = v == "1"; break;
                        case "follow_mouse": s.FollowMouseMonitor = v == "1"; break;
                        case "react_clock": s.ReactToClock = v != "0"; break;
                        case "aqi_on": s.EnableAirQuality = v != "0"; break;
                        case "track_tint": s.LiveTrackTint = v != "0"; break;
                        case "opacity":
                            int op;
                            if (int.TryParse(v, out op)) s.OpacityPercent = Math.Max(60, Math.Min(100, op));
                            break;
                        case "scale":
                            int sc;
                            if (int.TryParse(v, out sc)) s.ScalePercent = Math.Max(80, Math.Min(135, sc));
                            break;
                        case "lyric_offset":
                            int lo;
                            if (int.TryParse(v, out lo)) s.LyricsOffsetMs = Math.Max(-5000, Math.Min(5000, lo));
                            break;
                        case "lat":
                            double lt;
                            if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out lt)) s.LastLat = lt;
                            break;
                        case "lon":
                            double ln;
                            if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out ln)) s.LastLon = ln;
                            break;
                        case "focus_done":
                            int fd;
                            if (int.TryParse(v, out fd)) s.FocusSessionsDone = Math.Max(0, fd);
                            break;
                        case "tb_on": s.EnableStyledTaskbar = v == "1"; break;
                        case "tb_hide_real": s.HideRealTaskbar = v != "0"; break;
                        case "tb_autohide": s.AutoHideNativeTaskbar = v == "1"; break;
                        case "tb_zoom": s.DockHoverZoom = v != "0"; break;
                        case "tb_top": s.TaskbarTopEdge = v == "1"; break;
                        case "tb_h":
                            int tbh;
                            if (int.TryParse(v, out tbh)) s.TaskbarHeight = Math.Max(38, Math.Min(64, tbh));
                            break;
                        case "tb_theme": Enum.TryParse(v, true, out s.TaskbarTheme); break;
                        case "genie_mode": Enum.TryParse(v, true, out s.MinimizeMode); break;
                        case "genie_ms":
                            int gm;
                            if (int.TryParse(v, out gm)) s.GenieDurationMs = Math.Max(180, Math.Min(900, gm));
                            break;
                        case "alttab_anim": s.EnableAltTabAnim = v != "0"; break;
                        case "desktop_anim": s.EnableDesktopAnim = v != "0"; break;
                        case "switcher_ms":
                            int sm;
                            if (int.TryParse(v, out sm)) s.SwitcherDurationMs = Math.Max(140, Math.Min(600, sm));
                            break;
                        case "embedded_island": s.EmbeddedIslandMode = v == "1"; break;
                        case "auto_hide": s.AutoHideTopEdge = v == "1"; break;
                        case "task":
                            if (v.Length > 2 && s.Tasks.Count < 16)
                                s.Tasks.Add(new TaskEntry { Done = v.StartsWith("1|"), Text = v.Substring(2) });
                            break;
                        case "file":
                            if (File.Exists(v) && s.FileTray.Count < 10) s.FileTray.Add(v);
                            break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("theme=" + Theme);
                sb.AppendLine("look=" + Look);
                sb.AppendLine("character=" + Character);
                sb.AppendLine("position=" + Position);
                sb.AppendLine("material=" + Material);
                sb.AppendLine("spectrum_style=" + Spectrum);
                sb.AppendLine("progress_style=" + ProgressStyle);
                sb.AppendLine("anim=" + Animation);
                sb.AppendLine("aqi_scale=" + AqiUnit);
                sb.AppendLine("pin=" + (PinExpanded ? "1" : "0"));
                sb.AppendLine("weather=" + (ShowWeather ? "1" : "0"));
                sb.AppendLine("privacy=" + (ShowPrivacyDots ? "1" : "0"));
                sb.AppendLine("spectrum=" + (ShowSpectrum ? "1" : "0"));
                sb.AppendLine("pill_lyrics=" + (ShowCollapsedLyrics ? "1" : "0"));
                sb.AppendLine("rings=" + (ShowTransferRings ? "1" : "0"));
                sb.AppendLine("seconds=" + (ShowSeconds ? "1" : "0"));
                sb.AppendLine("12h=" + (Use12Hour ? "1" : "0"));
                sb.AppendLine("week_mon=" + (WeekStartsMonday ? "1" : "0"));
                sb.AppendLine("follow_mouse=" + (FollowMouseMonitor ? "1" : "0"));
                sb.AppendLine("react_clock=" + (ReactToClock ? "1" : "0"));
                sb.AppendLine("aqi_on=" + (EnableAirQuality ? "1" : "0"));
                sb.AppendLine("track_tint=" + (LiveTrackTint ? "1" : "0"));
                sb.AppendLine("opacity=" + OpacityPercent);
                sb.AppendLine("scale=" + ScalePercent);
                sb.AppendLine("lyric_offset=" + LyricsOffsetMs);
                if (!double.IsNaN(LastLat) && !double.IsNaN(LastLon))
                {
                    sb.AppendLine("lat=" + LastLat.ToString("0.0", CultureInfo.InvariantCulture));
                    sb.AppendLine("lon=" + LastLon.ToString("0.0", CultureInfo.InvariantCulture));
                }
                sb.AppendLine("focus_done=" + FocusSessionsDone);
                sb.AppendLine("tb_on=" + (EnableStyledTaskbar ? "1" : "0"));
                sb.AppendLine("tb_hide_real=" + (HideRealTaskbar ? "1" : "0"));
                sb.AppendLine("tb_autohide=" + (AutoHideNativeTaskbar ? "1" : "0"));
                sb.AppendLine("tb_zoom=" + (DockHoverZoom ? "1" : "0"));
                sb.AppendLine("tb_top=" + (TaskbarTopEdge ? "1" : "0"));
                sb.AppendLine("tb_h=" + TaskbarHeight);
                sb.AppendLine("tb_theme=" + TaskbarTheme);
                sb.AppendLine("genie_mode=" + MinimizeMode);
                sb.AppendLine("genie_ms=" + GenieDurationMs);
                sb.AppendLine("alttab_anim=" + (EnableAltTabAnim ? "1" : "0"));
                sb.AppendLine("desktop_anim=" + (EnableDesktopAnim ? "1" : "0"));
                sb.AppendLine("switcher_ms=" + SwitcherDurationMs);
                sb.AppendLine("embedded_island=" + (EmbeddedIslandMode ? "1" : "0"));
                sb.AppendLine("auto_hide=" + (AutoHideTopEdge ? "1" : "0"));
                foreach (var tk in Tasks) sb.AppendLine("task=" + (tk.Done ? "1|" : "0|") + tk.Text);
                foreach (var f in FileTray) sb.AppendLine("file=" + f);
                File.WriteAllText(SettingsPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }

    internal sealed class SystemTelemetry
    {
        private ulong _prevIdle, _prevKernel, _prevUser;
        private long _prevRx, _prevTx;
        private DateTime _prevNetUtc = DateTime.UtcNow;
        private bool _hasCpu, _hasNet;

        public int CpuPercent;
        public int RamPercent;
        public double RamUsedGb;
        public double RamTotalGb;
        public int BatteryPercent = 100;
        public bool OnAc = true;
        public bool HasBattery = false;
        public double DiskFreeGb;
        public double NetDownKbps;
        public double NetUpKbps;
        public double SelfWorkingSetMb;

        // 24-point sparkline history buffers
        public float[] CpuHist = new float[24];
        public float[] RamHist = new float[24];
        public float[] NetHist = new float[24];
        public int HistCount;

        public void Sample()
        {
            Native.FILETIME idle, kernel, user;
            if (Native.GetSystemTimes(out idle, out kernel, out user))
            {
                ulong i = idle.ToUInt64(), k = kernel.ToUInt64(), u = user.ToUInt64();
                if (_hasCpu)
                {
                    ulong di = i - _prevIdle;
                    ulong dt = (k - _prevKernel) + (u - _prevUser);
                    if (dt > 0) CpuPercent = (int)Math.Max(0, Math.Min(100, Math.Round((1.0 - (double)di / dt) * 100.0)));
                }
                _prevIdle = i; _prevKernel = k; _prevUser = u; _hasCpu = true;
            }

            var mem = new Native.MEMORYSTATUSEX { dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MEMORYSTATUSEX)) };
            if (Native.GlobalMemoryStatusEx(ref mem))
            {
                RamPercent = (int)mem.dwMemoryLoad;
                RamTotalGb = mem.ullTotalPhys / 1073741824.0;
                RamUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824.0;
            }

            Native.SYSTEM_POWER_STATUS sps;
            if (Native.GetSystemPowerStatus(out sps))
            {
                HasBattery = sps.BatteryFlag != 128 && sps.BatteryLifePercent <= 100;
                OnAc = sps.ACLineStatus == 1;
                if (HasBattery) BatteryPercent = sps.BatteryLifePercent;
            }

            try
            {
                ulong fb, tb, tf;
                if (Native.GetDiskFreeSpaceExW(@"C:\", out fb, out tb, out tf))
                    DiskFreeGb = fb / 1073741824.0;
            }
            catch { }

            try
            {
                long rx = 0, tx = 0;
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    var st = ni.GetIPv4Statistics();
                    rx += st.BytesReceived;
                    tx += st.BytesSent;
                }
                var now = DateTime.UtcNow;
                double dt = (now - _prevNetUtc).TotalSeconds;
                if (_hasNet && dt > 0.2)
                {
                    NetDownKbps = Math.Max(0, (rx - _prevRx) / 1024.0 / dt);
                    NetUpKbps = Math.Max(0, (tx - _prevTx) / 1024.0 / dt);
                }
                _prevRx = rx; _prevTx = tx; _prevNetUtc = now; _hasNet = true;
            }
            catch { }

            try
            {
                using (var p = System.Diagnostics.Process.GetCurrentProcess())
                    SelfWorkingSetMb = p.WorkingSet64 / 1048576.0;
            }
            catch { }

            PushHist(CpuHist, CpuPercent / 100f);
            PushHist(RamHist, RamPercent / 100f);
            PushHist(NetHist, (float)Math.Min(1.0, Math.Log10(1.0 + NetDownKbps) / 4.0));
            if (HistCount < 24) HistCount++;
        }

        private static void PushHist(float[] arr, float val)
        {
            for (int i = 0; i < arr.Length - 1; i++) arr[i] = arr[i + 1];
            arr[arr.Length - 1] = Math.Max(0f, Math.Min(1f, val));
        }
    }

    internal sealed class ForecastSlot
    {
        public string TimeLabel;
        public string Temp;
        public string Cond;
    }

    internal sealed class WeatherSnapshot
    {
        public bool Loaded;
        public bool Fetching;
        public string Temp = "--";
        public string Condition = "Loading...";
        public string City = "Local";
        public string Wind = "--";
        public string Humidity = "--";
        public string Visibility = "--";
        public string FeelsLike = "--";
        public string Sunrise = "06:30 AM";
        public string Sunset = "06:15 PM";
        public double SunriseHour = 6.5;
        public double SunsetHour = 18.25;
        public double Latitude = double.NaN;
        public double Longitude = double.NaN;
        public List<ForecastSlot> Hourly = new List<ForecastSlot>();
        public DateTime LastFetchUtc = DateTime.MinValue;

        public void RefreshAsync(Action onUpdated)
        {
            if (Fetching || (Loaded && (DateTime.UtcNow - LastFetchUtc).TotalMinutes < 30)) return;
            Fetching = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    var req = (HttpWebRequest)WebRequest.Create("https://wttr.in/?format=j1");
                    req.Timeout = 5500;
                    req.ReadWriteTimeout = 5500;
                    req.UserAgent = "AvoraIslandLite/1.5";
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        string json = sr.ReadToEnd();
                        var js = new JavaScriptSerializer();
                        var root = js.DeserializeObject(json) as Dictionary<string, object>;
                        if (root != null)
                        {
                            var curArr = root.ContainsKey("current_condition") ? root["current_condition"] as object[] : null;
                            if (curArr != null && curArr.Length > 0)
                            {
                                var c = curArr[0] as Dictionary<string, object>;
                                if (c != null)
                                {
                                    Temp = Str(c, "temp_C") + "°C";
                                    FeelsLike = Str(c, "FeelsLikeC") + "°C";
                                    Wind = Str(c, "windspeedKmph") + " km/h";
                                    Humidity = Str(c, "humidity") + "%";
                                    Visibility = Str(c, "visibility") + " km";
                                    Condition = FirstVal(c, "weatherDesc");
                                }
                            }
                            var areaArr = root.ContainsKey("nearest_area") ? root["nearest_area"] as object[] : null;
                            if (areaArr != null && areaArr.Length > 0)
                            {
                                var a = areaArr[0] as Dictionary<string, object>;
                                if (a != null)
                                {
                                    City = FirstVal(a, "areaName");
                                    double tLat, tLon;
                                    if (double.TryParse(Str(a, "latitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out tLat))
                                        Latitude = Math.Round(tLat, 1);
                                    if (double.TryParse(Str(a, "longitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out tLon))
                                        Longitude = Math.Round(tLon, 1);
                                }
                            }
                            var wArr = root.ContainsKey("weather") ? root["weather"] as object[] : null;
                            if (wArr != null && wArr.Length > 0)
                            {
                                var day0 = wArr[0] as Dictionary<string, object>;
                                if (day0 != null)
                                {
                                    var astroArr = day0.ContainsKey("astronomy") ? day0["astronomy"] as object[] : null;
                                    if (astroArr != null && astroArr.Length > 0)
                                    {
                                        var astro = astroArr[0] as Dictionary<string, object>;
                                        if (astro != null)
                                        {
                                            string srStr = Str(astro, "sunrise");
                                            string ssStr = Str(astro, "sunset");
                                            if (!string.IsNullOrEmpty(srStr)) { Sunrise = srStr; SunriseHour = ParseHour(srStr, 6.5); }
                                            if (!string.IsNullOrEmpty(ssStr)) { Sunset = ssStr; SunsetHour = ParseHour(ssStr, 18.25); }
                                        }
                                    }
                                    var hArr = day0.ContainsKey("hourly") ? day0["hourly"] as object[] : null;
                                    if (hArr != null)
                                    {
                                        var slots = new List<ForecastSlot>();
                                        int nowH = DateTime.Now.Hour;
                                        for (int i = 0; i < hArr.Length; i++)
                                        {
                                            var h = hArr[i] as Dictionary<string, object>;
                                            if (h == null) continue;
                                            int tm = 0;
                                            int.TryParse(Str(h, "time"), out tm);
                                            int hr = tm / 100;
                                            if (hr < nowH - 2 && slots.Count == 0 && i < hArr.Length - 3) continue;
                                            slots.Add(new ForecastSlot
                                            {
                                                TimeLabel = hr.ToString("00") + ":00",
                                                Temp = Str(h, "tempC") + "°",
                                                Cond = FirstVal(h, "weatherDesc")
                                            });
                                            if (slots.Count >= 6) break;
                                        }
                                        // Wrap from day 1 if fewer than 6 remaining today
                                        if (slots.Count < 6 && wArr.Length > 1)
                                        {
                                            var day1 = wArr[1] as Dictionary<string, object>;
                                            var h1 = day1 != null && day1.ContainsKey("hourly") ? day1["hourly"] as object[] : null;
                                            if (h1 != null)
                                            {
                                                for (int i = 0; i < h1.Length && slots.Count < 6; i++)
                                                {
                                                    var h = h1[i] as Dictionary<string, object>;
                                                    if (h == null) continue;
                                                    int tm = 0;
                                                    int.TryParse(Str(h, "time"), out tm);
                                                    slots.Add(new ForecastSlot
                                                    {
                                                        TimeLabel = (tm / 100).ToString("00") + ":00",
                                                        Temp = Str(h, "tempC") + "°",
                                                        Cond = FirstVal(h, "weatherDesc")
                                                    });
                                                }
                                            }
                                        }
                                        Hourly = slots;
                                    }
                                }
                            }
                            Loaded = true;
                            LastFetchUtc = DateTime.UtcNow;
                            onUpdated();
                        }
                    }
                }
                catch
                {
                    if (!Loaded) Condition = "Offline";
                }
                finally { Fetching = false; }
            });
        }

        private static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? v.ToString().Trim() : "";
        }

        private static string FirstVal(Dictionary<string, object> d, string key)
        {
            object v;
            if (!d.TryGetValue(key, out v)) return "";
            var arr = v as object[];
            if (arr != null && arr.Length > 0)
            {
                var item = arr[0] as Dictionary<string, object>;
                if (item != null) return Str(item, "value");
            }
            return "";
        }

        private static double ParseHour(string s, double fallback)
        {
            DateTime dt;
            if (DateTime.TryParseExact(s.Trim(), new[] { "hh:mm tt", "h:mm tt" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt.Hour + dt.Minute / 60.0;
            return fallback;
        }
    }

    internal sealed class AirQualitySnapshot
    {
        public bool Loaded;
        public bool Fetching;
        public string StatusNote = "Loading 24h PM2.5 & AQI from Open-Meteo...";
        public int UsAqi;
        public int EuAqi;
        public float Pm25;
        public float Pm10;
        public float Ozone;
        public float No2;
        public float[] HourlyPm25 = new float[24];
        public DateTime LastFetchUtc = DateTime.MinValue;

        public void RefreshAsync(double latHint, double lonHint, Action onUpdated)
        {
            if (Fetching || (Loaded && (DateTime.UtcNow - LastFetchUtc).TotalMinutes < 30)) return;
            Fetching = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    double lat = double.IsNaN(latHint) ? 28.6 : Math.Round(latHint, 1);
                    double lon = double.IsNaN(lonHint) ? 77.2 : Math.Round(lonHint, 1);
                    if (double.IsNaN(latHint) || double.IsNaN(lonHint))
                    {
                        try
                        {
                            var lreq = (HttpWebRequest)WebRequest.Create("https://wttr.in/?format=j1");
                            lreq.Timeout = 3500;
                            lreq.UserAgent = "AvoraIslandLite/1.5";
                            using (var lr = (HttpWebResponse)lreq.GetResponse())
                            using (var lsr = new StreamReader(lr.GetResponseStream(), Encoding.UTF8))
                            {
                                var root = new JavaScriptSerializer().DeserializeObject(lsr.ReadToEnd()) as Dictionary<string, object>;
                                var areas = root != null && root.ContainsKey("nearest_area") ? root["nearest_area"] as object[] : null;
                                if (areas != null && areas.Length > 0)
                                {
                                    var a = areas[0] as Dictionary<string, object>;
                                    double tLat, tLon;
                                    if (a != null && a.ContainsKey("latitude") && double.TryParse(a["latitude"].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out tLat))
                                        lat = Math.Round(tLat, 1);
                                    if (a != null && a.ContainsKey("longitude") && double.TryParse(a["longitude"].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out tLon))
                                        lon = Math.Round(tLon, 1);
                                }
                            }
                        }
                        catch { }
                    }

                    string url = string.Format(CultureInfo.InvariantCulture,
                        "https://air-quality-api.open-meteo.com/v1/air-quality?latitude={0:0.0}&longitude={1:0.0}&current=us_aqi,european_aqi,pm2_5,pm10,ozone,nitrogen_dioxide&hourly=pm2_5&past_days=1&forecast_days=1",
                        lat, lon);
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Timeout = 7000;
                    req.ReadWriteTimeout = 7000;
                    req.UserAgent = "AvoraIslandLite/1.5";
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        var root = new JavaScriptSerializer().DeserializeObject(sr.ReadToEnd()) as Dictionary<string, object>;
                        if (root != null)
                        {
                            var cur = root.ContainsKey("current") ? root["current"] as Dictionary<string, object> : null;
                            if (cur != null)
                            {
                                UsAqi = (int)Math.Round(Num(cur, "us_aqi"));
                                EuAqi = (int)Math.Round(Num(cur, "european_aqi"));
                                Pm25 = (float)Num(cur, "pm2_5");
                                Pm10 = (float)Num(cur, "pm10");
                                Ozone = (float)Num(cur, "ozone");
                                No2 = (float)Num(cur, "nitrogen_dioxide");
                            }
                            var hr = root.ContainsKey("hourly") ? root["hourly"] as Dictionary<string, object> : null;
                            var arr = hr != null && hr.ContainsKey("pm2_5") ? hr["pm2_5"] as IList : null;
                            if (arr != null && arr.Count > 0)
                            {
                                int start = Math.Max(0, arr.Count - 24);
                                for (int i = 0; i < 24 && start + i < arr.Count; i++)
                                {
                                    double v = 0;
                                    if (arr[start + i] != null) double.TryParse(arr[start + i].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
                                    HourlyPm25[i] = (float)v;
                                }
                            }
                            Loaded = true;
                            StatusNote = "";
                            LastFetchUtc = DateTime.UtcNow;
                            onUpdated();
                        }
                    }
                }
                catch (Exception ex)
                {
                    StatusNote = "AQI unavailable: " + ex.Message;
                    onUpdated();
                }
                finally { Fetching = false; }
            });
        }

        public int GetScaledAqi(AqiScale scale, out string label, out Color badgeColor)
        {
            int val = UsAqi;
            if (scale == AqiScale.EU)
            {
                val = EuAqi;
                if (val <= 20) { label = "Good"; badgeColor = Color.FromArgb(255, 52, 199, 89); }
                else if (val <= 40) { label = "Fair"; badgeColor = Color.FromArgb(255, 163, 217, 79); }
                else if (val <= 60) { label = "Moderate"; badgeColor = Color.FromArgb(255, 255, 204, 0); }
                else if (val <= 80) { label = "Poor"; badgeColor = Color.FromArgb(255, 255, 149, 0); }
                else { label = "Very Poor"; badgeColor = Color.FromArgb(255, 255, 69, 58); }
                return val;
            }
            if (scale == AqiScale.India)
            {
                val = (int)Math.Round(Pm25 * (Pm25 <= 30 ? 1.66 : Pm25 <= 60 ? 1.66 : 2.1));
                if (val <= 50) { label = "Good"; badgeColor = Color.FromArgb(255, 52, 199, 89); }
                else if (val <= 100) { label = "Satisfactory"; badgeColor = Color.FromArgb(255, 163, 217, 79); }
                else if (val <= 200) { label = "Moderate"; badgeColor = Color.FromArgb(255, 255, 204, 0); }
                else if (val <= 300) { label = "Poor"; badgeColor = Color.FromArgb(255, 255, 149, 0); }
                else { label = "Severe"; badgeColor = Color.FromArgb(255, 255, 69, 58); }
                return val;
            }
            // US AQI
            if (val <= 50) { label = "Good"; badgeColor = Color.FromArgb(255, 52, 199, 89); }
            else if (val <= 100) { label = "Moderate"; badgeColor = Color.FromArgb(255, 255, 204, 0); }
            else if (val <= 150) { label = "Sensitive"; badgeColor = Color.FromArgb(255, 255, 149, 0); }
            else if (val <= 200) { label = "Unhealthy"; badgeColor = Color.FromArgb(255, 255, 69, 58); }
            else { label = "Hazardous"; badgeColor = Color.FromArgb(255, 191, 90, 242); }
            return val;
        }

        private static double Num(Dictionary<string, object> d, string k)
        {
            object v;
            double r;
            if (d.TryGetValue(k, out v) && v != null && double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out r))
                return r;
            return 0;
        }
    }

    internal sealed class LyricLine
    {
        public double TimeSec;
        public string Text;
    }

    internal sealed class LyricsEngine
    {
        public string TrackKey = "";
        public List<LyricLine> Lines = new List<LyricLine>();
        public string Status = "Play a song to load synced lyrics";
        public DateTime TrackStartUtc = DateTime.UtcNow;
        private bool _fetching;

        private static string CacheDir
        {
            get
            {
                string d = Path.Combine(IslandSettings.DataDir, "lyrics");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        public static void ClearCache(out int files, out long bytes)
        {
            files = 0; bytes = 0;
            try
            {
                foreach (var f in Directory.GetFiles(CacheDir))
                {
                    try { var fi = new FileInfo(f); bytes += fi.Length; fi.Delete(); files++; } catch { }
                }
            }
            catch { }
        }

        public void SetTrack(string title, Action onLoaded)
        {
            string key = (title ?? "").Trim();
            if (key == TrackKey) return;
            TrackKey = key;
            TrackStartUtc = DateTime.UtcNow;
            Lines.Clear();
            if (string.IsNullOrEmpty(key))
            {
                Status = "Play a song to load synced lyrics";
                return;
            }

            // Parse "Artist - Track" or "Track - Artist"
            string artist = "", track = key;
            int dash = key.IndexOf(" - ");
            if (dash > 0)
            {
                artist = key.Substring(0, dash).Trim();
                track = key.Substring(dash + 3).Trim();
            }

            // Check cache first
            string cacheFile = Path.Combine(CacheDir, HashKey(key) + ".lrc");
            if (File.Exists(cacheFile))
            {
                try
                {
                    ParseLrc(File.ReadAllText(cacheFile, Encoding.UTF8));
                    if (Lines.Count > 0) { Status = ""; onLoaded(); return; }
                }
                catch { }
            }

            if (_fetching) return;
            _fetching = true;
            Status = "Fetching synced lyrics...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    string q = string.IsNullOrEmpty(artist)
                        ? ("https://lrclib.net/api/search?q=" + Uri.EscapeDataString(track))
                        : ("https://lrclib.net/api/search?artist_name=" + Uri.EscapeDataString(artist) + "&track_name=" + Uri.EscapeDataString(track));
                    var req = (HttpWebRequest)WebRequest.Create(q);
                    req.Timeout = 5000;
                    req.UserAgent = "AvoraIslandLite/1.5 (https://github.com/VoidRanger-47/Avora)";
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        var arr = new JavaScriptSerializer().DeserializeObject(sr.ReadToEnd()) as object[];
                        if (arr != null)
                        {
                            for (int i = 0; i < arr.Length; i++)
                            {
                                var item = arr[i] as Dictionary<string, object>;
                                if (item == null) continue;
                                object sl;
                                if (item.TryGetValue("syncedLyrics", out sl) && sl != null && !string.IsNullOrWhiteSpace(sl.ToString()))
                                {
                                    string lrc = sl.ToString();
                                    if (key == TrackKey)
                                    {
                                        try { File.WriteAllText(cacheFile, lrc, Encoding.UTF8); } catch { }
                                        ParseLrc(lrc);
                                        Status = "";
                                        onLoaded();
                                    }
                                    return;
                                }
                            }
                        }
                    }
                    if (key == TrackKey) Status = "No synced lyrics found";
                }
                catch
                {
                    if (key == TrackKey) Status = "Lyrics offline";
                }
                finally { _fetching = false; }
            });
        }

        private void ParseLrc(string raw)
        {
            var list = new List<LyricLine>();
            var rows = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < rows.Length; i++)
            {
                string row = rows[i].Trim();
                if (!row.StartsWith("[")) continue;
                int close = row.IndexOf(']');
                if (close < 5) continue;
                string ts = row.Substring(1, close - 1);
                int colon = ts.IndexOf(':');
                if (colon <= 0) continue;
                double min, sec;
                if (!double.TryParse(ts.Substring(0, colon), NumberStyles.Float, CultureInfo.InvariantCulture, out min)) continue;
                if (!double.TryParse(ts.Substring(colon + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out sec)) continue;
                string text = row.Substring(close + 1).Trim();
                if (text.Length == 0) continue;
                list.Add(new LyricLine { TimeSec = min * 60.0 + sec, Text = text });
            }
            list.Sort(delegate (LyricLine a, LyricLine b) { return a.TimeSec.CompareTo(b.TimeSec); });
            Lines = list;
        }

        public int GetCurrentIndex(int offsetMs)
        {
            if (Lines.Count == 0) return -1;
            double elapsed = (DateTime.UtcNow - TrackStartUtc).TotalSeconds + (offsetMs / 1000.0);
            int idx = 0;
            for (int i = 0; i < Lines.Count; i++)
            {
                if (Lines[i].TimeSec <= elapsed) idx = i;
                else break;
            }
            return idx;
        }

        private static string HashKey(string s)
        {
            using (var sha = SHA1.Create())
            {
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(s.ToLowerInvariant()));
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(b[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }

    internal sealed class ClipEntry
    {
        public string Text;
        public DateTime Time;
    }

    internal sealed class TransferEntry
    {
        public string Name;
        public string FullPath;
        public long Bytes;
        public bool Active;
        public DateTime UpdatedUtc;
    }

    internal sealed class DownloadTracker
    {
        public List<TransferEntry> Items = new List<TransferEntry>();
        public bool HasActive;
        private string _dlDir;

        public DownloadTracker()
        {
            try
            {
                _dlDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
            catch { }
        }

        public void Refresh()
        {
            if (string.IsNullOrEmpty(_dlDir) || !Directory.Exists(_dlDir)) return;
            try
            {
                var files = new DirectoryInfo(_dlDir).GetFiles();
                Array.Sort(files, delegate (FileInfo a, FileInfo b) { return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc); });
                var list = new List<TransferEntry>();
                bool active = false;
                for (int i = 0; i < files.Length && list.Count < 5; i++)
                {
                    var fi = files[i];
                    string ext = fi.Extension.ToLowerInvariant();
                    bool isPart = ext == ".crdownload" || ext == ".part" || ext == ".tmp" || ext == ".opdownload";
                    if (isPart) active = true;
                    list.Add(new TransferEntry
                    {
                        Name = fi.Name,
                        FullPath = fi.FullName,
                        Bytes = fi.Length,
                        Active = isPart,
                        UpdatedUtc = fi.LastWriteTimeUtc
                    });
                }
                Items = list;
                HasActive = active;
            }
            catch { }
        }

        public static string FormatBytes(long b)
        {
            if (b >= 1073741824) return string.Format("{0:0.0} GB", b / 1073741824.0);
            if (b >= 1048576) return string.Format("{0:0.0} MB", b / 1048576.0);
            if (b >= 1024) return string.Format("{0:0} KB", b / 1024.0);
            return b + " B";
        }
    }

    internal static class SkyCalc
    {
        public static double GetMoonPhase(DateTime utc)
        {
            double synodic = 29.530588853;
            DateTime epoch = new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);
            double days = (utc - epoch).TotalDays;
            double phase = (days % synodic) / synodic;
            if (phase < 0) phase += 1.0;
            return phase;
        }

        public static string MoonPhaseName(double phase)
        {
            if (phase < 0.06 || phase >= 0.94) return "New Moon";
            if (phase < 0.22) return "Waxing Crescent";
            if (phase < 0.28) return "First Quarter";
            if (phase < 0.46) return "Waxing Gibbous";
            if (phase < 0.54) return "Full Moon";
            if (phase < 0.72) return "Waning Gibbous";
            if (phase < 0.78) return "Last Quarter";
            return "Waning Crescent";
        }
    }
}
