using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Copixy
{
    // =====================================================================
    //  App windows kit (Figma "Settings UI": Settings, Help, About, Support).
    //  Fixed metrics, Sm controls: header 48, controls 28, Body 12, cards r8.
    //  Layout is done in device px: design px × K (no WinForms auto-scaling).
    // =====================================================================

    static class Dk
    {
        public static Font Font(Control c, float px, int weight) { return Res.GetFont("Lato", px * Ds.K(c), weight); }
        public static Font Body(Control c) { return Font(c, 12, 400); }      // Body/Body Sm
        public static Font Label(Control c) { return Font(c, 12, 700); }     // Label/Label Sm
        public static Font LabelMd(Control c) { return Font(c, 13, 700); }   // Label/Label Md
        public static Font LabelLg(Control c) { return Font(c, 15, 700); }   // Label/Label Lg 15 (card titles, names)
        public static Font H6(Control c) { return Font(c, 18, 700); }        // Headline/H6 18 (window title)
        public static Font H5(Control c) { return Font(c, 22, 700); }        // Headline/H5
        public static Font Link(Control c) { return Font(c, Ds.MdText, 400); } // Text Link Md (Body Md, one px below Figma)

        /// <summary>Opaque color of a card over the window surface.</summary>
        public static Color CardBase { get { var t = Ds.T; return Ds.Over(t.Card, t.SurfaceHigh); } }

        public static float Measure(Graphics g, string s, Font f)
        {
            var h = g.TextRenderingHint;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float w = g.MeasureString(s ?? "", f, PointF.Empty, StringFormat.GenericTypographic).Width;
            g.TextRenderingHint = h;
            return w;
        }

        public static int TextWidth(Control c, string s, Font f)
        {
            using (var g = c.CreateGraphics()) return (int)Math.Ceiling(Measure(g, s, f));
        }

        /// <summary>Word wrap to the width (line height is then set by the caller, like Figma's fixed line height).</summary>
        public static List<string> Wrap(Graphics g, string text, Font f, float width)
        {
            var lines = new List<string>();
            foreach (var para in (text ?? "").Split('\n'))
            {
                string line = "";
                foreach (var word in para.Split(' '))
                {
                    string t = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && Measure(g, t, f) > width) { lines.Add(line); line = word; }
                    else line = t;
                }
                lines.Add(line);
            }
            return lines;
        }

        public static int WrapCount(Control c, string text, Font f, float width)
        {
            using (var g = c.CreateGraphics()) return Wrap(g, text, f, width).Count;
        }

        /// <summary>Chevron 7 × 3.5, stroke 1.1 (Figma Chevron xSm), centred on (cx, cy).</summary>
        public static void Chevron(Graphics g, float cx, float cy, bool up, Color c, float k)
        {
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = 3.5f * k, h = 1.75f * k * (up ? -1 : 1);
            using (var p = new Pen(c, 1.1f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[] { new PointF(cx - w, cy - h), new PointF(cx, cy + h), new PointF(cx + w, cy - h) });
            g.SmoothingMode = sm;
        }

        /// <summary>Figma Info-Default 24: warning circle 18 with a white "i".</summary>
        public static void InfoIcon(Graphics g, float x, float y, float k)
        {
            var t = Ds.T;
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(t.WarnIcon)) g.FillEllipse(b, x + 2 * k, y + 2 * k, 20 * k, 20 * k);
            using (var p = new Pen(Color.White, 2 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(p, x + 12 * k, y + 11 * k, x + 12 * k, y + 17 * k);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x + 10.75f * k, y + 6.5f * k, 2.5f * k, 2.5f * k);
            g.SmoothingMode = sm;
        }

        /// <summary>Figma CheckBox Md (24): Unchecked — 18 r4 Overlay 3 + 1 px Border/Overlay 3; Checked — 18 r3 Primary + white check.</summary>
        public static void CheckBox(Graphics g, float x, float y, bool on, bool hot, bool enabled, float k)
        {
            var t = Ds.T;
            var r = new RectangleF(x + 3 * k, y + 3 * k, 18 * k, 18 * k);
            int a = enabled ? 255 : 110;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (on)
            {
                Color c = hot && enabled ? ControlPaint.Light(t.Primary, 0.15f) : t.Primary;
                Theme.Fill(g, r, 3 * k, Color.FromArgb(a, c));
                using (var p = new Pen(Color.FromArgb(a, Color.White), 2 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(p, new[] { new PointF(x + 7 * k, y + 12 * k), new PointF(x + 10.5f * k, y + 15.5f * k), new PointF(x + 17 * k, y + 8.5f * k) });
            }
            else
            {
                Theme.Fill(g, r, 4 * k, Fade(hot && enabled ? t.Overlay3 : t.Overlay2, a));
                Theme.StrokeInside(g, r, 4 * k, Fade(t.BorderNeutral3, a), Theme.Px(1, k));
            }
        }

        /// <summary>Figma Radio Md (24): Unselected — circle 20 Overlay 3 + border; Selected — Primary ring + dot 10.</summary>
        public static void Radio(Graphics g, float x, float y, bool on, bool hot, bool enabled, float k)
        {
            var t = Ds.T;
            int a = enabled ? 255 : 110;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (on)
            {
                Color c = Color.FromArgb(a, hot && enabled ? ControlPaint.Light(t.Primary, 0.15f) : t.Primary);
                using (var p = new Pen(c, 2 * k)) g.DrawEllipse(p, x + 3 * k, y + 3 * k, 18 * k, 18 * k);
                using (var b = new SolidBrush(c)) g.FillEllipse(b, x + 7 * k, y + 7 * k, 10 * k, 10 * k);
            }
            else
            {
                using (var b = new SolidBrush(Fade(hot && enabled ? t.Overlay3 : t.Overlay2, a))) g.FillEllipse(b, x + 2 * k, y + 2 * k, 20 * k, 20 * k);
                float w = Theme.Px(1, k);
                using (var p = new Pen(Fade(t.BorderNeutral3, a), w)) g.DrawEllipse(p, x + 2 * k + w / 2, y + 2 * k + w / 2, 20 * k - w, 20 * k - w);
            }
        }

        static Color Fade(Color c, int a) { return a >= 255 ? c : Color.FromArgb(c.A * a / 255, c); }

        /// <summary>Lines of text with a fixed line height (Figma: Body Sm 12 → 16).</summary>
        public static void Paragraph(Graphics g, List<string> lines, Font f, Color c, Rectangle r, int lineH, StringAlignment h)
        {
            for (int i = 0; i < lines.Count; i++)
                Theme.UiText(g, lines[i], f, c, new Rectangle(r.X, r.Y + i * lineH, r.Width, lineH), h);
        }
    }

    /// <summary>Card: Background/Neutral/Overlay 1, radius 8, optional title (Label Lg 14 Bold, Text/Secondary) at 12, 12.</summary>
    class DsCard : Panel
    {
        public string Title;
        public int TitleTop = 12;   // design px (Settings uses 4)
        public DsCard(string title)
        {
            Title = title;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float k = Ds.K(this);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.Fill(g, new RectangleF(0, 0, Width, Height), 8 * k, Ds.T.Card);
            if (!string.IsNullOrEmpty(Title))
                Theme.UiText(g, Title, Dk.LabelLg(this), Ds.T.TextSecondary, new Rectangle((int)(12 * k), (int)(TitleTop * k), Width - (int)(24 * k), (int)(24 * k)), StringAlignment.Near);
        }
    }

    /// <summary>Static text: one or more lines with a fixed line height.</summary>
    class DsText : Control
    {
        public float Px = 12;
        public int Weight = 400, LineH = 16;
        public Func<Theme, Color> Color = t => t.TextPrimary;
        public StringAlignment Align = StringAlignment.Near;
        public bool Wrap;

        public DsText(string text)
        {
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = System.Drawing.Color.Transparent;
        }

        public Font TextFont { get { return Dk.Font(this, Px, Weight); } }

        /// <summary>Number of lines at the current width.</summary>
        public int Lines { get { return Wrap ? Dk.WrapCount(this, Text, TextFont, Width) : 1; } }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float k = Ds.K(this);
            var f = TextFont;
            var lines = Wrap ? Dk.Wrap(g, Text, f, Width) : new List<string> { Text };
            int lh = (int)Math.Round(LineH * k);
            if (!Wrap) lh = Height;
            Dk.Paragraph(g, lines, f, Color(Ds.T), new Rectangle(0, 0, Width, lh), lh, Align);
        }
    }

    /// <summary>Check box with text (Figma "Checkbox Text": box 24, gap 4, Body Sm 12).</summary>
    class DsCheck : DsControl
    {
        bool on;
        public event EventHandler CheckedChanged;
        public DsCheck(string text, bool value) { Text = text; on = value; TabStop = true; }

        public bool Checked
        {
            get { return on; }
            set { if (on == value) return; on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }

        /// <summary>Width that fits the text (device px).</summary>
        public void FitWidth()
        {
            float k = Ds.K(this);
            Size = new Size((int)Math.Ceiling(28 * k) + Dk.TextWidth(this, Text, Dk.Body(this)) + 2, (int)Math.Round(24 * k));
        }

        /// <summary>
        /// Fits into <paramref name="maxW"/> device px: one line when the text fits, otherwise the text wraps
        /// (lines of 16, 4 from the top, the box stays at the top). Returns the height.
        /// </summary>
        public int FitTo(int maxW)
        {
            FitWidth();
            if (Width <= maxW) return Height;
            float k = Ds.K(this);
            int lines = Dk.WrapCount(this, Text, Dk.Body(this), maxW - (int)Math.Ceiling(28 * k));
            Size = new Size(maxW, Math.Max((int)Math.Round(24 * k), (int)Math.Round((16 * lines + 8) * k)));
            return Height;
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) { Checked = !Checked; Focus(); } }
        protected override bool IsInputKey(Keys k) { return k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space) Checked = !Checked; }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float k = Ds.K(this);
            bool multi = Height > (int)Math.Round(24 * k) + 1;
            float y = multi ? 0 : (Height - 24 * k) / 2f;
            Dk.CheckBox(g, 0, y, on, hot, Enabled, k);
            if (Focused && ShowFocusCues) Theme.StrokeOutside(g, new RectangleF(3 * k, y + 3 * k, 18 * k, 18 * k), 4 * k, Color.FromArgb(120, Ds.T.Primary), Theme.Px(1, k));
            Color tc = Enabled ? Ds.T.TextPrimary : Ds.T.TextDisabled;
            int tx = (int)(28 * k);
            if (!multi)
                Theme.UiText(g, Text, Dk.Body(this), tc, new Rectangle(tx, 0, Width - tx, Height), StringAlignment.Near);
            else
            {
                var f = Dk.Body(this);
                int lh = (int)Math.Round(16 * k);
                Dk.Paragraph(g, Dk.Wrap(g, Text, f, Width - tx), f, tc, new Rectangle(tx, (int)Math.Round(4 * k), Width - tx, lh), lh, StringAlignment.Near);
            }
        }
    }

    /// <summary>Radio button with text (Figma "Radio Text"). Radios with the same Group in one parent are exclusive.</summary>
    class DsRadio : DsControl
    {
        bool on;
        public string Group = "";
        public event EventHandler CheckedChanged;
        public DsRadio(string text, bool value) { Text = text; on = value; TabStop = true; }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                if (on && Parent != null)
                    foreach (Control c in Parent.Controls)
                    {
                        var r = c as DsRadio;
                        if (r != null && r != this && r.Group == Group) r.Checked = false;
                    }
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public void FitWidth()
        {
            float k = Ds.K(this);
            Size = new Size((int)Math.Ceiling(28 * k) + Dk.TextWidth(this, Text, Dk.Body(this)) + 2, (int)Math.Round(24 * k));
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) { Checked = true; Focus(); } }
        protected override bool IsInputKey(Keys k) { return k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space) Checked = true; }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float k = Ds.K(this);
            float y = (Height - 24 * k) / 2f;
            Dk.Radio(g, 0, y, on, hot, Enabled, k);
            if (Focused && ShowFocusCues)
                using (var p = new Pen(Color.FromArgb(120, Ds.T.Primary), Theme.Px(1, k))) g.DrawEllipse(p, 1 * k, y + 1 * k, 22 * k, 22 * k);
            Theme.UiText(g, Text, Dk.Body(this), Enabled ? Ds.T.TextPrimary : Ds.T.TextDisabled,
                new Rectangle((int)(28 * k), 0, Width - (int)(28 * k), Height), StringAlignment.Near);
        }
    }

    /// <summary>Text link (Figma "Text Link" Md): Text/Core/Primary, underlined on hover.</summary>
    class DsLink : DsControl
    {
        public DsLink(string text) { Text = text; TabStop = true; Cursor = Cursors.Hand; }

        public void FitWidth()
        {
            float k = Ds.K(this);
            Size = new Size(Dk.TextWidth(this, Text, Dk.Link(this)) + 2, (int)Math.Round(20 * k));
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float k = Ds.K(this);
            var f = Dk.Link(this);
            Color c = down ? ControlPaint.Dark(Ds.T.Link, 0.1f) : Ds.T.Link;
            Theme.UiText(g, Text, f, c, ClientRectangle, StringAlignment.Near);
            if (hot || (Focused && ShowFocusCues))
            {
                float px = f.Size;
                int y = (int)Math.Round(Height / 2f + px * 0.42f);
                int w = Math.Min(Width, (int)Math.Ceiling(Dk.Measure(g, Text, f)));
                using (var b = new SolidBrush(c)) g.FillRectangle(b, 0, y, w, Theme.Px(1, k));
            }
        }
    }

    /// <summary>1 px divider (Divider/Overlay 1); vertical when taller than wide.</summary>
    class DsDivider : Control
    {
        public DsDivider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(Ds.T.Divider1)) e.Graphics.FillRectangle(b, ClientRectangle);
        }
    }

    /// <summary>Warning: Info icon 24 + Text/Warning/Primary; Boxed — Background/Warning/Secondary, 1 px Border/Warning/Subtle, r8, padding 8 / 12.</summary>
    class DsNote : Control
    {
        public bool Boxed = true;
        public DsNote(string text)
        {
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        float TextW { get { float k = Ds.K(this); return Width - 44 * k - 12 * k; } }

        /// <summary>Height for the current width, in device px.</summary>
        public int FitHeight()
        {
            float k = Ds.K(this);
            int n = Dk.WrapCount(this, Text, Dk.Body(this), TextW);
            return (int)Math.Round((8 + Math.Max(24, n * 16) + 8) * k);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var t = Ds.T;
            float k = Ds.K(this);
            var r = new RectangleF(0, 0, Width, Height);
            if (Boxed)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.Fill(g, r, 8 * k, t.WarnBg);
                Theme.StrokeInside(g, r, 8 * k, t.WarnBorder, Theme.Px(1, k));
            }
            Dk.InfoIcon(g, 12 * k, 8 * k, k);
            var f = Dk.Body(this);
            var lines = Dk.Wrap(g, Text, f, TextW);
            int lh = (int)Math.Round(16 * k);
            int top = (int)Math.Round((lines.Count == 1 ? 12 : 8) * k);
            Dk.Paragraph(g, lines, f, t.WarnText, new Rectangle((int)(44 * k), top, (int)TextW, lh), lh, StringAlignment.Near);
        }
    }

    // ---------------------------------------------------------------------
    //  Drop-down list (Figma Text field + Chevron, list like the Mode menu)
    // ---------------------------------------------------------------------

    /// <summary>
    /// The list shown under a drop-down, styled like the toolbar menus (Figma "Mode menu - Sm"): Surface/High,
    /// radius 8, 1 px Border/Focus/Overlay 1 outside, Shadow/400; padding 4, rows 28, check xSm at 8, text at 32;
    /// scrolls past 10 rows. A per-pixel-alpha (layered) window, so the rounded corners and the soft shadow are real.
    /// </summary>
    class DsListView : Form
    {
        readonly IList<string> items;
        readonly int sel;
        readonly Action<int> pick;
        readonly Control anchor;
        readonly float k;
        readonly int margin;          // room for the shadow around the panel
        int hot = -1, top, panelW, panelH;
        bool chosen, closing;
        const int MaxRows = 10;
        public static DateTime LastClosed;
        public static Control LastAnchor;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct PT { public int X, Y; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct SZ { public int W, H; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 1)]
        struct BLEND { public byte Op, Flags, Alpha, Format; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref PT pptDst, ref SZ psize, IntPtr hdcSrc, ref PT pprSrc, int crKey, ref BLEND pblend, int dwFlags);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        DsListView(Control anchor, IList<string> items, int sel, Action<int> pick)
        {
            this.anchor = anchor; this.items = items; this.sel = sel; this.pick = pick;
            hot = sel;
            k = Ds.K(anchor);
            margin = (int)Math.Ceiling(24 * k);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            TopMost = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80;   // WS_EX_LAYERED | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        int RowH { get { return (int)Math.Round(28 * k); } }
        int Pad { get { return (int)Math.Round(4 * k); } }
        int VisibleRows { get { return Math.Min(MaxRows, items.Count); } }
        Rectangle PanelRect { get { return new Rectangle(margin, margin, panelW, panelH); } }

        int RowAt(Point p)
        {
            var pr = PanelRect;
            if (p.X < pr.Left || p.X >= pr.Right || p.Y < pr.Top + Pad || p.Y >= pr.Bottom - Pad) return -1;
            int i = top + (p.Y - pr.Top - Pad) / RowH;
            return i >= 0 && i < items.Count ? i : -1;
        }

        /// <summary>Opens the list under (or above) the anchor control.</summary>
        public static void Show(Control anchor, IList<string> items, int sel, Action<int> pick)
        {
            var v = new DsListView(anchor, items, sel, pick);
            float k = v.k;
            int w = anchor.Width;
            using (var g = anchor.CreateGraphics())
            {
                var f = Dk.Body(anchor);
                foreach (var s in items) w = Math.Max(w, (int)Math.Ceiling(Dk.Measure(g, s, f) + 52 * k));
            }
            v.panelW = Math.Min(w, (int)(420 * k));
            v.panelH = v.Pad * 2 + v.VisibleRows * v.RowH;
            if (sel >= 0) v.top = Math.Max(0, Math.Min(sel - v.VisibleRows / 2, items.Count - v.VisibleRows));
            var scr = Screen.FromControl(anchor).WorkingArea;
            var p = anchor.PointToScreen(new Point(0, anchor.Height + (int)(4 * k)));
            if (p.Y + v.panelH > scr.Bottom) p = anchor.PointToScreen(new Point(0, -(int)(4 * k) - v.panelH));
            p.X = Math.Max(scr.Left, Math.Min(scr.Right - v.panelW, p.X));
            v.Bounds = new Rectangle(p.X - v.margin, p.Y - v.margin, v.panelW + v.margin * 2, v.panelH + v.margin * 2);
            var owner = anchor.FindForm();
            if (owner != null) v.Owner = owner;
            v.Show();
            v.Render();
            v.Activate();
        }

        /// <summary>Paints the whole window (shadow, panel, rows) into a 32-bit bitmap and hands it to the layered window.</summary>
        void Render()
        {
            if (IsDisposed || !IsHandleCreated) return;
            using (var bmp = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    PaintList(g);
                }
                IntPtr screenDc = GetDC(IntPtr.Zero), memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(memDc, hBmp);
                var size = new SZ { W = Width, H = Height };
                var src = new PT();
                var dst = new PT { X = Left, Y = Top };
                var blend = new BLEND { Op = 0, Flags = 0, Alpha = 255, Format = 1 };   // AC_SRC_OVER, AC_SRC_ALPHA
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);   // ULW_ALPHA
                SelectObject(memDc, old);
                DeleteObject(hBmp);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        void PaintList(Graphics g)
        {
            var t = Ds.T;
            var pr = PanelRect;
            t.Panel(g, pr, 8 * k, k, 4);   // Shadow/400, Surface/High, 1 px Border/Focus/Overlay 1 outside, radius 8
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var f = Dk.Body(anchor);
            for (int i = 0; i < VisibleRows; i++)
            {
                int idx = top + i;
                var r = new Rectangle(pr.X + Pad, pr.Y + Pad + i * RowH, pr.Width - Pad * 2, RowH);
                if (idx == hot) Theme.Fill(g, r, 4 * k, t.IconBgHover);
                if (idx == sel) Glyphs.Draw(g, "check.xs", new RectangleF(r.X + 8 * k, r.Y, 16 * k, r.Height), 16 * k, t.Icon);
                Theme.UiText(g, items[idx], f, t.TextPrimary, new Rectangle(r.X + (int)(32 * k), r.Y, r.Width - (int)(44 * k), r.Height), StringAlignment.Near, ellipsis: true);
            }
            if (items.Count > VisibleRows)
            {
                float trackH = pr.Height - 8 * k, kh = Math.Max(20 * k, trackH * VisibleRows / items.Count);
                float ky = pr.Y + 4 * k + (trackH - kh) * top / (items.Count - VisibleRows);
                Theme.Fill(g, new RectangleF(pr.Right - 6 * k, ky, 4 * k, kh), 2 * k, t.ScrollKnob);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = RowAt(e.Location);
            if (h != hot && h >= 0) { hot = h; Render(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int i = RowAt(e.Location);
            if (i >= 0) Choose(i);
            else if (!PanelRect.Contains(e.Location)) CloseList();   // click on the shadow
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int nt = Math.Max(0, Math.Min(items.Count - VisibleRows, top - Math.Sign(e.Delta) * 3));
            if (nt != top) { top = nt; Render(); }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Down:
                case Keys.Up:
                    hot = Math.Max(0, Math.Min(items.Count - 1, (hot < 0 ? sel : hot) + (keyData == Keys.Down ? 1 : -1)));
                    if (hot < top) top = hot;
                    if (hot >= top + VisibleRows) top = hot - VisibleRows + 1;
                    Render();
                    return true;
                case Keys.Enter:
                case Keys.Space:
                    if (hot >= 0) Choose(hot);
                    return true;
                case Keys.Escape:
                case Keys.Tab:
                    CloseList();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); CloseList(); }

        void Choose(int i)
        {
            if (chosen) return;
            chosen = true;
            CloseList();
            pick(i);
        }

        void CloseList()
        {
            if (closing || IsDisposed) return;
            closing = true;
            LastClosed = DateTime.Now;
            LastAnchor = anchor;
            var a = anchor as DsDropdown; if (a != null) a.Open = false;
            var c = anchor as DsCombo; if (c != null) c.Open = false;
            if (!anchor.IsDisposed) anchor.Invalidate();
            var owner = Owner;
            BeginInvoke((MethodInvoker)delegate { Close(); Dispose(); if (owner != null && !owner.IsDisposed && owner.Visible) owner.Activate(); });
        }

        /// <summary>True right after the list of this anchor was closed by a click (so the same click doesn't reopen it).</summary>
        public static bool JustClosed(Control anchor)
        {
            return LastAnchor == anchor && (DateTime.Now - LastClosed).TotalMilliseconds < 250;
        }
    }

    /// <summary>Drop-down (Figma Text field Sm with Chevron-Down xSm): 28 high, r4, text at 8, chevron 16 at the right.</summary>
    class DsDropdown : DsControl
    {
        public readonly List<string> Items = new List<string>();
        int sel = -1;
        public bool Open;
        public event EventHandler SelectedIndexChanged;

        public DsDropdown() { TabStop = true; }

        public int SelectedIndex
        {
            get { return sel; }
            set
            {
                value = Items.Count == 0 ? -1 : Math.Max(0, Math.Min(Items.Count - 1, value));
                if (sel == value) return;
                sel = value; Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public string SelectedItem { get { return sel >= 0 && sel < Items.Count ? Items[sel] : null; } }

        void ShowList()
        {
            if (!Enabled || Items.Count == 0 || DsListView.JustClosed(this)) return;
            Open = true; Invalidate();
            DsListView.Show(this, Items, sel, i => SelectedIndex = i);
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Focus(); ShowList(); } }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.Space || k == Keys.Enter || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Up) SelectedIndex = sel - 1;
            else if (e.KeyCode == Keys.Down && !e.Alt) SelectedIndex = sel + 1;
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.F4 || (e.KeyCode == Keys.Down && e.Alt)) ShowList();
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var t = Ds.T;
            float k = Ds.K(this);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var st = !Enabled ? Theme.FieldState.Disabled : Open ? Theme.FieldState.Active : hot ? Theme.FieldState.Hover : Theme.FieldState.Idle;
            var r = new RectangleF(0, 0, Width, Height);
            if (st == Theme.FieldState.Active) { t.FieldSurface(g, r, 4 * k, k, Theme.FieldState.Idle); Theme.StrokeInside(g, r, 4 * k, t.Primary, Theme.Px(1, k)); }
            else t.FieldSurface(g, r, 4 * k, k, st);
            if (Focused && ShowFocusCues && !Open) Theme.StrokeInside(g, r, 4 * k, Color.FromArgb(140, t.Primary), Theme.Px(1, k));
            Theme.UiText(g, SelectedItem, Dk.Body(this), Enabled ? t.TextPrimary : t.TextDisabled,
                new Rectangle((int)(8 * k), 0, Width - (int)(40 * k), Height), StringAlignment.Near, ellipsis: true);
            Dk.Chevron(g, Width - 16 * k, Height / 2f, false, Enabled ? t.TextSecondary : t.TextDisabled, k);
        }
    }

    /// <summary>Numeric field with up / down spin buttons (Figma Spin Button 28 × 24 inside a Text field Sm).</summary>
    class DsSpin : DsTextField
    {
        public int Min = 0, Max = 100, Step = 1;
        public event EventHandler ValueChanged;
        readonly SpinButtons spin;
        int last;

        public DsSpin(int min, int max, int value)
        {
            Min = min; Max = max; Numeric = true; RightInset = 26;
            spin = new SpinButtons(this);
            Controls.Add(spin);
            Text = value.ToString();
            last = Value;
            Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Up) { Value = Value + Step; e.Handled = true; }
                else if (e.KeyCode == Keys.Down) { Value = Value - Step; e.Handled = true; }
            };
            Box.Leave += delegate { Value = Value; Text = Value.ToString(); };
            Box.TextChanged += delegate { int v = Value; if (v != last) { last = v; if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); } };
        }

        public int Value
        {
            get { int v; if (!int.TryParse(Text, out v)) v = last; return Math.Max(Min, Math.Min(Max, v)); }
            set { int v = Math.Max(Min, Math.Min(Max, value)); if (Text != v.ToString()) { Text = v.ToString(); Box.SelectionStart = Text.Length; } }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (spin == null) return;   // base constructor lays out before the spin buttons exist
            float k = Ds.K(this);
            spin.SetBounds(Width - (int)(28 * k), (Height - (int)(24 * k)) / 2, (int)(28 * k), (int)(24 * k));
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); spin.Invalidate(); }

        class SpinButtons : DsControl
        {
            readonly DsSpin owner;
            int part;   // -1 none, 0 up, 1 down
            readonly Timer repeat = new Timer { Interval = 400 };

            public SpinButtons(DsSpin owner)
            {
                this.owner = owner;
                repeat.Tick += delegate { repeat.Interval = 60; Bump(); };
            }

            void Bump() { owner.Value = owner.Value + (part == 0 ? owner.Step : -owner.Step); }

            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int p = e.Y < Height / 2 ? 0 : 1; if (p != part && !down) { part = p; Invalidate(); } }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); part = -1; repeat.Stop(); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left || !owner.Enabled) return;
                part = e.Y < Height / 2 ? 0 : 1;
                Bump();
                repeat.Interval = 400; repeat.Start();
            }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); repeat.Stop(); }
            protected override void Dispose(bool disposing) { if (disposing) repeat.Dispose(); base.Dispose(disposing); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var t = Ds.T;
                float k = Ds.K(this);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (hot && part >= 0 && owner.Enabled)
                    Theme.Fill(g, new RectangleF(2 * k, part == 0 ? 0 : Height / 2f, Width - 4 * k, Height / 2f), 2 * k, down ? t.IconBgPressed : t.IconBgHover);
                Color c = owner.Enabled ? t.TextPrimary : t.TextDisabled;
                Dk.Chevron(g, Width / 2f, Height / 4f + 0.5f * k, true, c, k);
                Dk.Chevron(g, Width / 2f, Height * 3 / 4f - 0.5f * k, false, c, k);
            }
        }
    }

    /// <summary>Editable numeric field with a chevron that opens preset values (Nudge amount).</summary>
    class DsCombo : DsTextField
    {
        public readonly List<string> Items = new List<string>();
        public bool Open;
        readonly Chev chev;

        public DsCombo()
        {
            Numeric = true; RightInset = 20;
            chev = new Chev(this);
            Controls.Add(chev);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (chev == null) return;
            float k = Ds.K(this);
            chev.SetBounds(Width - (int)(28 * k), 0, (int)(28 * k), Height);
        }

        void ShowList()
        {
            if (DsListView.JustClosed(this)) return;
            int sel = Items.IndexOf(Text);
            Open = true;
            DsListView.Show(this, Items, sel, i => { Text = Items[i]; Box.SelectionStart = Text.Length; Open = false; });
        }

        class Chev : DsControl
        {
            readonly DsCombo owner;
            public Chev(DsCombo o) { owner = o; Cursor = Cursors.Default; }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left && owner.Enabled) owner.ShowList(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                float k = Ds.K(this);
                Dk.Chevron(e.Graphics, Width - 16 * k, Height / 2f, false, owner.Enabled ? Ds.T.TextSecondary : Ds.T.TextDisabled, k);
            }
        }
    }

    // ---------------------------------------------------------------------
    //  Scrolling (Figma Knob-Vertical: 8 px wide, knob 4 px, Border/Neutral/Subtler)
    // ---------------------------------------------------------------------

    class DbPanel : Panel
    {
        public DbPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Ds.T.SurfaceHigh); base.OnPaint(e); }
    }

    class DsScroll : Control
    {
        public readonly DbPanel Content = new DbPanel();
        readonly Bar bar;
        int offset;

        public DsScroll()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Controls.Add(Content);
            bar = new Bar(this);
            Controls.Add(bar);
            bar.BringToFront();
        }

        public int Max { get { return Math.Max(0, Content.Height - Height); } }

        public int Offset
        {
            get { return offset; }
            set
            {
                int v = Math.Max(0, Math.Min(Max, value));
                if (v == offset && Content.Top == -v) return;
                offset = v;
                Content.Top = -v;
                bar.Invalidate();
            }
        }

        public void SetContentHeight(int h)
        {
            Content.SetBounds(0, -offset, Content.Width, h);
            LayoutBar();
        }

        void LayoutBar()
        {
            float k = Ds.K(this);
            Content.Width = Width - (int)(10 * k);   // the bar gets its own strip: no overlapping siblings
            bar.SetBounds(Width - (int)(10 * k), (int)(4 * k), (int)(8 * k), Math.Max(1, Height - (int)(8 * k)));
            Offset = offset;
            bar.Visible = Content.Height > Height;
            bar.BringToFront();
            bar.Invalidate();
        }

        public void ScrollBy(int d) { Offset = offset + d; }

        /// <summary>Scrolls so the control (anywhere inside Content) is visible.</summary>
        public void EnsureVisible(Control c)
        {
            if (c == null || !Content.Contains(c)) return;
            var r = Content.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
            int pad = (int)(12 * Ds.K(this));
            if (r.Top - pad < offset) Offset = r.Top - pad;
            else if (r.Bottom + pad > offset + Height) Offset = r.Bottom + pad - Height;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutBar();
        }

        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Ds.T.SurfaceHigh); }

        class Bar : Control
        {
            readonly DsScroll s;
            bool hot, drag;
            int dragY, dragOffset;

            public Bar(DsScroll s)
            {
                this.s = s;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);
                BackColor = Color.Transparent;
            }

            RectangleF Knob
            {
                get
                {
                    float k = Ds.K(this);
                    float ch = Math.Max(1, s.Content.Height), view = s.Height;
                    float kh = Math.Max(24 * k, Height * view / ch);
                    float ky = s.Max == 0 ? 0 : (Height - kh) * s.Offset / s.Max;
                    // Figma Scroll-Vertical: Idle 4 px at 2; Hover / Pressed 6 px at 1
                    return hot || drag ? new RectangleF(1 * k, ky, 6 * k, kh) : new RectangleF(2 * k, ky, 4 * k, kh);
                }
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                var kr = Knob;
                if (e.Y >= kr.Top && e.Y <= kr.Bottom) { drag = true; dragY = e.Y; dragOffset = s.Offset; Capture = true; Invalidate(); }
                else s.ScrollBy(e.Y < kr.Top ? -s.Height + 40 : s.Height - 40);   // page up / down
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (!drag) return;
                var kr = Knob;
                float free = Height - kr.Height;
                if (free > 0) s.Offset = dragOffset + (int)((e.Y - dragY) * s.Max / free);
            }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = false; Capture = false; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (s.Max <= 0) return;
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var kr = Knob;
                var t = Ds.T;
                Theme.Fill(g, kr, kr.Width / 2f, drag ? t.ScrollKnobPressed : hot ? t.ScrollKnobHover : t.ScrollKnob);
            }
        }
    }

    // ---------------------------------------------------------------------
    //  Window shell (Figma Dialog-Header Sm + Content + Buttons)
    // ---------------------------------------------------------------------

    /// <summary>
    /// App window: header 48 (Copixy icon 32 at 16, title H6 16 Bold at 60, close Sm 28), divider,
    /// optional fixed band, body (scrolling or not), divider, footer 52 (padding 12, controls 28, 16 from the sides).
    /// </summary>
    class DsWindow : Form, IMessageFilter
    {
        protected readonly float k;
        protected int W;                         // design width (SetDesignWidth can widen it)
        protected readonly Control BodyHost;     // DsScroll or a plain panel
        protected readonly Panel Body;           // where the content goes
        protected readonly DsScroll Scroller;      // null for non-scrolling windows
        protected readonly Panel Footer;
        protected int BandH;                     // fixed band under the header (design px), painted by PaintBand
        readonly DsIconButton closeBtn;
        readonly bool oldSm;
        int leftX = 16, rightX;
        const int HeaderH = 48, FooterH = 53;

        protected int P(float design) { return (int)Math.Round(design * k); }

        public DsWindow(string title, int width, bool scroll)
        {
            oldSm = Ds.Sm;
            Ds.Sm = true;   // these windows use the Sm controls (28 px, Body 12), whatever the toolbar size
            Text = title;
            W = width;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font(Res.UiFamily, 8.25f);
            BackColor = Ds.T.SurfaceHigh;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            try { Icon = Res.AppIcon(32); } catch { }
            using (var g = CreateGraphics()) k = g.DpiX / 96f;
            rightX = width - 16;
            ClientSize = new Size(P(width), P(HeaderH + 200 + FooterH));

            closeBtn = new DsIconButton("close.sm") { GlyphSize = 20, Tip = L.T("Close (Esc)") };
            closeBtn.SetBounds(P(width - 16 - 28), P(10), P(28), P(28));
            closeBtn.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(closeBtn);

            if (scroll)
            {
                Scroller = new DsScroll();
                BodyHost = Scroller;
                Body = Scroller.Content;
            }
            else
            {
                Body = new DbPanel();
                BodyHost = Body;
            }
            Controls.Add(BodyHost);

            Footer = new DbPanel();
            Footer.Paint += (s, e) => { using (var b = new SolidBrush(Ds.T.Divider1)) e.Graphics.FillRectangle(b, 0, 0, Footer.Width, Theme.Px(1, k)); };
            Controls.Add(Footer);
        }

        /// <summary>Sets the body height (design px); a scrolling body gets contentH and shows at most viewH.</summary>
        protected void SetBody(int contentH, int viewH)
        {
            if (Scroller == null) viewH = contentH;
            int top = P(HeaderH + BandH);
            ClientSize = new Size(P(W), top + P(viewH) + P(FooterH));
            BodyHost.SetBounds(0, top, P(W), P(viewH));
            if (Scroller != null) Scroller.SetContentHeight(P(contentH));
            else Body.Height = P(viewH);
            Footer.SetBounds(0, ClientSize.Height - P(FooterH), P(W), P(FooterH));
        }

        /// <summary>
        /// Changes the design width (the window grows for long translations): moves the close button and the
        /// right-aligned footer buttons. Call before <see cref="SetBody"/>.
        /// </summary>
        protected void SetDesignWidth(int w)
        {
            if (w == W) return;
            int dd = P(w) - P(W);
            W = w;
            rightX = w - 16;
            closeBtn.SetBounds(P(w - 16 - 28), P(10), P(28), P(28));
            foreach (Control c in Footer.Controls) if (c.Tag as string == "right") c.Left += dd;
            ClientSize = new Size(P(w), ClientSize.Height);
        }

        /// <summary>Narrowest design width that fits the footer: links, at least 24 between the groups, buttons.</summary>
        protected int FooterMinWidth()
        {
            int links = 0, btnLeft = int.MaxValue, btnRight = 0;
            foreach (Control c in Footer.Controls)
            {
                if (c.Tag as string == "right") { btnLeft = Math.Min(btnLeft, c.Left); btnRight = Math.Max(btnRight, c.Right); }
                else links = Math.Max(links, c.Right);
            }
            int buttons = btnRight > 0 ? btnRight - btnLeft : 0;
            return (int)Math.Ceiling((links + buttons) / k) + (links > 0 ? 24 + 16 : 32);
        }

        /// <summary>Largest body view (design px) that keeps the window on the screen.</summary>
        protected int MaxView(int wanted)
        {
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int avail = (int)(wa.Height / k) - HeaderH - BandH - FooterH - 48;
            return Math.Max(200, Math.Min(wanted, avail));
        }

        protected DsButton AddButton(string text, DsButton.Kind kind, int minW = 64)
        {
            var b = new DsButton(text, kind);
            int w = Math.Max(minW, (int)Math.Ceiling(Dk.TextWidth(this, text, Dk.Label(this)) / k) + 24);
            foreach (Control c in Footer.Controls) if (c.Tag as string == "right") c.Left -= P(w + 8);
            b.SetBounds(P(rightX - w), P(13), P(w), P(28));
            b.Tag = "right";
            Footer.Controls.Add(b);
            return b;
        }

        protected DsLink AddFooterLink(string text, EventHandler click)
        {
            var l = new DsLink(text);
            Footer.Controls.Add(l);
            l.FitWidth();
            l.Location = new Point(P(leftX), P(17));
            leftX += (int)Math.Ceiling(l.Width / k) + 24;
            l.Click += click;
            return l;
        }

        // ---- helpers for building the body (design px, relative to the parent) ----

        protected T Put<T>(Control parent, T c, float x, float y, float w, float h) where T : Control
        {
            parent.Controls.Add(c);
            c.SetBounds(P(x), P(y), P(w), P(h));
            return c;
        }

        protected DsText Label(Control parent, string text, float x, float y, float w, float h = 16, Func<Theme, Color> color = null)
        {
            var t = new DsText(text);
            if (color != null) t.Color = color;
            return Put(parent, t, x, y, w, h);
        }

        protected DsText Paragraph(Control parent, string text, float x, float y, float w, Func<Theme, Color> color = null)
        {
            var t = new DsText(text) { Wrap = true };
            if (color != null) t.Color = color;
            Put(parent, t, x, y, w, 16);
            t.Height = P(16) * t.Lines;
            return t;
        }

        protected DsCheck Check(Control parent, string text, bool value, float x, float y)
        {
            var c = new DsCheck(text, value);
            parent.Controls.Add(c);
            c.Location = new Point(P(x), P(y));
            c.FitWidth();
            return c;
        }

        protected DsTextField Field(Control parent, float x, float y, float w, string text = "", TextBox inner = null)
        {
            var f = inner == null ? new DsTextField() : new DsTextField(inner);
            f.Text = text;
            f.BaseColor = Dk.CardBase;
            return Put(parent, f, x, y, w, 28);
        }

        protected DsDropdown Dropdown(Control parent, float x, float y, float w, IEnumerable<string> items, int sel)
        {
            var d = new DsDropdown();
            d.Items.AddRange(items);
            d.SelectedIndex = sel;
            return Put(parent, d, x, y, w, 28);
        }

        // ---- window behaviour ----

        protected virtual void PaintBand(Graphics g) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var t = Ds.T;
            g.Clear(t.SurfaceHigh);
            var icon = Res.Scaled(t.Dark ? "dlg-icon-dark" : "dlg-icon", P(32));
            if (icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(icon, new Rectangle(P(16), P(8), P(32), P(32)));
                g.PixelOffsetMode = PixelOffsetMode.Default;
            }
            Theme.UiText(g, Text, Dk.H6(this), t.TextPrimary, new Rectangle(P(60), P(12), P(W - 60 - 60), P(24)), StringAlignment.Near, ellipsis: true);
            int lw = Theme.Px(1, k) > 0 ? (int)Theme.Px(1, k) : 1;
            using (var b = new SolidBrush(t.Divider1)) g.FillRectangle(b, 0, P(HeaderH) - lw, Width, lw);
            if (BandH > 0) PaintBand(g);
            using (var p = new Pen(t.PanelBorder)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; /* CS_DROPSHADOW */ return cp; }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Ds.RoundCorners(this); }

        protected override void OnLoad(EventArgs e)
        {
            // over a TopMost owner (Settings opened from the capture toolbar) a normal window would open
            // behind it: invisible, while the owner is already disabled — clicks only beep
            if (Owner != null && Owner.TopMost) TopMost = true;
            base.OnLoad(e);
            Application.AddMessageFilter(this);
            if (Scroller != null) { HookFocus(Body); Scroller.SetContentHeight(Body.Height); }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
        }

        void HookFocus(Control c)
        {
            foreach (Control ch in c.Controls)
            {
                var cc = ch;
                cc.GotFocus += delegate { Scroller.EnsureVisible(cc is TextBox && cc.Parent != null ? cc.Parent : cc); };
                HookFocus(ch);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Application.RemoveMessageFilter(this);
            Ds.Sm = oldSm;
            base.OnFormClosed(e);
        }

        /// <summary>The mouse wheel scrolls the body wherever the cursor is over it (values never change by accident).</summary>
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x020A || Scroller == null || !Visible) return false;
            var c = Control.FromChildHandle(m.HWnd);
            if (c == null || c.FindForm() != this) return false;
            var pos = Cursor.Position;
            if (!Scroller.RectangleToScreen(Scroller.ClientRectangle).Contains(pos)) return false;
            int delta = (short)((long)m.WParam >> 16);
            Scroller.ScrollBy(-delta * P(48) / 120);
            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y < P(HeaderH))
            {
                Ds.ReleaseCapture();
                Ds.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            }
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
            return base.ProcessDialogKey(keyData);
        }
    }
}
