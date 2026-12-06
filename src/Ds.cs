using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Copixy
{
    // =====================================================================
    //  Deformarium design system controls for the app's windows
    //  (Dialog-Header / Divider / Buttons from "Copixy UI" in Figma).
    //  Sizes are design px at 96 DPI; WinForms auto-scaling handles DPI.
    // =====================================================================

    static class Ds
    {
        public static Theme T { get { return Theme.Current; } }

        /// <summary>Design px → device px for the control's DPI.</summary>
        public static float K(Control c)
        {
            try { using (var g = c.CreateGraphics()) return g.DpiX / 96f; } catch { return 1f; }
        }

        /// <summary>Compact (Sm) dialogs and controls — the "Compact toolbars" setting. Md otherwise.</summary>
        public static bool Sm;
        /// <summary>Body / button text size: Md 13, Sm 12 (user's choice, one px below the Figma 14 / 13).</summary>
        public const float MdText = 13, SmText = 12;
        /// <summary>Md or Sm value, in design px.</summary>
        public static float Z(float md, float sm) { return Sm ? sm : md; }
        /// <summary>Corner radius of buttons and fields: 6 (Md) / 4 (Sm).</summary>
        public static float R { get { return Z(6, 4); } }

        public static Font Body(Control c) { return Res.GetFont("Lato", Z(MdText, SmText) * K(c), 400); }
        public static Font Label(Control c) { return Res.GetFont("Lato", Z(MdText, SmText) * K(c), 700); }
        public static Font Title(Control c) { return Res.GetFont("Lato", Z(18, 15) * K(c), 700); }   // Figma Headline/H6 18 (Md), Label/Label Lg 15 (Sm)

        /// <summary>Color of a translucent token over the dialog surface (for controls that need an opaque color).</summary>
        public static Color Over(Color top, Color bottom)
        {
            float a = top.A / 255f;
            return Color.FromArgb(255,
                (int)(top.R * a + bottom.R * (1 - a)),
                (int)(top.G * a + bottom.G * (1 - a)),
                (int)(top.B * a + bottom.B * (1 - a)));
        }

        public static void Text(Graphics g, string s, Font f, Color c, Rectangle r, StringAlignment h)
        {
            Theme.UiText(g, s, f, c, r, h, ellipsis: true);
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        /// <summary>Windows 11: rounded window corners and dark/light frame color.</summary>
        public static void RoundCorners(Form f)
        {
            try { int v = 2; DwmSetWindowAttribute(f.Handle, 33, ref v, 4); } catch { }
        }
    }

    /// <summary>Base for icon/text buttons: hover and pressed tracking.</summary>
    class DsControl : Control
    {
        protected bool hot, down;
        public string Tip;
        ToolTip tt;

        public DsControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Default;
        }

        protected override void OnCreateControl()
        {
            base.OnCreateControl();
            if (Tip != null) { tt = new ToolTip(); tt.SetToolTip(this, Tip); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
        protected override void Dispose(bool disposing) { if (disposing && tt != null) tt.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Button: Fill (primary), Outlined, Text — Size Md (32 px), Inter Bold 13.</summary>
    class DsButton : DsControl, IButtonControl
    {
        public enum Kind { Fill, Outlined, Text }
        public Kind Style;
        public string Glyph;
        public DialogResult DialogResult { get; set; }

        public DsButton(string text, Kind style)
        {
            Text = text; Style = style;
            Size = new Size(64, 32);
            TabStop = true;
        }

        public void NotifyDefault(bool value) { }
        public void PerformClick() { OnClick(EventArgs.Empty); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var t = Ds.T;
            float k = Ds.K(this);
            var r = new RectangleF(0, 0, Width, Height);
            Color fg;
            if (Style == Kind.Fill)
            {
                if (!Enabled) { Theme.Fill(g, r, Ds.R * k, t.Overlay2); fg = t.TextDisabled; }
                else
                {
                    Theme.Fill(g, r, Ds.R * k, down ? ControlPaint.Dark(t.Primary, 0.1f) : hot ? ControlPaint.Light(t.Primary, 0.15f) : t.Primary);
                    fg = t.OnPrimary;
                }
            }
            else
            {
                if (down) Theme.Fill(g, r, Ds.R * k, t.Overlay2);
                else if (hot) Theme.Fill(g, r, Ds.R * k, t.Overlay1);
                if (Style == Kind.Outlined) Theme.StrokeInside(g, r, Ds.R * k, t.BorderMinor2, Theme.Px(1, k));
                fg = t.TextMinor;
            }
            if (!Enabled) fg = t.TextDisabled;
            if (Focused && ShowFocusCues) Theme.StrokeInside(g, RectangleF.Inflate(r, -1, -1), Ds.R * k, Color.FromArgb(120, t.Primary), Theme.Px(1, k));
            var f = Ds.Label(this);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;   // measure as Theme.UiText draws
            float tw = g.MeasureString(Text, f, PointF.Empty, StringFormat.GenericTypographic).Width;
            // Figma Button: icon 20 (Md) / 16 (Sm), gap 8
            float gs = Ds.Z(20, 16) * k;
            // the glyph drawn at its own design size (20 = ".sm", 16 = ".xs"), never a scaled 24 — and on whole pixels
            string gn = Glyph == null ? null : Ds.Sm ? (Glyphs.Has(Glyph + ".xs") ? Glyph + ".xs" : Glyph) : (Glyphs.Has(Glyph + ".sm") ? Glyph + ".sm" : Glyph);
            float gw = Glyph != null ? gs + 8 * k : 0;
            float x = (float)Math.Round((Width - tw - gw) / 2f);
            if (Glyph != null) Glyphs.Draw(g, gn, new RectangleF(x, 0, gs, Height), gs, fg);
            Ds.Text(g, Text, f, fg, new Rectangle((int)(x + gw), 0, (int)tw + 4, Height), StringAlignment.Near);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (DialogResult != DialogResult.None) { var f = FindForm(); if (f != null) f.DialogResult = DialogResult; }
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) PerformClick(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    /// <summary>Icon button (Figma icon components: Idle / Hover / Pressed).</summary>
    class DsIconButton : DsControl
    {
        public string Glyph;
        public float GlyphSize = 20;
        public bool Subtle;

        public DsIconButton(string glyph) { Glyph = glyph; Size = new Size(28, 28); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var t = Ds.T;
            float k = Ds.K(this);
            var r = new RectangleF(0, 0, Width, Height);
            Color fg = Subtle ? t.IconSubtle : t.Icon;
            float rad = (Height >= 32 * k ? 6 : 4) * k;   // Md 32 → 6, Sm 28 → 4
            if (down) { Theme.Fill(g, r, rad, t.IconBgPressed); fg = t.IconPressed; }
            else if (hot) { Theme.Fill(g, r, rad, t.IconBgHover); fg = t.IconHover; }
            Glyphs.Draw(g, Glyph, r, GlyphSize * k, fg);
        }
    }

    /// <summary>Non-interactive glyph (e.g. the "×" between width and height).</summary>
    class DsGlyph : Control
    {
        readonly string glyph; readonly float size;
        public DsGlyph(string glyph, float size)
        {
            this.glyph = glyph; this.size = size;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size((int)size, (int)size);
        }
        protected override void OnPaint(PaintEventArgs e) { Glyphs.Draw(e.Graphics, glyph, ClientRectangle, size * Ds.K(this), Ds.T.TextPrimary); }
    }

    /// <summary>Text label, Body Md (Inter 13).</summary>
    class DsLabel : Control
    {
        public bool Secondary;
        public DsLabel(string text)
        {
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.Transparent;
            Size = new Size(120, 20);
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Ds.Text(e.Graphics, Text, Ds.Body(this), Secondary ? Ds.T.TextSecondary : Ds.T.TextPrimary, ClientRectangle, StringAlignment.Near);
        }
    }

    /// <summary>Text field (Figma "Text field", Size Primary): 32 px, radius 6, surface per "Text Field_Surface".</summary>
    class DsTextField : Control
    {
        readonly TextBox box;
        bool hot;
        public bool Numeric;
        /// <summary>Design px kept free on the right for a child control (spin buttons, chevron).</summary>
        public int RightInset;
        /// <summary>Opaque color under the field (a card, the dialog); the TextBox needs a solid BackColor.</summary>
        public Color? BaseColor;
        /// <summary>A read-only box that still looks like an ordinary field (hotkey recorder, wallet address).</summary>
        public bool LookEditable;
        /// <summary>Read-only that can still be clicked into and selected (wallet addresses): the Read Only surface never changes.</summary>
        public bool Selectable;
        public TextBox Box { get { return box; } }

        public DsTextField() : this(new TextBox()) { }

        public DsTextField(TextBox inner)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            box = inner;
            box.BorderStyle = BorderStyle.None;
            box.TextChanged += delegate { OnTextChanged(EventArgs.Empty); };
            box.KeyPress += (s, e) => { if (Numeric && !char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
            box.GotFocus += delegate { InvalidateRing(); };
            box.LostFocus += delegate { InvalidateRing(); };
            box.MouseEnter += delegate { hot = true; Invalidate(); };
            box.MouseLeave += delegate { hot = false; Invalidate(); };
            Controls.Add(box);
            Size = new Size(120, 32);
        }

        [Browsable(true)]
        public override string Text { get { return box.Text; } set { box.Text = value; } }

        public bool ReadOnly { get { return box.ReadOnly; } set { box.ReadOnly = value; box.TabStop = !value; Invalidate(); } }

        public void FocusInput() { box.Focus(); box.SelectAll(); }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (!ReadOnly || LookEditable || Selectable) box.Focus(); }

        protected Theme.FieldState State
        {
            get
            {
                if (!Enabled) return Theme.FieldState.Disabled;
                if (ReadOnly && !LookEditable) return Theme.FieldState.ReadOnly;
                if (box.Focused) return Theme.FieldState.Active;
                return hot ? Theme.FieldState.Hover : Theme.FieldState.Idle;
            }
        }

        /// <summary>Opaque version of the state's fill (the TextBox needs a solid BackColor).</summary>
        Color Bg { get { var t = Ds.T; return Ds.Over(t.FieldFill(State), BaseColor ?? t.SurfaceHigh); } }

        // The Active border is 2 px centred on the edge: its outer half lies outside this control,
        // so the parent paints the ring under us and we paint the inner half on top.
        Control ringHost;
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (ringHost != null) ringHost.Paint -= PaintRing;
            ringHost = Parent;
            if (ringHost != null) ringHost.Paint += PaintRing;
        }

        void PaintRing(object sender, PaintEventArgs e)
        {
            if (!Visible || State != Theme.FieldState.Active) return;
            float k = Ds.K(this);
            Theme.StrokeCenter(e.Graphics, Bounds, Ds.R * k, Ds.T.Primary, Theme.Px(2, k));
        }

        void InvalidateRing()
        {
            Invalidate();
            if (Parent != null) { var b = Bounds; b.Inflate(4, 4); Parent.Invalidate(b, false); }
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); InvalidateRing(); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            float k = Ds.K(this);
            box.Font = Ds.Body(this);
            int h = box.PreferredHeight;
            box.SetBounds((int)(8 * k), (Height - h) / 2, Width - (int)((16 + RightInset) * k), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var t = Ds.T;
            float k = Ds.K(this);
            var r = new RectangleF(0, 0, Width, Height);
            var bg = Bg;
            t.FieldSurface(g, r, Ds.R * k, k, State, bg);
            box.BackColor = bg;
            box.ForeColor = !Enabled ? t.TextDisabled : ReadOnly && !LookEditable && !Selectable ? t.TextSecondary : t.TextPrimary;
        }
    }

    /// <summary>
    /// Dialog shell: Dialog-Header (title Inter Medium 17 + close), divider, body, divider, buttons row.
    /// Surface/High background, radius 16 (Windows 11 rounds the window), Shadow/500.
    /// </summary>
    class DsDialog : Form
    {
        protected readonly Panel Body;
        readonly Panel footer;
        readonly DsIconButton closeBtn;
        readonly string title;
        int leftX = 16, rightX;
        // Figma dialog, Md / Sm: header 56 / 48 (padding 16 / 12, title Bold 17 / 15), body padding 16 / 12,
        // footer = divider + 16 / 12 + buttons 32 / 28 + 16 / 12, buttons 16 from the sides; background radius 16 / 12
        static int HeaderH { get { return (int)Ds.Z(56, 48); } }
        static int FooterH { get { return (int)Ds.Z(65, 53); } }
        public static int Pad { get { return (int)Ds.Z(16, 12); } }
        static int BtnH { get { return (int)Ds.Z(32, 28); } }
        readonly int designWidth;

        public DsDialog(string title, int width)
        {
            this.title = title;
            designWidth = width;
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font(Res.UiFamily, 8.25f);
            BackColor = Ds.T.SurfaceHigh;
            ClientSize = new Size(width, 400);
            rightX = width - 16;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            closeBtn = new DsIconButton("close") { Size = new Size(28, 28), GlyphSize = 20, Tip = L.T("Close (Esc)"), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            closeBtn.Location = new Point(width - 16 - 28, (HeaderH - 28) / 2);
            closeBtn.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(closeBtn);

            Body = new Panel { Location = new Point(0, HeaderH), Size = new Size(width, 300), BackColor = Color.Transparent };
            Controls.Add(Body);
            footer = new Panel { Size = new Size(width, FooterH), BackColor = Color.Transparent, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
            footer.Location = new Point(0, ClientSize.Height - FooterH);
            footer.Paint += (s, e) =>
            {
                int lw = Math.Max(1, (int)Math.Round(Ds.K(this)));
                using (var b = new SolidBrush(Ds.T.Divider2)) e.Graphics.FillRectangle(b, 0, 0, footer.Width, lw);
            };
            Controls.Add(footer);
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; /* CS_DROPSHADOW */ return cp; }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Ds.RoundCorners(this); }

        /// <summary>Body height in design px; the window grows to header + body + footer.</summary>
        protected void SetBodyHeight(int h)
        {
            float k = Body.Width / (float)designWidth;
            Body.Height = (int)Math.Round(h * k);
            ClientSize = new Size(ClientSize.Width, Body.Bottom + footer.Height);
            footer.Top = ClientSize.Height - footer.Height;
        }

        /// <summary>Footer buttons: the first "left" one goes to the left edge, the others are right-aligned with 8 px gaps.</summary>
        protected DsButton AddFooterButton(string text, DsButton.Kind kind, bool left)
        {
            var b = new DsButton(text, kind);
            using (var g = CreateGraphics())
            {
                float k = g.DpiX / 96f;
                int w = (int)Math.Ceiling(g.MeasureString(text, Res.GetFont("Lato", Ds.Z(Ds.MdText, Ds.SmText) * k, 700), PointF.Empty, StringFormat.GenericTypographic).Width / k) + 24;
                b.Size = new Size(w, BtnH);
            }
            int by = 1 + Pad;
            if (left) { b.Location = new Point(leftX, by); leftX += b.Width + 8; }
            else
            {
                foreach (Control c in footer.Controls) if (c.Tag as string == "right") c.Left -= b.Width + 8;
                b.Location = new Point(rightX - b.Width, by);
                b.Tag = "right";
            }
            footer.Controls.Add(b);
            return b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var t = Ds.T;
            float k = Ds.K(this);
            g.Clear(t.SurfaceHigh);
            Ds.Text(g, title, Ds.Title(this), t.TextPrimary, new Rectangle((int)(Pad * k), (int)(Pad * k), Width - (int)(60 * k), (int)(24 * k)), StringAlignment.Near);
            int lw = Math.Max(1, (int)Math.Round(k));
            using (var b = new SolidBrush(t.Divider1)) g.FillRectangle(b, 0, (int)(HeaderH * k) - lw, Width, lw);
            using (var p = new Pen(t.PanelBorder)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            // drag the window by its header
            if (e.Button == MouseButtons.Left && e.Y < HeaderH * Ds.K(this))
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
