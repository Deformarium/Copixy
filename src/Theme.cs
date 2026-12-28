using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Copixy
{
    /// <summary>
    /// Design tokens of the Deformarium design system ("Mode" collection: Light / Dark, theme "Dashbe"),
    /// resolved from the Figma variables used by the Copixy UI.
    /// </summary>
    sealed class Theme
    {
        public bool Dark;

        /// <summary>Theme of the app windows (set from Settings.Theme).</summary>
        static Theme current;
        public static Theme Current { get { return current ?? Light; } set { current = value; } }

        // surfaces
        public Color SurfaceHigh, SurfaceDefault, SurfaceSunken;
        public Color PanelBorder;                 // Border/Focus/Overlay 1
        public Color Overlay1, Overlay2, Overlay3; // Figma Background/Neutral/Overlay 2..4 (the DS renumbered them)
        public Color BorderNeutral1, BorderNeutral3, BorderMinor2, FocusOuter;
        public Color Divider1, Divider2;
        public Color FieldActive, FieldDisabled;   // Background/White/Secondary, Background/Disabled/Disabled
        // icons
        public Color Icon, IconHover, IconPressed, IconSubtle, IconSelected, IconDisabled;
        public Color IconBgHover, IconBgPressed, Selected, SelBorder1, SelBorder2;
        // text
        public Color TextPrimary, TextSecondary, TextDisabled, TextMinor, Primary, OnPrimary;
        // shadows (Shadow/300 for bars, 400 for menus, 500 for dialogs)
        public Color Shadow300, Shadow400, Shadow500;
        public int Shadow300Blur;
        // app windows (Settings, Help, About, Support): cards, check boxes, links, scroll bar, warnings
        public Color Card;                        // Background/Neutral/Overlay 1 (7 % both themes)
        public Color TextSelect;   // selected text in the toolbar W / H and x / y fields
        public Color CoordBg, CoordBgHover, CoordBorder, CoordBorderHover;   // Background/On Image/Overlay 1, 2; Border/Focus/Overlay 2, Outer
        public Color Link, ScrollKnob, ScrollKnobHover, ScrollKnobPressed, TextTertiary;   // knob: Border/Neutral/Subtler, Subtle, Bolder
        public Color WarnIcon, WarnBg, WarnBorder, WarnText;
        // delayed-capture countdown badge (Figma "Count_Down"): viewfinder corners Brand/Gradint stop Top / Bottom
        public Color BadgeCornerTop, BadgeCornerBottom;

        /// <summary>Drawing palette, in menu order (Figma "Palette Drop Menu - Md", 2026-12-05).</summary>
        public static readonly Color[] Accents =
        {
            Hex("#ff2722"), Hex("#ff8914"), Hex("#ffd314"), Hex("#1459ff"),
            Hex("#19e900"), Hex("#cf14ff"), Hex("#ffffff"), Hex("#000000"),
        };

        /// <summary>The palette before 2026-12-05: a colour saved from it maps to the new swatch of the same hue.</summary>
        public static readonly int[] OldAccents =
        {
            unchecked((int)0xFFDD2723), unchecked((int)0xFFD56A00), unchecked((int)0xFFC09C00), unchecked((int)0xFF3B6EE9),
            unchecked((int)0xFF109600), unchecked((int)0xFFBC2BE1),
        };

        public static readonly Theme Light = new Theme
        {
            Dark = false,
            SurfaceHigh = Hex("#ffffff"), SurfaceDefault = Hex("#f1f4f7"), SurfaceSunken = Hex("#6476901a"),
            PanelBorder = Hex("#0000001a"),
            Overlay1 = Hex("#6476901c"), Overlay2 = Hex("#64769033"), Overlay3 = Hex("#6476904d"),
            BorderNeutral1 = Hex("#64769026"), BorderNeutral3 = Hex("#64769066"), BorderMinor2 = Hex("#5076b259"), FocusOuter = Hex("#000000"),
            Divider1 = Hex("#64769026"), Divider2 = Hex("#64769040"),
            FieldActive = Hex("#ffffff"), FieldDisabled = Hex("#8080800d"),
            Icon = Hex("#1d242f"), IconHover = Hex("#000000"), IconPressed = Hex("#000000"), IconSubtle = Hex("#647690"),
            IconSelected = Hex("#ffffff"), IconDisabled = Hex("#bfbfbf"),
            IconBgHover = Hex("#64769033"), IconBgPressed = Hex("#6476904d"), Selected = Hex("#196ef4"),
            SelBorder1 = Hex("#196ef459"), SelBorder2 = Hex("#196ef426"),
            TextPrimary = Hex("#1d242f"), TextSecondary = Hex("#647690"), TextDisabled = Hex("#bfbfbf"), TextMinor = Hex("#44679c"),
            Primary = Hex("#196ef4"), OnPrimary = Hex("#ffffff"),
            Shadow300 = Hex("#0000002b"), Shadow400 = Hex("#00000026"), Shadow500 = Hex("#00000026"), Shadow300Blur = 10,
            TextSelect = Hex("#196ef45a"),
            CoordBg = Hex("#ffffffe5"), CoordBgHover = Hex("#ffffff"), CoordBorder = Hex("#00000033"), CoordBorderHover = Hex("#000000"),
            Card = Hex("#64769012"), Link = Hex("#125fd8"), ScrollKnob = Hex("#c9d0db"), ScrollKnobHover = Hex("#bac2cf"), ScrollKnobPressed = Hex("#98a5b7"), TextTertiary = Hex("#647690b3"),
            WarnIcon = Hex("#d56a00"), WarnBg = Hex("#fff4ed"), WarnBorder = Hex("#ffbd95"), WarnText = Hex("#a94800"),
            BadgeCornerTop = Hex("#153c77"), BadgeCornerBottom = Hex("#0c223d"),
        };

        public static readonly Theme DarkTheme = new Theme
        {
            Dark = true,
            SurfaceHigh = Hex("#151a23"), SurfaceDefault = Hex("#0c1017"), SurfaceSunken = Hex("#000000"),
            PanelBorder = Hex("#ffffff1a"),
            Overlay1 = Hex("#64769026"), Overlay2 = Hex("#64769040"), Overlay3 = Hex("#64769052"),
            BorderNeutral1 = Hex("#64769033"), BorderNeutral3 = Hex("#647690b3"), BorderMinor2 = Hex("#5076b299"), FocusOuter = Hex("#ffffff"),
            Divider1 = Hex("#64769033"), Divider2 = Hex("#6476904d"),
            FieldActive = Hex("#ffffff1a"), FieldDisabled = Hex("#8080801a"),
            Icon = Hex("#f1f4f7"), IconHover = Hex("#ffffff"), IconPressed = Hex("#ffffff"), IconSubtle = Hex("#75869d"),
            IconSelected = Hex("#ffffff"), IconDisabled = Hex("#5a5a5a"),
            IconBgHover = Hex("#64769040"), IconBgPressed = Hex("#64769052"), Selected = Hex("#196ef4"),
            SelBorder1 = Hex("#196ef499"), SelBorder2 = Hex("#196ef44d"),
            TextPrimary = Hex("#f1f4f7"), TextSecondary = Hex("#75869d"), TextDisabled = Hex("#5a5a5a"), TextMinor = Hex("#d3e2f8"),
            Primary = Hex("#196ef4"), OnPrimary = Hex("#ffffff"),
            Shadow300 = Hex("#00000080"), Shadow400 = Hex("#000000"), Shadow500 = Hex("#00000080"), Shadow300Blur = 8,
            TextSelect = Hex("#196ef4bf"),
            CoordBg = Hex("#000000cc"), CoordBgHover = Hex("#000000"), CoordBorder = Hex("#ffffff33"), CoordBorderHover = Hex("#ffffff"),
            Card = Hex("#64769012"), Link = Hex("#3a81fa"), ScrollKnob = Hex("#2e3847"), ScrollKnobHover = Hex("#374353"), ScrollKnobPressed = Hex("#414d60"), TextTertiary = Hex("#647690b3"),
            WarnIcon = Hex("#d56a00"), WarnBg = Hex("#4d1d00"), WarnBorder = Hex("#652f00"), WarnText = Hex("#ffd8c6"),
            BadgeCornerTop = Hex("#f5f7fa"), BadgeCornerBottom = Hex("#c4ceda"),
        };

        /// <summary>0 = as in Windows, 1 = light, 2 = dark.</summary>
        public static Theme For(int setting)
        {
            var t = Pick(setting);
            Current = t;
            return t;
        }

        static Theme Pick(int setting)
        {
            if (setting == 1) return Light;
            if (setting == 2) return DarkTheme;
            return SystemIsDark() ? DarkTheme : Light;
        }

        public static bool SystemIsDark()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    if (v is int) return (int)v == 0;
                }
            }
            catch { }
            return false;
        }

        public static Color Hex(string s)
        {
            s = s.TrimStart('#');
            int r = Convert.ToInt32(s.Substring(0, 2), 16), g = Convert.ToInt32(s.Substring(2, 2), 16), b = Convert.ToInt32(s.Substring(4, 2), 16);
            int a = s.Length >= 8 ? Convert.ToInt32(s.Substring(6, 2), 16) : 255;
            return Color.FromArgb(a, r, g, b);
        }

        // ------------------------------------------------------------------
        //  Drawing helpers shared by the capture UI and the dialogs
        // ------------------------------------------------------------------

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Max(0.5f, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
            if (rad <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // GDI+ puts pixel centres on integer coordinates by default, so an anti-aliased shape whose
        // edges sit on whole numbers bleeds half a pixel to each side. PixelOffsetMode.Half moves the
        // grid so whole-number edges fall exactly between pixels: 32x32 stays 32x32 with sharp edges.

        /// <summary>Stroke width in whole device pixels (1 px at 100 %, 1 at 125 %, 2 at 150–200 %…).</summary>
        public static float Px(float designPx, float scale)
        {
            return Math.Max(1f, (float)Math.Round(designPx * scale));
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            if (c.A == 0) return;
            var po = g.PixelOffsetMode; g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var p = Round(r, rad))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
            g.PixelOffsetMode = po;
        }

        /// <summary>Border drawn inside the rectangle (Figma strokeAlign = inside).</summary>
        public static void StrokeInside(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            if (c.A == 0) return;
            DrawStroke(g, RectangleF.Inflate(r, -w / 2f, -w / 2f), Math.Max(0, rad - w / 2f), c, w);
        }

        /// <summary>Border drawn outside the rectangle (Figma strokeAlign = outside).</summary>
        public static void StrokeOutside(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            if (c.A == 0) return;
            DrawStroke(g, RectangleF.Inflate(r, w / 2f, w / 2f), rad + w / 2f, c, w);
        }

        /// <summary>Border centred on the rectangle edge (Figma strokeAlign = center).</summary>
        public static void StrokeCenter(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            if (c.A == 0) return;
            DrawStroke(g, r, rad, c, w);
        }

        static void DrawStroke(Graphics g, RectangleF pathRect, float rad, Color c, float w)
        {
            using (var pen = new Pen(c, w)) DrawStroke(g, pathRect, rad, pen);
        }

        public static void DrawStroke(Graphics g, RectangleF pathRect, float rad, Pen pen)
        {
            var po = g.PixelOffsetMode; g.PixelOffsetMode = PixelOffsetMode.Half;
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(pathRect, rad))
                g.DrawPath(pen, p);
            g.PixelOffsetMode = po; g.SmoothingMode = sm;
        }

        // ---------------- UI text ----------------

        /// <summary>
        /// Interface text, crisp like native Windows apps: ClearType with grid fitting (the font's hinting
        /// snaps stems to whole pixels) and the line origin on a whole pixel. Only for opaque backgrounds
        /// (toolbars, menus, dialogs) — never for text that ends up in a screenshot.
        /// Vertically centred in <paramref name="r"/> by the font's line height, like a Figma text box.
        /// </summary>
        public static void UiText(Graphics g, string text, Font f, Color c, Rectangle r, StringAlignment h, bool ellipsis = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            var oldHint = g.TextRenderingHint;
            var oldPo = g.PixelOffsetMode;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.None;
            using (var sf = new StringFormat(StringFormat.GenericTypographic))
            using (var b = new SolidBrush(c))
            {
                sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces;
                float w = g.MeasureString(text, f, PointF.Empty, sf).Width;
                float lh = f.GetHeight(g);
                // Baseline where Figma puts it: the typographic ascender + descender block centred in r,
                // snapped to a whole pixel; then the draw origin = baseline − GDI+'s own baseline offset.
                float px = FontPx(f, g);
                float asc, desc;
                TypoMetrics(f, px, out asc, out desc);
                float baseline = (float)Math.Round(r.Y + (r.Height - (asc + desc)) / 2f + asc);
                float y = baseline - BaselineOffset(f, px);
                if (ellipsis && w > r.Width)
                {
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    sf.FormatFlags &= ~StringFormatFlags.NoClip;
                    g.DrawString(text, f, b, new RectangleF(r.X, y, r.Width, lh), sf);
                }
                else
                {
                    float x = h == StringAlignment.Near ? r.X : h == StringAlignment.Center ? r.X + (r.Width - w) / 2f : r.Right - w;
                    g.DrawString(text, f, b, (float)Math.Round(x), y, sf);
                }
            }
            g.TextRenderingHint = oldHint;
            g.PixelOffsetMode = oldPo;
        }

        static float FontPx(Font f, Graphics g)
        {
            return f.Unit == GraphicsUnit.Pixel ? f.Size : f.SizeInPoints * g.DpiY / 72f;
        }

        /// <summary>Typographic ascender / descender in px — what Figma uses to place text in its line box.</summary>
        static void TypoMetrics(Font f, float px, out float asc, out float desc)
        {
            if (f.FontFamily.Name.StartsWith("CopixyLabel", StringComparison.OrdinalIgnoreCase))
            {
                // Lato 2.015: hhea / typo ascender 1974, descender 426, 2000 units per em
                // (its Windows metrics are 2233 / 599, which put text about a pixel higher)
                asc = 1974f * px / 2000f; desc = 426f * px / 2000f;
                return;
            }
            float em = f.FontFamily.GetEmHeight(f.Style);
            asc = f.FontFamily.GetCellAscent(f.Style) * px / em;
            desc = f.FontFamily.GetCellDescent(f.Style) * px / em;
        }

        static readonly Dictionary<string, float> baseOffsets = new Dictionary<string, float>();

        /// <summary>Distance from the DrawString origin to the baseline, measured on the font itself (bottom of "H").</summary>
        static float BaselineOffset(Font f, float px)
        {
            string key = f.FontFamily.Name + "|" + f.Style + "|" + px.ToString("0.###");
            float v;
            if (baseOffsets.TryGetValue(key, out v)) return v;
            using (var path = new GraphicsPath())
            using (var sf = new StringFormat(StringFormat.GenericTypographic))
            {
                path.AddString("H", f.FontFamily, (int)f.Style, px, PointF.Empty, sf);
                var b = path.GetBounds();
                v = b.Height > 0 ? b.Bottom : f.FontFamily.GetCellAscent(f.Style) * px / f.FontFamily.GetEmHeight(f.Style);
            }
            if (baseOffsets.Count > 200) baseOffsets.Clear();
            baseOffsets[key] = v;
            return v;
        }

        // ---------------- Text field surface (Figma "Text Field_Surface") ----------------

        public enum FieldState { Idle, Hover, Active, ReadOnly, Disabled }

        /// <summary>Background of the text field in the given state (may be transparent: Hover has no fill).</summary>
        public Color FieldFill(FieldState st)
        {
            switch (st)
            {
                case FieldState.Hover: return Color.Transparent;
                case FieldState.Active: return FieldActive;
                case FieldState.ReadOnly: return Overlay2;
                case FieldState.Disabled: return FieldDisabled;
                default: return Overlay1;
            }
        }

        /// <summary>
        /// Text field surface: fill plus border.
        /// Idle — Overlay 1 + 1 px inside border, gradient Border/Overlay 3 (top) → Border/Overlay 1 at 20 % height;
        /// Hover — no fill, 1 px inside Border/Overlay 3; Active — White/Secondary + 2 px centre Border/Core/Bolder;
        /// Read Only — Overlay 2; Disabled — Background/Disabled.
        /// fillOverride: an opaque colour to paint instead of FieldFill (for controls hosting a TextBox).
        /// </summary>
        public void FieldSurface(Graphics g, RectangleF r, float rad, float scale, FieldState st, Color? fillOverride = null)
        {
            Fill(g, r, rad, fillOverride ?? FieldFill(st));
            float w1 = Px(1, scale);
            switch (st)
            {
                case FieldState.Idle:
                {
                    var pr = RectangleF.Inflate(r, -w1 / 2f, -w1 / 2f);
                    using (var lg = new LinearGradientBrush(r, BorderNeutral3, BorderNeutral1, LinearGradientMode.Vertical))
                    {
                        lg.WrapMode = WrapMode.TileFlipXY;   // no wrap-around seam at the bottom edge
                        lg.InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { BorderNeutral3, BorderNeutral1, BorderNeutral1 },
                            Positions = new[] { 0f, 0.2f, 1f },
                        };
                        using (var pen = new Pen(lg, w1)) DrawStroke(g, pr, Math.Max(0, rad - w1 / 2f), pen);
                    }
                    break;
                }
                case FieldState.Hover:
                    StrokeInside(g, r, rad, BorderNeutral3, w1);
                    break;
                case FieldState.Active:
                    StrokeCenter(g, r, rad, Primary, Px(2, scale));
                    break;
            }
        }

        /// <summary>A surface (bar, menu, dialog): drop shadow, fill, 1 px outside border.</summary>
        public void Panel(Graphics g, Rectangle r, float rad, float scale, int level)
        {
            Color sc; float oy, blur;
            if (level >= 5) { sc = Shadow500; oy = 12; blur = 24; }
            else if (level == 4) { sc = Shadow400; oy = 4; blur = 16; }
            else { sc = Shadow300; oy = 3; blur = Shadow300Blur; }
            DropShadow(g, r, rad, sc, oy * scale, blur * scale);
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            Fill(g, r, rad, SurfaceHigh);
            StrokeOutside(g, r, rad, PanelBorder, Px(1, scale));
            g.SmoothingMode = sm;
        }

        // ---------------- blurred drop shadow (cached bitmaps) ----------------

        static readonly Dictionary<string, Bitmap> shadowCache = new Dictionary<string, Bitmap>();

        /// <summary>Figma-like drop shadow: a blurred copy of the rounded rect (blur = Figma "blur" radius).</summary>
        public static void DropShadow(Graphics g, Rectangle r, float rad, Color c, float offY, float blur)
        {
            if (c.A == 0 || r.Width <= 0 || r.Height <= 0) return;
            int pad = (int)Math.Ceiling(blur) + 2;
            string key = r.Width + "x" + r.Height + "|" + rad.ToString("0.#") + "|" + c.ToArgb() + "|" + blur.ToString("0.#");
            Bitmap bmp;
            if (!shadowCache.TryGetValue(key, out bmp))
            {
                if (shadowCache.Count > 40) { foreach (var b in shadowCache.Values) b.Dispose(); shadowCache.Clear(); }
                bmp = MakeShadow(r.Width, r.Height, rad, c, blur, pad);
                shadowCache[key] = bmp;
            }
            g.DrawImageUnscaled(bmp, r.X - pad, r.Y - pad + (int)Math.Round(offY));
        }

        static Bitmap MakeShadow(int w, int h, float rad, Color c, float blur, int pad)
        {
            int W = w + pad * 2, H = h + pad * 2;
            var a = new byte[W * H];
            using (var m = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(m))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var p = Round(new RectangleF(pad, pad, w, h), rad))
                        g.FillPath(Brushes.White, p);
                }
                var bd = m.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var px = new byte[bd.Stride * H];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                m.UnlockBits(bd);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++) a[y * W + x] = px[y * bd.Stride + x * 4 + 3];
            }
            // Figma blur ≈ Gaussian with sigma = blur / 2: three box blurs approximate it
            float sigma = Math.Max(0.5f, blur / 2f);
            int box = Math.Max(1, (int)Math.Round(Math.Sqrt(12 * sigma * sigma / 3 + 1)));
            int radius = Math.Max(0, (box - 1) / 2);
            var tmp = new byte[a.Length];
            for (int pass = 0; pass < 3 && radius > 0; pass++)
            {
                BoxH(a, tmp, W, H, radius);
                BoxV(tmp, a, W, H, radius);
            }
            var outBmp = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            var od = outBmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            var o = new byte[od.Stride * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int al = a[y * W + x] * c.A / 255;
                    int i = y * od.Stride + x * 4;
                    o[i] = (byte)(c.B * al / 255); o[i + 1] = (byte)(c.G * al / 255); o[i + 2] = (byte)(c.R * al / 255); o[i + 3] = (byte)al;
                }
            Marshal.Copy(o, 0, od.Scan0, o.Length);
            outBmp.UnlockBits(od);
            return outBmp;
        }

        static void BoxH(byte[] src, byte[] dst, int w, int h, int r)
        {
            int n = r * 2 + 1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w, sum = 0;
                for (int x = -r; x <= r; x++) sum += src[row + Math.Max(0, Math.Min(w - 1, x))];
                for (int x = 0; x < w; x++)
                {
                    dst[row + x] = (byte)(sum / n);
                    sum += src[row + Math.Min(w - 1, x + r + 1)] - src[row + Math.Max(0, x - r)];
                }
            }
        }

        static void BoxV(byte[] src, byte[] dst, int w, int h, int r)
        {
            int n = r * 2 + 1;
            for (int x = 0; x < w; x++)
            {
                int sum = 0;
                for (int y = -r; y <= r; y++) sum += src[Math.Max(0, Math.Min(h - 1, y)) * w + x];
                for (int y = 0; y < h; y++)
                {
                    dst[y * w + x] = (byte)(sum / n);
                    sum += src[Math.Min(h - 1, y + r + 1) * w + x] - src[Math.Max(0, y - r) * w + x];
                }
            }
        }
    }
}
