using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;

namespace AvoraIslandLite
{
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

    internal enum IslandTab
    {
        Media = 0,
        Vitals = 1,
        Calendar = 2,
        Weather = 3,
        Sky = 4,
        Files = 5
    }

    // Windhawk clean flat material: soft downward depth shading, shadow, subtle accent wash, ZERO bright rim line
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
                    return Make("Graphite", false, 0x222326, 0x16171A, 0x2B2D32, 0x8AB4F8, 0xF3F4F6, 0xB8BCC6, 0x7E8492);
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
                    return Make("Porcelain", true, 0xF6F6F9, 0xEAEAF0, 0xDFDFE8, 0x0A66D9, 0x141519, 0x454954, 0x707582);
                default:
                    return Make("Obsidian", false, 0x141417, 0x0A0A0D, 0x1E1E24, 0xFF6B5E, 0xF5F5F7, 0xADADB8, 0x71717E);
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
                AccentSoft = Color.FromArgb(light ? 28 : 34, a.R, a.G, a.B),
                TextPrimary = FromHex(t1),
                TextSecondary = FromHex(t2),
                TextMuted = FromHex(t3),
                Shadow = Color.FromArgb(light ? 65 : 135, 0, 0, 0)
            };
        }

        private static Color FromHex(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }
    }

    internal sealed class IslandSettings
    {
        public IslandThemeId Theme = IslandThemeId.Obsidian;
        public ClockCharacter Character = ClockCharacter.SkyCat;
        public IslandPosition Position = IslandPosition.TopCenter;
        public bool PinExpanded = false;
        public bool ShowWeather = true;
        public bool ShowPrivacyDots = true;
        public bool ShowSpectrum = true;
        public int OpacityPercent = 96;
        public List<string> FileTray = new List<string>();

        private static string SettingsPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AvoraIslandLite");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "settings.ini");
            }
        }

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
                        case "character": Enum.TryParse(v, true, out s.Character); break;
                        case "position": Enum.TryParse(v, true, out s.Position); break;
                        case "pin": s.PinExpanded = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                        case "weather": s.ShowWeather = v != "0"; break;
                        case "privacy": s.ShowPrivacyDots = v != "0"; break;
                        case "spectrum": s.ShowSpectrum = v != "0"; break;
                        case "opacity":
                            int op;
                            if (int.TryParse(v, out op)) s.OpacityPercent = Math.Max(65, Math.Min(100, op));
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
                sb.AppendLine("character=" + Character);
                sb.AppendLine("position=" + Position);
                sb.AppendLine("pin=" + (PinExpanded ? "1" : "0"));
                sb.AppendLine("weather=" + (ShowWeather ? "1" : "0"));
                sb.AppendLine("privacy=" + (ShowPrivacyDots ? "1" : "0"));
                sb.AppendLine("spectrum=" + (ShowSpectrum ? "1" : "0"));
                sb.AppendLine("opacity=" + OpacityPercent);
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

        public void Sample()
        {
            // CPU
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

            // RAM
            var mem = new Native.MEMORYSTATUSEX { dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MEMORYSTATUSEX)) };
            if (Native.GlobalMemoryStatusEx(ref mem))
            {
                RamPercent = (int)mem.dwMemoryLoad;
                RamTotalGb = mem.ullTotalPhys / 1073741824.0;
                RamUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824.0;
            }

            // Battery
            Native.SYSTEM_POWER_STATUS sps;
            if (Native.GetSystemPowerStatus(out sps))
            {
                HasBattery = sps.BatteryFlag != 128 && sps.BatteryLifePercent <= 100;
                OnAc = sps.ACLineStatus == 1;
                if (HasBattery) BatteryPercent = sps.BatteryLifePercent;
            }

            // Disk C:
            try
            {
                ulong fb, tb, tf;
                if (Native.GetDiskFreeSpaceExW(@"C:\", out fb, out tb, out tf))
                    DiskFreeGb = fb / 1073741824.0;
            }
            catch { }

            // Network
            try
            {
                long rx = 0, tx = 0;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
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
        }
    }

    internal sealed class WeatherSnapshot
    {
        public bool Loaded;
        public bool Fetching;
        public string Temp = "--";
        public string Condition = "Offline";
        public string City = "Local";
        public string Wind = "--";
        public string Humidity = "--";
        public DateTime LastFetchUtc = DateTime.MinValue;

        public void RefreshAsync(Action onUpdated)
        {
            if (Fetching || (Loaded && (DateTime.UtcNow - LastFetchUtc).TotalMinutes < 30)) return;
            Fetching = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    var req = (HttpWebRequest)WebRequest.Create("https://wttr.in/?format=%t|%C|%l|%w|%h");
                    req.Timeout = 4500;
                    req.ReadWriteTimeout = 4500;
                    req.UserAgent = "AvoraIslandLite/1.0";
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        string text = sr.ReadToEnd().Trim();
                        var parts = text.Split('|');
                        if (parts.Length >= 5)
                        {
                            Temp = parts[0].Replace("+", "").Trim();
                            Condition = parts[1].Trim();
                            City = parts[2].Split(',')[0].Trim();
                            Wind = parts[3].Trim();
                            Humidity = parts[4].Trim();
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
                finally
                {
                    Fetching = false;
                }
            });
        }
    }

    internal static class SkyCalc
    {
        // Fast pure-math lunar phase (0 = new, 0.5 = full)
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
