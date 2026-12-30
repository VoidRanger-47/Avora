using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace AvoraIslandLite
{
    internal sealed class RenderContext
    {
        public IslandSettings Settings;
        public ThemePalette Pal;
        public Color ActiveAccent;
        public SystemTelemetry Telemetry;
        public WeatherSnapshot Weather;
        public AirQualitySnapshot Aqi;
        public LyricsEngine Lyrics;
        public DownloadTracker Downloads;
        public List<ClipEntry> Clips;
        public List<BluetoothDeviceInfo> BtDevices;
        public List<HitRegion> Hits;
        public Font FontTime, FontTitle, FontBody, FontSmall, FontMicro, FontBig, FontMono;
        public string NowPlayingTitle;
        public string NowPlayingSrc;
        public bool CamActive, MicActive, MicMuted;
        public float AudioPeak;
        public float[] Bars;
        public float Phase;
        public float LastVolToastAlpha, LastVolScalar;
        public bool LastVolMuted;
        public float LastBrightToastAlpha;
        public int LastBrightPct;
        public bool FocusRunning;
        public TimeSpan FocusRemaining;
        public float ClockPulse;
        public IslandTab Tab;
        public DrapeoStyleSpec DrapeoSpec;
        public string HoverId;
        public string PressedId;
        public Dictionary<string, float> HoverMix;
        public string QaToastId;
        public string QaToastText;
        public float QaToastAlpha;
        public bool KineticOpen;
    }

    internal static class IslandRenderers
    {
        public static string TabName(IslandTab tab)
        {
            switch (tab)
            {
                case IslandTab.Dash: return "Dash";
                case IslandTab.Media: return "Media";
                case IslandTab.Lyrics: return "Lyrics";
                case IslandTab.Vitals: return "Vitals";
                case IslandTab.Weather: return "Weather";
                case IslandTab.Sky: return "Sky";
                case IslandTab.Aqi: return "AQI";
                case IslandTab.Calendar: return "Calendar";
                case IslandTab.Tasks: return "Tasks";
                case IslandTab.Mixer: return "Mixer";
                case IslandTab.Taskbar: return "Taskbar";
                case IslandTab.Files: return "Files";
                case IslandTab.Clipboard: return "Clip";
                case IslandTab.Bluetooth: return "BT";
                case IslandTab.Transfers: return "Transfers";
                default: return "Dash";
            }
        }

        public static GraphicsPath RoundedPath(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            if (r.Width <= 0.5f || r.Height <= 0.5f) { p.AddRectangle(r); return p; }
            float d = Math.Min(Math.Min(r.Width, r.Height), Math.Max(0.5f, radius * 2f));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
            return s.Substring(0, max - 1) + "…";
        }

        public static void DrawClockCharacter(Graphics g, RectangleF box, ClockCharacter ch, float pulse, bool reactToClock)
        {
            var now = DateTime.Now;
            double hrAng = ((now.Hour % 12) + now.Minute / 60.0) / 12.0 * Math.PI * 2.0 - Math.PI * 0.5;
            double minAng = ((now.Minute + now.Second / 60.0) / 60.0) * Math.PI * 2.0 - Math.PI * 0.5;
            float cx = box.X + box.Width * 0.5f;
            float cy = box.Y + box.Height * 0.5f;
            float rad = box.Width * 0.5f;

            // Optional 12 subtle rays on the top of the hour (Windhawk "React to clock")
            if (reactToClock && (now.Minute == 0 && now.Second < 8))
            {
                using (var ray = new Pen(Color.FromArgb(140, 255, 214, 102), 1.1f))
                {
                    for (int i = 0; i < 12; i++)
                    {
                        double a = i / 12.0 * Math.PI * 2.0;
                        float r0 = rad + 0.5f;
                        float r1 = rad + 3.2f;
                        g.DrawLine(ray, cx + (float)Math.Cos(a) * r0, cy + (float)Math.Sin(a) * r0,
                                        cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1);
                    }
                }
            }

            float scale = 1f + pulse * 0.08f;
            var b = new RectangleF(cx - rad * scale, cy - rad * scale, box.Width * scale, box.Height * scale);
            var prevClip = g.Clip;
            using (var cp = new GraphicsPath())
            {
                cp.AddEllipse(b);
                // Soft sky backdrop gradient per character
                Color topC = Color.FromArgb(255, 16, 20, 44);
                Color botC = Color.FromArgb(255, 34, 24, 62);
                if (ch == ClockCharacter.Astronaut)
                {
                    topC = Color.FromArgb(255, 46, 98, 172);
                    botC = Color.FromArgb(255, 128, 184, 232);
                }
                else if (ch == ClockCharacter.BlackHole)
                {
                    topC = Color.FromArgb(255, 12, 10, 18);
                    botC = Color.FromArgb(255, 30, 18, 14);
                }
                else if (ch == ClockCharacter.AuroraPlanet)
                {
                    topC = Color.FromArgb(255, 22, 16, 48);
                    botC = Color.FromArgb(255, 58, 34, 96);
                }
                using (var bg = new LinearGradientBrush(b, topC, botC, LinearGradientMode.Vertical))
                    g.FillPath(bg, cp);

                g.SetClip(cp, CombineMode.Intersect);
                switch (ch)
                {
                    case ClockCharacter.SkyCat:
                        // Tiny stars
                        using (var st = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
                        {
                            g.FillEllipse(st, b.X + 4f, b.Y + 4f, 1.5f, 1.5f);
                            g.FillEllipse(st, b.Right - 6f, b.Y + 5f, 1.3f, 1.3f);
                            g.FillEllipse(st, b.Right - 5f, cy + 1f, 1.1f, 1.1f);
                        }
                        // Crescent moon
                        using (var moon = new SolidBrush(Color.FromArgb(255, 255, 226, 148)))
                            g.FillEllipse(moon, b.X + 4f, b.Y + 3.5f, 9f, 9f);
                        using (var cut = new SolidBrush(topC))
                            g.FillEllipse(cut, b.X + 7f, b.Y + 2.5f, 8.5f, 8.5f);
                        // Cat silhouette (ears + head + body curve)
                        using (var cat = new SolidBrush(Color.FromArgb(255, 240, 242, 252)))
                        {
                            g.FillPolygon(cat, new[] { new PointF(cx - 4.5f, cy + 2f), new PointF(cx - 3.5f, cy - 2f), new PointF(cx - 1f, cy + 1f) });
                            g.FillPolygon(cat, new[] { new PointF(cx + 4.5f, cy + 2f), new PointF(cx + 3.5f, cy - 2f), new PointF(cx + 1f, cy + 1f) });
                            g.FillEllipse(cat, cx - 4.5f, cy + 0.5f, 9f, 7.5f);
                            g.FillEllipse(cat, cx - 5.5f, cy + 5.5f, 11f, 8f);
                        }
                        break;

                    case ClockCharacter.AuroraPlanet:
                        // Tilted lavender ring (back half)
                        var m = g.Transform;
                        g.TranslateTransform(cx, cy);
                        g.RotateTransform(-22f);
                        using (var backRing = new Pen(Color.FromArgb(140, 198, 174, 255), 1.5f))
                            g.DrawArc(backRing, -9.5f, -3.5f, 19f, 7f, 180, 180);
                        g.Transform = m;
                        // Planet sphere gradient
                        using (var pg = new LinearGradientBrush(new RectangleF(cx - 5f, cy - 5f, 10f, 10f), Color.FromArgb(255, 162, 204, 255), Color.FromArgb(255, 92, 116, 224), LinearGradientMode.ForwardDiagonal))
                            g.FillEllipse(pg, cx - 5f, cy - 5f, 10f, 10f);
                        // Front ring half
                        g.TranslateTransform(cx, cy);
                        g.RotateTransform(-22f);
                        using (var frontRing = new Pen(Color.FromArgb(235, 220, 202, 255), 1.6f))
                            g.DrawArc(frontRing, -9.5f, -3.5f, 19f, 7f, 0, 180);
                        g.Transform = m;
                        // Two tiny moons
                        using (var m1 = new SolidBrush(Color.FromArgb(255, 240, 244, 255)))
                        {
                            g.FillEllipse(m1, b.X + 4f, b.Y + 4f, 2.4f, 2.4f);
                            g.FillEllipse(m1, b.Right - 6f, b.Bottom - 6f, 2.0f, 2.0f);
                        }
                        break;

                    case ClockCharacter.Astronaut:
                        // Soft clouds at bottom
                        using (var cl = new SolidBrush(Color.FromArgb(110, 255, 255, 255)))
                            g.FillEllipse(cl, b.X - 2f, b.Bottom - 6f, b.Width + 4f, 10f);
                        // Suit shoulders
                        using (var suit = new SolidBrush(Color.FromArgb(255, 245, 247, 252)))
                        {
                            g.FillEllipse(suit, cx - 6.5f, cy + 3.5f, 13f, 8f);
                            g.FillEllipse(suit, cx - 5.5f, cy - 5.5f, 11f, 10.5f);
                        }
                        // Gold visor + glossy glint
                        using (var vis = new LinearGradientBrush(new RectangleF(cx - 3.8f, cy - 3.2f, 7.6f, 5.6f), Color.FromArgb(255, 255, 214, 96), Color.FromArgb(255, 206, 128, 30), LinearGradientMode.Vertical))
                            g.FillEllipse(vis, cx - 3.8f, cy - 3.2f, 7.6f, 5.6f);
                        using (var gl = new SolidBrush(Color.FromArgb(190, 255, 255, 255)))
                            g.FillEllipse(gl, cx - 2.3f, cy - 2.4f, 2.4f, 1.5f);
                        break;

                    case ClockCharacter.BlackHole:
                        var mb = g.Transform;
                        g.TranslateTransform(cx, cy);
                        g.RotateTransform(-18f);
                        using (var glow = new Pen(Color.FromArgb(90, 255, 132, 42), 5.0f))
                            g.DrawEllipse(glow, -9f, -3.2f, 18f, 6.4f);
                        using (var disc = new Pen(Color.FromArgb(255, 255, 198, 106), 1.9f))
                            g.DrawEllipse(disc, -9f, -3.0f, 18f, 6.0f);
                        g.Transform = mb;
                        // Event horizon halo + pitch core
                        using (var rim = new Pen(Color.FromArgb(180, 255, 168, 86), 1.3f))
                            g.DrawEllipse(rim, cx - 4.4f, cy - 4.4f, 8.8f, 8.8f);
                        using (var core = new SolidBrush(Color.Black))
                            g.FillEllipse(core, cx - 4.0f, cy - 4.0f, 8.0f, 8.0f);
                        break;
                }
                g.Clip = prevClip;
            }

            // Windhawk gold inner hour dot + pale outer minute dot
            float hx = cx + (float)Math.Cos(hrAng) * (rad * 0.45f);
            float hy = cy + (float)Math.Sin(hrAng) * (rad * 0.45f);
            float mx = cx + (float)Math.Cos(minAng) * (rad * 0.78f);
            float my = cy + (float)Math.Sin(minAng) * (rad * 0.78f);
            using (var hb = new SolidBrush(Color.FromArgb(255, 255, 206, 74)))
                g.FillEllipse(hb, hx - 1.7f, hy - 1.7f, 3.4f, 3.4f);
            using (var mb2 = new SolidBrush(Color.FromArgb(255, 236, 242, 255)))
                g.FillEllipse(mb2, mx - 1.3f, my - 1.3f, 2.6f, 2.6f);
        }

        public static void DrawWeatherGlyph(Graphics g, RectangleF r, string condition, float phase)
        {
            string c = (condition ?? "").ToLowerInvariant();
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            float s = Math.Min(r.Width, r.Height);

            bool rain = c.Contains("rain") || c.Contains("drizzle") || c.Contains("shower");
            bool storm = c.Contains("thunder") || c.Contains("storm");
            bool snow = c.Contains("snow") || c.Contains("sleet") || c.Contains("ice");
            bool cloud = c.Contains("cloud") || c.Contains("overcast") || c.Contains("mist") || c.Contains("fog") || rain || snow || storm;
            bool sun = c.Contains("sun") || c.Contains("clear") || c.Contains("partly") || !cloud;

            if (sun)
            {
                float sx = cloud ? cx + s * 0.14f : cx;
                float sy = cloud ? cy - s * 0.14f : cy;
                float sr = s * (cloud ? 0.2f : 0.24f);
                using (var rayPen = new Pen(Color.FromArgb(220, 255, 204, 68), Math.Max(1.1f, s * 0.065f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI * 0.25 + phase * 0.08;
                        g.DrawLine(rayPen, sx + (float)Math.Cos(a) * (sr + s * 0.07f), sy + (float)Math.Sin(a) * (sr + s * 0.07f),
                                           sx + (float)Math.Cos(a) * (sr + s * 0.17f), sy + (float)Math.Sin(a) * (sr + s * 0.17f));
                    }
                }
                using (var sb = new LinearGradientBrush(new RectangleF(sx - sr, sy - sr, sr * 2f, sr * 2f), Color.FromArgb(255, 255, 224, 96), Color.FromArgb(255, 255, 164, 48), LinearGradientMode.Vertical))
                    g.FillEllipse(sb, sx - sr, sy - sr, sr * 2f, sr * 2f);
            }

            if (cloud)
            {
                Color cTop = (storm || rain) ? Color.FromArgb(255, 160, 174, 198) : Color.FromArgb(255, 232, 238, 248);
                Color cBot = (storm || rain) ? Color.FromArgb(255, 108, 122, 148) : Color.FromArgb(255, 184, 196, 214);
                var cb = new RectangleF(cx - s * 0.36f, cy - s * 0.04f, s * 0.72f, s * 0.34f);
                using (var br = new LinearGradientBrush(cb, cTop, cBot, LinearGradientMode.Vertical))
                {
                    g.FillEllipse(br, cx - s * 0.24f, cy - s * 0.18f, s * 0.38f, s * 0.36f);
                    g.FillEllipse(br, cx - s * 0.02f, cy - s * 0.11f, s * 0.32f, s * 0.30f);
                    using (var rp = RoundedPath(new RectangleF(cb.X, cb.Y + s * 0.08f, cb.Width, cb.Height * 0.72f), s * 0.12f))
                        g.FillPath(br, rp);
                }
            }

            if (rain || storm)
            {
                using (var drop = new Pen(Color.FromArgb(240, 90, 186, 255), Math.Max(1.1f, s * 0.055f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float dy = (phase * 6f) % (s * 0.14f);
                    for (int i = -1; i <= 1; i++)
                    {
                        float rx = cx + i * s * 0.16f;
                        g.DrawLine(drop, rx, cy + s * 0.28f + dy * 0.4f, rx - s * 0.05f, cy + s * 0.42f + dy * 0.4f);
                    }
                }
            }
            if (snow)
            {
                using (var fl = new SolidBrush(Color.FromArgb(240, 235, 245, 255)))
                {
                    for (int i = -1; i <= 1; i++)
                        g.FillEllipse(fl, cx + i * s * 0.18f - 1.5f, cy + s * 0.30f + ((i + 1) % 2) * s * 0.07f, 3f, 3f);
                }
            }
            if (storm)
            {
                using (var bolt = new SolidBrush(Color.FromArgb(255, 255, 218, 68)))
                    g.FillPolygon(bolt, new[] {
                        new PointF(cx + s * 0.02f, cy + s * 0.18f),
                        new PointF(cx - s * 0.08f, cy + s * 0.34f),
                        new PointF(cx + s * 0.01f, cy + s * 0.34f),
                        new PointF(cx - s * 0.04f, cy + s * 0.48f),
                        new PointF(cx + s * 0.10f, cy + s * 0.29f),
                        new PointF(cx + s * 0.01f, cy + s * 0.29f)
                    });
            }
        }

        public static void DrawTabIcon(Graphics g, IslandTab tab, RectangleF r, Color color)
        {
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            using (var pen = new Pen(color, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var br = new SolidBrush(color))
            {
                switch (tab)
                {
                    case IslandTab.Dash: // 2x2 Avora Hub grid
                        g.DrawRectangle(pen, cx - 4.5f, cy - 4.5f, 3.6f, 3.6f);
                        g.DrawRectangle(pen, cx + 0.9f, cy - 4.5f, 3.6f, 3.6f);
                        g.DrawRectangle(pen, cx - 4.5f, cy + 0.9f, 3.6f, 3.6f);
                        g.DrawRectangle(pen, cx + 0.9f, cy + 0.9f, 3.6f, 3.6f);
                        break;
                    case IslandTab.Tasks: // Checkbox + check
                        g.DrawRectangle(pen, cx - 4.2f, cy - 4.2f, 8.4f, 8.4f);
                        g.DrawLines(pen, new[] { new PointF(cx - 2.3f, cy), new PointF(cx - 0.5f, cy + 2f), new PointF(cx + 2.6f, cy - 2f) });
                        break;
                    case IslandTab.Taskbar: // Dock bar
                        g.DrawRectangle(pen, cx - 5.2f, cy + 0.5f, 10.4f, 4f);
                        g.FillRectangle(br, cx - 3.6f, cy - 2.6f, 2f, 2f);
                        g.FillRectangle(br, cx - 1f, cy - 2.6f, 2f, 2f);
                        g.FillRectangle(br, cx + 1.6f, cy - 2.6f, 2f, 2f);
                        break;
                    case IslandTab.Mixer: // Sliders
                        g.DrawLine(pen, cx - 3.6f, cy - 4.5f, cx - 3.6f, cy + 4.5f);
                        g.DrawLine(pen, cx, cy - 4.5f, cx, cy + 4.5f);
                        g.DrawLine(pen, cx + 3.6f, cy - 4.5f, cx + 3.6f, cy + 4.5f);
                        g.FillEllipse(br, cx - 5.2f, cy - 2.4f, 3.2f, 3.2f);
                        g.FillEllipse(br, cx - 1.6f, cy + 0.6f, 3.2f, 3.2f);
                        g.FillEllipse(br, cx + 2.0f, cy - 3.2f, 3.2f, 3.2f);
                        break;
                    case IslandTab.Media: // Music note
                        g.FillEllipse(br, cx - 4.2f, cy + 1.2f, 3.6f, 3f);
                        g.FillEllipse(br, cx + 1.0f, cy + 0.2f, 3.6f, 3f);
                        g.DrawLine(pen, cx - 1f, cy + 2f, cx - 1f, cy - 4.5f);
                        g.DrawLine(pen, cx + 4.2f, cy + 1f, cx + 4.2f, cy - 5.2f);
                        g.DrawLine(pen, cx - 1f, cy - 4.5f, cx + 4.2f, cy - 5.2f);
                        break;
                    case IslandTab.Lyrics: // Quote / lyric lines
                        g.DrawLine(pen, cx - 4.5f, cy - 3.2f, cx + 4.5f, cy - 3.2f);
                        g.DrawLine(pen, cx - 4.5f, cy, cx + 2.5f, cy);
                        g.DrawLine(pen, cx - 4.5f, cy + 3.2f, cx + 4f, cy + 3.2f);
                        break;
                    case IslandTab.Vitals: // Pulse line
                        g.DrawLines(pen, new[] {
                            new PointF(cx - 5.5f, cy + 0.5f), new PointF(cx - 2.5f, cy + 0.5f),
                            new PointF(cx - 1f, cy - 4.5f), new PointF(cx + 1f, cy + 4.2f),
                            new PointF(cx + 2.5f, cy + 0.5f), new PointF(cx + 5.5f, cy + 0.5f)
                        });
                        break;
                    case IslandTab.Weather: // Sun
                        g.FillEllipse(br, cx - 2.6f, cy - 2.6f, 5.2f, 5.2f);
                        for (int i = 0; i < 4; i++)
                        {
                            double a = i * Math.PI * 0.5;
                            g.DrawLine(pen, cx + (float)Math.Cos(a) * 4.2f, cy + (float)Math.Sin(a) * 4.2f,
                                            cx + (float)Math.Cos(a) * 5.6f, cy + (float)Math.Sin(a) * 5.6f);
                        }
                        break;
                    case IslandTab.Sky: // Crescent moon
                        g.DrawArc(pen, cx - 4.5f, cy - 4.5f, 9f, 9f, 45, 250);
                        g.DrawArc(pen, cx - 1.5f, cy - 4.2f, 7f, 7f, 65, 210);
                        break;
                    case IslandTab.Aqi: // Wind waves
                        g.DrawArc(pen, cx - 5f, cy - 3.5f, 8f, 3.5f, 180, 180);
                        g.DrawLine(pen, cx - 5f, cy + 0.5f, cx + 4.5f, cy + 0.5f);
                        g.DrawLine(pen, cx - 3.5f, cy + 3.2f, cx + 3f, cy + 3.2f);
                        break;
                    case IslandTab.Calendar: // Calendar box
                        g.DrawRectangle(pen, cx - 4.5f, cy - 3.8f, 9f, 8.2f);
                        g.DrawLine(pen, cx - 4.5f, cy - 1.2f, cx + 4.5f, cy - 1.2f);
                        g.DrawLine(pen, cx - 2.2f, cy - 5.2f, cx - 2.2f, cy - 3.6f);
                        g.DrawLine(pen, cx + 2.2f, cy - 5.2f, cx + 2.2f, cy - 3.6f);
                        break;
                    case IslandTab.Files: // Folder
                        g.DrawLines(pen, new[] {
                            new PointF(cx - 5f, cy + 4f), new PointF(cx - 5f, cy - 3.8f),
                            new PointF(cx - 1.2f, cy - 3.8f), new PointF(cx + 0.2f, cy - 2f),
                            new PointF(cx + 5f, cy - 2f), new PointF(cx + 5f, cy + 4f), new PointF(cx - 5f, cy + 4f)
                        });
                        break;
                    case IslandTab.Clipboard: // Clipboard
                        g.DrawRectangle(pen, cx - 3.8f, cy - 3.5f, 7.6f, 8.2f);
                        g.DrawLine(pen, cx - 1.8f, cy - 4.6f, cx + 1.8f, cy - 4.6f);
                        break;
                    case IslandTab.Bluetooth: // BT rune
                        g.DrawLines(pen, new[] {
                            new PointF(cx - 2.8f, cy - 2.2f), new PointF(cx + 3f, cy + 2.2f),
                            new PointF(cx, cy + 4.8f), new PointF(cx, cy - 4.8f),
                            new PointF(cx + 3f, cy - 2.2f), new PointF(cx - 2.8f, cy + 2.2f)
                        });
                        break;
                    case IslandTab.Transfers: // Download arrow
                        g.DrawLine(pen, cx, cy - 4.5f, cx, cy + 2.2f);
                        g.DrawLines(pen, new[] { new PointF(cx - 3.2f, cy - 0.6f), new PointF(cx, cy + 2.5f), new PointF(cx + 3.2f, cy - 0.6f) });
                        g.DrawLine(pen, cx - 4.5f, cy + 4.5f, cx + 4.5f, cy + 4.5f);
                        break;
                }
            }
        }

        public static void DrawSpectrum(Graphics g, float x, float y, float w, float h, float[] bars, SpectrumStyle style, Color accent, Color muted, float phase)
        {
            int n = bars.Length;
            if (n <= 0) return;
            float gap = (w - n * 3.5f) / Math.Max(1, n - 1);
            if (gap < 1.5f) gap = 1.5f;
            float bw = Math.Max(2.2f, Math.Min(5f, (w - gap * (n - 1)) / n));

            if (style == SpectrumStyle.Wave)
            {
                var pts = new PointF[n];
                for (int i = 0; i < n; i++)
                {
                    float px = x + i * (w / Math.Max(1, n - 1));
                    float py = y + h * 0.5f + (float)Math.Sin(phase * 1.4f + i * 0.85f) * bars[i] * (h * 0.44f);
                    pts[i] = new PointF(px, py);
                }
                using (var glow = new Pen(Color.FromArgb(65, accent), 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawCurve(glow, pts, 0.5f);
                using (var pen = new Pen(accent, 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawCurve(pen, pts, 0.5f);
                return;
            }

            for (int i = 0; i < n; i++)
            {
                float bx = x + i * (bw + gap);
                float bh = Math.Max(3.5f, bars[i] * h);
                Color c = i < n - 2 ? accent : muted;
                using (var br = new SolidBrush(c))
                {
                    if (style == SpectrumStyle.Dots)
                    {
                        float dy = y + (h - bh) * 0.5f;
                        int dots = Math.Max(1, (int)Math.Round(bh / 5.5f));
                        for (int d = 0; d < dots; d++)
                            g.FillEllipse(br, bx, dy + d * 5.2f, bw, bw);
                    }
                    else if (style == SpectrumStyle.Mirror)
                    {
                        using (var p = RoundedPath(new RectangleF(bx, y + (h - bh) * 0.5f, bw, bh), bw * 0.5f))
                            g.FillPath(br, p);
                    }
                    else
                    {
                        using (var p = RoundedPath(new RectangleF(bx, y + h - bh, bw, bh), bw * 0.5f))
                            g.FillPath(br, p);
                    }
                }
            }
        }

        public static void DrawProgressBar(Graphics g, RectangleF r, float pct, ProgressBarStyle style, Color accent, Color trackBg)
        {
            pct = Math.Max(0f, Math.Min(1f, pct));
            float h = style == ProgressBarStyle.Minimal ? 2.5f : 5.0f;
            var track = new RectangleF(r.X, r.Y + (r.Height - h) * 0.5f, r.Width, h);
            using (var tp = RoundedPath(track, h * 0.5f))
            using (var tb = new SolidBrush(trackBg))
                g.FillPath(tb, tp);

            float fw = Math.Max(h, track.Width * pct);
            if (style == ProgressBarStyle.Glow)
            {
                var gr = new RectangleF(track.X - 1f, track.Y - 2.5f, fw + 2f, h + 5f);
                using (var gp = RoundedPath(gr, (h + 5f) * 0.5f))
                using (var gb = new SolidBrush(Color.FromArgb(62, accent)))
                    g.FillPath(gb, gp);
            }
            var fill = new RectangleF(track.X, track.Y, fw, h);
            using (var fp = RoundedPath(fill, h * 0.5f))
            using (var fb = new SolidBrush(accent))
                g.FillPath(fb, fp);

            if (style != ProgressBarStyle.Minimal)
            {
                using (var knob = new SolidBrush(Color.White))
                    g.FillEllipse(knob, track.X + fw - 4f, track.Y + h * 0.5f - 4f, 8f, 8f);
            }
        }

        public static void DrawCompact(Graphics g, RectangleF r, RenderContext ctx)
        {
            ctx.Hits.Add(new HitRegion(r, "pill:toggle"));
            var pal = ctx.Pal;

            // Volume / Brightness flyouts take priority on compact pill
            if (ctx.LastVolToastAlpha > 0.05f)
            {
                DrawHudBar(g, r, "VOL", ctx.LastVolMuted ? "Muted" : ((int)Math.Round(ctx.LastVolScalar * 100f) + "%"),
                    ctx.LastVolMuted ? 0f : ctx.LastVolScalar, ctx);
                return;
            }
            if (ctx.LastBrightToastAlpha > 0.05f)
            {
                DrawHudBar(g, r, "SUN", ctx.LastBrightPct + "%", ctx.LastBrightPct / 100f, ctx);
                return;
            }

            float leftX = r.X + 10f;
            float cy = r.Y + r.Height * 0.5f;

            // Left: Transfer progress ring OR playing indicator OR clock character
            if (ctx.Settings.ShowTransferRings && ctx.Downloads.HasActive)
            {
                var rr = new RectangleF(leftX + 2f, cy - 8f, 16f, 16f);
                using (var tr = new Pen(Color.FromArgb(55, pal.TextMuted), 2.2f))
                    g.DrawEllipse(tr, rr);
                float sweep = (ctx.Phase * 120f) % 360f;
                using (var ar = new Pen(ctx.ActiveAccent, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(ar, rr, sweep, 130f);
                leftX += 24f;
            }
            else if (!string.IsNullOrEmpty(ctx.NowPlayingTitle))
            {
                // Mini spinning album-colored vinyl dot
                var vr = new RectangleF(leftX + 2f, cy - 9f, 18f, 18f);
                using (var vb = new LinearGradientBrush(vr, ctx.ActiveAccent, Color.FromArgb(255, 22, 22, 28), LinearGradientMode.ForwardDiagonal))
                    g.FillEllipse(vb, vr);
                using (var hole = new SolidBrush(pal.BottomBg))
                    g.FillEllipse(hole, vr.X + 6.8f, vr.Y + 6.8f, 4.4f, 4.4f);
                leftX += 25f;
            }
            else if (ctx.FocusRunning)
            {
                using (var fb = new SolidBrush(Color.FromArgb(255, 255, 149, 0)))
                    g.FillEllipse(fb, leftX + 4f, cy - 4.5f, 9f, 9f);
                leftX += 18f;
            }
            else if (ctx.Settings.Character != ClockCharacter.Minimal)
            {
                DrawClockCharacter(g, new RectangleF(leftX, cy - 11.5f, 23f, 23f), ctx.Settings.Character, ctx.ClockPulse, ctx.Settings.ReactToClock);
                leftX += 29f;
            }

            // Center text: Focus timer > Collapsed live lyrics > Track title > Clock
            var now = DateTime.Now;
            string timeFmt = ctx.Settings.Use12Hour
                ? (ctx.Settings.ShowSeconds ? "h:mm:ss" : "h:mm")
                : (ctx.Settings.ShowSeconds ? "HH:mm:ss" : "HH:mm");

            string centerText;
            if (ctx.FocusRunning)
            {
                centerText = string.Format("Focus {0:00}:{1:00}", (int)ctx.FocusRemaining.TotalMinutes, ctx.FocusRemaining.Seconds);
            }
            else if (ctx.Settings.ShowCollapsedLyrics && !string.IsNullOrEmpty(ctx.NowPlayingTitle))
            {
                int li = ctx.Lyrics.GetCurrentIndex(ctx.Settings.LyricsOffsetMs);
                centerText = (li >= 0 && li < ctx.Lyrics.Lines.Count)
                    ? Truncate(ctx.Lyrics.Lines[li].Text, 36)
                    : Truncate(ctx.NowPlayingTitle, 32);
            }
            else if (!string.IsNullOrEmpty(ctx.NowPlayingTitle))
            {
                centerText = Truncate(ctx.NowPlayingTitle, 22);
            }
            else
            {
                centerText = now.ToString(timeFmt);
            }

            float rightReserve = (ctx.Settings.ShowWeather && ctx.Weather.Loaded) ? 62f : 52f;
            using (var tb = new SolidBrush(pal.TextPrimary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                var tr = new RectangleF(leftX, r.Y, Math.Max(40f, r.Right - leftX - rightReserve), r.Height);
                g.DrawString(centerText, ctx.FontTime, tb, tr, sf);
            }

            // Right cluster: pulsing Camera/Mic privacy dots + spectrum or weather glyph/temp
            float rx = r.Right - 11f;
            if (ctx.CamActive)
            {
                using (var gl = new SolidBrush(Color.FromArgb(90, 48, 209, 88)))
                    g.FillEllipse(gl, rx - 9f, cy - 5.5f, 11f, 11f);
                using (var cb = new SolidBrush(Color.FromArgb(255, 48, 209, 88)))
                    g.FillEllipse(cb, rx - 7f, cy - 3.5f, 7f, 7f);
                rx -= 12f;
            }
            if (ctx.MicActive)
            {
                var micRect = new RectangleF(rx - 10f, cy - 7f, 13f, 14f);
                Color mc = ctx.MicMuted ? Color.FromArgb(255, 130, 132, 142) : Color.FromArgb(255, 255, 149, 0);
                if (!ctx.MicMuted)
                {
                    using (var gl = new SolidBrush(Color.FromArgb(90, 255, 149, 0)))
                        g.FillEllipse(gl, rx - 9f, cy - 5.5f, 11f, 11f);
                }
                using (var mb = new SolidBrush(mc))
                    g.FillEllipse(mb, rx - 7f, cy - 3.5f, 7f, 7f);
                ctx.Hits.Add(new HitRegion(micRect, "mic"));
                rx -= 12f;
            }

            if (ctx.Settings.ShowSpectrum && !string.IsNullOrEmpty(ctx.NowPlayingTitle) && ctx.AudioPeak > 0.01f)
            {
                DrawSpectrum(g, rx - 24f, cy - 8f, 24f, 16f, new[] { ctx.Bars[0], ctx.Bars[1], ctx.Bars[2], ctx.Bars[3] },
                    ctx.Settings.Spectrum, ctx.ActiveAccent, pal.TextMuted, ctx.Phase);
            }
            else if (ctx.Settings.ShowWeather && ctx.Weather.Loaded)
            {
                DrawWeatherGlyph(g, new RectangleF(rx - 46f, cy - 8.5f, 17f, 17f), ctx.Weather.Condition, ctx.Phase);
                using (var wb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                    g.DrawString(ctx.Weather.Temp.Replace("C", ""), ctx.FontSmall, wb, new RectangleF(rx - 30f, r.Y, 30f, r.Height), sf);
            }
            else
            {
                using (var db = new SolidBrush(pal.TextMuted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                    g.DrawString(now.ToString("ddd d"), ctx.FontSmall, db, new RectangleF(rx - 48f, r.Y, 48f, r.Height), sf);
            }

            // Hairline progress indicator along bottom when playing
            if (!string.IsNullOrEmpty(ctx.NowPlayingTitle))
            {
                float pct = Math.Min(1f, (float)((DateTime.UtcNow - ctx.Lyrics.TrackStartUtc).TotalSeconds / 210.0));
                using (var pb = new SolidBrush(Color.FromArgb(160, ctx.ActiveAccent)))
                    g.FillRectangle(pb, r.X + 22f, r.Bottom - 2.2f, Math.Max(12f, (r.Width - 44f) * pct), 1.8f);
            }
        }

        private static void DrawHudBar(Graphics g, RectangleF r, string label, string val, float pct, RenderContext ctx)
        {
            float cy = r.Y + r.Height * 0.5f;
            using (var tb = new SolidBrush(ctx.Pal.TextPrimary))
                g.DrawString(label, ctx.FontMicro, tb, r.X + 14f, cy - 5.5f);
            DrawProgressBar(g, new RectangleF(r.X + 46f, cy - 6f, r.Width - 102f, 12f), pct, ctx.Settings.ProgressStyle, ctx.ActiveAccent, ctx.Pal.CardBg);
            using (var vb = new SolidBrush(ctx.Pal.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString(val, ctx.FontSmall, vb, new RectangleF(r.Right - 52f, r.Y, 38f, r.Height), sf);
        }

        public static void DrawExpanded(Graphics g, RectangleF r, RenderContext ctx)
        {
            var pal = ctx.Pal;
            float padX = 16f;
            float headerY = r.Y + 12f;

            // Sleek 15-tab rail: active tab shows icon + label, inactive tabs show crisp vector icons
            float tx = r.X + padX;
            int tabCount = 15;
            for (int i = 0; i < tabCount; i++)
            {
                var t = (IslandTab)i;
                bool active = ctx.Tab == t;
                string name = TabName(t);
                float measured = g.MeasureString(name, ctx.FontMicro).Width;
                float tw = active ? Math.Max(56f, measured + 32f) : 22f;
                var tr = new RectangleF(tx, headerY, tw, 23f);
                bool isGlassTab = ctx.DrapeoSpec != null && ctx.DrapeoSpec.Look == DrapeoLook.LiquidGlass;
                if (active)
                {
                    float trRad = ctx.DrapeoSpec != null ? Math.Min(11.5f, ctx.DrapeoSpec.CardRadius) : 11.5f;
                    if (isGlassTab)
                    {
                        Color gFill = pal.IsLight ? Color.FromArgb(148, 255, 255, 255) : Color.FromArgb(78, 224, 240, 255);
                        DrapeoRenderers.DrawSurfaceCard(g, tr, trRad, gFill, Color.FromArgb(185, 255, 255, 255), 1.0f, 0f, true, true);
                    }
                    else
                    {
                        using (var tp = RoundedPath(tr, trRad))
                        using (var tb = new SolidBrush(Color.FromArgb(pal.IsLight ? 32 : 46, ctx.ActiveAccent)))
                            g.FillPath(tb, tp);
                    }
                    DrawTabIcon(g, t, new RectangleF(tr.X + 6f, tr.Y + 3.5f, 16f, 16f), ctx.ActiveAccent);
                    using (var fb = new SolidBrush(ctx.ActiveAccent))
                    using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                        g.DrawString(name, ctx.FontMicro, fb, new RectangleF(tr.X + 24f, tr.Y, tr.Width - 26f, tr.Height), sf);
                }
                else
                {
                    DrawTabIcon(g, t, new RectangleF(tr.X + 3f, tr.Y + 3.5f, 16f, 16f), pal.TextSecondary);
                }
                ctx.Hits.Add(new HitRegion(tr, "tab:" + i));
                tx += tw + 2.5f;
            }

            // Collapse (–) pixel-centered vector button (close/quit button removed; use right-click Exit)
            var colRect = new RectangleF(r.Right - padX - 24f, headerY, 24f, 23f);
            if (ctx.DrapeoSpec != null && ctx.DrapeoSpec.Look == DrapeoLook.LiquidGlass)
            {
                Color cFill = pal.IsLight ? Color.FromArgb(128, 255, 255, 255) : Color.FromArgb(62, 224, 240, 255);
                DrapeoRenderers.DrawSurfaceCard(g, colRect, 11.5f, cFill, Color.FromArgb(165, 255, 255, 255), 1.0f, 0f, true, true);
            }
            else
            {
                using (var cp = RoundedPath(colRect, 11.5f))
                using (var cb = new SolidBrush(pal.CardBg))
                    g.FillPath(cb, cp);
            }
            using (var cpen = new Pen(pal.TextSecondary, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float ccx = colRect.X + colRect.Width * 0.5f;
                float ccy = colRect.Y + colRect.Height * 0.5f;
                g.DrawLine(cpen, ccx - 4.5f, ccy, ccx + 4.5f, ccy);
            }
            ctx.Hits.Add(new HitRegion(colRect, "collapse"));

            var body = new RectangleF(r.X + padX, headerY + 32f, r.Width - padX * 2f, r.Height - 56f);
            switch (ctx.Tab)
            {
                case IslandTab.Dash: DrapeoRenderers.DrawDashTab(g, body, ctx, ctx.DrapeoSpec); break;
                case IslandTab.Media: DrawMediaTab(g, body, ctx); break;
                case IslandTab.Lyrics: DrawLyricsTab(g, body, ctx); break;
                case IslandTab.Vitals: DrawVitalsTab(g, body, ctx); break;
                case IslandTab.Weather: DrawWeatherTab(g, body, ctx); break;
                case IslandTab.Sky: DrawSkyTab(g, body, ctx); break;
                case IslandTab.Aqi: DrawAqiTab(g, body, ctx); break;
                case IslandTab.Calendar: DrawCalendarTab(g, body, ctx); break;
                case IslandTab.Tasks: DrapeoRenderers.DrawTasksTab(g, body, ctx, ctx.DrapeoSpec); break;
                case IslandTab.Mixer: DrapeoRenderers.DrawMixerTab(g, body, ctx, ctx.DrapeoSpec); break;
                case IslandTab.Taskbar: DrawTaskbarTab(g, body, ctx); break;
                case IslandTab.Files: DrawFilesTab(g, body, ctx); break;
                case IslandTab.Clipboard: DrawClipboardTab(g, body, ctx); break;
                case IslandTab.Bluetooth: DrawBluetoothTab(g, body, ctx); break;
                case IslandTab.Transfers: DrawTransfersTab(g, body, ctx); break;
            }
        }

        private static void DrawMediaTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            // Vinyl peeking out behind glowing rounded cover card
            var vinyl = new RectangleF(b.X + 34f, b.Y + 10f, 70f, 70f);
            using (var vb = new SolidBrush(Color.FromArgb(255, 16, 16, 20)))
                g.FillEllipse(vb, vinyl);
            using (var gr = new Pen(Color.FromArgb(45, 255, 255, 255), 0.9f))
            {
                g.DrawEllipse(gr, vinyl.X + 8f, vinyl.Y + 8f, 54f, 54f);
                g.DrawEllipse(gr, vinyl.X + 16f, vinyl.Y + 16f, 38f, 38f);
            }
            using (var lbl = new SolidBrush(ctx.ActiveAccent))
                g.FillEllipse(lbl, vinyl.X + 26f, vinyl.Y + 26f, 18f, 18f);
            using (var hole = new SolidBrush(pal.BottomBg))
                g.FillEllipse(hole, vinyl.X + 32f, vinyl.Y + 32f, 6f, 6f);

            var art = new RectangleF(b.X, b.Y + 4f, 80f, 80f);
            using (var ap = RoundedPath(art, 16f))
            using (var ab = new LinearGradientBrush(art, ctx.ActiveAccent, Color.FromArgb(220, pal.CardBg), LinearGradientMode.ForwardDiagonal))
                g.FillPath(ab, ap);
            using (var mf = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("♪", ctx.FontBig, mf, art, sf);

            bool playing = !string.IsNullOrEmpty(ctx.NowPlayingTitle);
            string title = playing ? ctx.NowPlayingTitle : "Nothing playing";
            string src = string.IsNullOrEmpty(ctx.NowPlayingSrc) ? "READY TO PLAY" : ctx.NowPlayingSrc.ToUpperInvariant();
            float rx = b.X + 116f;
            float rw = b.Right - rx;

            // Source badge pill
            var badge = new RectangleF(rx, b.Y + 4f, Math.Min(110f, 22f + src.Length * 5.8f), 19f);
            using (var bp = RoundedPath(badge, 9.5f))
            using (var bb = new SolidBrush(Color.FromArgb(pal.IsLight ? 28 : 38, ctx.ActiveAccent)))
                g.FillPath(bb, bp);
            using (var sb = new SolidBrush(ctx.ActiveAccent))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(src, ctx.FontMicro, sb, badge, sf);

            // Live spectrum top-right
            DrawSpectrum(g, b.Right - 72f, b.Y + 4f, 70f, 22f, ctx.Bars, ctx.Settings.Spectrum, ctx.ActiveAccent, pal.TextMuted, ctx.Phase);

            using (var tb = new SolidBrush(pal.TextPrimary))
                g.DrawString(Truncate(title, 34), ctx.FontTitle, tb, new RectangleF(rx, b.Y + 29f, rw, 26f));

            // Mini lyric preview line or status
            string sub = playing ? "Click Lyrics tab for synced karaoke" : "Start playback in any media app to react live";
            if (playing && ctx.Lyrics.Lines.Count > 0)
            {
                int li = ctx.Lyrics.GetCurrentIndex(ctx.Settings.LyricsOffsetMs);
                if (li >= 0 && li < ctx.Lyrics.Lines.Count) sub = "♪ " + ctx.Lyrics.Lines[li].Text;
            }
            using (var subB = new SolidBrush(pal.TextSecondary))
                g.DrawString(Truncate(sub, 52), ctx.FontSmall, subB, new RectangleF(rx, b.Y + 57f, rw, 18f));

            // Selectable progress bar (Pill / Glow / Minimal)
            float pct = playing ? Math.Min(1f, (float)((DateTime.UtcNow - ctx.Lyrics.TrackStartUtc).TotalSeconds / 210.0)) : 0f;
            DrawProgressBar(g, new RectangleF(b.X, b.Y + 102f, b.Width, 14f), pct, ctx.Settings.ProgressStyle, ctx.ActiveAccent, pal.CardBg);

            // Transport buttons + brightness quick step + volume
            float cy = b.Bottom - 54f;
            string[] ids = { "media:prev", "media:play", "media:next", "media:mute" };
            float bx = b.X;
            for (int i = 0; i < 4; i++)
            {
                float bw = i == 1 ? 56f : (i == 3 ? 52f : 42f);
                var br = new RectangleF(bx, cy, bw, 32f);
                using (var bp = RoundedPath(br, 10f))
                using (var bb = new SolidBrush(i == 1 ? ctx.ActiveAccent : pal.CardBg))
                    g.FillPath(bb, bp);
                Color fg = i == 1 ? (pal.IsLight ? Color.White : Color.Black) : pal.TextPrimary;
                float icx = br.X + br.Width * 0.5f;
                float icy = br.Y + br.Height * 0.5f;
                using (var fb = new SolidBrush(fg))
                {
                    if (i == 0)
                    {
                        g.FillRectangle(fb, icx - 6f, icy - 4.5f, 1.8f, 9f);
                        g.FillPolygon(fb, new[] { new PointF(icx - 4f, icy), new PointF(icx + 4.5f, icy - 4.8f), new PointF(icx + 4.5f, icy + 4.8f) });
                    }
                    else if (i == 1)
                    {
                        g.FillPolygon(fb, new[] { new PointF(icx - 6f, icy - 5f), new PointF(icx + 1f, icy), new PointF(icx - 6f, icy + 5f) });
                        g.FillRectangle(fb, icx + 2.8f, icy - 4.8f, 2f, 9.6f);
                        g.FillRectangle(fb, icx + 6.2f, icy - 4.8f, 2f, 9.6f);
                    }
                    else if (i == 2)
                    {
                        g.FillPolygon(fb, new[] { new PointF(icx - 4.5f, icy - 4.8f), new PointF(icx + 4f, icy), new PointF(icx - 4.5f, icy + 4.8f) });
                        g.FillRectangle(fb, icx + 4.2f, icy - 4.5f, 1.8f, 9f);
                    }
                    else
                    {
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString("Mute", ctx.FontMicro, fb, br, sf);
                    }
                }
                ctx.Hits.Add(new HitRegion(br, ids[i]));
                bx += bw + 8f;
            }

            // Brightness − / + mini buttons
            var bm = new RectangleF(b.Right - 166f, cy, 26f, 32f);
            var bp2 = new RectangleF(b.Right - 136f, cy, 26f, 32f);
            using (var mp = RoundedPath(bm, 9f)) using (var mb = new SolidBrush(pal.CardBg)) g.FillPath(mb, mp);
            using (var pp = RoundedPath(bp2, 9f)) using (var pb = new SolidBrush(pal.CardBg)) g.FillPath(pb, pp);
            using (var tf = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("☼−", ctx.FontMicro, tf, bm, sf);
                g.DrawString("☼+", ctx.FontMicro, tf, bp2, sf);
            }
            ctx.Hits.Add(new HitRegion(bm, "bright:down"));
            ctx.Hits.Add(new HitRegion(bp2, "bright:up"));

            bool muted;
            float vol = CoreAudioHelper.GetOutputVolume(out muted);
            string volStr = muted ? "VOL MUTED" : ("VOL " + (int)Math.Round(vol * 100f) + "%");
            var volLblRect = new RectangleF(b.Right - 104f, cy, 104f, 32f);
            using (var vb = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString(volStr, ctx.FontMono, vb, volLblRect, sf);
            ctx.Hits.Add(new HitRegion(volLblRect, "media:vol"));

            using (var rb = new SolidBrush(pal.TextMuted))
                g.DrawString(string.Format("Avora • {0:0.0} MB RAM • {1} • {2} • Scroll to switch tabs",
                    ctx.Telemetry.SelfWorkingSetMb, pal.Name, ctx.Settings.Material), ctx.FontMicro, rb, b.X, b.Bottom - 12f);
        }

        private static void DrawLyricsTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            if (ctx.Lyrics.Lines.Count == 0)
            {
                using (var p = RoundedPath(b, 14f))
                using (var bg = new SolidBrush(pal.CardBg))
                    g.FillPath(bg, p);
                using (var tb = new SolidBrush(pal.TextPrimary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(ctx.Lyrics.Status + "\n\nSynced lyrics fetched from LRCLIB & cached locally.", ctx.FontBody, tb, b, sf);
                return;
            }

            int cur = ctx.Lyrics.GetCurrentIndex(ctx.Settings.LyricsOffsetMs);
            float centerY = b.Y + b.Height * 0.48f;
            for (int d = -2; d <= 2; d++)
            {
                int idx = cur + d;
                if (idx < 0 || idx >= ctx.Lyrics.Lines.Count) continue;
                bool active = d == 0;
                float ly = centerY + d * (active ? 0f : (Math.Abs(d) == 1 ? 30f : 56f));
                var lr = new RectangleF(b.X + 8f, ly - (active ? 18f : 12f), b.Width - 16f, active ? 36f : 24f);
                if (active)
                {
                    using (var ap = RoundedPath(lr, 10f))
                    using (var ab = new SolidBrush(Color.FromArgb(pal.IsLight ? 24 : 36, ctx.ActiveAccent)))
                        g.FillPath(ab, ap);
                }
                int alpha = active ? 255 : (Math.Abs(d) == 1 ? 155 : 85);
                Color tc = Color.FromArgb(alpha, active ? pal.TextPrimary : pal.TextSecondary);
                using (var fb = new SolidBrush(tc))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(ctx.Lyrics.Lines[idx].Text, active ? ctx.FontTitle : ctx.FontBody, fb, lr, sf);
            }

            using (var ob = new SolidBrush(pal.TextMuted))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far })
                g.DrawString(string.Format("Sync offset: {0}ms (Right-click → Lyrics sync)", ctx.Settings.LyricsOffsetMs), ctx.FontMicro, ob, new RectangleF(b.X, b.Bottom - 13f, b.Width, 13f), sf);
        }

        private static void DrawVitalsTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            float gap = 8f;
            float cw = (b.Width - gap * 2f) / 3f;
            float ch = (b.Height - gap) * 0.5f;
            var t = ctx.Telemetry;

            DrawSparkTile(g, new RectangleF(b.X, b.Y, cw, ch), "CPU", t.CpuPercent + "%", "Processor load", t.CpuHist, ctx);
            DrawSparkTile(g, new RectangleF(b.X + cw + gap, b.Y, cw, ch), "RAM", t.RamPercent + "%", string.Format("{0:0.0}/{1:0.0} GB", t.RamUsedGb, t.RamTotalGb), t.RamHist, ctx);
            DrawStatTile(g, new RectangleF(b.X + (cw + gap) * 2f, b.Y, cw, ch), "BATTERY", t.HasBattery ? t.BatteryPercent + "%" : "AC", t.OnAc ? "Plugged in" : "On battery", t.BatteryPercent / 100f, ctx);

            DrawStatTile(g, new RectangleF(b.X, b.Y + ch + gap, cw, ch), "DISK C:", string.Format("{0:0} GB", t.DiskFreeGb), "Free space", 0f, ctx);
            DrawSparkTile(g, new RectangleF(b.X + cw + gap, b.Y + ch + gap, cw, ch), "NETWORK", FormatSpeed(t.NetDownKbps), "Up " + FormatSpeed(t.NetUpKbps), t.NetHist, ctx);
            DrawStatTile(g, new RectangleF(b.X + (cw + gap) * 2f, b.Y + ch + gap, cw, ch), "ISLAND RAM", string.Format("{0:0.0} MB", t.SelfWorkingSetMb), "Native lite engine", Math.Min(1f, (float)(t.SelfWorkingSetMb / 40.0)), ctx);
        }

        private static void DrawSparkTile(Graphics g, RectangleF r, string label, string val, string sub, float[] hist, RenderContext ctx)
        {
            var pal = ctx.Pal;
            using (var p = RoundedPath(r, 12f)) using (var bg = new SolidBrush(pal.CardBg)) g.FillPath(bg, p);
            using (var lb = new SolidBrush(pal.TextMuted)) g.DrawString(label, ctx.FontMicro, lb, r.X + 10f, r.Y + 9f);
            using (var vb = new SolidBrush(pal.TextPrimary)) g.DrawString(val, ctx.FontTitle, vb, r.X + 10f, r.Y + 23f);
            using (var sb = new SolidBrush(pal.TextSecondary)) g.DrawString(sub, ctx.FontSmall, sb, r.X + 10f, r.Y + 46f);

            // Crisp filled sparkline
            float gx = r.X + 10f, gy = r.Bottom - 26f, gw = r.Width - 20f, gh = 18f;
            var pts = new PointF[hist.Length];
            var poly = new PointF[hist.Length + 2];
            for (int i = 0; i < hist.Length; i++)
            {
                float px = gx + (i / (float)(hist.Length - 1)) * gw;
                float py = gy + gh - Math.Max(0.06f, hist[i]) * gh;
                pts[i] = new PointF(px, py);
                poly[i + 1] = pts[i];
            }
            poly[0] = new PointF(gx, gy + gh);
            poly[hist.Length + 1] = new PointF(gx + gw, gy + gh);
            using (var fb = new LinearGradientBrush(new RectangleF(gx, gy, gw, gh), Color.FromArgb(65, ctx.ActiveAccent), Color.FromArgb(0, ctx.ActiveAccent), LinearGradientMode.Vertical))
                g.FillPolygon(fb, poly);
            using (var lp = new Pen(ctx.ActiveAccent, 1.5f))
                g.DrawLines(lp, pts);
        }

        private static void DrawStatTile(Graphics g, RectangleF r, string label, string val, string sub, float pct, RenderContext ctx)
        {
            var pal = ctx.Pal;
            using (var p = RoundedPath(r, 12f)) using (var bg = new SolidBrush(pal.CardBg)) g.FillPath(bg, p);
            using (var lb = new SolidBrush(pal.TextMuted)) g.DrawString(label, ctx.FontMicro, lb, r.X + 10f, r.Y + 9f);
            using (var vb = new SolidBrush(pal.TextPrimary)) g.DrawString(val, ctx.FontTitle, vb, r.X + 10f, r.Y + 23f);
            using (var sb = new SolidBrush(pal.TextSecondary)) g.DrawString(sub, ctx.FontSmall, sb, r.X + 10f, r.Y + 46f);
            if (pct > 0.001f)
            {
                var track = new RectangleF(r.X + 10f, r.Bottom - 12f, r.Width - 20f, 4f);
                using (var tp = RoundedPath(track, 2f)) using (var tb = new SolidBrush(Color.FromArgb(40, pal.TextMuted))) g.FillPath(tb, tp);
                using (var fp = RoundedPath(new RectangleF(track.X, track.Y, Math.Max(4f, track.Width * Math.Min(1f, pct)), track.Height), 2f))
                using (var fb = new SolidBrush(ctx.ActiveAccent)) g.FillPath(fb, fp);
            }
        }

        private static void DrawWeatherTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            var w = ctx.Weather;
            var hero = new RectangleF(b.X, b.Y, b.Width, 92f);
            using (var hp = RoundedPath(hero, 14f)) using (var hb = new SolidBrush(pal.CardBg)) g.FillPath(hb, hp);

            DrawWeatherGlyph(g, new RectangleF(hero.X + 14f, hero.Y + 12f, 68f, 68f), w.Condition, ctx.Phase);
            using (var tb = new SolidBrush(pal.TextPrimary)) g.DrawString(w.Loaded ? w.Temp : "--°", ctx.FontBig, tb, hero.X + 94f, hero.Y + 14f);
            using (var cb = new SolidBrush(ctx.ActiveAccent)) g.DrawString(w.City.ToUpperInvariant(), ctx.FontMicro, cb, hero.X + 96f, hero.Y + 48f);
            using (var db = new SolidBrush(pal.TextSecondary)) g.DrawString(w.Condition, ctx.FontBody, db, hero.X + 96f, hero.Y + 62f);

            using (var mb = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far })
                g.DrawString(string.Format("Feels {0}\nWind {1}\nHumidity {2}\nVis {3}", w.FeelsLike, w.Wind, w.Humidity, w.Visibility),
                    ctx.FontSmall, mb, new RectangleF(hero.Right - 160f, hero.Y + 14f, 144f, 66f), sf);

            // 6-slot upcoming forecast strip
            float sy = hero.Bottom + 10f;
            float sh = b.Bottom - sy;
            float gap = 7f;
            float sw = (b.Width - gap * 5f) / 6f;
            for (int i = 0; i < 6; i++)
            {
                var sr = new RectangleF(b.X + i * (sw + gap), sy, sw, sh);
                using (var sp = RoundedPath(sr, 11f)) using (var sb = new SolidBrush(pal.CardBg)) g.FillPath(sb, sp);
                if (i < w.Hourly.Count)
                {
                    var slot = w.Hourly[i];
                    using (var lb = new SolidBrush(pal.TextMuted))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                        g.DrawString(slot.TimeLabel, ctx.FontMicro, lb, new RectangleF(sr.X, sr.Y + 8f, sr.Width, 14f), sf);
                    DrawWeatherGlyph(g, new RectangleF(sr.X + (sr.Width - 28f) * 0.5f, sr.Y + 26f, 28f, 28f), slot.Cond, ctx.Phase);
                    using (var vb = new SolidBrush(pal.TextPrimary))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                        g.DrawString(slot.Temp, ctx.FontTitle, vb, new RectangleF(sr.X, sr.Bottom - 30f, sr.Width, 24f), sf);
                }
                else
                {
                    using (var lb = new SolidBrush(pal.TextMuted))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString("—", ctx.FontBody, lb, sr, sf);
                }
            }
        }

        private static void DrawSkyTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            var w = ctx.Weather;
            double phase = SkyCalc.GetMoonPhase(DateTime.UtcNow);
            double illum = (1.0 - Math.Cos(phase * Math.PI * 2.0)) * 0.5 * 100.0;

            // Left card: Detailed cratered moon
            var moonCard = new RectangleF(b.X, b.Y, 178f, b.Height);
            using (var mcp = RoundedPath(moonCard, 14f)) using (var mcb = new SolidBrush(pal.CardBg)) g.FillPath(mcb, mcp);
            var moonBox = new RectangleF(moonCard.X + 49f, moonCard.Y + 24f, 80f, 80f);
            var prevClip = g.Clip;
            using (var mp = new GraphicsPath())
            {
                mp.AddEllipse(moonBox);
                g.SetClip(mp, CombineMode.Intersect);
                using (var mb = new LinearGradientBrush(moonBox, Color.FromArgb(255, 244, 246, 255), Color.FromArgb(255, 198, 206, 224), LinearGradientMode.ForwardDiagonal))
                    g.FillEllipse(mb, moonBox);
                using (var cr = new SolidBrush(Color.FromArgb(26, 110, 118, 138)))
                {
                    g.FillEllipse(cr, moonBox.X + 18f, moonBox.Y + 22f, 16f, 14f);
                    g.FillEllipse(cr, moonBox.X + 46f, moonBox.Y + 38f, 12f, 12f);
                    g.FillEllipse(cr, moonBox.X + 26f, moonBox.Y + 52f, 10f, 9f);
                }
                float mag = (float)(Math.Sin(phase * Math.PI) * moonBox.Width * 1.05);
                float shift = phase <= 0.5 ? mag : -mag;
                using (var sh = new SolidBrush(Color.FromArgb(238, pal.CardBg.R, pal.CardBg.G, pal.CardBg.B)))
                    g.FillEllipse(sh, moonBox.X + shift, moonBox.Y - 1f, moonBox.Width, moonBox.Height + 2f);
                g.Clip = prevClip;
            }
            using (var tb = new SolidBrush(pal.TextPrimary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                g.DrawString(SkyCalc.MoonPhaseName(phase), ctx.FontBody, tb, new RectangleF(moonCard.X + 6f, moonCard.Y + 120f, moonCard.Width - 12f, 22f), sf);
            using (var sb = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                g.DrawString(string.Format("{0:0}% illuminated", illum), ctx.FontSmall, sb, new RectangleF(moonCard.X + 6f, moonCard.Y + 144f, moonCard.Width - 12f, 18f), sf);

            // Right card: Sunrise / Sunset golden sky curve
            var arcCard = new RectangleF(moonCard.Right + 10f, b.Y, b.Width - moonCard.Width - 10f, b.Height);
            using (var acp = RoundedPath(arcCard, 14f)) using (var acb = new SolidBrush(pal.CardBg)) g.FillPath(acb, acp);

            using (var lb = new SolidBrush(ctx.ActiveAccent))
                g.DrawString("SOLAR ARC & DAYLIGHT", ctx.FontMicro, lb, arcCard.X + 16f, arcCard.Y + 14f);

            float ax = arcCard.X + 24f, ay = arcCard.Y + 46f, aw = arcCard.Width - 48f, ah = 84f;
            float horizonY = ay + ah * 0.72f;
            using (var hz = new Pen(Color.FromArgb(80, pal.TextMuted), 1.1f) { DashStyle = DashStyle.Dash })
                g.DrawLine(hz, ax, horizonY, ax + aw, horizonY);

            // Sine sky arc
            var pts = new PointF[40];
            for (int i = 0; i < 40; i++)
            {
                float t = i / 39f;
                pts[i] = new PointF(ax + t * aw, horizonY - (float)Math.Sin(t * Math.PI) * (ah * 0.65f));
            }
            using (var ap = new Pen(Color.FromArgb(95, pal.TextMuted), 2.0f))
                g.DrawLines(ap, pts);

            var now = DateTime.Now;
            double nowH = now.Hour + now.Minute / 60.0;
            float prog = (float)((nowH - w.SunriseHour) / Math.Max(1.0, w.SunsetHour - w.SunriseHour));
            float clamped = Math.Max(0f, Math.Min(1f, prog));
            if (prog >= 0f && prog <= 1f)
            {
                int k = Math.Max(2, (int)(clamped * 39) + 1);
                var donePts = new PointF[k];
                Array.Copy(pts, donePts, k);
                using (var gp = new Pen(Color.FromArgb(255, 255, 196, 68), 2.5f))
                    g.DrawLines(gp, donePts);
                var sp = pts[Math.Min(39, k - 1)];
                using (var glow = new SolidBrush(Color.FromArgb(85, 255, 196, 68)))
                    g.FillEllipse(glow, sp.X - 9f, sp.Y - 9f, 18f, 18f);
                using (var sun = new SolidBrush(Color.FromArgb(255, 255, 222, 102)))
                    g.FillEllipse(sun, sp.X - 5f, sp.Y - 5f, 10f, 10f);
            }
            else
            {
                // Nighttime resting star dot at apex + glowing moon horizon marker
                var apex = pts[20];
                using (var mGlow = new SolidBrush(Color.FromArgb(65, ctx.ActiveAccent)))
                    g.FillEllipse(mGlow, apex.X - 7f, apex.Y - 7f, 14f, 14f);
                using (var mDot = new SolidBrush(Color.FromArgb(220, 232, 238, 255)))
                    g.FillEllipse(mDot, apex.X - 3.5f, apex.Y - 3.5f, 7f, 7f);
            }

            using (var tb = new SolidBrush(pal.TextPrimary))
            {
                g.DrawString("Sunrise  " + w.Sunrise, ctx.FontSmall, tb, arcCard.X + 20f, horizonY + 14f);
                using (var sf = new StringFormat { Alignment = StringAlignment.Far })
                    g.DrawString("Sunset  " + w.Sunset, ctx.FontSmall, tb, new RectangleF(arcCard.Right - 140f, horizonY + 14f, 120f, 18f), sf);
            }
            double rem = w.SunsetHour - nowH;
            string status = rem > 0 ? string.Format("{0:0}h {1:00}m daylight left  •  Vis {2}", (int)rem, (int)((rem - Math.Floor(rem)) * 60), w.Visibility)
                                    : string.Format("Nighttime  •  Vis {0}", w.Visibility);
            using (var sb = new SolidBrush(pal.TextSecondary))
                g.DrawString(status, ctx.FontSmall, sb, arcCard.X + 20f, arcCard.Bottom - 26f);
        }

        private static void DrawAqiTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            var a = ctx.Aqi;
            if (!ctx.Settings.EnableAirQuality)
            {
                using (var p = RoundedPath(b, 14f)) using (var bg = new SolidBrush(pal.CardBg)) g.FillPath(bg, p);
                using (var tb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("Air Quality disabled.\nEnable from Right-click → Air quality.", ctx.FontBody, tb, b, sf);
                return;
            }
            if (!a.Loaded)
            {
                using (var p = RoundedPath(b, 14f)) using (var bg = new SolidBrush(pal.CardBg)) g.FillPath(bg, p);
                using (var tb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(a.StatusNote, ctx.FontBody, tb, b, sf);
                return;
            }

            string label;
            Color badgeC;
            int val = a.GetScaledAqi(ctx.Settings.AqiUnit, out label, out badgeC);
            var hero = new RectangleF(b.X, b.Y, b.Width, 68f);
            using (var hp = RoundedPath(hero, 14f)) using (var hb = new SolidBrush(pal.CardBg)) g.FillPath(hb, hp);
            using (var vb = new SolidBrush(badgeC)) g.DrawString(val.ToString(), ctx.FontBig, vb, hero.X + 16f, hero.Y + 10f);
            using (var lb = new SolidBrush(pal.TextPrimary)) g.DrawString(label + " (" + ctx.Settings.AqiUnit + " scale)", ctx.FontTitle, lb, hero.X + 86f, hero.Y + 14f);
            using (var sb = new SolidBrush(pal.TextSecondary))
                g.DrawString(string.Format("PM2.5 {0:0.0}  •  PM10 {1:0.0}  •  O₃ {2:0}  •  NO₂ {3:0}", a.Pm25, a.Pm10, a.Ozone, a.No2),
                    ctx.FontSmall, sb, hero.X + 86f, hero.Y + 40f);

            // 24-hour PM2.5 bar chart
            var chart = new RectangleF(b.X, hero.Bottom + 10f, b.Width, b.Bottom - hero.Bottom - 10f);
            using (var cp = RoundedPath(chart, 14f)) using (var cb = new SolidBrush(pal.CardBg)) g.FillPath(cb, cp);
            using (var ttl = new SolidBrush(pal.TextMuted)) g.DrawString("24-HOUR PM2.5 (µg/m³)", ctx.FontMicro, ttl, chart.X + 14f, chart.Y + 10f);

            float maxPm = 10f;
            for (int i = 0; i < 24; i++) if (a.HourlyPm25[i] > maxPm) maxPm = a.HourlyPm25[i];
            float cx = chart.X + 14f, cw = chart.Width - 28f, cy = chart.Y + 28f, ch = chart.Height - 42f;
            float bw = (cw - 23f * 3f) / 24f;
            for (int i = 0; i < 24; i++)
            {
                float h = Math.Max(3f, (a.HourlyPm25[i] / maxPm) * ch);
                Color bc = a.HourlyPm25[i] > 55 ? Color.FromArgb(255, 255, 69, 58)
                         : (a.HourlyPm25[i] > 25 ? Color.FromArgb(255, 255, 196, 46) : Color.FromArgb(255, 52, 199, 89));
                using (var bp = RoundedPath(new RectangleF(cx + i * (bw + 3f), cy + ch - h, bw, h), 2.5f))
                using (var bb = new SolidBrush(bc)) g.FillPath(bb, bp);
            }
        }

        private static void DrawCalendarTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            var now = DateTime.Now;
            var left = new RectangleF(b.X, b.Y, 178f, b.Height);
            using (var lp = RoundedPath(left, 14f)) using (var lb = new SolidBrush(pal.CardBg)) g.FillPath(lb, lp);
            using (var monthFont = new Font("Segoe UI", 14.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (var tb = new SolidBrush(pal.TextPrimary)) g.DrawString(now.ToString("MMMM"), monthFont, tb, left.X + 14f, left.Y + 16f);
            using (var yb = new SolidBrush(ctx.ActiveAccent)) g.DrawString(now.ToString("yyyy"), ctx.FontTitle, yb, left.X + 14f, left.Y + 46f);
            using (var sb = new SolidBrush(pal.TextSecondary)) g.DrawString(now.ToString("dddd"), ctx.FontBody, sb, left.X + 14f, left.Y + 76f);
            string fmt = ctx.Settings.Use12Hour
                ? (ctx.Settings.ShowSeconds ? "h:mm:ss tt" : "h:mm tt")
                : (ctx.Settings.ShowSeconds ? "HH:mm:ss" : "HH:mm");
            using (var clk = new SolidBrush(pal.TextPrimary)) g.DrawString(now.ToString(fmt), ctx.FontTitle, clk, left.X + 14f, left.Bottom - 40f);

            string[] days = ctx.Settings.WeekStartsMonday
                ? new[] { "M", "T", "W", "T", "F", "S", "S" }
                : new[] { "S", "M", "T", "W", "T", "F", "S" };
            float gx = left.Right + 14f;
            float cellW = (b.Right - gx) / 7f;
            for (int i = 0; i < 7; i++)
            {
                bool wknd = ctx.Settings.WeekStartsMonday ? (i >= 5) : (i == 0 || i == 6);
                using (var db = new SolidBrush(wknd ? ctx.ActiveAccent : pal.TextMuted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                    g.DrawString(days[i], ctx.FontMicro, db, new RectangleF(gx + i * cellW, b.Y + 4f, cellW, 14f), sf);
            }

            var first = new DateTime(now.Year, now.Month, 1);
            int offset = (int)first.DayOfWeek;
            if (ctx.Settings.WeekStartsMonday) offset = (offset + 6) % 7;
            int total = DateTime.DaysInMonth(now.Year, now.Month);
            for (int d = 1; d <= total; d++)
            {
                int slot = offset + d - 1;
                int row = slot / 7;
                int col = slot % 7;
                var cr = new RectangleF(gx + col * cellW + 3f, b.Y + 24f + row * 27f, cellW - 6f, 23f);
                if (d == now.Day)
                {
                    using (var tp = RoundedPath(cr, 11.5f)) using (var tb = new SolidBrush(ctx.ActiveAccent)) g.FillPath(tb, tp);
                }
                using (var nb = new SolidBrush(d == now.Day ? (pal.IsLight ? Color.White : Color.Black) : pal.TextPrimary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(d.ToString(), ctx.FontBody, nb, cr, sf);
            }
        }

        private static void DrawFilesTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            if (ctx.Settings.FileTray.Count == 0)
            {
                using (var p = RoundedPath(b, 14f))
                using (var pen = new Pen(Color.FromArgb(95, pal.TextMuted), 1.3f) { DashStyle = DashStyle.Dash })
                    g.DrawPath(pen, p);
                using (var tb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("Drag & drop files onto the island to park them here.\nPaths are referenced only — nothing is copied.", ctx.FontBody, tb, b, sf);
                return;
            }

            float y = b.Y;
            int maxShow = Math.Min(4, ctx.Settings.FileTray.Count);
            for (int i = 0; i < maxShow; i++)
            {
                string fp = ctx.Settings.FileTray[i];
                var row = new RectangleF(b.X, y, b.Width - 30f, 34f);
                using (var rp = RoundedPath(row, 10f)) using (var rbg = new SolidBrush(pal.CardBg)) g.FillPath(rbg, rp);

                string ext = Path.GetExtension(fp).TrimStart('.').ToUpperInvariant();
                if (ext.Length == 0) ext = "FILE";
                if (ext.Length > 4) ext = ext.Substring(0, 4);
                var badge = new RectangleF(row.X + 8f, row.Y + 7f, 38f, 20f);
                using (var bp = RoundedPath(badge, 6f)) using (var bb = new SolidBrush(Color.FromArgb(38, ctx.ActiveAccent))) g.FillPath(bb, bp);
                using (var eb = new SolidBrush(ctx.ActiveAccent))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(ext, ctx.FontMicro, eb, badge, sf);

                using (var nb = new SolidBrush(pal.TextPrimary))
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center })
                    g.DrawString(Truncate(Path.GetFileName(fp), 46), ctx.FontBody, nb, new RectangleF(row.X + 54f, row.Y, row.Width - 62f, row.Height), sf);
                ctx.Hits.Add(new HitRegion(row, "file:open:" + i));

                var del = new RectangleF(row.Right + 4f, y, 26f, 34f);
                using (var df = new SolidBrush(pal.TextMuted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("×", ctx.FontTitle, df, del, sf);
                ctx.Hits.Add(new HitRegion(del, "file:del:" + i));
                y += 40f;
            }

            var clr = new RectangleF(b.Right - 72f, b.Bottom - 20f, 72f, 20f);
            using (var cb = new SolidBrush(ctx.ActiveAccent))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString("Clear All", ctx.FontMicro, cb, clr, sf);
            ctx.Hits.Add(new HitRegion(clr, "file:clear"));
        }

        private static void DrawClipboardTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            if (ctx.Clips.Count == 0)
            {
                using (var p = RoundedPath(b, 14f)) using (var bg = new SolidBrush(pal.CardBg)) g.FillPath(bg, p);
                using (var tb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("Clipboard history is empty.\nCopy any text to capture it here (auto-clears at midnight).", ctx.FontBody, tb, b, sf);
                return;
            }

            float y = b.Y;
            int maxShow = Math.Min(4, ctx.Clips.Count);
            for (int i = 0; i < maxShow; i++)
            {
                var c = ctx.Clips[i];
                var row = new RectangleF(b.X, y, b.Width, 34f);
                using (var rp = RoundedPath(row, 10f)) using (var rbg = new SolidBrush(pal.CardBg)) g.FillPath(rbg, rp);
                string clean = c.Text.Replace("\r", " ").Replace("\n", " ").Trim();
                using (var nb = new SolidBrush(pal.TextPrimary))
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(Truncate(clean, 56), ctx.FontBody, nb, new RectangleF(row.X + 12f, row.Y, row.Width - 78f, row.Height), sf);
                using (var ts = new SolidBrush(pal.TextMuted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                    g.DrawString(c.Time.ToString("HH:mm"), ctx.FontMicro, ts, new RectangleF(row.Right - 60f, row.Y, 48f, row.Height), sf);
                ctx.Hits.Add(new HitRegion(row, "clip:" + i));
                y += 40f;
            }

            var clr = new RectangleF(b.Right - 72f, b.Bottom - 20f, 72f, 20f);
            using (var cb = new SolidBrush(ctx.ActiveAccent))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString("Clear History", ctx.FontMicro, cb, clr, sf);
            ctx.Hits.Add(new HitRegion(clr, "clip:clear"));
        }

        private static void DrawBluetoothTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            if (ctx.BtDevices.Count == 0)
            {
                using (var p = RoundedPath(b, 14f)) using (var bg = new SolidBrush(pal.CardBg)) g.FillPath(bg, p);
                using (var tb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("No paired Bluetooth devices detected.\nTurn on Bluetooth to see headphones, mice & keyboards.", ctx.FontBody, tb, b, sf);
                return;
            }

            float y = b.Y;
            int maxShow = Math.Min(4, ctx.BtDevices.Count);
            for (int i = 0; i < maxShow; i++)
            {
                var d = ctx.BtDevices[i];
                var row = new RectangleF(b.X, y, b.Width, 40f);
                using (var rp = RoundedPath(row, 11f)) using (var rbg = new SolidBrush(pal.CardBg)) g.FillPath(rbg, rp);

                using (var dot = new SolidBrush(d.Connected ? Color.FromArgb(255, 48, 209, 88) : pal.TextMuted))
                    g.FillEllipse(dot, row.X + 12f, row.Y + 16f, 8f, 8f);
                using (var nb = new SolidBrush(pal.TextPrimary))
                    g.DrawString(Truncate(d.Name, 38), ctx.FontBody, nb, row.X + 28f, row.Y + 5f);
                using (var kb = new SolidBrush(pal.TextMuted))
                    g.DrawString(d.Kind + (d.Connected ? "  •  Connected" : "  •  Paired"), ctx.FontMicro, kb, row.X + 28f, row.Y + 21.5f);
                if (d.BatteryPercent >= 0)
                {
                    Color bc = d.BatteryPercent <= 20 ? Color.FromArgb(255, 255, 69, 58) : ctx.ActiveAccent;
                    using (var bb = new SolidBrush(bc))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                        g.DrawString(d.BatteryPercent + "%", ctx.FontTitle, bb, new RectangleF(row.Right - 64f, row.Y, 52f, row.Height), sf);
                }
                y += 47f;
            }
        }

        private static void DrawTaskbarTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            var s = ctx.Settings;

            // Top control row: Styled Taskbar toggle | Auto-hide Windows bar | Hover Zoom | Genie Mode | Test Genie
            float bx = b.X;
            string[] btnLabels = {
                s.EnableStyledTaskbar ? "Taskbar: ON" : "Taskbar: OFF",
                s.HideRealTaskbar ? "Win Bar: Hidden" : "Win Bar: Shown",
                s.DockHoverZoom ? "Zoom: ON" : "Zoom: OFF",
                "Min: " + s.MinimizeMode,
                "Test Genie"
            };
            string[] btnIds = { "tb:toggle", "tb:autohide", "tb:zoom", "tb:genie", "tb:preview" };
            bool[] btnOn = { s.EnableStyledTaskbar, s.HideRealTaskbar, s.DockHoverZoom, s.MinimizeMode != MinimizeAnimMode.Off, false };
            float[] btnW = { 104f, 114f, 84f, 98f, 82f };
            float gap = 6f;
            for (int i = 0; i < 5; i++)
            {
                var r = new RectangleF(bx, b.Y, btnW[i], 28f);
                Color bgC = i == 4 ? ctx.ActiveAccent : (btnOn[i] ? Color.FromArgb(46, ctx.ActiveAccent) : pal.CardBg);
                Color fgC = i == 4 ? ((ctx.ActiveAccent.R * 0.299 + ctx.ActiveAccent.G * 0.587 + ctx.ActiveAccent.B * 0.114 > 150) ? Color.FromArgb(255, 16, 18, 22) : Color.White) : (btnOn[i] ? ctx.ActiveAccent : pal.TextPrimary);
                using (var p = RoundedPath(r, 9f)) using (var bg = new SolidBrush(bgC)) g.FillPath(bg, p);
                using (var fg = new SolidBrush(fgC))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(btnLabels[i], ctx.FontMicro, fg, r, sf);
                ctx.Hits.Add(new HitRegion(r, btnIds[i]));
                bx += btnW[i] + gap;
            }

            // 5x3 Grid of ALL 15 Windhawk Windows 11 Taskbar Styler Themes!
            float gy = b.Y + 38f;
            float gh = b.Bottom - gy - 16f;
            float cw = (b.Width - gap * 4f) / 5f;
            float ch = (gh - gap * 2f) / 3f;
            for (int i = 0; i < TaskbarThemeSpec.All.Length; i++)
            {
                var spec = TaskbarThemeSpec.All[i];
                int row = i / 5, col = i % 5;
                var cr = new RectangleF(b.X + col * (cw + gap), gy + row * (ch + gap), cw, ch);
                bool active = s.TaskbarTheme == spec.Id;
                using (var p = RoundedPath(cr, 10f))
                using (var bg = new SolidBrush(active ? Color.FromArgb(42, spec.Accent) : pal.CardBg))
                    g.FillPath(bg, p);
                if (active)
                {
                    using (var p = RoundedPath(cr, 10f))
                    using (var pen = new Pen(spec.Accent, 1.4f))
                        g.DrawPath(pen, p);
                }

                // Live miniature taskbar preview swatch
                var sw = new RectangleF(cr.X + 8f, cr.Y + 8f, cr.Width - 16f, 12f);
                using (var sp = RoundedPath(sw, Math.Min(6f, spec.Radius * 0.35f)))
                using (var sbg = new LinearGradientBrush(sw, Color.FromArgb(Math.Max(70, (int)spec.BarTop.A), spec.BarTop), Color.FromArgb(Math.Max(80, (int)spec.BarBot.A), spec.BarBot), LinearGradientMode.Vertical))
                    g.FillPath(sbg, sp);
                using (var dot = new SolidBrush(spec.Accent))
                {
                    g.FillEllipse(dot, sw.X + sw.Width * 0.5f - 8f, sw.Y + 4f, 4f, 4f);
                    g.FillEllipse(dot, sw.X + sw.Width * 0.5f - 2f, sw.Y + 4f, 4f, 4f);
                    g.FillEllipse(dot, sw.X + sw.Width * 0.5f + 4f, sw.Y + 4f, 4f, 4f);
                }

                using (var nb = new SolidBrush(active ? pal.TextPrimary : pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(spec.Name, ctx.FontMicro, nb, new RectangleF(cr.X + 2f, cr.Bottom - 21f, cr.Width - 4f, 18f), sf);
                ctx.Hits.Add(new HitRegion(cr, "tb:theme:" + i));
            }

            using (var ft = new SolidBrush(pal.TextMuted))
                g.DrawString("15 Dock & Taskbar themes • Fluid Funnel active • Right-click dock to switch", ctx.FontMicro, ft, b.X, b.Bottom - 12f);
        }

        private static void DrawTransfersTab(Graphics g, RectangleF b, RenderContext ctx)
        {
            var pal = ctx.Pal;
            if (ctx.Downloads.Items.Count == 0)
            {
                using (var p = RoundedPath(b, 14f)) using (var bg = new SolidBrush(pal.CardBg)) g.FillPath(bg, p);
                using (var tb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("No recent downloads found in your Downloads folder.", ctx.FontBody, tb, b, sf);
                return;
            }

            float y = b.Y;
            int maxShow = Math.Min(4, ctx.Downloads.Items.Count);
            for (int i = 0; i < maxShow; i++)
            {
                var item = ctx.Downloads.Items[i];
                var row = new RectangleF(b.X, y, b.Width, 40f);
                using (var rp = RoundedPath(row, 11f)) using (var rbg = new SolidBrush(pal.CardBg)) g.FillPath(rbg, rp);
                using (var dot = new SolidBrush(item.Active ? ctx.ActiveAccent : Color.FromArgb(255, 48, 209, 88)))
                    g.FillEllipse(dot, row.X + 12f, row.Y + 16f, 8f, 8f);
                using (var nb = new SolidBrush(pal.TextPrimary))
                    g.DrawString(Truncate(item.Name, 44), ctx.FontBody, nb, row.X + 28f, row.Y + 5f);
                using (var kb = new SolidBrush(pal.TextMuted))
                    g.DrawString((item.Active ? "Downloading  •  " : "Completed  •  ") + DownloadTracker.FormatBytes(item.Bytes), ctx.FontMicro, kb, row.X + 28f, row.Y + 21.5f);
                ctx.Hits.Add(new HitRegion(row, "dl:" + i));
                y += 47f;
            }
        }

        private static string FormatSpeed(double kbps)
        {
            if (kbps >= 1024.0) return string.Format("{0:0.0} MB/s", kbps / 1024.0);
            return string.Format("{0:0} KB/s", kbps);
        }
    }
}
