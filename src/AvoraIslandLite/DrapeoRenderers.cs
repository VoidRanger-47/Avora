using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace AvoraIslandLite
{
    internal static class DrapeoRenderers
    {
        public static void DrawMinecraftGrassCap(Graphics g, RectangleF r, bool expanded)
        {
            // Pixel-blocky grass top rim (+ hanging grass drips over dark soil strip when expanded)
            float blk = 6f;
            int cols = (int)Math.Ceiling(r.Width / blk);
            Color[] grass = { Color.FromArgb(255, 94, 168, 58), Color.FromArgb(255, 118, 198, 68), Color.FromArgb(255, 74, 140, 43) };
            Color[] dirt = { Color.FromArgb(255, 108, 74, 46), Color.FromArgb(255, 86, 58, 36) };
            if (!expanded)
            {
                for (int c = 0; c < cols; c++)
                {
                    float bx = r.X + c * blk;
                    float bw = Math.Min(blk, r.Right - bx);
                    using (var gb = new SolidBrush(grass[(c * 7) % grass.Length]))
                        g.FillRectangle(gb, bx, r.Y, bw, 4f);
                }
                return;
            }
            using (var dirtBg = new SolidBrush(Color.FromArgb(255, 72, 48, 32)))
                g.FillRectangle(dirtBg, r.X, r.Y, r.Width, 9f);
            for (int c = 0; c < cols; c++)
            {
                float bx = r.X + c * blk;
                float bw = Math.Min(blk, r.Right - bx);
                using (var gb = new SolidBrush(grass[(c * 7) % grass.Length]))
                    g.FillRectangle(gb, bx, r.Y, bw, 4.5f);
                if (c % 3 == 0 || c % 5 == 0)
                {
                    float dripH = (c % 2 == 0) ? 7.5f : 6f;
                    using (var gb = new SolidBrush(grass[(c + 1) % grass.Length]))
                        g.FillRectangle(gb, bx, r.Y + 4f, bw, dripH - 4f);
                }
                else
                {
                    using (var db = new SolidBrush(dirt[c % 2]))
                        g.FillRectangle(db, bx, r.Y + 4.5f, bw, 4.5f);
                }
            }
        }

        public static void DrawMinecraftBevelCard(Graphics g, RectangleF r, Color fill, Color outerBorder, float borderW)
        {
            // Authentic 3D Minecraft inventory-slot / stone-block bevel
            using (var br = new SolidBrush(fill))
                g.FillRectangle(br, r.X, r.Y, r.Width, r.Height);
            float inset = Math.Max(1.5f, borderW * 0.75f);
            using (var hi = new Pen(Color.FromArgb(68, 255, 255, 255), 1.5f))
            {
                g.DrawLine(hi, r.X + inset, r.Y + inset, r.Right - inset, r.Y + inset);
                g.DrawLine(hi, r.X + inset, r.Y + inset, r.X + inset, r.Bottom - inset);
            }
            using (var sh = new Pen(Color.FromArgb(135, 0, 0, 0), 1.5f))
            {
                g.DrawLine(sh, r.X + inset, r.Bottom - inset, r.Right - inset, r.Bottom - inset);
                g.DrawLine(sh, r.Right - inset, r.Y + inset, r.Right - inset, r.Bottom - inset);
            }
            if (borderW > 0.1f)
            {
                using (var pen = new Pen(outerBorder, borderW))
                    g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
            }
        }

        public static void DrawSurfaceCard(Graphics g, RectangleF r, float radius, Color fill, Color border, float borderW, float hardShadow, bool glassRim, bool isGlass)
        {
            if (hardShadow > 0f)
            {
                var sr = new RectangleF(r.X + hardShadow, r.Y + hardShadow, r.Width, r.Height);
                using (var sp = IslandRenderers.RoundedPath(sr, radius))
                using (var sb = new SolidBrush(Color.FromArgb(235, 4, 5, 8)))
                    g.FillPath(sb, sp);
            }
            if (radius <= 0.5f && hardShadow > 0f && !glassRim && !isGlass)
            {
                DrawMinecraftBevelCard(g, r, fill, border, borderW);
                return;
            }

            using (var p = IslandRenderers.RoundedPath(r, radius))
            {
                if (isGlass)
                {
                    // Optical multi-layer glass surface: diagonal light transmission + top meniscus lip + bottom thickness shade.
                    bool lightFill = IsLight(fill) && fill.A > 140;
                    Color topTint = lightFill
                        ? Color.FromArgb(Math.Min(230, fill.A + 28), Math.Min(255, fill.R + 18), Math.Min(255, fill.G + 20), Math.Min(255, fill.B + 24))
                        : Color.FromArgb(Math.Min(210, fill.A + 30), Math.Min(255, fill.R + 42), Math.Min(255, fill.G + 48), Math.Min(255, fill.B + 58));
                    Color botTint = lightFill
                        ? Color.FromArgb(Math.Max(24, fill.A - 18), Math.Max(0, fill.R - 14), Math.Max(0, fill.G - 10), Math.Max(0, Math.Min(255, fill.B + 6)))
                        : Color.FromArgb(Math.Max(20, fill.A - 12), Math.Max(0, fill.R - 10), Math.Max(0, fill.G - 8), Math.Max(0, Math.Min(255, fill.B + 8)));
                    using (var gb = new LinearGradientBrush(r, topTint, botTint, LinearGradientMode.ForwardDiagonal))
                        g.FillPath(gb, p);

                    var prevClip = g.Clip;
                    g.SetClip(p, CombineMode.Intersect);
                    float sheenH = Math.Max(6f, r.Height * 0.42f);
                    var topRect = new RectangleF(r.X, r.Y, r.Width, sheenH);
                    using (var sheen = new LinearGradientBrush(topRect,
                        Color.FromArgb(lightFill ? 82 : 52, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255),
                        LinearGradientMode.Vertical))
                        g.FillRectangle(sheen, topRect);

                    // Razor-thin inner top specular highlight line mimicking curved glass bevel.
                    using (var lip = new LinearGradientBrush(
                        new RectangleF(r.X, r.Y, r.Width, 2f),
                        Color.FromArgb(0, 255, 255, 255),
                        Color.FromArgb(lightFill ? 175 : 138, 255, 255, 255),
                        LinearGradientMode.Horizontal))
                    {
                        var lcb = new ColorBlend(3)
                        {
                            Colors = new[] {
                                Color.FromArgb(16, 255, 255, 255),
                                Color.FromArgb(lightFill ? 190 : 150, 255, 255, 255),
                                Color.FromArgb(20, 215, 236, 255)
                            },
                            Positions = new[] { 0f, 0.38f, 1f }
                        };
                        lip.InterpolationColors = lcb;
                        using (var lipPen = new Pen(lip, 1.0f))
                            g.DrawLine(lipPen, r.X + radius * 0.45f, r.Y + 0.9f, r.Right - radius * 0.45f, r.Y + 0.9f);
                    }

                    // Delicate bottom inner depth shadow for physical glass slab thickness.
                    float botH = Math.Max(4f, r.Height * 0.22f);
                    var botRect = new RectangleF(r.X, r.Bottom - botH, r.Width, botH);
                    using (var innerSh = new LinearGradientBrush(botRect,
                        Color.FromArgb(0, 0, 0, 0),
                        Color.FromArgb(lightFill ? 22 : 42, 8, 12, 24),
                        LinearGradientMode.Vertical))
                        g.FillRectangle(innerSh, botRect);
                    g.Clip = prevClip;
                }
                else
                {
                    using (var br = new SolidBrush(fill))
                        g.FillPath(br, p);
                }

                if (glassRim)
                {
                    using (var rim = new LinearGradientBrush(r, Color.FromArgb(235, 255, 255, 255), Color.FromArgb(65, 255, 255, 255), LinearGradientMode.ForwardDiagonal))
                    {
                        var cb = new ColorBlend(4);
                        cb.Colors = new[] {
                            Color.FromArgb(238, 255, 255, 255),
                            Color.FromArgb(46, 224, 240, 255),
                            Color.FromArgb(38, 206, 228, 255),
                            Color.FromArgb(196, 244, 238, 255)
                        };
                        cb.Positions = new[] { 0f, 0.36f, 0.68f, 1f };
                        rim.InterpolationColors = cb;
                        using (var pen = new Pen(rim, borderW))
                            g.DrawPath(pen, p);
                    }
                }
                else if (borderW > 0.1f)
                {
                    using (var pen = new Pen(border, borderW))
                        g.DrawPath(pen, p);
                }
            }
        }

        // Look-authentic Drapeo progress bar / equalizer visualizer!
        public static void DrawLookVisualizer(Graphics g, RectangleF r, float pct, float phase, DrapeoLook look, Color accent, Color muted)
        {
            pct = Math.Max(0f, Math.Min(1f, pct));
            float midY = r.Y + r.Height * 0.5f;

            if (look == DrapeoLook.Material)
            {
                // Drapeo Material: playful wavy sine scrubber (~~~o---)
                int splitX = (int)(r.X + r.Width * pct);
                var wavePts = new List<PointF>();
                for (float x = r.X; x <= splitX; x += 3f)
                    wavePts.Add(new PointF(x, midY + (float)Math.Sin((x - r.X) * 0.28f + phase * 1.6f) * 3.8f));
                if (wavePts.Count >= 2)
                    using (var wp = new Pen(accent, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLines(wp, wavePts.ToArray());
                using (var lp = new Pen(Color.FromArgb(95, muted), 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(lp, Math.Max(r.X, splitX), midY, r.Right, midY);
                using (var kb = new SolidBrush(accent))
                    g.FillEllipse(kb, splitX - 4f, midY - 4f, 8f, 8f);
                return;
            }

            if (look == DrapeoLook.Matte)
            {
                // Drapeo Matte (s-island.webp): dual-tone mountain area waveform
                int n = 28;
                var topPts = new PointF[n];
                var polyDone = new List<PointF>();
                var polyRest = new List<PointF>();
                float splitX = r.X + r.Width * pct;
                polyDone.Add(new PointF(r.X, r.Bottom - 1f));
                polyRest.Add(new PointF(splitX, r.Bottom - 1f));
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)(n - 1);
                    float px = r.X + t * r.Width;
                    float amp = 0.28f + 0.62f * (float)(0.5 + 0.5 * Math.Sin(i * 0.65 + phase * 0.4) * Math.Cos(i * 0.31));
                    float py = r.Bottom - 2f - amp * (r.Height - 3f);
                    topPts[i] = new PointF(px, py);
                    if (px <= splitX) polyDone.Add(topPts[i]);
                    else polyRest.Add(topPts[i]);
                }
                polyDone.Add(new PointF(splitX, r.Bottom - 1f));
                polyRest.Add(new PointF(r.Right, r.Bottom - 1f));
                if (polyDone.Count >= 3)
                    using (var bd = new SolidBrush(Color.FromArgb(205, accent))) g.FillPolygon(bd, polyDone.ToArray());
                if (polyRest.Count >= 3)
                    using (var br = new SolidBrush(Color.FromArgb(95, muted))) g.FillPolygon(br, polyRest.ToArray());
                using (var div = new Pen(Color.FromArgb(215, 255, 255, 255), 1.0f))
                    g.DrawLine(div, splitX, r.Y + 2f, splitX, r.Bottom - 1f);
                return;
            }

            if (look == DrapeoLook.Minecraft)
            {
                // Iconic Minecraft XP bar: dark stone trough + segmented bright lime XP orbs/ticks
                using (var bg = new SolidBrush(Color.FromArgb(255, 16, 20, 14)))
                    g.FillRectangle(bg, r.X, midY - 5f, r.Width, 10f);
                using (var bd = new Pen(Color.FromArgb(255, 10, 12, 9), 1.5f))
                    g.DrawRectangle(bd, r.X, midY - 5f, r.Width, 10f);
                int segs = 20;
                float sw = (r.Width - 4f) / segs;
                int filled = (int)Math.Round(pct * segs);
                for (int i = 0; i < segs; i++)
                {
                    float sx = r.X + 2f + i * sw;
                    if (i < filled)
                    {
                        using (var br = new SolidBrush(i % 2 == 0 ? Color.FromArgb(255, 126, 232, 86) : Color.FromArgb(255, 94, 168, 58)))
                            g.FillRectangle(br, sx, midY - 3f, Math.Max(1.5f, sw - 1.2f), 6f);
                        using (var hi = new SolidBrush(Color.FromArgb(145, 224, 255, 160)))
                            g.FillRectangle(hi, sx, midY - 3f, Math.Max(1.5f, sw - 1.2f), 2f);
                    }
                    else
                    {
                        using (var br = new SolidBrush(Color.FromArgb(255, 36, 44, 32)))
                            g.FillRectangle(br, sx, midY - 3f, Math.Max(1.5f, sw - 1.2f), 6f);
                    }
                }
                return;
            }

            if (look == DrapeoLook.Arcade || look == DrapeoLook.Neo)
            {
                // Chunky segmented rainbow/LED block scrubber
                int segs = 22;
                float gap = 2.5f;
                float sw = (r.Width - gap * (segs - 1)) / segs;
                int filled = (int)Math.Round(pct * segs);
                Color[] arcColors = { Color.FromArgb(255, 255, 111, 168), Color.FromArgb(255, 167, 139, 250), Color.FromArgb(255, 76, 201, 240) };
                for (int i = 0; i < segs; i++)
                {
                    float h = 5f + (float)Math.Abs(Math.Sin(i * 0.72f + phase * 0.6f)) * (r.Height - 6f);
                    Color c = i <= filled
                        ? (look == DrapeoLook.Arcade ? arcColors[(i * 3) / segs % 3] : accent)
                        : Color.FromArgb(70, muted);
                    using (var br = new SolidBrush(c))
                        g.FillRectangle(br, r.X + i * (sw + gap), midY - h * 0.5f, sw, h);
                }
                return;
            }

            if (look == DrapeoLook.Monochrome)
            {
                // Signature 3-row dot-matrix equalizer
                int cols = 22;
                float cw = r.Width / cols;
                int filled = (int)Math.Round(pct * cols);
                for (int c = 0; c < cols; c++)
                {
                    int rows = 1 + (int)Math.Round(Math.Abs(Math.Sin(c * 0.8 + phase * 0.7)) * 2.0);
                    for (int row = -rows; row <= rows; row++)
                    {
                        float py = midY + row * 3.8f;
                        if (py < r.Y || py > r.Bottom - 2f) continue;
                        Color dc = c <= filled ? Color.FromArgb(245, 245, 247) : Color.FromArgb(72, 160, 160, 170);
                        using (var br = new SolidBrush(dc))
                            g.FillEllipse(br, r.X + c * cw, py - 1.3f, 2.6f, 2.6f);
                    }
                }
                return;
            }

            // Liquid Glass (l-glass.webp): vertical pill bars!
            int pills = 26;
            float pGap = 2.6f;
            float pw = Math.Max(2f, (r.Width - pGap * (pills - 1)) / pills);
            int pFill = (int)Math.Round(pct * pills);
            for (int i = 0; i < pills; i++)
            {
                float h = 4f + (float)Math.Abs(Math.Sin(i * 0.65f + phase * 0.8f)) * (r.Height - 5f);
                Color pc = i <= pFill ? Color.FromArgb(235, accent) : Color.FromArgb(80, muted);
                using (var pp = IslandRenderers.RoundedPath(new RectangleF(r.X + i * (pw + pGap), midY - h * 0.5f, pw, h), pw * 0.5f))
                using (var pb = new SolidBrush(pc))
                    g.FillPath(pb, pp);
            }
        }

        public static void DrawMeter(Graphics g, RectangleF track, float pct, Color fill, Color trackBg, bool segmented, float radius)
        {
            pct = Math.Max(0f, Math.Min(1f, pct));
            if (segmented)
            {
                int cells = 10;
                float gap = 2f;
                float cw = (track.Width - gap * (cells - 1)) / cells;
                int on = (int)Math.Round(pct * cells);
                for (int i = 0; i < cells; i++)
                {
                    using (var cb = new SolidBrush(i < on ? fill : Color.FromArgb(55, 255, 255, 255)))
                        g.FillRectangle(cb, track.X + i * (cw + gap), track.Y, cw, track.Height);
                }
                return;
            }
            using (var tp = IslandRenderers.RoundedPath(track, radius))
            using (var tb = new SolidBrush(trackBg))
                g.FillPath(tb, tp);
            float fw = Math.Max(track.Height, track.Width * pct);
            using (var fp = IslandRenderers.RoundedPath(new RectangleF(track.X, track.Y, fw, track.Height), radius))
            using (var fb = new SolidBrush(fill))
                g.FillPath(fb, fp);
        }

        private static float GetHoverMix(RenderContext ctx, string id)
        {
            if (ctx.HoverMix != null && ctx.HoverMix.TryGetValue(id, out float v)) return v;
            return ctx.HoverId == id ? 1f : 0f;
        }

        private static Color LiftColor(Color c, float amount)
        {
            int d = (int)Math.Round(amount);
            return Color.FromArgb(c.A,
                Math.Max(0, Math.Min(255, c.R + d)),
                Math.Max(0, Math.Min(255, c.G + d)),
                Math.Max(0, Math.Min(255, c.B + d)));
        }

        private static RectangleF ApplyInteractiveRect(RectangleF r, float hoverT, bool pressed, float baseShadow, out float effShadow)
        {
            float dy = pressed ? 1.5f : (-1.6f * hoverT);
            float dx = pressed ? Math.Min(1.5f, baseShadow * 0.7f) : 0f;
            float inset = pressed ? 1.1f : (-0.7f * hoverT);
            effShadow = pressed ? 0f : (baseShadow + hoverT * 0.8f);
            return new RectangleF(r.X + dx + inset, r.Y + dy + inset, Math.Max(4f, r.Width - inset * 2f), Math.Max(4f, r.Height - inset * 2f));
        }

        // Signature Drapeo Bento Dashboard tab inside AvoraIsland!
        public static void DrawDashTab(Graphics g, RectangleF b, RenderContext ctx, DrapeoStyleSpec spec)
        {
            var pal = ctx.Pal;
            bool isGlass = spec != null && spec.Look == DrapeoLook.LiquidGlass;
            bool lightGlass = isGlass && pal.IsLight;
            Color cardFill = isGlass
                ? (lightGlass ? Color.FromArgb(176, 248, 251, 255) : Color.FromArgb(132, 16, 22, 36))
                : (spec != null ? spec.CardBg : pal.CardBg);
            Color border = isGlass
                ? (lightGlass ? Color.FromArgb(190, 255, 255, 255) : Color.FromArgb(118, 255, 255, 255))
                : (spec != null ? spec.Border : Color.FromArgb(45, pal.TextMuted));
            float bw = isGlass ? 1.0f : (spec != null ? spec.BorderWidth : 0f);
            float sh = spec != null ? spec.ShadowOffset : 0f;
            float rad = spec != null ? spec.CardRadius : 12f;
            bool seg = spec != null && spec.UseSegmentedMeters;
            bool glassRim = spec != null && spec.GlassRim;
            Color ac1 = spec != null ? spec.Accent : ctx.ActiveAccent;
            Color ac2 = spec != null ? spec.Accent2 : ctx.ActiveAccent;
            Color ac3 = spec != null ? spec.Accent3 : Color.FromArgb(255, 255, 196, 68);
            Color ac4 = spec != null ? spec.Accent4 : Color.FromArgb(255, 122, 199, 160);
            // Sculpt translucent jewel-tinted glass chips instead of flat opaque slabs on Liquid Glass.
            if (isGlass)
            {
                ac1 = Color.FromArgb(lightGlass ? 220 : 168, lightGlass ? Color.FromArgb(16, 104, 214) : Color.FromArgb(148, 214, 255));
                ac2 = Color.FromArgb(lightGlass ? 215 : 162, lightGlass ? Color.FromArgb(14, 126, 180) : Color.FromArgb(128, 206, 255));
                ac3 = Color.FromArgb(lightGlass ? 218 : 162, lightGlass ? Color.FromArgb(202, 62, 106) : Color.FromArgb(255, 164, 192));
                ac4 = Color.FromArgb(lightGlass ? 215 : 158, lightGlass ? Color.FromArgb(22, 138, 88) : Color.FromArgb(136, 234, 186));
            }
            Font numFont = (spec != null && spec.UseMono) ? new Font("Consolas", 15f, FontStyle.Bold, GraphicsUnit.Point) : ctx.FontBig;
            bool ownsNumFont = (spec != null && spec.UseMono);

            try
            {
                float gap = 8f;
                // Row 1 (Height 96): Clock Card | Weather Card | V/B Vertical Sliders | Quick Actions 2x2
                float r1H = 96f;
                float clockW = 142f;
                float wxW = 118f;
                float vbW = 68f;
                float qaW = b.Width - clockW - wxW - vbW - gap * 3f;

                // 1) Styled Clock Card (click opens Calendar tab!)
                var clkRect = new RectangleF(b.X, b.Y, clockW, r1H);
                float clkHov = GetHoverMix(ctx, "dash:calendar");
                bool clkPrs = ctx.PressedId == "dash:calendar";
                Color clkBorder = clkHov > 0.05f ? Color.FromArgb(Math.Min(255, 110 + (int)(clkHov * 145)), ac2) : border;
                DrawSurfaceCard(g, clkRect, rad, LiftColor(cardFill, clkHov * (clkPrs ? -6 : 9)), clkBorder, Math.Max(bw, clkHov > 0.05f ? 1.4f : 0f), sh, glassRim, isGlass);
                ctx.Hits.Add(new HitRegion(clkRect, "dash:calendar"));
                var now = DateTime.Now;
                string hrStr = ctx.Settings.Use12Hour ? now.ToString("hh") : now.ToString("HH");
                var hrBox = new RectangleF(clkRect.X + 9f, clkRect.Y + 12f, 50f, 44f);
                DrawSurfaceCard(g, hrBox, spec != null && spec.Look == DrapeoLook.Material ? 20f : Math.Min(10f, rad), ac1, border, isGlass ? 1.0f : (bw > 1f ? 1.5f : 0f), sh > 0f ? 2f : 0f, isGlass, isGlass);
                Color hrFg = IsLight(ac1) ? Color.FromArgb(255, 18, 20, 24) : Color.White;
                using (var hb = new SolidBrush(hrFg))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(hrStr, numFont, hb, hrBox, sf);

                using (var colB = new SolidBrush(pal.TextMuted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(":", numFont, colB, new RectangleF(hrBox.Right, hrBox.Y, 14f, hrBox.Height), sf);

                var mnBox = new RectangleF(hrBox.Right + 14f, clkRect.Y + 12f, 50f, 44f);
                Color mnFill = isGlass
                    ? (lightGlass ? Color.FromArgb(148, 255, 255, 255) : Color.FromArgb(72, 18, 26, 44))
                    : pal.BottomBg;
                DrawSurfaceCard(g, mnBox, spec != null && spec.Look == DrapeoLook.Material ? 20f : Math.Min(10f, rad), mnFill, border, 1.0f, 0f, isGlass, isGlass);
                using (var mb = new SolidBrush(pal.TextPrimary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(now.ToString("mm"), numFont, mb, mnBox, sf);

                // Day/Date pill
                var dtPill = new RectangleF(clkRect.X + 10f, clkRect.Bottom - 30f, clkRect.Width - 20f, 20f);
                DrawSurfaceCard(g, dtPill, Math.Min(10f, rad), ac2, border, isGlass ? 1.0f : (bw > 1f ? 1.2f : 0f), 0f, isGlass, isGlass);
                using (var db = new SolidBrush(IsLight(ac2) ? Color.FromArgb(255, 16, 18, 22) : Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(now.ToString("ddd • MMM dd").ToUpperInvariant(), ctx.FontMicro, db, dtPill, sf);

                // 2) Weather Card (click opens Weather tab!)
                var wxRect = new RectangleF(clkRect.Right + gap, b.Y, wxW, r1H);
                float wxHov = GetHoverMix(ctx, "dash:weather");
                bool wxPrs = ctx.PressedId == "dash:weather";
                Color wxBorder = wxHov > 0.05f ? Color.FromArgb(Math.Min(255, 110 + (int)(wxHov * 145)), ac2) : border;
                DrawSurfaceCard(g, wxRect, rad, LiftColor(cardFill, wxHov * (wxPrs ? -6 : 9)), wxBorder, Math.Max(bw, wxHov > 0.05f ? 1.4f : 0f), sh, glassRim, isGlass);
                ctx.Hits.Add(new HitRegion(wxRect, "dash:weather"));
                var wxTile = new RectangleF(wxRect.X + 10f, wxRect.Y + 12f, 42f, 42f);
                DrawSurfaceCard(g, wxTile, Math.Min(10f, rad), ac2, border, isGlass ? 1.0f : (bw > 1f ? 1.4f : 0f), sh > 0f ? 2f : 0f, isGlass, isGlass);
                IslandRenderers.DrawWeatherGlyph(g, new RectangleF(wxTile.X + 6f, wxTile.Y + 6f, 30f, 30f), ctx.Weather.Condition, ctx.Phase);
                using (var tb = new SolidBrush(pal.TextPrimary))
                    g.DrawString(ctx.Weather.Loaded ? ctx.Weather.Temp.Replace("C", "") : "--°", ctx.FontTitle, tb, wxTile.Right + 8f, wxTile.Y + 4f);
                using (var cb = new SolidBrush(pal.TextSecondary))
                    g.DrawString(IslandRenderers.Truncate(ctx.Weather.Condition, 11), ctx.FontMicro, cb, wxTile.Right + 8f, wxTile.Y + 26f);
                using (var loc = new SolidBrush(pal.TextMuted))
                    g.DrawString(IslandRenderers.Truncate(ctx.Weather.City, 14) + "  •  " + ctx.Weather.Humidity, ctx.FontMicro, loc, wxRect.X + 10f, wxRect.Bottom - 24f);

                // 3) Side-by-Side Vertical Volume & Brightness Sliders (click, drag, or scroll!)
                var vbRect = new RectangleF(wxRect.Right + gap, b.Y, vbW, r1H);
                DrawSurfaceCard(g, vbRect, rad, cardFill, border, bw, sh, glassRim, isGlass);
                bool muted;
                float vol = CoreAudioHelper.GetOutputVolume(out muted);
                int vPct = muted ? 0 : (int)Math.Round(vol * 100f);
                var volBar = new RectangleF(vbRect.X + 6f, vbRect.Y + 10f, 27f, r1H - 20f);
                var brtBar = new RectangleF(vbRect.Right - 33f, vbRect.Y + 10f, 27f, r1H - 20f);
                DrawMiniVertBar(g, volBar, vPct, LiftColor(ac1, GetHoverMix(ctx, "dash:vol") * 22f), cardFill, ctx.FontMicro, "dash:vol", false, muted, GetHoverMix(ctx, "dash:vol") > 0.05f, isGlass ? lightGlass : (bool?)null);
                DrawMiniVertBar(g, brtBar, ctx.LastBrightPct, LiftColor(ac3, GetHoverMix(ctx, "dash:bright") * 22f), cardFill, ctx.FontMicro, "dash:bright", true, false, GetHoverMix(ctx, "dash:bright") > 0.05f, isGlass ? lightGlass : (bool?)null);
                ctx.Hits.Add(new HitRegion(volBar, "dash:vol"));
                ctx.Hits.Add(new HitRegion(brtBar, "dash:bright"));

                // 4) Quick Actions 2x2 Grid (Animated hover/press/feedback!)
                var qaRect = new RectangleF(vbRect.Right + gap, b.Y, qaW, r1H);
                DrawSurfaceCard(g, qaRect, rad, cardFill, border, bw, sh, glassRim, isGlass);
                string focusLabel = ctx.FocusRunning
                    ? string.Format("■ {0:00}:{1:00}", (int)ctx.FocusRemaining.TotalMinutes, ctx.FocusRemaining.Seconds)
                    : "Focus 25m";
                string[] qaLabels = {
                    "Clean RAM",
                    "Clr Cache",
                    focusLabel,
                    ctx.KineticOpen ? "Close K." : "Kinetic"
                };
                string[] qaIds = { "qa:ram", "qa:tmp", "qa:focus", "qa:kinetic" };
                Color[] qaCols = {
                    ac2,
                    ac3,
                    ctx.FocusRunning ? Color.FromArgb(255, 255, 112, 67) : ac1,
                    ctx.KineticOpen ? LiftColor(ac4, 28f) : ac4
                };
                float qw = (qaRect.Width - 20f) * 0.5f;
                float qh = (qaRect.Height - 22f) * 0.5f;
                for (int i = 0; i < 4; i++)
                {
                    int row = i / 2, col = i % 2;
                    string qid = qaIds[i];
                    var baseQr = new RectangleF(qaRect.X + 7f + col * (qw + 6f), qaRect.Y + 8f + row * (qh + 6f), qw, qh);
                    float hov = GetHoverMix(ctx, qid);
                    bool prs = ctx.PressedId == qid;
                    bool isToast = ctx.QaToastId == qid && ctx.QaToastAlpha > 0.02f;
                    bool isLive = (qid == "qa:focus" && ctx.FocusRunning) || (qid == "qa:kinetic" && ctx.KineticOpen);
                    float effSh;
                    var qr = ApplyInteractiveRect(baseQr, hov, prs, sh > 0f ? 2f : 0f, out effSh);
                    Color baseCol = qaCols[i];
                    if (isToast) baseCol = LiftColor(Color.FromArgb(255, 58, 196, 108), ctx.QaToastAlpha * 18f);
                    else if (prs) baseCol = LiftColor(baseCol, -24f);
                    else if (hov > 0.01f) baseCol = LiftColor(baseCol, 22f * hov);
                    Color qBorder = isLive ? Color.FromArgb(235, 255, 255, 255) : (hov > 0.05f ? Color.FromArgb(140 + (int)(hov * 115), 255, 255, 255) : border);
                    float qBw = (isLive || hov > 0.05f) ? Math.Max(1.6f, bw > 1f ? 1.6f : 1.4f) : (bw > 1f ? 1.4f : 0f);
                    DrawSurfaceCard(g, qr, Math.Min(8f, rad), baseCol, qBorder, qBw, effSh, isGlass, isGlass);
                    string drawLabel = isToast && !string.IsNullOrEmpty(ctx.QaToastText) ? ctx.QaToastText : qaLabels[i];
                    Color fg = IsLight(baseCol) ? Color.FromArgb(255, 16, 18, 22) : Color.White;
                    using (var tb = new SolidBrush(fg))
                    using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.None })
                        g.DrawString(drawLabel, ctx.FontMicro, tb, new RectangleF(qr.X - 2f, qr.Y, qr.Width + 4f, qr.Height), sf);
                    ctx.Hits.Add(new HitRegion(baseQr, qid));
                }

                // Row 2 (Remaining height ~100): Mini Media Card + Transport Controls + Look Visualizer | System Meters (CPU/RAM/DISK)
                float r2Y = b.Y + r1H + gap;
                float r2H = b.Bottom - r2Y;
                float mediaW = b.Width - 178f - gap;

                var mRect = new RectangleF(b.X, r2Y, mediaW, r2H);
                float mHov = GetHoverMix(ctx, "dash:media");
                Color mBorder = mHov > 0.05f ? Color.FromArgb(Math.Min(255, 110 + (int)(mHov * 145)), ac1) : border;
                DrawSurfaceCard(g, mRect, rad, LiftColor(cardFill, mHov * 7f), mBorder, Math.Max(bw, mHov > 0.05f ? 1.4f : 0f), sh, glassRim, isGlass);
                ctx.Hits.Add(new HitRegion(mRect, "dash:media"));
                var art = new RectangleF(mRect.X + 10f, mRect.Y + 11f, r2H - 22f, r2H - 22f);
                DrawSurfaceCard(g, art, spec != null && spec.Look == DrapeoLook.Material ? 20f : Math.Min(10f, rad), ac1, border, isGlass ? 1.0f : (bw > 1f ? 1.5f : 0f), 0f, isGlass, isGlass);
                using (var mf = new SolidBrush(IsLight(ac1) ? Color.FromArgb(255, 18, 20, 24) : Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("♪", ctx.FontTitle, mf, art, sf);

                float mx = art.Right + 10f, mw = mRect.Right - mx - 12f;
                bool playing = !string.IsNullOrEmpty(ctx.NowPlayingTitle);
                using (var tb = new SolidBrush(pal.TextPrimary))
                    g.DrawString(IslandRenderers.Truncate(playing ? ctx.NowPlayingTitle : "Ready to play", 28), ctx.FontBody, tb, mx, mRect.Y + 10f);
                using (var sb = new SolidBrush(pal.TextSecondary))
                    g.DrawString(playing ? ctx.NowPlayingSrc : "Any active media app", ctx.FontMicro, sb, mx, mRect.Y + 27f);

                float pct = playing ? Math.Min(1f, (float)((DateTime.UtcNow - ctx.Lyrics.TrackStartUtc).TotalSeconds / 210.0)) : 0.42f;
                DrapeoLook effLook = (spec != null && spec.Look != DrapeoLook.None) ? spec.Look : DrapeoLook.Matte;
                DrawLookVisualizer(g, new RectangleF(mx, mRect.Y + 43f, mw, 18f), pct, ctx.Phase, effLook, ac1, pal.TextMuted);

                // Mini Transport Controls (Prev / Play-Pause / Next) + Kinetic pill
                string[] trIds = { "media:prev", "media:play", "media:next" };
                string[] trIcons = { "‹", playing && ctx.AudioPeak > 0.015f ? "❚❚" : "▶", "›" };
                float tx = mx;
                float ty = mRect.Bottom - 27f;
                for (int i = 0; i < 3; i++)
                {
                    float tw = i == 1 ? 28f : 22f;
                    var baseTr = new RectangleF(tx, ty, tw, 19f);
                    float tHov = GetHoverMix(ctx, trIds[i]);
                    bool tPrs = ctx.PressedId == trIds[i];
                    bool tFlash = ctx.QaToastId == trIds[i] && ctx.QaToastAlpha > 0.05f;
                    float effTSh;
                    var tr = ApplyInteractiveRect(baseTr, tHov, tPrs, 0f, out effTSh);
                    Color tBg = tFlash ? ac1 : (i == 1 ? Color.FromArgb(Math.Min(255, 65 + (int)(tHov * 75)), ac1) : Color.FromArgb(Math.Min(255, 36 + (int)(tHov * 58)), 255, 255, 255));
                    Color tBd = tHov > 0.05f ? ac1 : Color.FromArgb(65, pal.TextMuted);
                    DrawSurfaceCard(g, tr, Math.Min(7f, rad), tBg, tBd, 1f, 0f, false, false);
                    Color tFg = tFlash && IsLight(ac1) ? Color.FromArgb(255, 16, 18, 22) : pal.TextPrimary;
                    using (var tf = new SolidBrush(tFg))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(trIcons[i], ctx.FontMicro, tf, tr, sf);
                    ctx.Hits.Add(new HitRegion(baseTr, trIds[i]));
                    tx += tw + 5f;
                }

                var baseKBtn = new RectangleF(mRect.Right - 68f, mRect.Bottom - 27f, 56f, 19f);
                float kHov = GetHoverMix(ctx, "qa:kinetic2");
                bool kPrs = ctx.PressedId == "qa:kinetic2";
                float effKSh;
                var kBtn = ApplyInteractiveRect(baseKBtn, kHov, kPrs, 0f, out effKSh);
                Color kBg = ctx.KineticOpen ? ac2 : Color.FromArgb(Math.Min(255, 42 + (int)(kHov * 80)), ac2);
                DrawSurfaceCard(g, kBtn, Math.Min(8f, rad), kBg, ac2, kHov > 0.05f ? 1.5f : 1f, 0f, false, false);
                Color kFg = ctx.KineticOpen ? (IsLight(ac2) ? Color.FromArgb(255, 16, 18, 22) : Color.White) : ac2;
                using (var kb = new SolidBrush(kFg))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(ctx.KineticOpen ? "Close" : "Kinetic", ctx.FontMicro, kb, kBtn, sf);
                ctx.Hits.Add(new HitRegion(baseKBtn, "qa:kinetic2"));

                // System Meters Card (click opens Vitals tab!)
                var sysRect = new RectangleF(mRect.Right + gap, r2Y, b.Width - mediaW - gap, r2H);
                float sysHov = GetHoverMix(ctx, "dash:vitals");
                bool sysPrs = ctx.PressedId == "dash:vitals";
                Color sysBorder = sysHov > 0.05f ? Color.FromArgb(Math.Min(255, 110 + (int)(sysHov * 145)), ac4) : border;
                DrawSurfaceCard(g, sysRect, rad, LiftColor(cardFill, sysHov * (sysPrs ? -6 : 9)), sysBorder, Math.Max(bw, sysHov > 0.05f ? 1.4f : 0f), sh, glassRim, isGlass);
                ctx.Hits.Add(new HitRegion(sysRect, "dash:vitals"));
                string[] mlbl = { "CPU", "RAM", "DISK" };
                float[] mval = { ctx.Telemetry.CpuPercent / 100f, ctx.Telemetry.RamPercent / 100f, 0.72f };
                string[] mtxt = { ctx.Telemetry.CpuPercent + "%", ctx.Telemetry.RamPercent + "%", ((int)ctx.Telemetry.DiskFreeGb) + "G" };
                Color[] mcol = { ac1, ac2, ac4 };
                float rowH = (r2H - 18f) / 3f;
                for (int i = 0; i < 3; i++)
                {
                    float ry = sysRect.Y + 10f + i * rowH;
                    var badge = new RectangleF(sysRect.X + 10f, ry + 2f, 36f, 18f);
                    DrawSurfaceCard(g, badge, Math.Min(6f, rad), mcol[i], border, bw > 1f ? 1f : 0f, 0f, false, false);
                    using (var fb = new SolidBrush(IsLight(mcol[i]) ? Color.FromArgb(255, 16, 18, 22) : Color.White))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(mlbl[i], ctx.FontMicro, fb, badge, sf);

                    DrawMeter(g, new RectangleF(badge.Right + 8f, ry + 7f, sysRect.Width - 96f, 8f), mval[i], mcol[i], Color.FromArgb(40, pal.TextMuted), seg, 4f);
                    using (var vb = new SolidBrush(pal.TextSecondary))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                        g.DrawString(mtxt[i], ctx.FontMicro, vb, new RectangleF(sysRect.Right - 42f, ry, 32f, 22f), sf);
                }
            }
            finally { if (ownsNumFont) numFont.Dispose(); }
        }

        private static void DrawMiniVertBar(Graphics g, RectangleF r, int pct, Color fill, Color cardBg, Font f, string id, bool isBrightness, bool isMuted, bool hovered = false, bool? forceLightCard = null)
        {
            bool lightCard = forceLightCard ?? IsLight(cardBg);
            using (var tp = IslandRenderers.RoundedPath(r, 8f))
            using (var tb = new SolidBrush(lightCard ? Color.FromArgb(hovered ? 42 : 26, 15, 23, 42) : Color.FromArgb(hovered ? 64 : 42, 255, 255, 255)))
                g.FillPath(tb, tp);
            int clamped = Math.Max(0, Math.Min(100, pct));
            float h = Math.Max(20f, r.Height * (clamped / 100f));
            var fr = new RectangleF(r.X, r.Bottom - h, r.Width, h);
            using (var fp = IslandRenderers.RoundedPath(fr, 8f))
            using (var fb = new SolidBrush(fill))
                g.FillPath(fb, fp);
            if (hovered)
            {
                using (var tp = IslandRenderers.RoundedPath(r, 8f))
                using (var hp = new Pen(Color.FromArgb(190, 255, 255, 255), 1.3f))
                    g.DrawPath(hp, tp);
            }

            // Subtle top icon (volume speaker vs brightness sun) so both bars are instantly identifiable
            float icx = r.X + r.Width * 0.5f;
            float icy = r.Y + 10f;
            bool iconOnFill = fr.Top <= icy + 5f;
            Color iconC = iconOnFill
                ? (IsLight(fill) ? Color.FromArgb(215, 16, 18, 22) : Color.FromArgb(235, 255, 255, 255))
                : (lightCard ? Color.FromArgb(175, 24, 30, 42) : Color.FromArgb(190, 255, 255, 255));
            if (isBrightness)
            {
                using (var sb = new SolidBrush(iconC)) g.FillEllipse(sb, icx - 2.4f, icy - 2.4f, 4.8f, 4.8f);
                using (var sp = new Pen(iconC, 1.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    for (int i = 0; i < 6; i++)
                    {
                        double a = i * Math.PI / 3.0;
                        g.DrawLine(sp, icx + (float)Math.Cos(a) * 3.8f, icy + (float)Math.Sin(a) * 3.8f,
                                       icx + (float)Math.Cos(a) * 5.2f, icy + (float)Math.Sin(a) * 5.2f);
                    }
                }
            }
            else
            {
                using (var sb = new SolidBrush(iconC))
                {
                    g.FillRectangle(sb, icx - 4.4f, icy - 1.8f, 2.2f, 3.6f);
                    g.FillPolygon(sb, new[] { new PointF(icx - 2.4f, icy - 1.8f), new PointF(icx + 0.6f, icy - 4.2f), new PointF(icx + 0.6f, icy + 4.2f), new PointF(icx - 2.4f, icy + 1.8f) });
                }
                using (var wp = new Pen(iconC, 1.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (isMuted)
                    {
                        g.DrawLine(wp, icx + 2.2f, icy - 2f, icx + 5.2f, icy + 2f);
                        g.DrawLine(wp, icx + 5.2f, icy - 2f, icx + 2.2f, icy + 2f);
                    }
                    else
                    {
                        g.DrawArc(wp, icx - 0.8f, icy - 3.2f, 4.8f, 6.4f, -55f, 110f);
                    }
                }
            }

            // Because min fill height covers the bottom 20px label pill, always contrast directly against `fill`!
            Color fg = IsLight(fill) ? Color.FromArgb(255, 16, 18, 22) : Color.White;
            string lbl = isMuted ? "×" : clamped.ToString();
            bool ownsFont = lbl.Length >= 3;
            Font drawFont = ownsFont ? new Font(f.FontFamily, Math.Max(6.2f, f.Size - 1.1f), f.Style, f.Unit) : f;
            try
            {
                using (var vb = new SolidBrush(fg))
                using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(lbl, drawFont, vb, new RectangleF(r.X - 2f, r.Bottom - 20f, r.Width + 4f, 18f), sf);
            }
            finally
            {
                if (ownsFont) drawFont.Dispose();
            }
        }

        public static void DrawTasksTab(Graphics g, RectangleF b, RenderContext ctx, DrapeoStyleSpec spec)
        {
            var pal = ctx.Pal;
            Color ac1 = spec != null ? spec.Accent : ctx.ActiveAccent;
            Color ac2 = spec != null ? spec.Accent2 : Color.FromArgb(255, 48, 209, 88);
            Color ac3 = spec != null ? spec.Accent3 : Color.FromArgb(255, 255, 196, 68);
            float rad = spec != null ? spec.CardRadius : 11f;
            Color cardFill = spec != null
                ? (spec.Look == DrapeoLook.LiquidGlass
                    ? (pal.IsLight ? Color.FromArgb(176, 248, 251, 255) : Color.FromArgb(132, 16, 22, 36))
                    : spec.CardBg)
                : pal.CardBg;
            Color border = spec != null ? spec.Border : Color.FromArgb(40, pal.TextMuted);
            float bw = spec != null ? spec.BorderWidth : 0f;
            float sh = spec != null ? spec.ShadowOffset : 0f;

            // Top bar: "+ Paste task" button + "Clear Done"
            var addBtn = new RectangleF(b.X, b.Y, 146f, 26f);
            DrawSurfaceCard(g, addBtn, Math.Min(9f, rad), ac1, border, bw > 1f ? 1.5f : 0f, sh > 0f ? 2f : 0f, false, false);
            using (var ab = new SolidBrush(IsLight(ac1) ? Color.FromArgb(255, 16, 18, 22) : Color.White))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("+ Add from Clipboard", ctx.FontMicro, ab, addBtn, sf);
            ctx.Hits.Add(new HitRegion(addBtn, "task:add"));

            var clrBtn = new RectangleF(b.Right - 84f, b.Y, 84f, 26f);
            DrawSurfaceCard(g, clrBtn, Math.Min(9f, rad), cardFill, border, bw > 1f ? 1.2f : 0f, 0f, false, false);
            using (var cb = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("Clear Done", ctx.FontMicro, cb, clrBtn, sf);
            ctx.Hits.Add(new HitRegion(clrBtn, "task:clear"));

            // Task rows (up to 3 visible)
            float y = b.Y + 34f;
            Color[] boxColors = { ac1, ac2, ac3 };
            if (ctx.Settings.Tasks.Count == 0)
            {
                var empty = new RectangleF(b.X, y, b.Width, 96f);
                DrawSurfaceCard(g, empty, rad, cardFill, border, bw, sh, false, false);
                using (var tb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("No tasks yet.\nCopy text & click '+ Add from Clipboard' to add a task.", ctx.FontBody, tb, empty, sf);
            }
            else
            {
                for (int i = 0; i < Math.Min(3, ctx.Settings.Tasks.Count); i++)
                {
                    var tk = ctx.Settings.Tasks[i];
                    var row = new RectangleF(b.X, y, b.Width, 29f);
                    DrawSurfaceCard(g, row, Math.Min(9f, rad), cardFill, border, bw > 1f ? 1.2f : 0f, 0f, false, false);
                    var chk = new RectangleF(row.X + 9f, row.Y + 7f, 15f, 15f);
                    using (var pen = new Pen(boxColors[i % 3], 2.0f))
                        g.DrawRectangle(pen, chk.X, chk.Y, chk.Width, chk.Height);
                    if (tk.Done)
                    {
                        using (var fb = new SolidBrush(boxColors[i % 3])) g.FillRectangle(fb, chk);
                    }
                    using (var nb = new SolidBrush(tk.Done ? pal.TextMuted : pal.TextPrimary))
                    using (var sf = new StringFormat { LineAlignment = StringAlignment.Center })
                        g.DrawString(IslandRenderers.Truncate(tk.Text, 50), ctx.FontBody, nb, new RectangleF(chk.Right + 10f, row.Y, row.Width - 40f, row.Height), sf);
                    ctx.Hits.Add(new HitRegion(row, "task:tog:" + i));
                    y += 33f;
                }
            }

            // Bottom embedded Focus Timer bar (exact Drapeo s-tasks.webp bottom card!)
            var fCard = new RectangleF(b.X, b.Bottom - 56f, b.Width, 56f);
            DrawSurfaceCard(g, fCard, rad, cardFill, border, bw, sh, false, false);
            string fText = ctx.FocusRunning
                ? string.Format("{0:00}:{1:00}", (int)ctx.FocusRemaining.TotalMinutes, ctx.FocusRemaining.Seconds)
                : "25:00";
            using (var fb = new SolidBrush(pal.TextPrimary))
                g.DrawString(fText, ctx.FontBig, fb, fCard.X + 14f, fCard.Y + 6f);
            using (var sub = new SolidBrush(pal.TextMuted))
                g.DrawString(ctx.FocusRunning ? "Focus running" : "Ready • Click Start", ctx.FontMicro, sub, fCard.X + 16f, fCard.Y + 36f);

            // 4 session progress pips
            for (int i = 0; i < 4; i++)
            {
                var pip = new RectangleF(fCard.X + 118f + i * 42f, fCard.Y + 26f, 36f, 5f);
                using (var pp = IslandRenderers.RoundedPath(pip, 2.5f))
                using (var pb = new SolidBrush(i < (ctx.Settings.FocusSessionsDone % 5) ? ac1 : Color.FromArgb(48, pal.TextMuted)))
                    g.FillPath(pb, pp);
            }

            var playBtn = new RectangleF(fCard.Right - 88f, fCard.Y + 13f, 74f, 30f);
            DrawSurfaceCard(g, playBtn, 15f, ac1, border, bw > 1f ? 1.5f : 0f, 0f, false, false);
            using (var pt = new SolidBrush(IsLight(ac1) ? Color.FromArgb(255, 16, 18, 22) : Color.White))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(ctx.FocusRunning ? "Stop" : "Start 25m", ctx.FontMicro, pt, playBtn, sf);
            ctx.Hits.Add(new HitRegion(playBtn, ctx.FocusRunning ? "focus:stop" : "focus:start"));
        }

        public static void DrawMixerTab(Graphics g, RectangleF b, RenderContext ctx, DrapeoStyleSpec spec)
        {
            var pal = ctx.Pal;
            Color ac1 = spec != null ? spec.Accent : ctx.ActiveAccent;
            Color ac2 = spec != null ? spec.Accent2 : Color.FromArgb(255, 76, 201, 240);
            float rad = spec != null ? spec.CardRadius : 12f;
            Color cardFill = spec != null
                ? (spec.Look == DrapeoLook.LiquidGlass
                    ? (pal.IsLight ? Color.FromArgb(176, 248, 251, 255) : Color.FromArgb(132, 16, 22, 36))
                    : spec.CardBg)
                : pal.CardBg;
            Color border = spec != null ? spec.Border : Color.FromArgb(40, pal.TextMuted);
            float bw = spec != null ? spec.BorderWidth : 0f;
            float sh = spec != null ? spec.ShadowOffset : 0f;
            bool seg = spec != null && spec.UseSegmentedMeters;

            // Master Output Card
            bool muted;
            float vol = CoreAudioHelper.GetOutputVolume(out muted);
            int vPct = muted ? 0 : (int)Math.Round(vol * 100f);

            var mCard = new RectangleF(b.X, b.Y, b.Width, 84f);
            DrawSurfaceCard(g, mCard, rad, cardFill, border, bw, sh, false, false);
            using (var lb = new SolidBrush(pal.TextMuted)) g.DrawString("MASTER OUTPUT", ctx.FontMicro, lb, mCard.X + 14f, mCard.Y + 12f);
            using (var vb = new SolidBrush(pal.TextPrimary)) g.DrawString(muted ? "Muted" : (vPct + "%"), ctx.FontBig, vb, mCard.X + 14f, mCard.Y + 26f);
            var volTrack = new RectangleF(mCard.X + 126f, mCard.Y + 42f, mCard.Width - 260f, 10f);
            DrawMeter(g, volTrack, vPct / 100f, ac1, Color.FromArgb(45, pal.TextMuted), seg, 5f);
            DrawSliderThumb(g, volTrack, vPct / 100f, pal.TextPrimary, ac1);
            ctx.Hits.Add(new HitRegion(volTrack, "mixer:vol"));

            string[] ids = { "vol:down", "vol:up", "media:mute" };
            string[] lbls = { "−", "+", "Mute" };
            float bx = mCard.Right - 122f;
            for (int i = 0; i < 3; i++)
            {
                float w = i == 2 ? 44f : 32f;
                var btn = new RectangleF(bx, mCard.Y + 30f, w, 30f);
                DrawSurfaceCard(g, btn, 9f, i == 2 && muted ? ac1 : Color.FromArgb(55, 255, 255, 255), border, 1f, 0f, false, false);
                using (var fb = new SolidBrush(pal.TextPrimary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(lbls[i], ctx.FontBody, fb, btn, sf);
                ctx.Hits.Add(new HitRegion(btn, ids[i]));
                bx += w + 5f;
            }

            // Brightness Card
            var bCard = new RectangleF(b.X, mCard.Bottom + 10f, b.Width, 78f);
            DrawSurfaceCard(g, bCard, rad, cardFill, border, bw, sh, false, false);
            using (var lb = new SolidBrush(pal.TextMuted)) g.DrawString("DISPLAY BRIGHTNESS", ctx.FontMicro, lb, bCard.X + 14f, bCard.Y + 12f);
            using (var vb = new SolidBrush(pal.TextPrimary)) g.DrawString(ctx.LastBrightPct + "%", ctx.FontBig, vb, bCard.X + 14f, bCard.Y + 26f);
            var brtTrack = new RectangleF(bCard.X + 126f, bCard.Y + 42f, bCard.Width - 220f, 10f);
            DrawMeter(g, brtTrack, ctx.LastBrightPct / 100f, ac2, Color.FromArgb(45, pal.TextMuted), seg, 5f);
            DrawSliderThumb(g, brtTrack, ctx.LastBrightPct / 100f, pal.TextPrimary, ac2);
            ctx.Hits.Add(new HitRegion(brtTrack, "mixer:bright"));

            var bd = new RectangleF(bCard.Right - 82f, bCard.Y + 30f, 34f, 30f);
            var bu = new RectangleF(bCard.Right - 43f, bCard.Y + 30f, 34f, 30f);
            DrawSurfaceCard(g, bd, 9f, Color.FromArgb(55, 255, 255, 255), border, 1f, 0f, false, false);
            DrawSurfaceCard(g, bu, 9f, Color.FromArgb(55, 255, 255, 255), border, 1f, 0f, false, false);
            using (var fb = new SolidBrush(pal.TextPrimary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("−", ctx.FontBody, fb, bd, sf);
                g.DrawString("+", ctx.FontBody, fb, bu, sf);
            }
            ctx.Hits.Add(new HitRegion(bd, "bright:down"));
            ctx.Hits.Add(new HitRegion(bu, "bright:up"));
        }

        private static void DrawSliderThumb(Graphics g, RectangleF track, float pct, Color knobFill, Color ring)
        {
            pct = Math.Max(0f, Math.Min(1f, pct));
            float kx = track.X + track.Width * pct;
            float ky = track.Y + track.Height * 0.5f;
            using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillEllipse(sb, kx - 7f, ky - 6f, 14f, 14f);
            using (var kb = new SolidBrush(knobFill)) g.FillEllipse(kb, kx - 6.5f, ky - 6.5f, 13f, 13f);
            using (var kp = new Pen(ring, 1.8f)) g.DrawEllipse(kp, kx - 6.5f, ky - 6.5f, 13f, 13f);
        }

        private static bool IsLight(Color c)
        {
            return (c.R * 0.299 + c.G * 0.587 + c.B * 0.114) > 150;
        }
    }

    // Full-screen Drapeo Kinetic Lyrics overlay (s-kinetic.webp) — ultra-lightweight borderless Win32 layered window!
    internal sealed class KineticLyricsOverlay
    {
        private const string ClsName = "AvoraKineticOverlayWnd";
        private IntPtr _hwnd;
        private Native.WndProc _keepAlive;
        private static readonly IntPtr TIMER_TICK = new IntPtr(7);
        private float _phase;
        private string _track;
        private string _src;
        private LyricsEngine _lyrics;
        private int _offsetMs;
        private Color _accent;
        private Action _onClosed;

        public bool IsOpen { get { return _hwnd != IntPtr.Zero; } }

        public void Toggle(string track, string src, LyricsEngine lyrics, int offsetMs, Color accent, Action onClosed)
        {
            if (_hwnd != IntPtr.Zero) { Close(); return; }
            _track = string.IsNullOrEmpty(track) ? "PAPER LANTERNS ON THE WATER" : track;
            _src = string.IsNullOrEmpty(src) ? "Avora Kinetic Lyrics" : src;
            _lyrics = lyrics;
            _offsetMs = offsetMs;
            _accent = accent;
            _onClosed = onClosed;

            _keepAlive = WndProc;
            IntPtr hInst = Native.GetModuleHandleW(null);
            var wc = new Native.WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf(typeof(Native.WNDCLASSEXW)),
                lpfnWndProc = _keepAlive,
                hInstance = hInst,
                hCursor = Native.LoadCursorW(IntPtr.Zero, new IntPtr(Native.IDC_ARROW)),
                lpszClassName = ClsName
            };
            Native.RegisterClassExW(ref wc);

            var wa = Native.GetTargetWorkArea(false);
            int w = Native.GetSystemMetrics(Native.SM_CXSCREEN);
            int h = Native.GetSystemMetrics(Native.SM_CYSCREEN);
            _hwnd = Native.CreateWindowExW(
                Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW,
                ClsName, "Avora Kinetic Lyrics", Native.WS_POPUP,
                0, 0, w, h, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
            if (_hwnd == IntPtr.Zero) return;
            Render(w, h);
            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            Native.SetTimer(_hwnd, TIMER_TICK, 50, IntPtr.Zero);
        }

        public void Close()
        {
            if (_hwnd != IntPtr.Zero)
            {
                Native.DestroyWindow(_hwnd);
                _hwnd = IntPtr.Zero;
                Native.TrimMemory();
                if (_onClosed != null) _onClosed();
            }
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == Native.WM_TIMER && wParam == TIMER_TICK)
            {
                _phase += 0.14f;
                Render(Native.GetSystemMetrics(Native.SM_CXSCREEN), Native.GetSystemMetrics(Native.SM_CYSCREEN));
                return IntPtr.Zero;
            }
            if (msg == Native.WM_LBUTTONUP || msg == Native.WM_RBUTTONUP || msg == 0x0100 /* WM_KEYDOWN */)
            {
                Close();
                return IntPtr.Zero;
            }
            if (msg == Native.WM_DESTROY)
            {
                Native.KillTimer(hWnd, TIMER_TICK);
                _hwnd = IntPtr.Zero;
                return IntPtr.Zero;
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void Render(int w, int h)
        {
            if (_hwnd == IntPtr.Zero || w <= 0 || h <= 0) return;
            string activeLine = _track.ToUpperInvariant();
            if (_lyrics != null && _lyrics.Lines.Count > 0)
            {
                int li = _lyrics.GetCurrentIndex(_offsetMs);
                if (li >= 0 && li < _lyrics.Lines.Count) activeLine = _lyrics.Lines[li].Text.ToUpperInvariant();
            }

            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            IntPtr mem = Native.CreateCompatibleDC(sdc);
            IntPtr bits;
            var bi = new Native.BITMAPINFO();
            bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = w;
            bi.bmiHeader.biHeight = -h;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            bi.bmiHeader.biCompression = Native.BI_RGB;
            IntPtr dib = Native.CreateDIBSection(mem, ref bi, Native.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
            IntPtr old = Native.SelectObject(mem, dib);

            try
            {
                using (var bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;

                    // Album-tinted ambient dark gradient backdrop
                    using (var bg = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                        Color.FromArgb(248, 16, 18, 28),
                        Color.FromArgb(248, 26, 20, 32), LinearGradientMode.ForwardDiagonal))
                        g.FillRectangle(bg, 0, 0, w, h);

                    // Soft moving ambient glow orb behind kinetic text
                    float ox = w * (0.42f + 0.10f * (float)Math.Sin(_phase * 0.3f));
                    float oy = h * 0.44f;
                    using (var gp = new GraphicsPath())
                    {
                        gp.AddEllipse(ox - w * 0.32f, oy - h * 0.35f, w * 0.64f, h * 0.70f);
                        using (var pgb = new PathGradientBrush(gp))
                        {
                            pgb.CenterColor = Color.FromArgb(95, _accent);
                            pgb.SurroundColors = new[] { Color.FromArgb(0, _accent) };
                            g.FillPath(pgb, gp);
                        }
                    }

                    // Giant outlined kinetic typography (exact Drapeo s-kinetic.webp signature!)
                    using (var fam = new FontFamily("Segoe UI"))
                    using (var path = new GraphicsPath())
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        float em = Math.Max(48f, Math.Min(126f, h * 0.145f));
                        path.AddString(activeLine, fam, (int)FontStyle.Bold, em, new RectangleF(w * 0.08f, h * 0.14f, w * 0.84f, h * 0.62f), sf);
                        using (var fill = new SolidBrush(Color.FromArgb(65, 255, 255, 255)))
                            g.FillPath(fill, path);
                        using (var stroke = new Pen(Color.FromArgb(238, 255, 255, 255), 3.0f) { LineJoin = LineJoin.Round })
                            g.DrawPath(stroke, path);
                    }

                    // Floating bottom player bar + vertical pill equalizer
                    var bar = new RectangleF(w * 0.5f - 210f, h - 108f, 420f, 62f);
                    DrapeoRenderers.DrawSurfaceCard(g, bar, 18f, Color.FromArgb(165, 18, 20, 28), Color.FromArgb(95, 255, 255, 255), 1.1f, 0f, true, true);
                    using (var tb = new SolidBrush(Color.White))
                    using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point))
                        g.DrawString(IslandRenderers.Truncate(_track, 32), f, tb, bar.X + 18f, bar.Y + 11f);
                    DrapeoRenderers.DrawLookVisualizer(g, new RectangleF(bar.X + 18f, bar.Y + 34f, bar.Width - 36f, 20f), 0.38f, _phase, DrapeoLook.LiquidGlass, Color.White, Color.Gray);

                    // Top-right Close hint
                    using (var cf = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point))
                    using (var cb = new SolidBrush(Color.FromArgb(190, 255, 255, 255)))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Far })
                        g.DrawString("Click anywhere or press any key to close ×", cf, cb, new RectangleF(w - 360f, 22f, 336f, 26f), sf);
                }

                var dst = new Native.POINT { X = 0, Y = 0 };
                var sz = new Native.SIZE { cx = w, cy = h };
                var src = new Native.POINT { X = 0, Y = 0 };
                var bl = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
                Native.UpdateLayeredWindow(_hwnd, sdc, ref dst, ref sz, mem, ref src, 0, ref bl, Native.ULW_ALPHA);
            }
            finally
            {
                Native.SelectObject(mem, old);
                Native.DeleteObject(dib);
                Native.DeleteDC(mem);
                Native.ReleaseDC(IntPtr.Zero, sdc);
            }
        }
    }
}
