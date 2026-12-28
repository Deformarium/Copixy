using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Copixy
{
    /// <summary>Full-screen capture window: frozen image of all monitors, selection frame, toolbar, drawing.</summary>
    partial class CaptureForm : Form
    {
        // ---- external dependencies ----
        readonly Settings S;
        readonly Action<IWin32Window> openSettings;
        readonly Action<string> onSaved;

        // ---- image ----
        Bitmap shot, dim;
        readonly Rectangle vs;               // virtual screen (screen coordinates)

        // ---- selection ----
        Rectangle sel;
        bool hasSel;
        Rectangle lastOverlay;

        enum DragMode { None, Create, Move, Resize, Draw, MoveStamp, Handle }   // MoveStamp: any object; Handle: resize, rotate, anchor point
        DragMode drag = DragMode.None;
        int handle = -1;
        Point dragStart, lastMouse;
        Rectangle selStart;

        // ---- drawing ----
        Tool tool = Tool.None;      // None = Move; the first one comes from Settings.StartTool
        readonly List<Shape> shapes = new List<Shape>();
        Shape cur;
        TextShape editing;
        Bitmap canvas;                       // screenshot + all applied shapes (created on the first shape)
        Shape hoverObj, dragObj;
        PointF objStart;
        bool dragMoved;
        bool clickOnly;                      // the press dropped the selection: a mere click draws nothing
        bool editingNew;
        TextShape editOrig;                  // the text before editing, and the list it was in
        Shape[] editBefore;
        Bitmap Canvas { get { return canvas ?? shot; } }
        bool caretOn = true;
        readonly Timer caretTimer = new Timer { Interval = 530 };

        // ---- toolbar ----
        float scale = 1f;
        /// <summary>Compact toolbars: Figma "Size=Sm" components (28 px buttons, 20 px icons), no scaling.</summary>
        bool compact;
        Rectangle tbMain, tbProp;
        bool tbAbove, tbInside, propOpen;
        int rowH;

        enum Kind { Icon, ToolMain, SmallIcon, Field, Times, Chevron, Swatch, Value, Mode, Sep, TextButton, CursorSize }

        class Item
        {
            public string Id, Icon, Tip, Text, Group;
            public Kind Kind;
            public int Row;
            public Rectangle R;
            public Color Swatch;
            public float Gap;       // design px before the item
            public int GapPx;
            public bool Toggle;     // has a Selected state (tools, options) instead of Pressed
        }

        Item pressedItem;

        readonly List<Item> items = new List<Item>();
        Item hover;
        readonly Timer tipTimer = new Timer { Interval = 450 };
        bool tipShow;
        Rectangle tipRect;

        // ---- tools menu (chevron) ----
        bool spaceHeld;           // Space held: temporary frame-move mode
        Point spaceLast;
        Tool lastDrawTool = Tool.Line;
        bool toolsPress;                   // tools button pressed and not yet released
        readonly Timer longPress = new Timer { Interval = 420 };

        struct MenuEntry { public Tool T; public string Icon, Name, Key; }
        static readonly MenuEntry[] DrawTools =
        {
            new MenuEntry { T = Tool.Line,    Icon = "line",      Name = "Line",      Key = "L" },
            new MenuEntry { T = Tool.Polyline, Icon = "polyline", Name = "Polyline",  Key = "N" },
            new MenuEntry { T = Tool.Pencil,  Icon = "pencil",    Name = "Pencil",    Key = "P" },
            new MenuEntry { T = Tool.Rect,    Icon = "square",    Name = "Rectangle", Key = "R" },
            new MenuEntry { T = Tool.Ellipse, Icon = "circle",    Name = "Ellipse",   Key = "O" },
            new MenuEntry { T = Tool.Text,    Icon = "type",      Name = "Text",      Key = "T" },
            new MenuEntry { T = Tool.Cursor,  Icon = "cursor", Name = "Cursor",    Key = "C" },
            new MenuEntry { T = Tool.Hand,    Icon = "hand", Name = "Hand", Key = "H" },
        };

        static int DrawToolIndex(Tool t)
        {
            for (int i = 0; i < DrawTools.Length; i++) if (DrawTools[i].T == t) return i;
            return -1;
        }

        static MenuEntry EntryOf(Tool t) { return DrawTools[DrawToolIndex(t)]; }

        /// <summary>Drawing tools hidden under the chevron (Settings → Tools), in the user's order.</summary>
        /// <summary>
        /// A tool picked from the chevron menu (or by its key) takes the place of the last visible tool, next to the
        /// chevron, until another menu tool is picked or the replaced tool is chosen again.
        /// </summary>
        Tool slotTool = Tool.None;

        /// <summary>Tools on the toolbar: the visible ones (Settings → Tools), the last one replaced by slotTool.</summary>
        List<Tool> BarTools()
        {
            var bar = S.OrderedTools().FindAll(S.IsToolShown);
            if (slotTool != Tool.None && !bar.Contains(slotTool) && bar.Count > 0) bar[bar.Count - 1] = slotTool;
            return bar;
        }

        /// <summary>Drawing tools in the chevron menu: all the others, in the user's order.</summary>
        List<Tool> HiddenTools() { var bar = BarTools(); return S.OrderedTools().FindAll(t => !bar.Contains(t)); }

        /// <summary>The tool the tools button shows and picks on click: the current or last used hidden tool.</summary>
        Tool ToolsButtonTool()
        {
            var hidden = HiddenTools();
            if (hidden.Contains(tool)) return tool;
            if (hidden.Contains(lastDrawTool)) return lastDrawTool;
            return hidden.Count > 0 ? hidden[0] : Tool.Line;
        }

        string focusField;        // "w" | "h" | "x" | "y" | null
        string fieldText = "";
        bool fieldFresh;

        // ---- magnifier (hold Z) ----
        bool zoomKey;            // Z is held
        bool zoomSticky;         // turned on by the toolbar button; right-click exits
        bool cursorHidden;
        bool ZoomActive { get { return zoomKey || zoomSticky; } }
        /// <summary>The magnifier is visible when enabled and the mouse is not over the toolbar/menu (a normal cursor is needed there).</summary>
        bool LoupeVisible
        {
            get { return ZoomActive && !OnToolbar(lastMouse) && !(popup != null && popup.R.Contains(lastMouse)); }
        }
        int LoupeD { get { return Math.Max(S.ZoomSize, Sc(S.ZoomSize)) / 2 * 2; } }

        // ---- precision cursor (Settings: on / off) ----
        // While an area is being selected: dashed guides through the cursor and a 100×100 ×10 Precision Area
        // next to it, with the hex color under the cursor (X copies it). With an area: the Precision Area only
        // over the frame edges and handles (and while resizing).
        // The magnifier wins on screen: while it is on (button or held Z) the precision cursor is hidden.
        const int PrecZoom = 10;
        DateTime precCopiedUntil;
        string precCopiedHex;
        Timer precTimer;

        bool GuidesVisible
        {
            get { return S.Precision && !ZoomActive && shot != null && (!hasSel || drag == DragMode.Create) && editing == null; }
        }

        bool PrecisionVisible
        {
            get
            {
                if (!S.Precision || ZoomActive || shot == null || popup != null || focusField != null || editing != null) return false;
                if (!hasSel || drag == DragMode.Create || drag == DragMode.Resize) return true;
                return drag == DragMode.None && !OnToolbar(lastMouse) && HitHandle(lastMouse) >= 0;
            }
        }

        Rectangle badgeRect;

        Color Accent { get { return theme.Selected; } }
        static int[] customColors;

        public CaptureForm(Settings settings, Bitmap screenshot, Rectangle virtualScreen,
                           Action<IWin32Window> openSettings, Action<string> onSaved)
        {
            S = settings;
            theme = Theme.For(S.Theme);
            shot = screenshot;
            vs = virtualScreen;
            this.openSettings = openSettings;
            this.onSaved = onSaved;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Text = "Copixy";
            Bounds = vs;
            Cursor = Cursors.Cross;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);

            // dimmed copy
            dim = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(dim))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(shot, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                int alpha = Settings.Clamp(S.DimPercent, 0, 90) * 255 / 100;
                if (alpha > 0)
                    using (var b = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0))) g.FillRectangle(b, 0, 0, dim.Width, dim.Height);
            }

            EraserShape.Source = new TextureBrush(shot) { WrapMode = WrapMode.Clamp };

            longPress.Tick += delegate
            {
                longPress.Stop();
                if (!toolsPress) return;
                toolsPress = false;
                SetMenuOpen(true);
            };

            caretTimer.Tick += delegate { caretOn = !caretOn; if (editing != null) Invalidate(sel); };
            tipTimer.Tick += delegate { tipTimer.Stop(); if (hover != null && hover.Tip != null) { tipShow = true; Redraw(); } };

            Point c = Cursor.Position;
            scale = Native.ScaleAt(c);
            compact = S.UiSize == 1;

            // start with the tool used last (or the first one); a menu tool takes the slot next to the chevron, as when it is picked
            var start = S.StartTool();
            if (DrawToolIndex(start) >= 0)
            {
                tool = lastDrawTool = start;
                if (!BarTools().Contains(tool)) slotTool = tool;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW: keep out of Alt+Tab
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // the coordinates follow the cursor from the start, before the first mouse move
            var cp = PointToClient(Cursor.Position);
            if (ClientRectangle.Contains(cp)) { lastMouse = cp; if (CoordsVisible) RefreshCoords(); }
            Activate();
            Native.SetForegroundWindow(Handle);
            Focus();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            spaceHeld = false;
            zoomKey = false;
            if (cursorHidden) { Cursor.Show(); cursorHidden = false; }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            zoomKey = zoomSticky = false;
            if (cursorHidden) { Cursor.Show(); cursorHidden = false; }
            caretTimer.Dispose();
            longPress.Dispose();
            tipTimer.Dispose();
            S.Save();
            if (EraserShape.Source != null) { EraserShape.Source.Dispose(); EraserShape.Source = null; }
            if (canvas != null) { canvas.Dispose(); canvas = null; }
            if (composed != null) { composed.Dispose(); composed = null; }
            if (dim != null) { dim.Dispose(); dim = null; }
            if (shot != null) { shot.Dispose(); shot = null; }
            base.OnFormClosed(e);
            GC.Collect();
        }

        int Sc(float v) { return (int)Math.Round(v * scale); }

        /// <summary>Base icon size: 24 px at 100 % (on the 48 px grid a 2 px stroke becomes exactly 1 px).</summary>
        int IconPx { get { return Math.Max(16, Sc(24)); } }

        bool ShowProp { get { return hasSel && (tool != Tool.None || propOpen || selObj != null); } }

        // =====================================================================
        //  Painting
        // =====================================================================

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (shot == null) return;
            var g = e.Graphics;
            Rectangle clip = e.ClipRectangle;

            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(dim, clip, clip, GraphicsUnit.Pixel);
            if (hasSel && sel.Width > 0 && sel.Height > 0)
            {
                Rectangle inter = Rectangle.Intersect(sel, clip);
                if (inter.Width > 0 && inter.Height > 0) g.DrawImage(Display, inter, inter, GraphicsUnit.Pixel);
            }
            g.CompositingMode = CompositingMode.SourceOver;
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            if (hasSel && sel.Width > 0 && sel.Height > 0)
            {
                // shapes (clipped to the frame)
                g.SetClip(sel);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (cur != null) { if (cur.Obj) DrawLive(g, cur); else DrawLiveUnder(g, cur); }
                if (editing != null) DrawEditing(g);
                g.ResetClip();
                DrawObjectHover(g);
                DrawSelected(g);

                DrawEraserCursor(g);
                DrawFrame(g);
                // UI chrome: whole-number edges must land between pixels (see Theme.Fill)
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;   // measurements match Theme.UiText
                if (drag == DragMode.Create || drag == DragMode.Resize) DrawBadge(g);
                if (drag != DragMode.Create && drag != DragMode.Resize) DrawToolbar(g);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SystemDefault;
                g.PixelOffsetMode = PixelOffsetMode.Default;
            }
            if (CoordsVisible)
            {
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                DrawCoords(g);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SystemDefault;
                g.PixelOffsetMode = PixelOffsetMode.Default;
            }
            DrawLoupe(g);
            DrawPrecision(g);
        }

        // ---------- coordinates (Figma component "coordinates") ----------
        // Before the area exists and while it is being drawn: the cursor position, in the top-left corner of the
        // monitor. With an area: its top-left corner, just above the frame (inside it when there is no room) —
        // click x or y to type a new position. Screen coordinates (0, 0 = top-left of the primary monitor).

        Rectangle coordX, coordY, coordDrawn;
        string coordHot;

        bool CoordsVisible { get { return S.ShowCoords && shot != null && !ZoomActive; } }
        bool CoordsOfCursor { get { return !hasSel || sel.Width <= 0 || sel.Height <= 0; } }
        bool CoordsEditable { get { return CoordsVisible && hasSel && !CoordsOfCursor && drag == DragMode.None && editing == null; } }

        Point CoordValue { get { return CoordsOfCursor ? new Point(lastMouse.X + vs.X, lastMouse.Y + vs.Y) : new Point(sel.X + vs.X, sel.Y + vs.Y); } }

        void LayoutCoords()
        {
            if (!CoordsVisible) { coordX = coordY = Rectangle.Empty; return; }
            var v = CoordValue;
            var f = UiFont(Ds.SmText);
            string xs = focusField == "x" ? fieldText : v.X.ToString(), ys = focusField == "y" ? fieldText : v.Y.ToString();
            int lw, xw, yw;
            using (var g = CreateGraphics())
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                lw = (int)Math.Ceiling(g.MeasureString("x:", f, PointF.Empty, StringFormat.GenericTypographic).Width);
                xw = (int)Math.Ceiling(g.MeasureString(xs.Length > 0 ? xs : "0", f, PointF.Empty, StringFormat.GenericTypographic).Width);
                yw = (int)Math.Ceiling(g.MeasureString(ys.Length > 0 ? ys : "0", f, PointF.Empty, StringFormat.GenericTypographic).Width);
            }
            int h = Sc(20), pad = Sc(4), gap = Sc(2);
            int wx = pad + lw + gap + Math.Max(xw, Sc(20)) + pad + Sc(focusField == "x" ? 2 : 0);
            int wy = pad + lw + gap + Math.Max(yw, Sc(20)) + pad + Sc(focusField == "y" ? 2 : 0);
            int x, y;
            if (CoordsOfCursor)
            {
                // up and to the left of the cursor (frame "Initial coordinates"); flipped near the monitor edges
                var mon = Screen.FromPoint(new Point(lastMouse.X + vs.X, lastMouse.Y + vs.Y)).Bounds;
                mon.Offset(-vs.X, -vs.Y);
                int tw = wx + Sc(4) + wy;
                x = lastMouse.X - Sc(8) - tw; y = lastMouse.Y - Sc(10) - h;
                if (x < mon.Left + Sc(2)) x = lastMouse.X + Sc(16);
                if (y < mon.Top + Sc(2)) y = lastMouse.Y + Sc(24);
            }
            else
            {
                var mon = Screen.FromPoint(new Point(sel.X + vs.X, sel.Y + vs.Y)).Bounds;
                mon.Offset(-vs.X, -vs.Y);
                x = sel.Left; y = sel.Top - Sc(6) - h;
                if (y < mon.Top + Sc(2)) { x = sel.Left + Sc(12); y = sel.Top + Sc(9); }   // no room above: inside the frame
                x = Math.Max(mon.Left + Sc(2), Math.Min(x, mon.Right - wx - wy - Sc(4) - Sc(2)));
            }
            coordX = new Rectangle(x, y, wx, h);
            coordY = new Rectangle(x + wx + Sc(4), y, wy, h);
        }

        /// <summary>Repaints the old and the new place of the coordinates.</summary>
        void RefreshCoords()
        {
            LayoutCoords();
            var nb = coordX.IsEmpty ? Rectangle.Empty : Rectangle.Inflate(Rectangle.Union(coordX, coordY), Sc(12), Sc(12));
            if (!coordDrawn.IsEmpty) Invalidate(coordDrawn);
            if (!nb.IsEmpty) Invalidate(nb);
            coordDrawn = nb;
        }

        void DrawCoords(Graphics g)
        {
            LayoutCoords();
            if (coordX.IsEmpty) return;
            var v = CoordValue;
            DrawCoordBox(g, coordX, "x:", v.X, "x");
            DrawCoordBox(g, coordY, "y:", v.Y, "y");
        }

        void DrawCoordBox(Graphics g, Rectangle r, string label, int value, string id)
        {
            bool focused = focusField == id, hot = coordHot == id && CoordsEditable;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.DropShadow(g, r, Sc(4), Color.FromArgb(38, 0, 0, 0), 2 * scale, 6 * scale);   // 0 / 2, blur 6, 15 %
            Theme.Fill(g, r, Sc(4), focused || hot ? theme.CoordBgHover : theme.CoordBg);
            if (focused) Theme.StrokeCenter(g, r, Sc(4), theme.Primary, Theme.Px(2, scale));
            else Theme.StrokeOutside(g, r, Sc(4), hot ? theme.CoordBorderHover : theme.CoordBorder, Theme.Px(1, scale));
            var f = UiFont(Ds.SmText);
            float lw = g.MeasureString(label, f, PointF.Empty, StringFormat.GenericTypographic).Width;
            int tx = r.X + Sc(4), vx = tx + (int)Math.Ceiling(lw) + Sc(2);
            DrawText(g, label, f, theme.TextPrimary, new Rectangle(tx, r.Y, vx - tx, r.Height), StringAlignment.Near);
            string t = focused ? fieldText : value.ToString();
            var vr = new Rectangle(vx, r.Y, r.Right - vx, r.Height);
            if (focused && fieldFresh && t.Length > 0)
            {
                var sz = g.MeasureString(t, f, PointF.Empty, StringFormat.GenericTypographic);
                using (var b = new SolidBrush(theme.TextSelect)) g.FillRectangle(b, vx - Sc(1), r.Y + Sc(3), sz.Width + Sc(2), r.Height - Sc(6));
            }
            DrawText(g, t, f, theme.TextPrimary, vr, StringAlignment.Near);
            if (focused && !fieldFresh)
            {
                float tw = t.Length > 0 ? g.MeasureString(t, f, PointF.Empty, StringFormat.GenericTypographic).Width : 0;
                using (var b = new SolidBrush(theme.TextPrimary))
                    g.FillRectangle(b, (int)Math.Round(vx + tw + Sc(1)), r.Y + Sc(4), (int)Theme.Px(1, scale), r.Height - Sc(8));
            }
        }

        Rectangle LoupeRect(Point p)
        {
            int d = LoupeD, extra = Sc(72);
            int w = Math.Max(d + Sc(40), Sc(300));   // + outline and drop shadow
            return new Rectangle(p.X - w / 2, p.Y - d / 2 - Sc(20) - extra, w, d + Sc(40) + extra * 2);
        }

        /// <summary>Shows/hides the system cursor depending on whether the magnifier is visible.</summary>
        void SyncLoupe()
        {
            bool v = LoupeVisible;
            if (v == cursorHidden) return;
            if (v) Cursor.Hide(); else Cursor.Show();
            cursorHidden = v;
            Invalidate(LoupeRect(lastMouse));
        }

        void SetZoom(bool on)
        {
            if (on == zoomKey) return;
            zoomKey = on;
            SyncLoupe();
            Invalidate(LoupeRect(lastMouse));
            if (S.Precision) InvalidatePrecision(lastMouse);   // precision cursor hides / returns
        }

        void SetZoomSticky(bool on)
        {
            if (on == zoomSticky) return;
            zoomSticky = on;
            SyncLoupe();
            Invalidate(LoupeRect(lastMouse));
            if (S.Precision) InvalidatePrecision(lastMouse);
            Redraw(true);
        }

        void DrawLoupe(Graphics g)
        {
            if (!LoupeVisible || shot == null) return;
            int Z = Settings.Clamp(S.ZoomFactor, 2, 16);
            Point m = lastMouse;
            int D = LoupeD;
            int n = D / Z + 3;
            if (n % 2 == 0) n++;
            int sx0 = m.X - n / 2, sy0 = m.Y - n / 2;
            int dx0 = m.X - (n / 2) * Z - Z / 2, dy0 = m.Y - (n / 2) * Z - Z / 2;
            var circle = new Rectangle(m.X - D / 2, m.Y - D / 2, D, D);
            // the same frame as the Precision Area (Figma "Precision cursor Zoomed Area UI"): drop shadow 0/3 blur 10
            // black 17 %, then 1 px white and 1 px black 50 % outside — fixed colors, the same in both themes
            Theme.DropShadow(g, Rectangle.Inflate(circle, 2, 2), 0, Color.FromArgb(43, 0, 0, 0), 3 * scale, 10 * scale);

            var state = g.Save();
            {
                g.SetClip(circle, CombineMode.Intersect);
                g.SmoothingMode = SmoothingMode.None;
                g.FillRectangle(Brushes.Black, circle);

                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                var src = Rectangle.Intersect(new Rectangle(sx0, sy0, n, n), new Rectangle(0, 0, shot.Width, shot.Height));
                Func<Rectangle, Rectangle> map = r => new Rectangle(dx0 + (r.X - sx0) * Z, dy0 + (r.Y - sy0) * Z, r.Width * Z, r.Height * Z);
                if (!src.IsEmpty)
                {
                    // compose the fragment 1:1 (as it looks on screen), then scale it up as a whole
                    using (var tile = new Bitmap(n, n, PixelFormat.Format32bppPArgb))
                    {
                        using (var tg = Graphics.FromImage(tile))
                        {
                            tg.Clear(Color.Black);
                            tg.CompositingMode = CompositingMode.SourceCopy;
                            var local = new Rectangle(src.X - sx0, src.Y - sy0, src.Width, src.Height);
                            tg.DrawImage(hasSel ? dim : shot, local, src, GraphicsUnit.Pixel);
                            if (hasSel)
                            {
                                var si = Rectangle.Intersect(src, sel);
                                if (!si.IsEmpty)
                                    tg.DrawImage(Display, new Rectangle(si.X - sx0, si.Y - sy0, si.Width, si.Height), si, GraphicsUnit.Pixel);
                            }
                        }
                        g.DrawImage(tile, new Rectangle(dx0, dy0, n * Z, n * Z), new Rectangle(0, 0, n, n), GraphicsUnit.Pixel);
                    }
                }
                g.PixelOffsetMode = PixelOffsetMode.Default;

                // selection frame, magnified
                if (hasSel && sel.Width > 0 && sel.Height > 0)
                {
                    var ms = map(sel);
                    using (var p = new Pen(Accent, 2f)) g.DrawRectangle(p, ms.X, ms.Y, ms.Width - 1, ms.Height - 1);
                }

                // crosshair through the pixel under the cursor (gaps around that pixel)
                var cp = new Rectangle(m.X - Z / 2, m.Y - Z / 2, Z, Z);
                using (var p = new Pen(Color.FromArgb(70, 255, 255, 255), 1f))
                {
                    g.DrawLine(p, circle.Left, m.Y, cp.Left - 3, m.Y);
                    g.DrawLine(p, cp.Right + 2, m.Y, circle.Right, m.Y);
                    g.DrawLine(p, m.X, circle.Top, m.X, cp.Top - 3);
                    g.DrawLine(p, m.X, cp.Bottom + 2, m.X, circle.Bottom);
                }
            }
            g.Restore(state);

            // outline, pixel-exact: 1 px white, then 1 px black 50 % outside
            g.SmoothingMode = SmoothingMode.None;
            using (var pw = new Pen(Color.White, 1f)) g.DrawRectangle(pw, circle.X - 1, circle.Y - 1, circle.Width + 1, circle.Height + 1);
            using (var pk = new Pen(Color.FromArgb(128, 0, 0, 0), 1f)) g.DrawRectangle(pk, circle.X - 2, circle.Y - 2, circle.Width + 3, circle.Height + 3);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // label
            string label = (hasSel && (drag == DragMode.Create || drag == DragMode.Resize))
                ? sel.Width + " × " + sel.Height
                : (m.X + vs.X) + ", " + (m.Y + vs.Y);
            int lw = (int)g.MeasureString(label, UiFont(12)).Width + Sc(18), lh = Sc(22);
            var lr = new Rectangle(m.X - lw / 2, circle.Bottom + Sc(8), lw, lh);
            if (lr.Bottom > ClientSize.Height) lr.Y = circle.Top - Sc(8) - lh;
            Theme.Fill(g, lr, lh / 2f, theme.TextPrimary);
            DrawText(g, label, UiFont(12), theme.SurfaceHigh, lr, StringAlignment.Center);

            // hint above the magnifier (only in the button-enabled mode)
            if (zoomSticky)
            {
                string hint = L.T("Right-click to exit magnifier");
                int hw = (int)g.MeasureString(hint, UiFont(11.5f)).Width + Sc(20), hh = Sc(22);
                var hr = new Rectangle(m.X - hw / 2, circle.Top - Sc(8) - hh, hw, hh);
                if (lr.Bottom <= circle.Top) hr.Y = lr.Top - Sc(6) - hh;          // label is already above — go above it
                if (hr.Top < 0) hr.Y = Math.Max(lr.Bottom, circle.Bottom) + Sc(6); // no room above — go below
                Theme.Fill(g, hr, hh / 2f, theme.Primary);
                DrawText(g, hint, UiFont(11.5f), Color.White, hr, StringAlignment.Center);
            }
        }

        // ---------- precision cursor ----------

        Rectangle MonitorAt(Point p)
        {
            Rectangle mon = Screen.FromPoint(new Point(p.X + vs.X, p.Y + vs.Y)).Bounds;
            mon.Offset(-vs.X, -vs.Y);
            return mon;
        }

        /// <summary>
        /// Side of the Precision Area: an odd number of whole ×10 pixels, so the focus pixel sits exactly in the
        /// middle (Figma "Initial zoom": 11 pixels = 110 px, + 1 px white + 1 px black outside = 112 / 114).
        /// On high-DPI screens the largest odd count that fits Sc(110).
        /// </summary>
        int PrecSide
        {
            get
            {
                int n = Math.Max(1, Sc(110) / PrecZoom);
                if (n % 2 == 0) n--;
                return n * PrecZoom;
            }
        }

        /// <summary>The hex label (and X to copy) only before an area exists: afterwards it has no use.</summary>
        bool PrecLabelVisible { get { return !hasSel; } }

        /// <summary>
        /// The Precision Area next to the cursor, on the outer side of the frame edge it shows: right of a right
        /// edge, above a top edge, diagonally out of a corner (centred on the cursor along a side). Without an area:
        /// down-right of the cursor with the hex label under it. Mirrored to the other side near the monitor edges.
        /// </summary>
        Rectangle PrecAreaRect(Point m)
        {
            Rectangle mon = MonitorAt(m);
            bool ax, ay, inside; int dx, dy;
            PrecFocus(m, out ax, out ay, out inside, out dx, out dy);
            int a = PrecSide, off = Sc(16), labelH = PrecLabelVisible ? Sc(28) + Sc(6) : 0, pad = Sc(4);
            // Anchor: on an edge the square is tied to the edge, not to the cursor, on the edge's axis — over a
            // vertical edge it follows the cursor only vertically, over a horizontal one only horizontally, over a
            // corner it stands still (until the edge moves or the cursor leaves the corner). The extra handle
            // tolerance keeps it clear of a cursor that is a few pixels off the edge.
            int bx = m.X, by = m.Y;
            bool onEdge = hasSel && sel.Width > 0 && sel.Height > 0
                && (drag == DragMode.Resize || drag == DragMode.Create || (drag == DragMode.None && HitHandle(m) >= 0));
            if (onEdge)
            {
                int tol = Math.Max(5, Sc(7));
                if (ax) { bx = dx > 0 ? sel.Right : sel.Left; }
                if (ay) { by = dy > 0 ? sel.Bottom : sel.Top; }
                off += tol;
            }
            int x = dx > 0 ? bx + off : dx < 0 ? bx - off - a : bx - a / 2;
            int y = dy > 0 ? by + off : dy < 0 ? by - off - a - labelH : by - (a + labelH) / 2;
            if (dx > 0 && x + a > mon.Right - pad) x = bx - off - a;
            else if (dx < 0 && x < mon.Left + pad) x = bx + off;
            if (dy > 0 && y + a + labelH > mon.Bottom - pad) y = by - off - a - labelH;
            else if (dy < 0 && y < mon.Top + pad) y = by + off;
            x = Math.Max(mon.Left + pad, Math.Min(mon.Right - pad - a, x));
            y = Math.Max(mon.Top + pad, Math.Min(mon.Bottom - pad - a - labelH, y));
            return new Rectangle(x, y, a, a);
        }

        /// <summary>
        /// The screen pixel shown in the centre of the Precision Area. Without an area: the cursor pixel (both axes).
        /// Over a frame edge / handle, while resizing and while creating: the edge pixel (the last pixel inside the
        /// area) on the edge's axis — so small idle cursor moves across the edge change nothing, and the picture moves
        /// only along the frame (or with the edge while it is dragged) — always together with the square itself,
        /// which follows the cursor along the edge. ax / ay: axes locked to an edge (they get the centre line pair);
        /// inside: lines only inside the area (corners); dx / dy: the outer side of the edge (−1, 0, 1).
        /// </summary>
        Point PrecFocus(Point m, out bool ax, out bool ay, out bool inside, out int dx, out int dy)
        {
            ax = ay = true; inside = false; dx = dy = 1;
            if (!hasSel || sel.Width <= 0 || sel.Height <= 0) return m;
            int h = drag == DragMode.Resize ? handle : drag == DragMode.Create ? 0 : HitHandle(m);
            if (h < 0) return m;
            bool cx = h != 1 && h != 5, cy = h != 3 && h != 7;   // which axes the edge / corner fixes
            int fx, fy;
            dx = dy = 0;
            if (cx)
            {
                bool left = Math.Abs(m.X - sel.Left) <= Math.Abs(m.X - sel.Right);
                fx = left ? sel.Left : sel.Right - 1; dx = left ? -1 : 1;
            }
            else fx = Math.Max(sel.Left, Math.Min(sel.Right - 1, m.X));
            if (cy)
            {
                bool top = Math.Abs(m.Y - sel.Top) <= Math.Abs(m.Y - sel.Bottom);
                fy = top ? sel.Top : sel.Bottom - 1; dy = top ? -1 : 1;
            }
            else fy = Math.Max(sel.Top, Math.Min(sel.Bottom - 1, m.Y));
            ax = cx; ay = cy; inside = cx && cy;
            return new Point(fx, fy);
        }

        Point PrecFocus(out bool ax, out bool ay, out bool inside)
        {
            int dx, dy;
            return PrecFocus(lastMouse, out ax, out ay, out inside, out dx, out dy);
        }

        Rectangle precDrawn;   // where the Precision Area (+ label) was painted last

        string PrecLabel(Color c)
        {
            string hex = HexOf(c);
            return DateTime.Now < precCopiedUntil ? L.T("Copied") + " " + precCopiedHex : hex;
        }

        Rectangle PrecLabelRect(Rectangle area, string text, Graphics g)
        {
            int w = (int)Math.Ceiling(g.MeasureString(text, UiFont(Z(Ds.MdText, Ds.SmText)), PointF.Empty, TextShape.Format).Width);
            int kw = DateTime.Now < precCopiedUntil ? 0 : (int)Math.Ceiling(g.MeasureString("X", LabelFont(12), PointF.Empty, TextShape.Format).Width) + Sc(10) + Sc(8);
            w += Sc(8) + Sc(12) + Sc(6) + kw + Sc(10);
            return new Rectangle(area.X, area.Bottom + Sc(6), Math.Max(w, Sc(60)), Sc(28));
        }

        static string HexOf(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        /// <summary>Color of the screen pixel under the cursor (with the drawings, if it is inside the area).</summary>
        Color ColorAt(Point m)
        {
            if (shot == null || m.X < 0 || m.Y < 0 || m.X >= shot.Width || m.Y >= shot.Height) return Color.Black;
            Bitmap src = hasSel && sel.Contains(m) ? Display : shot;
            return Color.FromArgb(255, src.GetPixel(m.X, m.Y));
        }

        void InvalidatePrecision(Point m)
        {
            Rectangle mon = MonitorAt(m);
            Invalidate(new Rectangle(m.X - 1, mon.Top, 3, mon.Height));
            Invalidate(new Rectangle(mon.Left, m.Y - 1, mon.Width, 3));
            var a = PrecAreaRect(m);
            int sh = Sc(24);
            Invalidate(Rectangle.Inflate(Rectangle.FromLTRB(a.Left, a.Top, a.Right + Sc(140), a.Bottom + Sc(34)), sh, sh));
            if (!precDrawn.IsEmpty) Invalidate(precDrawn);
        }

        void CopyPrecisionColor()
        {
            bool ax, ay, inside;
            string hex = HexOf(ColorAt(PrecFocus(out ax, out ay, out inside)));
            try { Clipboard.SetText(hex); } catch { return; }
            precCopiedHex = hex;
            precCopiedUntil = DateTime.Now.AddMilliseconds(1400);
            if (precTimer == null)
            {
                precTimer = new Timer { Interval = 1450 };
                precTimer.Tick += delegate { precTimer.Stop(); InvalidatePrecision(lastMouse); };
            }
            precTimer.Stop();
            precTimer.Start();
            InvalidatePrecision(lastMouse);
        }

        /// <summary>The visible screen fragment (dim outside the area, drawings inside), n×n pixels from (sx0, sy0), 1:1.</summary>
        Bitmap ComposeTile(int sx0, int sy0, int n)
        {
            var tile = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
            var src = Rectangle.Intersect(new Rectangle(sx0, sy0, n, n), new Rectangle(0, 0, shot.Width, shot.Height));
            using (var tg = Graphics.FromImage(tile))
            {
                tg.Clear(Color.Black);
                if (src.IsEmpty) return tile;
                tg.CompositingMode = CompositingMode.SourceCopy;
                tg.DrawImage(hasSel ? dim : shot, new Rectangle(src.X - sx0, src.Y - sy0, src.Width, src.Height), src, GraphicsUnit.Pixel);
                if (hasSel)
                {
                    var si = Rectangle.Intersect(src, sel);
                    if (!si.IsEmpty)
                        tg.DrawImage(Display, new Rectangle(si.X - sx0, si.Y - sy0, si.Width, si.Height), si, GraphicsUnit.Pixel);
                }
            }
            return tile;
        }

        void DrawPrecision(Graphics g)
        {
            if (!S.Precision || shot == null) return;
            Point m = lastMouse;
            var oldPo = g.PixelOffsetMode;
            var oldSm = g.SmoothingMode;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            if (PrecisionVisible)
            {
                var a = PrecAreaRect(m);
                int Z = PrecZoom;
                bool ax, ay, inside;
                Point f = PrecFocus(out ax, out ay, out inside);
                int n = a.Width / Z + 3;
                if (n % 2 == 0) n++;
                int sx0 = f.X - n / 2, sy0 = f.Y - n / 2;
                int acx = a.X + a.Width / 2, acy = a.Y + a.Height / 2;
                int dx0 = acx - Z / 2 - (n / 2) * Z, dy0 = acy - Z / 2 - (n / 2) * Z;

                // Figma "Precision cursor Zoomed Area UI" (Initial zoom): square 100×100, then 1 px white and 1 px black 50 %
                // outside, drop shadow 0/3 blur 10 black 17 % — fixed colors, the same in both themes
                var frame = Rectangle.Inflate(a, 2, 2);
                Theme.DropShadow(g, frame, 0, Color.FromArgb(43, 0, 0, 0), 3 * scale, 10 * scale);
                var state = g.Save();
                g.SetClip(a, CombineMode.Intersect);
                g.SmoothingMode = SmoothingMode.None;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                using (var tile = ComposeTile(sx0, sy0, n))
                    g.DrawImage(tile, new Rectangle(dx0, dy0, n * Z, n * Z), new Rectangle(0, 0, n, n), GraphicsUnit.Pixel);

                // pixel mesh (Settings): 1 px lines between the magnified pixels
                if (S.PrecisionMesh)
                    using (var pm = new Pen(Color.FromArgb(56, 128, 128, 128), 1f))
                        for (int k = 0; k <= n; k++)
                        {
                            int gx = dx0 + k * Z, gy = dy0 + k * Z;
                            if (gx >= a.Left && gx < a.Right) g.DrawLine(pm, gx, a.Top, gx, a.Bottom - 1);
                            if (gy >= a.Top && gy < a.Bottom) g.DrawLine(pm, a.Left, gy, a.Right - 1, gy);
                        }

                // the focus pixel (the cursor pixel, or the frame's edge pixel under the cursor) sits in the centre:
                // a pair of 1 px lines along each locked axis — white, with black 2-2 dashes on top
                var cp = new Rectangle(acx - Z / 2, acy - Z / 2, Z, Z);
                Rectangle ms = Rectangle.Empty;
                if (hasSel && sel.Width > 0 && sel.Height > 0)
                    ms = new Rectangle(dx0 + (sel.X - sx0) * Z, dy0 + (sel.Y - sy0) * Z, sel.Width * Z, sel.Height * Z);
                var lineClip = inside && !ms.IsEmpty ? Rectangle.Intersect(a, ms) : a;
                using (var pw = new Pen(Color.White, 1f))
                using (var pb = new Pen(Color.Black, 1f) { DashPattern = new float[] { 2, 2 } })
                {
                    if (ax)
                        foreach (int x in new[] { cp.Left, cp.Right - 1 })
                        {
                            g.DrawLine(pw, x, lineClip.Top, x, lineClip.Bottom - 1);
                            g.DrawLine(pb, x, lineClip.Top, x, lineClip.Bottom - 1);
                        }
                    if (ay)
                        foreach (int y in new[] { cp.Top, cp.Bottom - 1 })
                        {
                            g.DrawLine(pw, lineClip.Left, y, lineClip.Right - 1, y);
                            g.DrawLine(pb, lineClip.Left, y, lineClip.Right - 1, y);
                        }
                }

                // the frame edges, magnified: 1 px on the inner side of the border between the pixels
                if (!ms.IsEmpty)
                    using (var p = new Pen(Accent, 1f)) g.DrawRectangle(p, ms.X, ms.Y, ms.Width - 1, ms.Height - 1);
                g.Restore(state);
                g.SmoothingMode = SmoothingMode.None;
                using (var pw = new Pen(Color.White, 1f)) g.DrawRectangle(pw, a.X - 1, a.Y - 1, a.Width + 1, a.Height + 1);
                using (var pk = new Pen(Color.FromArgb(128, 0, 0, 0), 1f)) g.DrawRectangle(pk, a.X - 2, a.Y - 2, a.Width + 3, a.Height + 3);

                precDrawn = Rectangle.Inflate(frame, Sc(14), Sc(14));
                // hex label: [● #RRGGBB  X] — only before the area exists
                if (PrecLabelVisible)
                {
                    Color c = ColorAt(f);
                    string text = PrecLabel(c);
                    var lr = PrecLabelRect(a, text, g);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    theme.Panel(g, lr, Sc(6), scale, 4);
                    float d = Sc(12);
                    var dot = new RectangleF(lr.X + Sc(8), lr.Y + (lr.Height - d) / 2f, d, d);
                    using (var b = new SolidBrush(c)) g.FillEllipse(b, dot);
                    using (var p = new Pen(Color.FromArgb(60, 0, 0, 0), Theme.Px(1, scale))) g.DrawEllipse(p, RectangleF.Inflate(dot, -0.5f, -0.5f));
                    int tx = (int)dot.Right + Sc(6);
                    var tr = new Rectangle(tx, lr.Y, lr.Right - tx, lr.Height);
                    DrawText(g, text, UiFont(compact ? Ds.SmText : Ds.MdText), theme.TextPrimary, tr, StringAlignment.Near);
                    if (DateTime.Now >= precCopiedUntil)
                    {
                        // key cap "X"
                        int kw = (int)Math.Ceiling(g.MeasureString("X", LabelFont(12), PointF.Empty, TextShape.Format).Width) + Sc(10);
                        var kr = new Rectangle(lr.Right - Sc(6) - kw, lr.Y + Sc(5), kw, lr.Height - Sc(10));
                        Theme.Fill(g, kr, Sc(4), theme.SurfaceSunken);
                        DrawText(g, "X", LabelFont(12), theme.TextSecondary, kr, StringAlignment.Center);
                    }
                    precDrawn = Rectangle.Union(precDrawn, Rectangle.Inflate(lr, Sc(24), Sc(24)));
                }
            }
            // dashed guides (drawn last) through the cursor pixel, across the monitor (black and white dashes: visible on any background)
            if (GuidesVisible)
            {
                Rectangle mon = MonitorAt(m);
                g.SmoothingMode = SmoothingMode.None;
                using (var pw = new Pen(Color.FromArgb(220, 255, 255, 255), 1f) { DashPattern = new float[] { 4, 4 } })
                using (var pb = new Pen(Color.FromArgb(220, 0, 0, 0), 1f) { DashPattern = new float[] { 4, 4 }, DashOffset = 4 })
                {
                    float x = m.X + 0.5f, y = m.Y + 0.5f;
                    g.DrawLine(pw, x, mon.Top, x, mon.Bottom); g.DrawLine(pb, x, mon.Top, x, mon.Bottom);
                    g.DrawLine(pw, mon.Left, y, mon.Right, y); g.DrawLine(pb, mon.Left, y, mon.Right, y);
                }
            }

            g.PixelOffsetMode = oldPo;
            g.SmoothingMode = oldSm;
        }

        /// <summary>Preview of the shape being drawn (respecting opacity and blend mode).</summary>
        void DrawLive(Graphics g, Shape s)
        {
            if (!Compositor.NeedsLayer(s)) { s.Draw(g); return; }
            Rectangle b = Rectangle.Intersect(Compositor.Bounds(s), sel);
            if (b.Width > 0 && b.Height > 0) DrawTile(g, Display, b, new List<Shape> { s });
        }

        // ---------- objects: cursors, text and Object Mode shapes (see ObjectEdit.cs) ----------

        static bool IsObject(Shape x) { return x.Obj || x is StampShape || x is TextShape; }

        /// <summary>Objects currently visible (after the last "Erase all"), except the text being edited.</summary>
        List<Shape> VisibleObjects()
        {
            var l = new List<Shape>();
            int from = shapes.FindLastIndex(x => x is EraseAllShape) + 1;
            for (int i = from; i < shapes.Count; i++)
                if (IsObject(shapes[i]) && shapes[i] != editing) l.Add(shapes[i]);
            return l;
        }

        /// <summary>Objects are dragged at once and show × on hover; with the shape tools a drag draws over them (a click still selects).</summary>
        bool ObjectsInteractive { get { return hasSel && (tool == Tool.None || IsStampTool || tool == Tool.Text); } }

        // Cursor and Hand both drop a cursor image; they differ only in the picture.
        bool IsStampTool { get { return tool == Tool.Cursor || tool == Tool.Hand; } }
        int StampStyle { get { return PropTool == Tool.Hand ? 1 : 0; } }

        bool IsLive(Shape o) { return o != null && shapes.Contains(o); }

        Rectangle ObjRect(Shape o)
        {
            if (o is StampShape) return ((StampShape)o).Rect;
            if (o.Obj) return Rectangle.Round(Shape.BoundsOf(Anchors(o) ?? new List<PointF>(FrameCorners(o))));
            var t = o as TextShape;
            if (t == null) return Rectangle.Empty;
            RectangleF b = t.Bounds(Compositor.Measure);
            b.Inflate(Sc(5), Sc(3));
            return Rectangle.Round(b);
        }

        // There is no separate selection tool: over an object every tool except the eraser works as one.
        Shape ObjectAt(Point p)
        {
            if (!hasSel || !sel.Contains(p) || tool == Tool.Eraser || IgnoreObjects) return null;
            var l = VisibleObjects();
            for (int i = l.Count - 1; i >= 0; i--)
                if (l[i].Obj ? l[i].Hit(p, HitTol) : ObjRect(l[i]).Contains(p)) return l[i];
            return tool == Tool.None && selObj != null && InFrame(selObj, p) ? selObj : null;
        }

        Rectangle ObjCloseRect(Shape o)
        {
            int d = Math.Max(16, Sc(18));
            Rectangle r = ObjRect(o);
            if (o.Obj)
            {
                // clear of the corner handle (or the anchor point), but on the screen
                Rectangle c = ClientRectangle;
                return new Rectangle(Math.Max(c.Left, Math.Min(r.Right + Sc(8), c.Right - d)), Math.Max(c.Top, r.Top - Sc(8) - d), d, d);
            }
            return new Rectangle(r.Right - d / 3, r.Top - d * 2 / 3, d, d);
        }

        Rectangle ObjArea(Shape o)
        {
            return Rectangle.Inflate(Rectangle.Union(ObjRect(o), ObjCloseRect(o)), 3, 3);
        }

        void DrawObjectHover(Graphics g)
        {
            var o = drag == DragMode.MoveStamp ? null : hoverObj;
            if (o == selObj) return;   // it has its own frame and ×
            if (o == null || !ObjectsInteractive || !IsLive(o) || o == editing) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (o is TextShape)
            {
                var r = ObjRect(o);
                using (var p = new Pen(Color.FromArgb(200, 255, 255, 255), Math.Max(1f, scale)) { DashStyle = DashStyle.Dash })
                    g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
            }
            DrawCloseButton(g, ObjCloseRect(o));
        }

        void DrawCloseButton(Graphics g, Rectangle c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Color.FromArgb(240, 30, 30, 35))) g.FillEllipse(b, c);
            using (var p = new Pen(Color.FromArgb(220, 255, 255, 255), Math.Max(1f, scale))) g.DrawEllipse(p, c);
            int k = c.Width / 4;
            using (var p = new Pen(Color.White, Math.Max(1.5f, scale * 1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                int cx = c.X + c.Width / 2, cy = c.Y + c.Height / 2;
                g.DrawLine(p, cx - k, cy - k, cx + k, cy + k);
                g.DrawLine(p, cx + k, cy - k, cx - k, cy + k);
            }
        }

        void SetHoverObj(Shape o)
        {
            if (o == hoverObj) return;
            if (hoverObj != null && IsLive(hoverObj)) Invalidate(ObjArea(hoverObj));
            hoverObj = o;
            if (o != null) Invalidate(ObjArea(o));
        }

        void PlaceStamp(Point p)
        {
            var st = new StampShape { SizeIdx = S.CursorSize, Style = StampStyle };
            var hs = st.HotSpot;
            st.Pos = new Point(p.X - hs.X, p.Y - hs.Y);
            PushUndo();
            shapes.Add(st);
            MarkDirty();
            hoverObj = st;
            BeginObjDrag(st, p);
            dragFresh = true;   // placing and moving it at once is one step
            Redraw(true);
        }

        void BeginObjDrag(Shape o, Point p)
        {
            drag = DragMode.MoveStamp;
            dragObj = o;
            dragStart = p;
            dragMoved = false;
            dragOrig = o;
            dragPushed = dragFresh = false;
            objStart = o is StampShape ? (PointF)((StampShape)o).Pos : o is TextShape ? ((TextShape)o).Pos : PointF.Empty;
            tipShow = false; hover = null;
        }

        void MoveObjTo(Shape o, PointF pos)
        {
            if (o == selObj) InvalidateObj(o);   // the frame may reach outside the area
            if (o is StampShape) ((StampShape)o).Pos = Point.Round(pos);
            else if (o is TextShape) ((TextShape)o).Pos = pos;
            if (o == selObj) InvalidateObj(o);
            if (o != editing) MarkDirty();
            Invalidate(Rectangle.Inflate(sel, 4, 4));
        }

        void DeleteObject(Shape o)
        {
            if (!IsLive(o)) return;
            Invalidate(ObjArea(o));
            InvalidateObj(o);
            PushUndo();
            shapes.Remove(o);
            hoverObj = null;
            if (o == selObj) selObj = null;
            MarkDirty();
            Redraw(true);
        }

        // ---------- final image: canvas + objects ----------

        Bitmap composed;
        bool composedDirty = true;

        void MarkDirty() { composedDirty = true; Invalidate(Rectangle.Inflate(sel, 4, 4)); }

        /// <summary>What is shown in the frame and goes into the file: drawings + cursors + text.</summary>
        Bitmap Display
        {
            get
            {
                var objs = VisibleObjects();
                if (objs.Count == 0) return Canvas;
                if (composed == null)
                    composed = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
                if (composedDirty)
                {
                    using (var g = Graphics.FromImage(composed))
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        // while an object is being dragged only the frame is refreshed (fast on big screens);
                        // the rest follows when the button is released
                        if (drag == DragMode.Handle || drag == DragMode.MoveStamp) g.SetClip(sel);
                        g.DrawImageUnscaled(Canvas, 0, 0);
                    }
                    foreach (var o in objs) Compositor.Apply(composed, Point.Empty, o, shot, true);
                    composedDirty = false;
                }
                return composed;
            }
        }

        void EnsureCanvas()
        {
            if (canvas != null) return;
            canvas = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(canvas))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(shot, 0, 0);
            }
        }

        void AddShape(Shape s)
        {
            PushUndo();
            shapes.Add(s);
            if (!IsObject(s))
            {
                EnsureCanvas();
                Compositor.Apply(canvas, Point.Empty, s, shot);
            }
            MarkDirty();
        }

        void RebuildCanvas()
        {
            EnsureCanvas();
            using (var g = Graphics.FromImage(canvas))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(shot, 0, 0);
            }
            foreach (var s in shapes) Compositor.Apply(canvas, Point.Empty, s, shot);
            MarkDirty();
        }

        void DrawEditing(Graphics g)
        {
            DrawLive(g, editing);
            RectangleF b = editing.Bounds(g);
            b.Inflate(Sc(5), Sc(3));
            using (var p = new Pen(Color.FromArgb(200, 255, 255, 255), Math.Max(1f, scale)) { DashStyle = DashStyle.Dash })
                g.DrawRectangle(p, b.X, b.Y, b.Width, b.Height);
            if (caretOn)
            {
                RectangleF c = editing.Caret(g);
                using (var br = new SolidBrush(editing.Color)) g.FillRectangle(br, c);
            }
        }

        Rectangle EraserCursorRect(Point p)
        {
            int d = S.EraserSize + 4;
            return new Rectangle(p.X - d / 2 - 2, p.Y - d / 2 - 2, d + 4, d + 4);
        }

        bool ShowEraserCursor
        {
            get { return tool == Tool.Eraser && hasSel && sel.Contains(lastMouse) && !OnToolbar(lastMouse) && (drag == DragMode.Draw || (drag == DragMode.None && !OverObject(lastMouse))); }
        }

        void DrawEraserCursor(Graphics g)
        {
            if (!ShowEraserCursor) return;
            float d = S.EraserSize;
            var r = new RectangleF(lastMouse.X - d / 2, lastMouse.Y - d / 2, d, d);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p1 = new Pen(Color.FromArgb(160, 0, 0, 0), 3f)) g.DrawEllipse(p1, r);
            using (var p2 = new Pen(Color.White, 1.2f)) g.DrawEllipse(p2, r);
        }

        void DrawFrame(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.None;
            int w = Math.Max(1, (int)Math.Round(scale));
            using (var p = new Pen(Accent, w) { Alignment = PenAlignment.Inset })
                g.DrawRectangle(p, sel.X, sel.Y, Math.Max(1, sel.Width), Math.Max(1, sel.Height));

            int hs = Math.Max(6, Sc(8)) / 2 * 2;
            using (var br = new SolidBrush(Color.White))
            using (var p = new Pen(Accent, w))
            {
                foreach (var pt in HandlePoints())
                {
                    var r = new Rectangle(pt.X - hs / 2, pt.Y - hs / 2, hs, hs);
                    g.FillRectangle(br, r);
                    g.DrawRectangle(p, r);
                }
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
        }

        void DrawBadge(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            theme.Panel(g, badgeRect, Sc(6), scale, 3);
            DrawText(g, sel.Width + " × " + sel.Height, UiFont(13), theme.TextPrimary, badgeRect, StringAlignment.Center);
        }

        // ---------- toolbar (Deformarium design system: "Copixy UI" in Figma) ----------
        //
        // Metrics in design px (×scale): bars are 40 high (padding 4, gap 4), buttons 32 with a 24 px glyph,
        // radius 6 for buttons and 8 for bars, menus with Shadow/400, bars with Shadow/300.

        Theme theme;

        void DrawToolbar(Graphics g)
        {
            if (tbMain.IsEmpty) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            theme.Panel(g, tbMain, Sc(8), scale, 3);
            if (ShowProp && !tbProp.IsEmpty) theme.Panel(g, tbProp, Sc(8), scale, 3);
            DrawGroups(g);
            foreach (var it in items) DrawItem(g, it);
            DrawPopup(g);
            if (tipShow && hover != null && !tipRect.IsEmpty && popup == null)
            {
                Theme.Fill(g, tipRect, Sc(6), theme.TextPrimary);
                var lines = hover.Tip.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    DrawText(g, lines[i], UiFont(12), theme.SurfaceHigh,
                        new Rectangle(tipRect.X, tipRect.Y + Sc(4) + i * Sc(16), tipRect.Width, Sc(16)), StringAlignment.Center);
            }
        }

        /// <summary>Sunken containers (thickness, opacity, sizes): from 4 px before the first item to 2 px after the last.</summary>
        void DrawGroups(Graphics g)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var a = items[i];
                if (a.Group == null || (i > 0 && items[i - 1].Group == a.Group)) continue;
                int j = i;
                while (j + 1 < items.Count && items[j + 1].Group == a.Group) j++;
                var r = Rectangle.FromLTRB(a.R.Left - Sc(4), a.R.Top, items[j].R.Right + Sc(Z(0, 2)), a.R.Bottom);   // Figma: right padding 0 (Md) / 2 (Sm)
                Theme.Fill(g, r, Sc(6), theme.SurfaceSunken);
            }
        }

        // ---- states ----
        enum St { Idle, Hover, Pressed, Selected, Disabled }

        St StateOf(Item it, bool toggle)
        {
            bool enabled = IsEnabled(it.Id);
            if (!enabled) return St.Disabled;
            if (toggle && IsActive(it.Id)) return St.Selected;
            if (pressedItem == it && hover == it) return St.Pressed;
            if (popup != null && popup.Anchor == it) return St.Pressed;
            if (hover == it && drag == DragMode.None) return St.Hover;
            return St.Idle;
        }

        /// <summary>Icon button: Idle / Hover / Pressed / Selected (blue, gradient border) / Disabled.</summary>
        void DrawIconButton(Graphics g, Rectangle r, string glyph, St st, float glyphPx)
        {
            Color fg = theme.Icon;
            switch (st)
            {
                case St.Hover: Theme.Fill(g, r, BtnR, theme.IconBgHover); fg = theme.IconHover; break;
                case St.Pressed: Theme.Fill(g, r, BtnR, theme.IconBgPressed); fg = theme.IconPressed; break;
                case St.Selected:
                    Theme.Fill(g, r, BtnR, theme.Selected);
                {
                    float bw = Theme.Px(1, scale);
                    using (var lg = new LinearGradientBrush(r, theme.SelBorder1, theme.SelBorder2, LinearGradientMode.Vertical))
                    using (var pen = new Pen(lg, bw))
                        Theme.DrawStroke(g, RectangleF.Inflate(r, -bw / 2f, -bw / 2f), Math.Max(0, BtnR - bw / 2f), pen);
                }
                    fg = theme.IconSelected;
                    break;
                case St.Disabled: fg = theme.IconDisabled; break;
            }
            if (glyph != null) Glyphs.Draw(g, Gx(glyph), r, glyphPx, fg);
        }

        float G24 { get { return 24 * scale; } }
        float G20 { get { return 20 * scale; } }

        // Toolbar metrics: Md (normal) or Sm (compact) components, in design px
        float Z(float normal, float sm) { return compact ? sm : normal; }
        /// <summary>Toolbar / menu icon: Md 24 px glyph, or the Sm 20 px artwork in compact mode.</summary>
        float GIcon { get { return Z(24, 20) * scale; } }
        /// <summary>Chevron glyph: Sm 20 px (Md), or xSm 16 px (compact).</summary>
        float GChev { get { return Z(20, 16) * scale; } }
        string Chev { get { return compact ? "chevron.xs" : "chevron"; } }
        string Gx(string glyph) { return Glyphs.Size(glyph, compact); }
        /// <summary>Corner radius of buttons: 6 (Md) or 4 (Sm).</summary>
        int BtnR { get { return Sc(Z(6, 4)); } }
        /// <summary>Body text: Lato Regular 14 (Md) / 13 (Sm).</summary>
        Font BodyFont { get { return UiFont(Z(Ds.MdText, Ds.SmText)); } }

        void DrawItem(Graphics g, Item it)
        {
            Rectangle r = it.R;
            switch (it.Kind)
            {
                case Kind.Sep:
                {
                    int h = Sc(22), w = Math.Max(1, (int)Math.Round(scale));
                    using (var b = new SolidBrush(theme.Divider2))
                        g.FillRectangle(b, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
                    break;
                }

                case Kind.Icon:
                    DrawIconButton(g, r, it.Icon, StateOf(it, it.Toggle), GIcon);
                    break;

                case Kind.ToolMain:
                {
                    var shown = ToolsButtonTool();
                    var st = HiddenTools().Contains(tool) ? St.Selected : StateOf(it, false);
                    DrawIconButton(g, r, ToolGlyph(shown), st, GIcon);
                    break;
                }

                case Kind.SmallIcon:
                    if (it.Icon == "fontsize")   // Md 24 / Sm 20, each from its own glyph
                        Glyphs.Draw(g, compact ? "fontsize.sm" : "fontsize", r, Sc(Z(24, 20)), IsEnabled(it.Id) ? theme.IconSubtle : theme.IconDisabled);
                    else
                        Glyphs.Draw(g, Glyphs.Size(it.Icon, true), r, G20, IsEnabled(it.Id) ? theme.IconSubtle : theme.IconDisabled);
                    break;

                case Kind.Times:
                    Glyphs.Draw(g, "times", r, 16 * scale, theme.TextPrimary);
                    break;

                case Kind.Chevron:
                {
                    var st = StateOf(it, false);
                    if (it.Id == "toolsChev" && HiddenTools().Contains(tool))
                    {
                        // a tool from the chevron menu is active
                        Theme.Fill(g, r, BtnR, theme.Selected);
                        Glyphs.Draw(g, Chev, r, GChev, theme.IconSelected);
                        break;
                    }
                    if (st == St.Hover) Theme.Fill(g, r, BtnR, theme.IconBgHover);
                    else if (st == St.Pressed) Theme.Fill(g, r, BtnR, theme.IconBgPressed);
                    Glyphs.Draw(g, Chev, r, GChev, st == St.Disabled ? theme.IconDisabled : theme.IconSubtle);
                    break;
                }

                case Kind.Field:
                {
                    bool focused = focusField == it.Id;
                    theme.FieldSurface(g, r, BtnR, scale, focused ? Theme.FieldState.Active : hover == it ? Theme.FieldState.Hover : Theme.FieldState.Idle);
                    string t = focused ? fieldText : (it.Id == "w" ? sel.Width : sel.Height).ToString();
                    var tr = new Rectangle(r.X + Sc(8), r.Y, r.Width - Sc(16), r.Height);
                    var f = BodyFont;
                    if (focused && fieldFresh && fieldText.Length > 0)
                    {
                        var sz = g.MeasureString(fieldText, f, PointF.Empty, TextShape.Format);
                        using (var b = new SolidBrush(theme.TextSelect))
                            g.FillRectangle(b, tr.X - Sc(1), r.Y + Sc(6), sz.Width + Sc(2), r.Height - Sc(12));
                    }
                    DrawText(g, t, f, theme.TextPrimary, tr, StringAlignment.Near);
                    if (focused && !fieldFresh)
                    {
                        float tw = t.Length > 0 ? g.MeasureString(t, f, PointF.Empty, TextShape.Format).Width : 0;
                        int cw = (int)Theme.Px(1, scale), cx = (int)Math.Round(tr.X + tw + Sc(1));
                        using (var b = new SolidBrush(theme.TextPrimary))
                            g.FillRectangle(b, cx, r.Y + Sc(Z(7, 6)), cw, r.Height - Sc(Z(14, 12)));
                    }
                    break;
                }

                case Kind.Swatch:
                {
                    var st = StateOf(it, false);
                    int sw = Sc(Z(32, 28));
                    var b28 = new Rectangle(r.X + (r.Width - sw) / 2, r.Y + (r.Height - sw) / 2, sw, sw);
                    Color c = it.Id == "cur" ? S.DrawColor : it.Swatch;
                    bool selected = it.Id != "cur" && S.DrawColor.ToArgb() == it.Swatch.ToArgb();
                    DrawSwatch(g, b28, c, st == St.Hover ? 1 : st == St.Pressed ? 2 : 0, selected);
                    break;
                }

                case Kind.Value:
                {
                    string unit = it.Id == "op" ? "%" : "px";
                    bool focused = focusField == it.Id;
                    string num = focused ? fieldText : ValueOf(it.Id).ToString();
                    string v = num + unit;
                    var f = BodyFont;
                    if (focused)
                    {
                        // typing: the number is selected at first, then a caret after the typed digits
                        float full = g.MeasureString(v, f, PointF.Empty, TextShape.Format).Width;
                        float nw = num.Length > 0 ? g.MeasureString(num, f, PointF.Empty, TextShape.Format).Width : 0;
                        float x0 = r.X + (r.Width - full) / 2f;
                        if (fieldFresh && num.Length > 0)
                            using (var b = new SolidBrush(theme.TextSelect))
                                g.FillRectangle(b, x0 - Sc(1), r.Y + Sc(6), nw + Sc(2), r.Height - Sc(12));
                        else
                            using (var b = new SolidBrush(theme.TextPrimary))
                                g.FillRectangle(b, (int)Math.Round(x0 + nw), r.Y + Sc(Z(7, 6)), (int)Theme.Px(1, scale), r.Height - Sc(Z(14, 12)));
                    }
                    DrawText(g, v, f, IsEnabled(it.Id) ? theme.TextPrimary : theme.TextDisabled, r, StringAlignment.Center);
                    break;
                }

                case Kind.Mode:
                {
                    var st = StateOf(it, false);
                    Theme.Fill(g, r, BtnR, st == St.Hover ? theme.Overlay2 : st == St.Pressed ? theme.Overlay3 : theme.SurfaceSunken);
                    string t = it.Id == "blend" ? BlendLabel(S.Blend) : it.Id == "font" ? S.FontFamily : WeightLabel(S.TextWeight);
                    // Figma "Mode Input Component": padding 8, chevron 20 (Md) / 16 (Sm) at the right
                    int cw2 = (int)GChev;
                    var tr = new Rectangle(r.X + Sc(8), r.Y, r.Width - Sc(16) - cw2, r.Height);
                    DrawText(g, Ellipsize(g, t, BodyFont, tr.Width), BodyFont, theme.TextPrimary, tr, StringAlignment.Near);
                    var cr = new Rectangle(r.Right - Sc(8) - cw2, r.Y, cw2, r.Height);
                    Glyphs.Draw(g, Chev, cr, GChev, theme.IconSubtle);
                    break;
                }

                case Kind.TextButton:
                {
                    var st = StateOf(it, false);
                    if (st == St.Hover) Theme.Fill(g, r, BtnR, theme.Overlay1);
                    else if (st == St.Pressed) Theme.Fill(g, r, BtnR, theme.Overlay2);
                    Theme.StrokeInside(g, r, BtnR, theme.BorderMinor2, Theme.Px(1, scale));
                    DrawText(g, it.Text, LabelFont(Z(Ds.MdText, Ds.SmText)), st == St.Disabled ? theme.TextDisabled : theme.TextMinor, r, StringAlignment.Center);
                    break;
                }

                case Kind.CursorSize:
                {
                    int idx = it.Id[2] - '0';
                    var st = S.CursorSize == idx ? St.Selected : StateOf(it, false);
                    DrawIconButton(g, r, null, st, 0);
                    // Small / Medium / Large: the Figma "Cursor" / "Hand" icons at 16, 20 and 24 px
                    // (compact: 12, 14, 16 px), white body with a black outline in both themes
                    string kind = StampStyle == 1 ? "hand" : "cursor";
                    int[] sizes = compact ? new[] { 14, 17, 20 } : new[] { 16, 20, 24 };
                    Glyphs.Draw(g, compact || idx < 2 ? kind + ".sm" : kind, r, Sc(sizes[idx]), theme.Icon);
                    break;
                }
            }
        }

        /// <summary>Color swatch (Figma "Color"): 28 px hit area, 18 px dot with a 15 % black inner line, 1.5 px ring when selected.</summary>
        void DrawSwatch(Graphics g, Rectangle b28, Color c, int state, bool selected)
        {
            if (state == 1) Theme.Fill(g, b28, b28.Width / 2f, theme.IconBgHover);
            else if (state == 2) Theme.Fill(g, b28, b28.Width / 2f, theme.IconBgPressed);
            float cx = b28.X + b28.Width / 2f, cy = b28.Y + b28.Height / 2f;
            // Md: 18 px dot, 1.5 px ring at r 11; Sm: 14.4 px dot, 1.2 px ring at r 8.8
            if (selected)
            {
                float rr = Z(11f, 8.8f) * scale;
                using (var p = new Pen(theme.FocusOuter, Z(1.5f, 1.2f) * scale)) g.DrawEllipse(p, cx - rr, cy - rr, rr * 2, rr * 2);
            }
            float d = Z(18f, 14.4f) * scale;
            var dot = new RectangleF(cx - d / 2, cy - d / 2, d, d);
            using (var b = new SolidBrush(Color.FromArgb(255, c))) g.FillEllipse(b, dot);
            var inner = RectangleF.Inflate(dot, -Theme.Px(1, scale) / 2f, -Theme.Px(1, scale) / 2f);
            using (var p = new Pen(Color.FromArgb(38, 0, 0, 0), Theme.Px(1, scale))) g.DrawEllipse(p, inner);
        }

        static string ToolGlyph(Tool t)
        {
            switch (t)
            {
                case Tool.Line: return "line";
                case Tool.Polyline: return "polyline";
                case Tool.Pencil: return "pencil";
                case Tool.Rect: return "rect";
                case Tool.Ellipse: return "ellipse";
                case Tool.Text: return "text";
                case Tool.Cursor: return "cursor";
                case Tool.Hand: return "hand";
                case Tool.Eraser: return "eraser";
                default: return "move";
            }
        }

        bool IsActive(string id)
        {
            if (id.StartsWith("t:")) return tool.ToString() == id.Substring(2);
            if (id == "arrow") return S.LineArrow;
            if (id == "zoom") return zoomSticky;
            if (id == "dashed") return S.Dashed && !FilledNow;
            if (id == "filled") return S.Filled;
            if (id == "objmode") return S.IsObjectMode(tool);
            return false;
        }

        /// <summary>Filled mode applies to rectangles and ellipses; it disables dashes and thickness.</summary>
        bool FilledNow { get { return S.Filled && (PropTool == Tool.Rect || PropTool == Tool.Ellipse); } }

        bool IsEnabled(string id)
        {
            if (id == "undo") return undo.Count > 0 || (editing != null && editing.Text.Length > 0);
            if (id == "redo") return redo.Count > 0;
            if (id == "dashed" || id == "thI" || id == "th") return !FilledNow;
            if (id == "th-") return !FilledNow && S.Thickness > 1;
            if (id == "th+") return !FilledNow && S.Thickness < 40;
            if (id == "size-") return S.TextSize > 8;
            if (id == "size+") return S.TextSize < 200;
            if (id == "eraseall") return HasVisibleDrawings;
            if (id == "er-") return S.EraserSize > 4;
            if (id == "op-") return S.Opacity > 10;
            if (id == "op+") return S.Opacity < 100;
            if (id == "er+") return S.EraserSize < 200;
            return true;
        }

        Font UiFont(float px, int weight = 400) { return Res.GetFont("Lato", px * scale, weight); }
        Font LabelFont(float px) { return Res.GetFont("Lato", px * scale, 700); }

        /// <summary>Interface text (toolbars, menus, tooltips): ClearType, grid-fitted, on whole pixels.</summary>
        static void DrawText(Graphics g, string text, Font f, Color c, Rectangle r, StringAlignment h)
        {
            Theme.UiText(g, text, f, c, r, h);
        }

        static void FillRound(Graphics g, Rectangle r, int rad, Color c) { Theme.Fill(g, r, rad, c); }

        static GraphicsPath RoundRect(Rectangle r, int rad) { return Theme.Round(r, rad); }

        // =====================================================================
        //  Popups: tools, blend mode, text weight, palette, area size presets
        // =====================================================================

        class PRow
        {
            public string Glyph, Text, Right;
            public string Family;          // check list: draw the text in this font (font menu)
            public bool Checked, Current, Divider, Button;
            public bool IsSwatch; public Color Swatch;
            public Action Click;
            public Rectangle R;
        }

        class Popup
        {
            public string Id;
            public Item Anchor;
            public int Style;              // 0 = icon list, 1 = check list, 2 = palette column, 3 = text list (presets)
            public Rectangle R;
            public int Hover = -1, Pressed = -1;
            public readonly List<PRow> Rows = new List<PRow>();
            // scrolling (font menu): at most MaxRows rows tall, wheel / keys scroll, a thin knob at the right
            public int MaxRows, ScrollY, ContentH;
            public Rectangle View;         // area the rows are clipped to
            public bool Scrolls { get { return ContentH > View.Height && View.Height > 0; } }
        }

        Popup popup;
        bool toolsMenuOpen { get { return popup != null && popup.Id == "tools"; } }
        Rectangle menuRect { get { return popup == null ? Rectangle.Empty : popup.R; } }

        void ClosePopup()
        {
            if (popup == null) return;
            popup = null;
            Redraw(true);
        }

        void SetMenuOpen(bool open)
        {
            if (open) OpenPopup("tools", items.Find(q => q.Id == "toolsChev") ?? items.Find(q => q.Id == "tools"));
            else if (toolsMenuOpen) ClosePopup();
        }

        void OpenPopup(string id, Item anchor)
        {
            tipShow = false;
            if (popup != null && popup.Id == id) { ClosePopup(); return; }
            var p = new Popup { Id = id, Anchor = anchor };
            switch (id)
            {
                case "tools":
                    p.Style = 0;
                    foreach (var ht in HiddenTools())
                    {
                        var t = ht; var m = EntryOf(t);
                        p.Rows.Add(new PRow { Glyph = ToolGlyph(t), Text = L.T(m.Name), Right = m.Key, Current = tool == t, Click = () => SetTool(t) });
                    }
                    break;
                case "blend":
                    p.Style = 1;
                    foreach (BlendMode bm in Enum.GetValues(typeof(BlendMode)))
                    {
                        var mode = bm;
                        p.Rows.Add(new PRow { Text = BlendLabel(bm), Checked = S.Blend == bm, Click = () => SetBlend(mode) });
                    }
                    break;
                case "font":
                    p.Style = 1;
                    // the current and recent fonts, then every installed font A–Z; scrolls, type to jump
                    p.MaxRows = 14;
                    foreach (var f in FontMenuFamilies()) AddFontRow(p, f);
                    p.Rows.Add(new PRow { Divider = true });
                    foreach (var f in Res.FamilyNames())
                        if (!f.StartsWith("CopixyLabel", StringComparison.OrdinalIgnoreCase)) AddFontRow(p, f);
                    break;
                case "weight":
                    p.Style = 1;
                    foreach (int w in Res.FamilyWeights(S.FontFamily))
                    {
                        int ww = w;
                        p.Rows.Add(new PRow { Text = WeightLabel(w), Checked = S.TextWeight == w, Click = () => { S.TextWeight = ww; if (editing != null) editing.Weight = ww; Invalidate(sel); Redraw(true); } });
                    }
                    break;
                case "palette":
                    p.Style = 2;
                    foreach (var c in Theme.Accents)
                    {
                        var cc = c;
                        p.Rows.Add(new PRow { IsSwatch = true, Swatch = c, Checked = S.DrawColor.ToArgb() == c.ToArgb(), Click = () => SetColor(cc) });
                    }
                    break;
                case "presets":
                    p.Style = 3;
                    foreach (var pr in AreaPresets.List(S))
                    {
                        var size = pr;
                        p.Rows.Add(new PRow { Text = size.Width + " × " + size.Height, Right = AreaPresets.Ratio(size.Width, size.Height), Click = () => ApplyPresetSize(size) });
                    }
                    p.Rows.Add(new PRow { Divider = true });
                    p.Rows.Add(new PRow { Button = true, Glyph = "edit", Text = L.T("Edit sizes"), Click = EditPresets });
                    break;
            }
            popup = p;
            LayoutPopup();
            Redraw(true);
        }

        void LayoutPopup()
        {
            if (popup == null) return;
            var p = popup;
            int padV, padH, rowH, gap, w;
            switch (p.Style)
            {
                // Figma menus, Md / Sm: tools 184 / 176, mode 140 / 128, palette 40 / 36, presets 230 / 200
                case 0: padV = padH = Sc(Z(8, 4)); rowH = Sc(Z(32, 28)); gap = Sc(Z(4, 2)); w = Sc(Z(184, 176)); break;
                case 1: padV = padH = Sc(Z(8, 4)); rowH = Sc(Z(32, 28)); gap = 0; w = Sc(Z(140, 128)); break;
                case 2: padV = padH = Sc(4); rowH = Sc(Z(32, 28)); gap = 0; w = Sc(Z(40, 36)); break;
                default: padV = padH = Sc(Z(8, 4)); rowH = Sc(Z(32, 28)); gap = 0; w = Sc(Z(230, 200)); break;
            }
            if (p.Id == "font") w = Math.Max(Sc(Z(240, 220)), p.Anchor != null ? p.Anchor.R.Width + padH * 2 : 0);   // names end with "…"
            else if (p.Style != 2) w = Math.Max(w, PopupContentW(p) + padH * 2);   // longer translations widen the menu
            int h = padV * 2;
            for (int i = 0; i < p.Rows.Count; i++)
            {
                h += p.Rows[i].Divider ? Sc(17) : rowH;
                if (i > 0) h += gap;
            }
            p.ContentH = h - padV * 2;
            if (p.MaxRows > 0) h = Math.Min(h, padV * 2 + p.MaxRows * rowH);
            Rectangle a = p.Anchor != null ? p.Anchor.R : tbMain;
            // both bars count as one block: a menu never covers the other bar
            Rectangle bar = tbProp.IsEmpty ? tbMain : Rectangle.Union(tbMain, tbProp);
            var mon = Screen.FromPoint(new Point(a.X + vs.X, a.Y + vs.Y)).Bounds;
            mon.Offset(-vs.X, -vs.Y);
            int x = p.Style == 2 ? a.X + a.Width / 2 - w / 2 : a.X - padH;
            if (p.Anchor != null && (p.Anchor.Id == "toolsChev" || p.Anchor.Id == "presets"))
            {
                var first = p.Anchor.Id == "toolsChev" ? p.Anchor : items.Find(q => q.Id == "w");
                if (first != null) x = first.R.X - padH;
            }
            x = Math.Max(mon.Left + 2, Math.Min(x, mon.Right - w - 2));
            // open away from the frame: below a bar that is below the frame, above otherwise
            bool down = !(tbAbove || tbInside);
            int y = down ? bar.Bottom + Sc(6) : bar.Top - Sc(6) - h;
            if (y + h > mon.Bottom) y = bar.Top - Sc(6) - h;
            if (y < mon.Top) y = Math.Min(bar.Bottom + Sc(6), mon.Bottom - h - 2);
            p.R = new Rectangle(x, y, w, h);
            p.View = new Rectangle(x, y + padV, w, h - padV * 2);
            p.ScrollY = Math.Max(0, Math.Min(p.ScrollY, p.ContentH - p.View.Height));
            int yy = y + padV - p.ScrollY;
            for (int i = 0; i < p.Rows.Count; i++)
            {
                if (i > 0) yy += gap;
                int rh = p.Rows[i].Divider ? Sc(17) : rowH;
                p.Rows[i].R = new Rectangle(x + padH, yy, w - padH * 2, rh);
                yy += rh;
            }
        }

        /// <summary>Font of a check-list row: the UI font, or the row's own family (font menu: each name in its face).</summary>
        Font RowFont(PRow row) { return row.Family == null ? BodyFont : Res.GetFont(row.Family, Z(Ds.MdText, Ds.SmText) * scale, 400); }

        /// <summary>Width the rows need (device px), laid out as DrawPopup draws them.</summary>
        int PopupContentW(Popup p)
        {
            int need = 0;
            using (var g = CreateGraphics())
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                Func<string, Font, int> tw = (s, f) => s == null ? 0 : (int)Math.Ceiling(g.MeasureString(s, f, PointF.Empty, TextShape.Format).Width);
                foreach (var row in p.Rows)
                {
                    if (row.Divider || row.IsSwatch) continue;
                    int w;
                    if (row.Button) w = Sc(12) + (int)GChev + Sc(8) + tw(row.Text, LabelFont(Z(Ds.MdText, Ds.SmText))) + Sc(12);
                    else if (p.Style == 1) w = Sc(32) + tw(row.Text, RowFont(row)) + Sc(12);
                    else
                    {
                        w = Sc(12) + (row.Glyph != null ? (int)GIcon + Sc(8) : 0) + tw(row.Text, BodyFont) + Sc(12);
                        if (row.Right != null) w += Sc(16) + tw(row.Right, BodyFont);
                    }
                    need = Math.Max(need, w);
                }
            }
            return need;
        }

        int PopupRowAt(Point pt)
        {
            if (popup == null || !popup.R.Contains(pt) || (popup.Scrolls && !popup.View.Contains(pt))) return -1;
            for (int i = 0; i < popup.Rows.Count; i++)
                if (!popup.Rows[i].Divider && popup.Rows[i].R.Contains(pt)) return i;
            return -1;
        }

        void DrawPopup(Graphics g)
        {
            if (popup == null) return;
            var p = popup;
            theme.Panel(g, p.R, Sc(8), scale, 4);
            var clip = g.Clip;
            if (p.Scrolls)
            {
                g.SetClip(p.View);
                // knob (Scroll-Vertical, idle): 4 wide, 2 from the right edge
                int kh = Math.Max(Sc(24), p.View.Height * p.View.Height / p.ContentH);
                int ky = p.View.Y + (p.View.Height - kh) * p.ScrollY / Math.Max(1, p.ContentH - p.View.Height);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.Fill(g, new Rectangle(p.R.Right - Sc(6), ky, Sc(4), kh), Sc(2), theme.ScrollKnob);
            }
            for (int i = 0; i < p.Rows.Count; i++)
            {
                var row = p.Rows[i];
                var r = row.R;
                if (p.Scrolls && !r.IntersectsWith(p.View)) continue;
                bool hov = p.Hover == i, prs = p.Pressed == i && hov;
                if (row.Divider)
                {
                    int lw = Math.Max(1, (int)Math.Round(scale));
                    using (var b = new SolidBrush(theme.Divider2)) g.FillRectangle(b, r.X, r.Y + Sc(8), r.Width, lw);
                    continue;
                }
                if (row.IsSwatch)
                {
                    int sw = Sc(Z(32, 28));
                    var b28 = new Rectangle(r.X + (r.Width - sw) / 2, r.Y, sw, sw);
                    DrawSwatch(g, b28, row.Swatch, prs ? 2 : hov ? 1 : 0, row.Checked);
                    continue;
                }
                if (row.Button)
                {
                    // Figma Button, Outlined, Md / Sm: icon 20 / 16, gap 8, Lato Bold 14 / 13
                    if (prs) Theme.Fill(g, r, BtnR, theme.Overlay2);
                    else if (hov) Theme.Fill(g, r, BtnR, theme.Overlay1);
                    Theme.StrokeInside(g, r, BtnR, theme.BorderMinor2, Theme.Px(1, scale));
                    var lf = LabelFont(Z(Ds.MdText, Ds.SmText));
                    float gi = GChev;
                    string bg = compact && Glyphs.Has(row.Glyph + ".xs") ? row.Glyph + ".xs" : row.Glyph;
                    float tw = g.MeasureString(row.Text, lf, PointF.Empty, TextShape.Format).Width;
                    float total = gi + Sc(8) + tw;
                    float gx = r.X + (r.Width - total) / 2f;
                    Glyphs.Draw(g, bg, new RectangleF(gx, r.Y, gi, r.Height), gi, theme.TextMinor);
                    DrawText(g, row.Text, lf, theme.TextMinor, new Rectangle((int)(gx + gi + Sc(8)), r.Y, (int)tw + Sc(4), r.Height), StringAlignment.Near);
                    continue;
                }
                if (prs) Theme.Fill(g, r, Sc(4), theme.Overlay3);
                else if (hov) Theme.Fill(g, r, Sc(4), theme.Overlay2);
                else if (row.Current) Theme.Fill(g, r, Sc(4), theme.Overlay1);
                if (p.Style == 1)
                {
                    // Figma "List Check": check xSm 16 at 8, text at 32 (gap 8), Lato 14 / 13
                    if (row.Checked) Glyphs.Draw(g, "check.xs", new RectangleF(r.X + Sc(8), r.Y, Sc(16), r.Height), Sc(16), theme.Icon);
                    var rf = RowFont(row);
                    DrawText(g, Ellipsize(g, row.Text, rf, r.Width - Sc(44)), rf, theme.TextPrimary, new Rectangle(r.X + Sc(32), r.Y, r.Width - Sc(44), r.Height), StringAlignment.Near);
                }
                else
                {
                    int tx = r.X + Sc(12);
                    if (row.Glyph != null)
                    {
                        Glyphs.Draw(g, Gx(row.Glyph), new RectangleF(tx, r.Y, GIcon, r.Height), GIcon, theme.Icon);
                        tx += (int)GIcon + Sc(8);
                    }
                    DrawText(g, row.Text, BodyFont, theme.TextPrimary, new Rectangle(tx, r.Y, r.Right - Sc(12) - tx, r.Height), StringAlignment.Near);
                    if (row.Right != null)
                        DrawText(g, row.Right, BodyFont, theme.TextSecondary, new Rectangle(r.X, r.Y, r.Width - Sc(12), r.Height), StringAlignment.Far);
                }
            }
            g.Clip = clip;
        }

        // =====================================================================
        //  Toolbar layout
        // =====================================================================

        /// <param name="gap">space before the item in design px; -1 = automatic: the bar gap (4),
        /// plus the 2 px right padding of a group that ends, plus the 4 px left padding of a group that starts</param>
        Item AddItem(int row, Kind kind, string id, float width, string icon = null, string tip = null, string text = null, float gap = -1, string group = null, bool toggle = false)
        {
            tip = L.T(tip); text = L.T(text);   // English in the code, translated here
            if (gap < 0)
            {
                Item prev = null;
                for (int i = items.Count - 1; i >= 0; i--) if (items[i].Row == row) { prev = items[i]; break; }
                gap = 4;
                if (prev != null && prev.Group != null && prev.Group != group) gap += (int)Z(0, 2);
                if (group != null && (prev == null || prev.Group != group)) gap += 4;
            }
            var it = new Item { Row = row, Kind = kind, Id = id, Icon = icon, Tip = tip, Text = text, Gap = gap, Group = group, Toggle = toggle, R = new Rectangle(0, 0, Sc(width), 0) };
            items.Add(it);
            return it;
        }

        /// <summary>A sunken "icon − value +" group (Figma "Thickness" / "Opacity").</summary>
        void AddStepper(string id, string glyph, float valueW, string tipMinus, string tipPlus, float iconW = 20)
        {
            AddItem(1, Kind.SmallIcon, id + "I", iconW, glyph, group: id);
            AddItem(1, Kind.Icon, id + "-", Z(32, 28), "minus", tipMinus, gap: (int)Z(4, 2), group: id);
            AddItem(1, Kind.Value, id, valueW, gap: 2, group: id);
            AddItem(1, Kind.Icon, id + "+", Z(32, 28), "plus", tipPlus, gap: 2, group: id);
        }

        /// <summary>Cuts a text to fit <paramref name="w"/> device px, ending with "…".</summary>
        static string Ellipsize(Graphics g, string s, Font f, int w)
        {
            if (string.IsNullOrEmpty(s) || g.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic).Width <= w) return s;
            for (int n = s.Length - 1; n > 0; n--)
            {
                string t = s.Substring(0, n).TrimEnd() + "…";
                if (g.MeasureString(t, f, PointF.Empty, StringFormat.GenericTypographic).Width <= w) return t;
            }
            return "…";
        }

        /// <summary>Width of a text at the current scale, in design px.</summary>
        int DesignTextW(string s, Font f)
        {
            using (var g = CreateGraphics())
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                return (int)Math.Ceiling(g.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic).Width / scale);
            }
        }

        /// <summary>Mode input (blend / weight): 120 as designed, wider when a translated option doesn't fit
        /// (padding 8, text, 8, chevron 20 / 16, 8).</summary>
        float ModeW<T>(IEnumerable<T> options, Func<T, string> name, float min = 120)
        {
            int w = 0;
            foreach (var o in options) { var n = name(o); w = Math.Max(w, DesignTextW(n == null ? "" : L.T(n), BodyFont)); }
            return Math.Max(min, w + 8 + 8 + (int)Z(20, 16) + 8);
        }

        /// <summary>Blend mode name for the UI; "Blend mode: Normal" lets a language word it apart from the "Normal" toolbar size.</summary>
        static string BlendLabel(BlendMode m) { string n = Compositor.Name(m); return L.T("Blend mode: " + n, L.T(n)); }

        /// <summary>Font weight name for the UI ("Light", "Bold"…), translated with its own context.</summary>
        static string WeightLabel(int w) { string n = Res.WeightName(w); return L.T("Font weight: " + n, n); }

        void BuildItems()
        {
            items.Clear();
            // --- main bar ---
            AddItem(0, Kind.Field, "w", 60, tip: "Width, px — type a number and press Enter", gap: 0);
            AddItem(0, Kind.Times, "x", 16);
            AddItem(0, Kind.Field, "h", 60, tip: "Height, px — type a number and press Enter");
            AddItem(0, Kind.Chevron, "presets", Z(20, 16), tip: "Screenshot area sizes");
            // Settings → Tools: the visible tools in the user's order, the rest under the tools button + chevron
            bool firstTool = true;
            foreach (var t in BarTools())
            {
                var m = EntryOf(t);
                AddItem(0, Kind.Icon, "t:" + t, Z(32, 28), ToolGlyph(t), L.T(m.Name) + " (" + m.Key + ")", gap: firstTool ? 4 : 0, toggle: true);
                firstTool = false;
            }
            if (HiddenTools().Count > 0)
            {
                // only the chevron: the hidden tools are in its menu (it is highlighted while one of them is active)
                AddItem(0, Kind.Chevron, "toolsChev", Z(20, 16), tip: "More drawing tools", gap: firstTool ? 4 : 0);
            }
            AddItem(0, Kind.Sep, "", 1);
            AddItem(0, Kind.Icon, "t:None", Z(32, 28), "move", "Move area (M)", toggle: true);
            AddItem(0, Kind.Icon, "t:Eraser", Z(32, 28), "eraser", "Eraser (E)", toggle: true);
            AddItem(0, Kind.Icon, "zoom", Z(32, 28), "zoom", "Magnifier (or hold Z)\nRight-click to exit", toggle: true);
            AddItem(0, Kind.Icon, "undo", Z(32, 28), "undo", "Undo (Ctrl+Z)");
            AddItem(0, Kind.Icon, "redo", Z(32, 28), "redo", "Redo (Ctrl+Y)");
            AddItem(0, Kind.Sep, "", 1);
            AddItem(0, Kind.Icon, "settings", Z(32, 28), "settings", "Settings");
            AddItem(0, Kind.Icon, "close", Z(32, 28), "close", "Close (Esc)");
            AddItem(0, Kind.Icon, "save", Z(32, 28), "save", "Save (Ctrl+S)\nCtrl+click — without dialog\nShift+click — with a delay\nCtrl+Shift+click — with a delay, without dialog");
            AddItem(0, Kind.Icon, "copy", Z(32, 28), "copy", "Copy to clipboard (Ctrl+C)\nShift+click — with a delay");

            // --- options bar ---
            if (!ShowProp) return;
            Tool pt = PropTool;   // a selected object shows its own options
            if (pt == Tool.Cursor || pt == Tool.Hand)
            {
                AddItem(1, Kind.CursorSize, "cs0", Z(32, 28), tip: "Small — 24 px", gap: 0);
                AddItem(1, Kind.CursorSize, "cs1", Z(32, 28), tip: "Medium — 40 px", gap: 0);
                AddItem(1, Kind.CursorSize, "cs2", Z(32, 28), tip: "Large — 64 px", gap: 0);
                return;
            }
            if (tool == Tool.Eraser)
            {
                AddStepper("er", "eraser", Z(40, 37), "Smaller (mouse wheel)", "Bigger (mouse wheel)");
                AddItem(1, Kind.TextButton, "eraseall", Math.Max(Z(84, 76), DesignTextW(L.T("Erase all"), LabelFont(Z(Ds.MdText, Ds.SmText))) + 24), tip: "Erase all drawings (Delete)", text: "Erase all");
                return;
            }
            // colors
            AddItem(1, Kind.Swatch, "cur", Z(32, 28), tip: "Color — click for the palette", gap: 0);   // the swatch itself opens the palette
            AddItem(1, Kind.Icon, "custom", Z(32, 28), "palette", "Custom color…", gap: 0);
            AddItem(1, Kind.Sep, "", 1);
            if (tool == Tool.Text)
            {
                // Figma "Options bar - Text - Md / Sm": font 128 / 112 (long names end with "…"), weight 128 / 112,
                // then "Text size": Font-Size icon 24 / 20, value 38 / 33
                AddItem(1, Kind.Mode, "font", Z(128, 112), tip: "Font");
                AddItem(1, Kind.Mode, "weight", ModeW(new[] { 300, 400, 500, 600, 700 }, WeightLabel, Z(128, 112)), tip: "Font weight");
                AddStepper("size", "fontsize", Z(38, 33), "Smaller (mouse wheel)", "Bigger (mouse wheel)", Z(24, 20));
            }
            else
            {
                bool rf = pt == Tool.Rect || pt == Tool.Ellipse;
                if (pt == Tool.Line || pt == Tool.Polyline)
                    AddItem(1, Kind.Icon, "arrow", Z(32, 28), "arrowhead", "Arrowhead on/off (A)", toggle: true);
                if (rf)
                    AddItem(1, Kind.Icon, "filled", Z(32, 28), pt == Tool.Rect ? "rect-filled" : "ellipse-filled", "Filled shape on/off (F)", toggle: true);
                if (pt == Tool.Line || pt == Tool.Polyline || rf)
                    AddItem(1, Kind.Icon, "dashed", Z(32, 28), "line-dashed", "Dashed on/off (D)", toggle: true);
                if (IsShapeTool(tool))
                    AddItem(1, Kind.Icon, "objmode", Z(32, 28), "object-mode", "Object Mode on/off (B)\nMove, resize and edit what you have drawn", toggle: true);
                AddStepper("th", "thickness", Z(40, 37), "Thinner (mouse wheel)", "Thicker (mouse wheel)");
            }
            AddStepper("op", "opacity", Z(36, 34), "Less opaque (keys 1…0)", "More opaque (keys 1…0)");
            AddItem(1, Kind.Mode, "blend", ModeW((BlendMode[])Enum.GetValues(typeof(BlendMode)), BlendLabel), tip: "Blend mode");
        }

        void LayoutToolbar()
        {
            if (!hasSel || sel.Width <= 0 || sel.Height <= 0)
            {
                items.Clear(); tbMain = tbProp = Rectangle.Empty; popup = null; return;
            }
            var selScr = new Rectangle(sel.X + vs.X, sel.Y + vs.Y, sel.Width, sel.Height);
            Screen scr = Screen.FromRectangle(selScr);
            Rectangle mon = scr.Bounds;
            mon.Offset(-vs.X, -vs.Y);
            scale = Native.ScaleAt(new Point(scr.Bounds.X + scr.Bounds.Width / 2, scr.Bounds.Y + scr.Bounds.Height / 2));
            compact = S.UiSize == 1;

            BuildItems();
            int pad = Sc(4), gap = Sc(8), rowGap = Sc(8);
            int B = Sc(Z(32, 28));
            rowH = B + pad * 2;
            int[] widths = new int[2];
            bool[] firstInRow = { true, true };
            foreach (var it in items)
            {
                int gp = firstInRow[it.Row] ? 0 : Sc(it.Gap);
                if (firstInRow[it.Row] && it.Group != null) gp = Sc(4);
                firstInRow[it.Row] = false;
                it.GapPx = gp;
                widths[it.Row] += gp + it.R.Width;
            }
            int mainW = widths[0] + pad * 2, propW = widths[1] + pad * 2;
            bool prop = ShowProp && widths[1] > 0;
            int needH = rowH + (prop ? rowGap + rowH : 0);

            int mainY, propY;
            tbAbove = tbInside = false;
            if (sel.Bottom + gap + needH <= mon.Bottom)
            {
                mainY = sel.Bottom + gap; propY = mainY + rowH + rowGap;
            }
            else if (sel.Top - gap - needH >= mon.Top)
            {
                tbAbove = true;
                mainY = sel.Top - gap - rowH; propY = mainY - rowGap - rowH;
            }
            else
            {
                tbInside = true;
                mainY = Math.Min(sel.Bottom, mon.Bottom) - gap - rowH; propY = mainY - rowGap - rowH;
            }

            // align to the frame's right edge by default; if it doesn't fit on the left, align to the left edge
            bool right = sel.Right - mainW >= mon.Left;
            int mainX = right ? sel.Right - mainW : sel.Left;
            int propX = right ? sel.Right - propW : sel.Left;
            mainX = Math.Max(mon.Left + 2, Math.Min(mainX, mon.Right - mainW - 2));
            propX = Math.Max(mon.Left + 2, Math.Min(propX, mon.Right - propW - 2));

            tbMain = new Rectangle(mainX, mainY, mainW, rowH);
            tbProp = prop ? new Rectangle(propX, propY, propW, rowH) : Rectangle.Empty;

            int[] x = { mainX + pad, propX + pad };
            int[] y = { mainY + pad, propY + pad };
            foreach (var it in items)
            {
                x[it.Row] += it.GapPx;
                it.R = new Rectangle(x[it.Row], y[it.Row], it.R.Width, B);
                x[it.Row] += it.R.Width;
            }
            if (hover != null && !items.Contains(hover)) { hover = null; tipShow = false; }
            if (popup != null)
            {
                if (popup.Anchor != null)
                {
                    var na = items.Find(q => q.Id == popup.Anchor.Id && q.Row == popup.Anchor.Row);
                    if (na == null) popup = null; else popup.Anchor = na;
                }
                LayoutPopup();
            }
            UpdateTipRect();
        }

        void UpdateTipRect()
        {
            tipRect = Rectangle.Empty;
            if (hover == null || hover.Tip == null) return;
            using (var g = CreateGraphics())
            {
                // each line 16 high, 4 above and below; as wide as the longest line + 9 on each side
                var lines = hover.Tip.Split('\n');
                float lw = 0;
                foreach (var ln in lines) lw = Math.Max(lw, g.MeasureString(ln, UiFont(12)).Width);
                int w = (int)lw + Sc(18), h = lines.Length * Sc(16) + Sc(8);
                int x = hover.R.X + hover.R.Width / 2 - w / 2;
                // main row: tooltip toward the frame; properties row: away from it
                bool down = hover.Row == 0 ? (tbAbove || tbInside) : !(tbAbove || tbInside);
                if (tbInside && hover.Row == 0) down = false;
                Rectangle row = hover.Row == 0 ? tbMain : tbProp;
                int y = down ? row.Bottom + Sc(6) : row.Top - Sc(6) - h;
                var mon = Screen.FromPoint(new Point(hover.R.X + vs.X, hover.R.Y + vs.Y)).Bounds;
                mon.Offset(-vs.X, -vs.Y);
                x = Math.Max(mon.Left + 2, Math.Min(x, mon.Right - w - 2));
                if (y < mon.Top) y = row.Bottom + Sc(6);
                if (y + h > mon.Bottom) y = row.Top - Sc(6) - h;
                tipRect = new Rectangle(x, y, w, h);
            }
        }

        void UpdateBadge()
        {
            int w = Sc(110), h = Sc(28);
            using (var g = CreateGraphics())
                w = (int)g.MeasureString(sel.Width + " × " + sel.Height, UiFont(13)).Width + Sc(24);
            int y = sel.Top - h - Sc(8);
            if (y < 0) y = sel.Top + Sc(8);
            // the top-left corner holds the coordinates, so the size goes to the top-right
            int x = S.ShowCoords ? Math.Max(0, sel.Right - w) : sel.Left;
            if (S.ShowCoords && drag == DragMode.Resize)
            {
                // a narrow frame: keep the size clear of the coordinates
                LayoutCoords();
                if (!coordY.IsEmpty && coordY.Right + Sc(4) > x && coordY.Bottom > y && coordY.Top < y + h) x = coordY.Right + Sc(4);
            }
            badgeRect = new Rectangle(x, y, w, h);
        }

        Rectangle OverlayBounds()
        {
            Rectangle r = Rectangle.Empty;
            int sh = Sc(30);
            if (hasSel)
            {
                r = Rectangle.Inflate(sel, Sc(12), Sc(12));
                if (!tbMain.IsEmpty) r = Rectangle.Union(r, Rectangle.Inflate(tbMain, sh, sh));
                if (!tbProp.IsEmpty) r = Rectangle.Union(r, Rectangle.Inflate(tbProp, sh, sh));
                if (popup != null) r = Rectangle.Union(r, Rectangle.Inflate(popup.R, sh, sh));
                if (!tipRect.IsEmpty) r = Rectangle.Union(r, Rectangle.Inflate(tipRect, 2, 2));
                if (!badgeRect.IsEmpty) r = Rectangle.Union(r, Rectangle.Inflate(badgeRect, sh, sh));
            }
            return r;
        }

        /// <summary>Re-layout the toolbar and repaint the changed area.</summary>
        void Redraw(bool relayout = false)
        {
            if (relayout) LayoutToolbar();
            if (drag == DragMode.Create || drag == DragMode.Resize) UpdateBadge(); else badgeRect = Rectangle.Empty;
            Rectangle nb = OverlayBounds();
            Rectangle inv = lastOverlay.IsEmpty ? nb : (nb.IsEmpty ? lastOverlay : Rectangle.Union(lastOverlay, nb));
            if (!inv.IsEmpty) Invalidate(inv);
            lastOverlay = nb;
            RefreshCoords();
        }

        // =====================================================================
        //  Mouse
        // =====================================================================

        Item HitItem(Point p)
        {
            if (!hasSel || drag != DragMode.None) return null;
            if (!tbMain.Contains(p) && !tbProp.Contains(p)) return null;
            foreach (var it in items)
                if (it.R.Contains(p) && it.Kind != Kind.Sep && it.Kind != Kind.Times && it.Kind != Kind.SmallIcon && (it.Kind != Kind.Value || IsEnabled(it.Id))) return it;
            return null;
        }

        bool OnToolbar(Point p) { return hasSel && (tbMain.Contains(p) || tbProp.Contains(p)); }

        Point[] HandlePoints()
        {
            int l = sel.Left, t = sel.Top, r = sel.Right, b = sel.Bottom, cx = (l + r) / 2, cy = (t + b) / 2;
            return new[] { new Point(l, t), new Point(cx, t), new Point(r, t), new Point(r, cy),
                           new Point(r, b), new Point(cx, b), new Point(l, b), new Point(l, cy) };
        }

        int HitHandle(Point p)
        {
            if (!hasSel) return -1;
            int t = Math.Max(5, Sc(7));
            var pts = HandlePoints();
            foreach (int i in new[] { 0, 2, 4, 6, 1, 3, 5, 7 })
                if (Math.Abs(p.X - pts[i].X) <= t && Math.Abs(p.Y - pts[i].Y) <= t) return i;
            int e = Math.Max(4, Sc(5));
            bool inX = p.X >= sel.Left && p.X <= sel.Right;
            bool inY = p.Y >= sel.Top && p.Y <= sel.Bottom;
            if (inX && Math.Abs(p.Y - sel.Top) <= e) return 1;
            if (inX && Math.Abs(p.Y - sel.Bottom) <= e) return 5;
            if (inY && Math.Abs(p.X - sel.Left) <= e) return 7;
            if (inY && Math.Abs(p.X - sel.Right) <= e) return 3;
            return -1;
        }

        static Cursor HandleCursor(int h)
        {
            switch (h)
            {
                case 0: case 4: return Cursors.SizeNWSE;
                case 2: case 6: return Cursors.SizeNESW;
                case 1: case 5: return Cursors.SizeNS;
                default: return Cursors.SizeWE;
            }
        }

        void UpdateCursor(Point p)
        {
            Cursor c;
            if (OnToolbar(p)) { var vi = HitItem(p); c = vi != null && vi.Kind == Kind.Value ? Cursors.IBeam : Cursors.Default; }
            else if (!hasSel) c = Cursors.Cross;
            else if (spaceHeld || drag == DragMode.Move) c = Cursors.SizeAll;
            else if (ObjectsInteractive && IsLive(hoverObj) && hoverObj != editing && ObjCloseRect(hoverObj).Contains(p)) c = Cursors.Hand;
            else if (editing != null && ObjRect(editing).Contains(p)) c = Cursors.SizeAll;
            else if (HandleAt(p) >= 0) c = CursorOfHandle(HandleAt(p));
            else if (tool == Tool.Eraser && drag == DragMode.None && sel.Contains(p) && OverObject(p)) c = Cursors.No;   // objects are not erased
            else if (!(cur is PolylineShape) && ObjectAt(p) != null)
            {
                // hand: a click selects it (whatever the tool); arrows: it can be dragged
                c = ObjectAt(p) != selObj && tool != Tool.None ? Cursors.Hand : Cursors.SizeAll;
            }
            else
            {
                int h = HitHandle(p);
                if (h >= 0) c = HandleCursor(h);
                else if (sel.Contains(p))
                    c = tool == Tool.None ? Cursors.SizeAll : tool == Tool.Text ? Cursors.IBeam : Cursors.Cross;
                else c = tool == Tool.None ? Cursors.Cross : Cursors.Default;
            }
            if (Cursor != c) Cursor = c;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Point p = e.Location;
            lastMouse = p;

            if (e.Button == MouseButtons.Right)
            {
                if (drag != DragMode.None) return;
                if (popup != null) { ClosePopup(); return; }
                if (tool == Tool.Polyline && cur is PolylineShape) { FinishPolyline(); return; }
                if (zoomSticky) { SetZoomSticky(false); return; }   // exit the magnifier; the previous tool stays active
                if (editing != null) { CommitText(); Redraw(true); return; }
                if (!hasSel) { Close(); return; }
                if (tool != Tool.None) { SetTool(Tool.None, false); return; }   // a step towards closing, not a choice of Move
                if (selObj != null) { SelectObj(null); return; }
                Close();
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            if (popup != null)
            {
                if (popup.R.Contains(p))
                {
                    popup.Pressed = PopupRowAt(p);
                    Invalidate(Rectangle.Inflate(popup.R, 2, 2));
                    return;
                }
                var hb = HitItem(p);
                if (hb == null || hb != popup.Anchor) { ClosePopup(); if (hb == null) return; }   // click outside — just close
            }

            if (CoordsEditable && (coordX.Contains(p) || coordY.Contains(p)))
            {
                string id = coordX.Contains(p) ? "x" : "y";
                if (focusField != null && focusField != id) ApplyField();
                FocusField(id);
                return;
            }

            var it = HitItem(p);
            if (focusField != null && (it == null || (it.Kind != Kind.Field && it.Kind != Kind.Value))) ApplyField();
            if (it != null)
            {
                pressedItem = it;
                Invalidate(Rectangle.Inflate(it.R, 2, 2));
            }
            if (it != null && it.Id == "tools")
            {
                tipShow = false;
                // icon: quick click selects the last tool, long press opens the menu
                if (popup != null) ClosePopup();
                toolsPress = true;
                longPress.Stop();
                longPress.Start();
                return;
            }
            if (it != null) { ClickItem(it); return; }
            if (OnToolbar(p)) return;

            if (spaceHeld && hasSel)
            {
                // Space + drag moves the frame with any tool
                if (editing != null) CommitText();
                tipShow = false; hover = null;
                dragStart = p;
                selStart = sel;
                drag = DragMode.Move;
                return;
            }

            if (editing != null)
            {
                // drag the text while it is being typed
                if (ObjRect(editing).Contains(p)) { BeginObjDrag(editing, p); return; }
                CommitText();
                if (ObjectAt(p) == null)
                {
                    if (tool == Tool.Text && hasSel && sel.Contains(p)) StartText(p);
                    Redraw(true);
                    return;
                }
            }

            pickObj = null;
            if (!(cur is PolylineShape))
            {
                if (PressHandle(p)) return;
                if (tool == Tool.Eraser && sel.Contains(p) && OverObject(p)) return;
                if (ObjectsInteractive && !IgnoreObjects && IsLive(hoverObj) && ObjCloseRect(hoverObj).Contains(p)) { DeleteObject(hoverObj); return; }
                var o = ObjectAt(p);
                if (o is TextShape && IsShapeTool(tool))
                {
                    if (tool == Tool.Polyline) { SelectObj(null); StartEditExisting((TextShape)o); return; }
                    pickObj = o;
                }
                else if (o != null && !(o is TextShape))
                {
                    if (!IsShapeTool(tool)) SelectObj(o);
                    if (o == selObj) { BeginObjDrag(o, p); InvalidateObj(o); return; }
                    if (tool == Tool.Polyline) { SelectObj(o); return; }   // this tool works with clicks: the first one selects
                    pickObj = o;
                }
            }

            if (ObjectsInteractive)
            {
                var hit = ObjectAt(p);
                if (hit != null) { SelectObj(null); BeginObjDrag(hit, p); return; }
            }

            bool deselected = selObj != null && !IgnoreObjects;
            tipShow = false; hover = null;
            dragStart = p;
            selStart = sel;

            if (!hasSel)
            {
                drag = DragMode.Create;
                hasSel = true;
                sel = new Rectangle(p, Size.Empty);
                Redraw(true);
                return;
            }

            if (tool == Tool.Polyline && (cur is PolylineShape || sel.Contains(p))) { SelectObj(null); PolylineClick(p); return; }

            int h = HitHandle(p);
            if (h >= 0) { pickObj = null; drag = DragMode.Resize; handle = h; Redraw(true); return; }

            SelectObj(null);
            if (sel.Contains(p))
            {
                if (tool == Tool.None) { drag = DragMode.Move; return; }
                if (tool == Tool.Text) { StartText(p); Redraw(true); return; }
                if (IsStampTool) { if (!deselected) PlaceStamp(p); return; }   // a click beside the selected cursor only deselects it
                StartShape(p);
                clickOnly = deselected;
                return;
            }

            if (tool == Tool.None)
            {
                // new selection
                drag = DragMode.Create;
                sel = new Rectangle(p, Size.Empty);
                Redraw(true);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point p = e.Location;
            if (ZoomActive)
            {
                Invalidate(LoupeRect(lastMouse));
                Invalidate(LoupeRect(p));
            }
            if (tool == Tool.Eraser && hasSel)
            {
                Invalidate(EraserCursorRect(lastMouse));
                Invalidate(EraserCursorRect(p));
            }
            if (S.Precision && p != lastMouse)
            {
                InvalidatePrecision(lastMouse);
                InvalidatePrecision(p);
            }
            lastMouse = p;
            if (ZoomActive) SyncLoupe();
            if (CoordsVisible)
            {
                string ch = CoordsEditable ? (coordX.Contains(p) ? "x" : coordY.Contains(p) ? "y" : null) : null;
                if (ch != coordHot) { coordHot = ch; Invalidate(Rectangle.Inflate(Rectangle.Union(coordX, coordY), 4, 4)); }
                if (CoordsOfCursor) RefreshCoords();
            }
            if (drag != DragMode.None) { DragTo(p); return; }
            if (coordHot != null) { Cursor = Cursors.Default; return; }

            if (!hasSel) { UpdateCursor(p); return; }

            if (popup != null)
            {
                int mh = PopupRowAt(p);
                if (mh != popup.Hover) { popup.Hover = mh; Invalidate(Rectangle.Inflate(popup.R, 2, 2)); }
                if (popup.R.Contains(p)) { if (Cursor != Cursors.Default) Cursor = Cursors.Default; return; }
            }
            if (tool == Tool.Polyline && cur is PolylineShape && !OnToolbar(p)) { UpdatePolyline(p); UpdateCursor(p); return; }

            if (ObjectsInteractive && !OnToolbar(p))
            {
                if (!(IsLive(hoverObj) && ObjCloseRect(hoverObj).Contains(p)))
                {
                    var o = ObjectAt(p);
                    SetHoverObj(o != null && o.Obj ? null : o);   // shapes show their handles when they are selected
                }
            }
            else SetHoverObj(null);

            var it = HitItem(p);
            if (it != hover)
            {
                hover = it;
                tipShow = false;
                tipTimer.Stop();
                if (it != null && it.Tip != null && S.ShowTips) tipTimer.Start();
                UpdateTipRect();
                Redraw();
            }
            UpdateCursor(p);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != null) { hover = null; tipShow = false; Redraw(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && pressedItem != null)
            {
                Invalidate(Rectangle.Inflate(pressedItem.R, 2, 2));
                pressedItem = null;
            }
            if (e.Button == MouseButtons.Left && popup != null && popup.Pressed >= 0)
            {
                int i = popup.Pressed;
                popup.Pressed = -1;
                if (i == PopupRowAt(e.Location))
                {
                    var act = popup.Rows[i].Click;
                    popup = null;
                    Redraw(true);
                    if (act != null) act();
                }
                else Invalidate(Rectangle.Inflate(popup.R, 2, 2));
                return;
            }
            if (e.Button == MouseButtons.Left && toolsPress)
            {
                toolsPress = false;
                longPress.Stop();
                SetTool(ToolsButtonTool());
                return;
            }
            if (e.Button != MouseButtons.Left || drag == DragMode.None) return;
            DragMode was = drag;
            DragTo(e.Location);
            drag = DragMode.None;
            if (was == DragMode.Handle)
            {
                MarkDirty();
                InvalidateObj(selObj);
                Redraw(true);
                UpdateCursor(e.Location);
                return;
            }
            if (was == DragMode.MoveStamp)
            {
                MarkDirty();
                var o = dragObj;
                dragObj = null;
                if (!dragMoved && o is TextShape && o != editing) StartEditExisting((TextShape)o);
                InvalidateObj(selObj);
                Redraw(true);
                UpdateCursor(e.Location);
                return;
            }

            if (was == DragMode.Create && (sel.Width < 4 || sel.Height < 4))
            {
                // click without dragging selects the whole monitor
                var scr = Screen.FromPoint(new Point(e.X + vs.X, e.Y + vs.Y));
                sel = scr.Bounds;
                sel.Offset(-vs.X, -vs.Y);
            }
            if (was == DragMode.Draw && cur != null)
            {
                bool empty = (cur is LineShape && ((LineShape)cur).IsEmpty) || (cur is BoxShape && ((BoxShape)cur).IsEmpty);
                // a click (not a drag) on an object selects it; one beside the selected object only drops the selection
                bool click = Math.Abs(e.X - dragStart.X) < 4 && Math.Abs(e.Y - dragStart.Y) < 4 && IsSmall(cur);
                var pick = pickObj;
                pickObj = null;
                if (click && IsLive(pick))
                {
                    cur = null;
                    if (pick is TextShape) StartEditExisting((TextShape)pick); else SelectObj(pick);
                }
                else if (!empty && !(click && clickOnly && cur.Obj)) AddShape(cur);
                cur = null;
                Invalidate(Rectangle.Inflate(sel, 2, 2));
            }
            Redraw(true);
            UpdateCursor(e.Location);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && cur is PolylineShape) { FinishPolyline(); return; }
            if (e.Button == MouseButtons.Left && hasSel && tool == Tool.None && editing == null && ObjectAt(e.Location) == null && sel.Contains(e.Location) && HitItem(e.Location) == null && HitHandle(e.Location) < 0)
                Copy();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (popup != null && popup.Scrolls && popup.R.Contains(e.Location))
            {
                popup.ScrollY -= Math.Sign(e.Delta) * Sc(Z(32, 28)) * 3;
                LayoutPopup();
                popup.Hover = PopupRowAt(e.Location);
                Invalidate(Rectangle.Inflate(popup.R, Sc(20), Sc(20)));
                return;
            }
            if (!hasSel || (tool == Tool.None && !propOpen && selObj == null)) return;
            int d = e.Delta > 0 ? 1 : -1;
            if (tool == Tool.Text) ChangeTextSize(d * TextStep);
            else if (tool == Tool.Eraser) ChangeEraser(d * 2);
            else if (PropTool == Tool.Cursor || PropTool == Tool.Hand) SetCursorSize(S.CursorSize + d);
            else ChangeThickness(d);
        }

        void DragTo(Point p)
        {
            bool shift = (ModifierKeys & Keys.Shift) != 0;
            bool alt = (ModifierKeys & Keys.Alt) != 0;
            Rectangle client = ClientRectangle;

            switch (drag)
            {
                case DragMode.Create:
                    if (spaceHeld)
                    {
                        int dx = p.X - spaceLast.X, dy = p.Y - spaceLast.Y;
                        dx = Math.Max(-sel.Left, Math.Min(dx, client.Right - sel.Right));
                        dy = Math.Max(-sel.Top, Math.Min(dy, client.Bottom - sel.Bottom));
                        dragStart.Offset(dx, dy);
                        sel.Offset(dx, dy);
                        spaceLast = new Point(spaceLast.X + dx, spaceLast.Y + dy);
                        Redraw(true);
                        break;
                    }
                    spaceLast = p;
                    sel = Rectangle.Intersect(MakeRect(dragStart, p, shift, alt), client);
                    Redraw(true);
                    break;

                case DragMode.Move:
                {
                    int x = selStart.X + p.X - dragStart.X, y = selStart.Y + p.Y - dragStart.Y;
                    x = Math.Max(0, Math.Min(x, client.Width - sel.Width));
                    y = Math.Max(0, Math.Min(y, client.Height - sel.Height));
                    sel = new Rectangle(x, y, sel.Width, sel.Height);
                    Redraw(true);
                    break;
                }

                case DragMode.Resize:
                {
                    int rdx = p.X - dragStart.X, rdy = p.Y - dragStart.Y;
                    bool side = handle == 1 || handle == 3 || handle == 5 || handle == 7;
                    if (shift && side)
                    {
                        // Shift on a side: the size changes in steps of the nudge amount (Settings → Nudge)
                        int n = Math.Max(1, S.Nudge);
                        rdx = (int)Math.Round(rdx / (double)n) * n;
                        rdy = (int)Math.Round(rdy / (double)n) * n;
                    }
                    sel = Rectangle.Intersect(ResizeRect(selStart, handle, rdx, rdy, shift, alt), client);
                    Redraw(true);
                    break;
                }

                case DragMode.MoveStamp:
                    if (dragObj != null)
                    {
                        int dx = p.X - dragStart.X, dy = p.Y - dragStart.Y;
                        if (Math.Abs(dx) > 2 || Math.Abs(dy) > 2) dragMoved = true;
                        if (dragMoved && dragObj.Obj) DragCopy(n => n.Offset(dx, dy));
                        else if (dragMoved)
                        {
                            if (!dragPushed && !dragFresh && dragObj != editing) { BeginEdit(dragObj); dragPushed = true; }
                            MoveObjTo(dragObj, new PointF(objStart.X + dx, objStart.Y + dy));
                        }
                    }
                    break;

                case DragMode.Handle:
                    DragHandle(p, shift, alt);
                    break;

                case DragMode.Draw:
                    UpdateShape(p, shift, alt);
                    Invalidate(Rectangle.Inflate(sel, 2, 2));
                    break;
            }
        }

        static Rectangle MakeRect(Point a, Point p, bool square, bool center)
        {
            int dx = p.X - a.X, dy = p.Y - a.Y;
            if (square)
            {
                int m = Math.Max(Math.Abs(dx), Math.Abs(dy));
                dx = (dx < 0 ? -1 : 1) * m;
                dy = (dy < 0 ? -1 : 1) * m;
            }
            if (center)
                return Rectangle.FromLTRB(a.X - Math.Abs(dx), a.Y - Math.Abs(dy), a.X + Math.Abs(dx), a.Y + Math.Abs(dy));
            return Rectangle.FromLTRB(Math.Min(a.X, a.X + dx), Math.Min(a.Y, a.Y + dy), Math.Max(a.X, a.X + dx), Math.Max(a.Y, a.Y + dy));
        }

        static Rectangle ResizeRect(Rectangle r, int h, int dx, int dy, bool shift, bool center)
        {
            bool mL = h == 0 || h == 6 || h == 7, mR = h == 2 || h == 3 || h == 4;
            bool mT = h == 0 || h == 1 || h == 2, mB = h == 4 || h == 5 || h == 6;
            float L = r.Left, T = r.Top, R = r.Right, Bt = r.Bottom;
            float cx = (L + R) / 2f, cy = (T + Bt) / 2f;
            if (mL) { L += dx; if (center) R -= dx; }
            if (mR) { R += dx; if (center) L -= dx; }
            if (mT) { T += dy; if (center) Bt -= dy; }
            if (mB) { Bt += dy; if (center) T -= dy; }

            bool corner = h == 0 || h == 2 || h == 4 || h == 6;
            if (shift && corner)
            {
                float w = R - L, hh = Bt - T;
                float m = Math.Max(Math.Abs(w), Math.Abs(hh));
                float sw = w < 0 ? -1 : 1, sh = hh < 0 ? -1 : 1;
                if (center) { L = cx - sw * m / 2; R = cx + sw * m / 2; T = cy - sh * m / 2; Bt = cy + sh * m / 2; }
                else
                {
                    if (mL) L = R - sw * m; else R = L + sw * m;
                    if (mT) T = Bt - sh * m; else Bt = T + sh * m;
                }
            }
            return Rectangle.FromLTRB((int)Math.Round(Math.Min(L, R)), (int)Math.Round(Math.Min(T, Bt)),
                                      (int)Math.Round(Math.Max(L, R)), (int)Math.Round(Math.Max(T, Bt)));
        }

        // ---------- shapes ----------

        void StartShape(Point p)
        {
            drag = DragMode.Draw;
            Color c = S.DrawColor;
            float w = S.Thickness;
            cur = null;
            switch (tool)
            {
                case Tool.Line: cur = new LineShape { A = p, B = p, Dashed = S.Dashed, Arrow = S.LineArrow, Color = c, Width = w }; break;
                case Tool.Eraser:
                    var er = new EraserShape { Width = S.EraserSize };
                    er.Points.Add(p);
                    cur = er;
                    break;
                case Tool.Rect: cur = new BoxShape { R = new RectangleF(p, SizeF.Empty), Dashed = S.Dashed, Filled = S.Filled, Color = c, Width = w }; break;
                case Tool.Ellipse: cur = new BoxShape { R = new RectangleF(p, SizeF.Empty), Ellipse = true, Dashed = S.Dashed, Filled = S.Filled, Color = c, Width = w }; break;
                case Tool.Pencil:
                    var ps = new PencilShape { Color = c, Width = w };
                    ps.Points.Add(p);
                    cur = ps;
                    break;
            }
            if (cur != null && IsShapeTool(tool)) cur.Obj = S.IsObjectMode(tool);
            if (cur != null && !(cur is EraserShape)) { cur.Opacity = S.Opacity / 100f; cur.Mode = S.Blend; }
            Invalidate(sel);
        }

        void UpdateShape(Point p, bool shift, bool alt)
        {
            if (cur is LineShape)
            {
                var l = (LineShape)cur;
                PointF b = p;
                if (shift)
                {
                    double dx = p.X - l.A.X, dy = p.Y - l.A.Y;
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
                    b = new PointF((float)(l.A.X + len * Math.Cos(ang)), (float)(l.A.Y + len * Math.Sin(ang)));
                }
                l.B = b;
            }
            else if (cur is BoxShape)
            {
                ((BoxShape)cur).R = MakeRect(dragStart, p, shift, alt);
            }
            else if (cur is PencilShape)
            {
                var ps = (PencilShape)cur;
                PointF last = ps.Points[ps.Points.Count - 1];
                if (Math.Abs(last.X - p.X) + Math.Abs(last.Y - p.Y) >= 1) ps.Points.Add(p);
            }
        }

        /// <summary>Everything drawn so far fits into a few pixels (a click with a shaking hand).</summary>
        static bool IsSmall(Shape s)
        {
            var b = s.Box;
            return b.Width < 4 && b.Height < 4;
        }

        // ---------- polyline ----------

        /// <summary>Left click: start the polyline or fix the current vertex and begin the next segment.</summary>
        void PolylineClick(Point p)
        {
            var pl = cur as PolylineShape;
            if (pl == null)
            {
                pl = new PolylineShape { Dashed = S.Dashed, Arrow = S.LineArrow, Color = S.DrawColor, Width = S.Thickness, Opacity = S.Opacity / 100f, Mode = S.Blend, Obj = S.IsObjectMode(Tool.Polyline) };
                pl.Points.Add(p);
                pl.Points.Add(p);
                cur = pl;
            }
            else
            {
                PointF last = pl.Points[pl.Points.Count - 1];
                PointF prev = pl.Points[pl.Points.Count - 2];
                if (Math.Abs(last.X - prev.X) + Math.Abs(last.Y - prev.Y) >= 2) pl.Points.Add(last);
            }
            Invalidate(sel);
        }

        void UpdatePolyline(Point p)
        {
            var pl = cur as PolylineShape;
            if (pl == null) return;
            PointF a = pl.Points[pl.Points.Count - 2];
            PointF b = p;
            if ((ModifierKeys & Keys.Shift) != 0)
            {
                double dx = p.X - a.X, dy = p.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
                double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
                b = new PointF((float)(a.X + len * Math.Cos(ang)), (float)(a.Y + len * Math.Sin(ang)));
            }
            pl.Points[pl.Points.Count - 1] = b;
            Invalidate(sel);
        }

        /// <summary>Right click / Enter / double click: keep the fixed vertices and finish.</summary>
        void FinishPolyline()
        {
            var pl = cur as PolylineShape;
            if (pl == null) return;
            cur = null;
            // drop the rubber-band segment and duplicate vertices
            if (pl.Points.Count > 2) pl.Points.RemoveAt(pl.Points.Count - 1);
            for (int i = pl.Points.Count - 1; i > 0; i--)
                if (Math.Abs(pl.Points[i].X - pl.Points[i - 1].X) + Math.Abs(pl.Points[i].Y - pl.Points[i - 1].Y) < 1) pl.Points.RemoveAt(i);
            if (pl.Points.Count >= 2) AddShape(pl);
            Invalidate(sel);
            Redraw(true);
        }

        // ---------- text ----------

        void StartText(Point p)
        {
            var t = new TextShape { Color = S.DrawColor, Family = S.FontFamily, Size = S.TextSize, Weight = S.TextWeight, Width = 1,
                                    Opacity = S.Opacity / 100f, Mode = S.Blend };
            using (var g = CreateGraphics())
                t.Pos = new PointF(p.X, p.Y - t.LineHeight(g) / 2);
            editing = t;
            editingNew = true;
            caretOn = true;
            caretTimer.Start();
        }

        /// <summary>Opens an existing text object for editing.</summary>
        void StartEditExisting(TextShape t)
        {
            // work on a copy: the original belongs to the undo history
            editBefore = shapes.ToArray();
            editOrig = t;
            t = (TextShape)Swap(t, t.Clone());
            editing = t;
            editingNew = false;
            t.CaretAt = -1;   // caret at the end
            // the toolbar shows this text's properties
            S.DrawColor = t.Color;
            S.TextSize = (int)Math.Round(t.Size);
            S.TextWeight = t.Weight;
            if (!string.IsNullOrEmpty(t.Family)) S.FontFamily = t.Family;
            S.Opacity = (int)Math.Round(t.Opacity * 100);
            S.Blend = t.Mode;
            ShowTool(Tool.Text);
            S.LastTool = tool;
            propOpen = false;
            hoverObj = null;
            caretOn = true;
            caretTimer.Start();
            MarkDirty();
            Redraw(true);
        }

        static bool SameText(TextShape a, TextShape b)
        {
            return a.Text == b.Text && a.Pos == b.Pos && a.Color == b.Color && a.Family == b.Family && a.Size == b.Size
                && a.Weight == b.Weight && a.Opacity == b.Opacity && a.Mode == b.Mode;
        }

        /// <summary>Editing changed nothing or was cancelled: the original text comes back.</summary>
        void RestoreText()
        {
            shapes.Clear();
            shapes.AddRange(editBefore);
        }

        void CommitText()
        {
            if (editing == null) return;
            bool empty = editing.Text.Trim().Length == 0;
            if (editingNew)
            {
                if (!empty) { PushUndo(); shapes.Add(editing); }
            }
            else if (SameText(editing, editOrig)) RestoreText();
            else
            {
                undo.Add(editBefore);
                redo.Clear();
                if (empty) shapes.Remove(editing);
            }
            editing = null;
            editOrig = null; editBefore = null;
            caretTimer.Stop();
            MarkDirty();
        }

        void CancelText()
        {
            if (editing == null) return;
            if (!editingNew) RestoreText();
            editing = null;
            editOrig = null; editBefore = null;
            caretTimer.Stop();
            MarkDirty();
            Redraw(true);
        }

        // =====================================================================
        //  Keyboard
        // =====================================================================

        protected override void WndProc(ref Message m)
        {
            // Alt must not activate the window's system menu
            if (m.Msg == Native.WM_SYSCOMMAND && ((int)m.WParam & 0xFFF0) == Native.SC_KEYMENU) return;
            if (m.Msg == Native.WM_SYSCHAR) return;
            base.WndProc(ref m);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu) && drag != DragMode.None) DragTo(lastMouse);
            if (e.KeyCode == Keys.Menu) e.Handled = true;
            CtrlChanged(e.KeyCode);
            if (e.KeyCode == Keys.Z && !e.Control && editing == null && focusField == null) SetZoom(true);
            if (e.KeyCode == Keys.Space && editing == null && focusField == null && !spaceHeld)
            {
                spaceHeld = true;
                spaceLast = lastMouse;
                e.Handled = true;
                UpdateCursor(lastMouse);
            }
        }

        /// <summary>Ctrl turns selecting objects off and on: the cursor shows it at once.</summary>
        void CtrlChanged(Keys k)
        {
            if (k == Keys.ControlKey && hasSel && drag == DragMode.None && popup == null) UpdateCursor(lastMouse);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            CtrlChanged(e.KeyCode);
            if (e.KeyCode == Keys.Z) SetZoom(false);
            if (e.KeyCode == Keys.Space && spaceHeld)
            {
                spaceHeld = false;
                UpdateCursor(lastMouse);
            }
            if ((e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu) && drag != DragMode.None) DragTo(lastMouse);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            bool ctrl = (keyData & Keys.Control) != 0, shift = (keyData & Keys.Shift) != 0, alt = (keyData & Keys.Alt) != 0;

            // --- font menu: arrows, Enter, type to jump (before text editing gets the keys) ---
            if (popup != null && popup.Id == "font" && !ctrl && !alt && k != Keys.Escape && FontMenuKey(k)) return true;

            // --- polyline in progress: Enter / Esc finish it ---
            if (cur is PolylineShape && (k == Keys.Enter || k == Keys.Escape)) { FinishPolyline(); return true; }

            // --- size input ---
            if (focusField != null)
            {
                int digit = -1;
                if (k >= Keys.D0 && k <= Keys.D9 && !shift) digit = k - Keys.D0;
                if (k >= Keys.NumPad0 && k <= Keys.NumPad9) digit = k - Keys.NumPad0;
                bool xy = focusField == "x" || focusField == "y";
                if (xy && (k == Keys.OemMinus || k == Keys.Subtract) && (fieldFresh || fieldText.Length == 0))
                {
                    fieldText = "-"; fieldFresh = false; Redraw(); return true;   // monitors left of / above the primary one
                }
                if (digit >= 0)
                {
                    if (fieldFresh) fieldText = "";
                    fieldFresh = false;
                    if (fieldText.Length < 5) fieldText += digit;
                    Redraw();
                    return true;
                }
                switch (k)
                {
                    case Keys.Back:
                        if (fieldFresh) fieldText = ""; else if (fieldText.Length > 0) fieldText = fieldText.Substring(0, fieldText.Length - 1);
                        fieldFresh = false; Redraw(); return true;
                    case Keys.Enter:
                        ApplyField(); return true;
                    case Keys.Tab:
                    {
                        if (IsValueField(focusField)) { ApplyField(); return true; }
                        string next = focusField == "w" ? "h" : focusField == "h" ? "w" : focusField == "x" ? "y" : "x";
                        ApplyField(); FocusField(next); return true;
                    }
                    case Keys.Escape:
                        focusField = null; Redraw(); return true;
                    case Keys.Up:
                    case Keys.Down:
                    {
                        int v; int.TryParse(fieldText, out v);
                        v += (k == Keys.Up ? 1 : -1) * (shift ? 10 : 1);
                        fieldText = (focusField == "x" || focusField == "y" ? v : Math.Max(1, v)).ToString(); fieldFresh = false;
                        string f = focusField; ApplyField(); FocusField(f); fieldFresh = false;
                        return true;
                    }
                }
                return true;
            }

            // --- text editing ---
            if (editing != null)
            {
                if (k == Keys.Escape || (k == Keys.Enter && ctrl)) { CommitText(); Redraw(true); return true; }
                if (k == Keys.Enter) { InsertText("\n"); return true; }
                if (k == Keys.Back)
                {
                    int ci = editing.CaretIndex;
                    if (ci > 0)
                    {
                        int from = ctrl ? WordLeft(ci) : ci - 1;
                        editing.Text = editing.Text.Remove(from, ci - from);
                        editing.CaretAt = from;
                    }
                    CaretMoved(); return true;
                }
                if (k == Keys.Delete)
                {
                    int ci = editing.CaretIndex;
                    if (ci < editing.Text.Length)
                    {
                        int to = ctrl ? WordRight(ci) : ci + 1;
                        editing.Text = editing.Text.Remove(ci, to - ci);
                        editing.CaretAt = ci;
                    }
                    CaretMoved(); return true;
                }
                // caret: ← → (Ctrl: by word), ↑ ↓ (by line), Home / End (Ctrl: the whole text)
                if (k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || k == Keys.Home || k == Keys.End)
                {
                    MoveCaret(k, ctrl); return true;
                }
                if (ctrl && k == Keys.V)
                {
                    try { if (Clipboard.ContainsText()) InsertText(Clipboard.GetText().Replace("\r\n", "\n").Replace('\r', '\n')); } catch { }
                    return true;
                }
                if (ctrl && k == Keys.Z) { CancelText(); return true; }
                return base.ProcessCmdKey(ref msg, keyData);
            }

            if (k == Keys.Escape)
            {
                if (popup != null) { ClosePopup(); return true; }
                if (zoomSticky) { SetZoomSticky(false); return true; }
                if (drag != DragMode.None) { CancelDrag(); return true; }
                if (selObj != null) { SelectObj(null); return true; }
                Close(); return true;
            }
            if (S.Precision && !ZoomActive && PrecLabelVisible && !ctrl && !alt && k == Keys.X && editing == null && focusField == null) { CopyPrecisionColor(); return true; }
            if (drag != DragMode.None) return base.ProcessCmdKey(ref msg, keyData);

            if (ctrl && k == Keys.C) { Copy(); return true; }
            if (shift && !ctrl && !alt && k == Keys.C && hasSel) { DelayedArea(CopyAfterDelay); return true; }   // plain C = Cursor tool
            if (!ctrl && !alt && k == Keys.Delete && hasSel)
            {
                var under = ObjectAt(lastMouse);
                if (IsLive(selObj)) DeleteObject(selObj);
                else if (under != null) DeleteObject(under);   // pointed at, not selected
                else if (IsLive(hoverObj) && ObjectsInteractive) DeleteObject(hoverObj);
                else EraseAll();
                return true;
            }
            if (!alt && k == Keys.S && ctrl != shift) { SaveKeys(shift, false); return true; }   // Ctrl+S now, Shift+S after the countdown
            if (!alt && k == Keys.S && ctrl) { SaveKeys(true, true); return true; }               // Ctrl+Shift+S: countdown, no dialog
            if (ctrl && !shift && k == Keys.Z) { Undo(); return true; }
            if (ctrl && (k == Keys.Y || (shift && k == Keys.Z))) { Redo(); return true; }
            if (!ctrl && !alt && k == Keys.Enter && hasSel) { Copy(); return true; }

            if (hasSel && !ctrl && !alt)
            {
                Tool t = Tool.None; bool isTool = true;
                switch (k)
                {
                    case Keys.L: t = Tool.Line; break;
                    case Keys.N: t = Tool.Polyline; break;
                    case Keys.F:
                        if (PropTool != Tool.Rect && PropTool != Tool.Ellipse) { S.Filled = true; SetTool(Tool.Rect); }
                        else { S.Filled = !S.Filled; ApplyOption("filled"); Redraw(true); }
                        return true;
                    case Keys.D:
                        if (PropTool != Tool.Line && PropTool != Tool.Polyline && PropTool != Tool.Rect && PropTool != Tool.Ellipse) { S.Dashed = true; SetTool(Tool.Line); }
                        else { S.Dashed = !S.Dashed; ApplyOption("dashed"); Redraw(true); }
                        return true;
                    case Keys.P: t = Tool.Pencil; break;
                    case Keys.R: t = Tool.Rect; break;
                    case Keys.O: t = Tool.Ellipse; break;
                    case Keys.T: t = Tool.Text; break;
                    case Keys.E: t = Tool.Eraser; break;
                    case Keys.C: t = Tool.Cursor; break;
                    case Keys.H: t = Tool.Hand; break;
                    case Keys.M: case Keys.V: SetTool(Tool.None); return true;
                    case Keys.A:
                        if (PropTool != Tool.Line && PropTool != Tool.Polyline) { S.LineArrow = true; SetTool(Tool.Line); }
                        else { S.LineArrow = !S.LineArrow; ApplyOption("arrow"); Redraw(true); }
                        return true;
                    case Keys.B: ToggleObjectMode();
                        return true;
                    default: isTool = false; break;
                }
                if (isTool) { SetTool(tool == t ? Tool.None : t); return true; }
            }

            if (hasSel && !ctrl && !alt && (tool != Tool.None || selObj != null) && tool != Tool.Eraser && ((k >= Keys.D0 && k <= Keys.D9) || (k >= Keys.NumPad0 && k <= Keys.NumPad9)))
            {
                int dgt = k >= Keys.NumPad0 ? k - Keys.NumPad0 : k - Keys.D0;
                SetOpacity(dgt == 0 ? 100 : dgt * 10);
                return true;
            }

            if (hasSel && (k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down))
            {
                int step = shift ? Math.Max(1, S.Nudge) : 1;   // Shift: the nudge amount (Settings → Nudge)
                int dx = k == Keys.Left ? -step : k == Keys.Right ? step : 0;
                int dy = k == Keys.Up ? -step : k == Keys.Down ? step : 0;
                if (!ctrl && selObj != null)
                {
                    EditSelected("move", o => o.Offset(dx, dy));   // the selected object moves instead of the frame
                    return true;
                }
                Rectangle c = ClientRectangle;
                if (ctrl)
                {
                    int w = Math.Max(1, Math.Min(sel.Width + dx, c.Right - sel.X));
                    int h = Math.Max(1, Math.Min(sel.Height + dy, c.Bottom - sel.Y));
                    sel = new Rectangle(sel.X, sel.Y, w, h);
                }
                else
                {
                    int x = Math.Max(0, Math.Min(sel.X + dx, c.Width - sel.Width));
                    int y = Math.Max(0, Math.Min(sel.Y + dy, c.Height - sel.Height));
                    sel = new Rectangle(x, y, sel.Width, sel.Height);
                }
                Redraw(true);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (editing != null && e.KeyChar >= ' ')
            {
                InsertText(e.KeyChar.ToString());
                e.Handled = true;
            }
        }

        // ---- text caret ----

        void InsertText(string s)
        {
            int ci = editing.CaretIndex;
            editing.Text = editing.Text.Insert(ci, s);
            editing.CaretAt = ci + s.Length;
            CaretMoved();
        }

        void CaretMoved()
        {
            caretOn = true;
            caretTimer.Stop(); caretTimer.Start();   // keep the caret visible while typing / moving
            Invalidate(sel);
        }

        int WordLeft(int i)
        {
            string t = editing.Text;
            while (i > 0 && char.IsWhiteSpace(t[i - 1])) i--;
            while (i > 0 && !char.IsWhiteSpace(t[i - 1])) i--;
            return i;
        }

        int WordRight(int i)
        {
            string t = editing.Text;
            while (i < t.Length && !char.IsWhiteSpace(t[i])) i++;
            while (i < t.Length && char.IsWhiteSpace(t[i]) && t[i] != '\n') i++;
            return i;
        }

        void MoveCaret(Keys k, bool ctrl)
        {
            string t = editing.Text;
            int ci = editing.CaretIndex;
            int lineStart = t.LastIndexOf('\n', Math.Max(0, ci - 1)) + 1;
            if (ci == 0) lineStart = 0;
            int lineEnd = t.IndexOf('\n', ci); if (lineEnd < 0) lineEnd = t.Length;
            switch (k)
            {
                case Keys.Left: ci = ctrl ? WordLeft(ci) : Math.Max(0, ci - 1); break;
                case Keys.Right: ci = ctrl ? WordRight(ci) : Math.Min(t.Length, ci + 1); break;
                case Keys.Home: ci = ctrl ? 0 : lineStart; break;
                case Keys.End: ci = ctrl ? t.Length : lineEnd; break;
                case Keys.Up:
                case Keys.Down:
                {
                    // same horizontal position on the line above / below
                    int ts, te;
                    if (k == Keys.Up) { if (lineStart == 0) { ci = 0; break; } te = lineStart - 1; ts = t.LastIndexOf('\n', Math.Max(0, te - 1)) + 1; if (te == 0) ts = 0; }
                    else { if (lineEnd >= t.Length) { ci = t.Length; break; } ts = lineEnd + 1; te = t.IndexOf('\n', ts); if (te < 0) te = t.Length; }
                    using (var g = CreateGraphics())
                    {
                        float x = editing.TextWidth(g, t.Substring(lineStart, ci - lineStart));
                        int best = ts; float bestD = float.MaxValue;
                        for (int j = ts; j <= te; j++)
                        {
                            float d = Math.Abs(editing.TextWidth(g, t.Substring(ts, j - ts)) - x);
                            if (d < bestD) { bestD = d; best = j; }
                        }
                        ci = best;
                    }
                    break;
                }
            }
            editing.CaretAt = ci;
            CaretMoved();
        }

        void CancelDrag()
        {
            if (drag == DragMode.Draw) cur = null;
            else if (drag == DragMode.Handle || (drag == DragMode.MoveStamp && dragPushed))
            {
                if (dragPushed) Restore(Pop(undo));   // back to the state before the drag
                dragObj = null;
            }
            else if (drag == DragMode.MoveStamp)
            {
                if (dragObj != null && !dragObj.Obj) MoveObjTo(dragObj, objStart);
                dragObj = null;
            }
            else if (drag == DragMode.Create)
            {
                if (selStart.Width > 0 && selStart.Height > 0) sel = selStart;
                else { hasSel = false; sel = Rectangle.Empty; }
            }
            else sel = selStart;
            drag = DragMode.None;
            MarkDirty();
            Redraw(true);
        }

        // =====================================================================
        //  Actions
        // =====================================================================

        /// <param name="remember">the next capture starts with this tool (the eraser is skipped: there is nothing to erase yet)</param>
        void SetTool(Tool t, bool remember = true)
        {
            if (remember && t != Tool.Eraser) S.LastTool = t;
            CommitText();
            FinishPolyline();
            SelectObj(null);
            if (zoomSticky) SetZoomSticky(false);   // picking a tool ends the magnifier (the precision cursor comes back)
            ShowTool(t);
            popup = null;
            if (t != Tool.None) propOpen = false;
            Redraw(true);
            UpdateCursor(PointToClient(Cursor.Position));
        }

        /// <summary>Makes the tool current and its button visible on the toolbar.</summary>
        void ShowTool(Tool t)
        {
            if (DrawToolIndex(t) >= 0 && !BarTools().Contains(t))
                slotTool = S.IsToolShown(t) ? Tool.None : t;   // a menu tool takes the slot next to the chevron; the replaced one gets it back
            tool = t;
            if (DrawToolIndex(t) >= 0) lastDrawTool = t;
        }

        void ClickItem(Item it)
        {
            tipShow = false;
            string id = it.Id;
            if (it.Kind == Kind.Field || it.Kind == Kind.Value)
            {
                // W / H, and the stepper values (text size, thickness, eraser, opacity): click and type
                if (focusField != null && focusField != id) ApplyField();
                FocusField(id);
                return;
            }
            if (id.StartsWith("t:"))
            {
                var t = (Tool)Enum.Parse(typeof(Tool), id.Substring(2));
                SetTool(tool == t ? Tool.None : t);
                return;
            }
            switch (id)
            {
                case "color":
                    if (tool == Tool.None) propOpen = !propOpen;
                    break;
                case "tools": SetMenuOpen(!toolsMenuOpen); return;
                case "toolsChev": OpenPopup("tools", it); return;
                case "palette": OpenPopup("palette", it); return;
                case "cur": OpenPopup("palette", it); return;
                case "presets": OpenPopup("presets", it); return;
                case "weight": OpenPopup("weight", it); return;
                case "font": OpenPopup("font", it); return;
                case "objmode": ToggleObjectMode(); return;
                case "filled": S.Filled = !S.Filled; ApplyOption("filled"); break;
                case "zoom": SetZoomSticky(!zoomSticky); return;
                case "undo": Undo(); return;
                case "redo": Redo(); return;
                case "copy":
                    if ((ModifierKeys & Keys.Shift) != 0) DelayedArea(CopyAfterDelay); else Copy();
                    return;
                case "save": SaveKeys((ModifierKeys & Keys.Shift) != 0, (ModifierKeys & Keys.Control) != 0); return;
                case "close": Close(); return;
                case "settings":
                    CommitText();
                    openSettings(this);
                    Redraw(true);
                    Invalidate();
                    return;
                case "sw": SetColor(it.Swatch); break;
                case "custom":
                    using (var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = S.DrawColor })
                    {
                        if (customColors != null) dlg.CustomColors = customColors;
                        if (dlg.ShowDialog(this) == DialogResult.OK) SetColor(dlg.Color);
                        customColors = dlg.CustomColors;
                    }
                    break;
                case "arrow": S.LineArrow = !S.LineArrow; ApplyOption("arrow"); break;
                case "dashed": S.Dashed = !S.Dashed; ApplyOption("dashed"); break;
                case "eraseall": EraseAll(); return;
                case "cs0": case "cs1": case "cs2": SetCursorSize(id[2] - '0'); return;
                case "op-": SetOpacity(S.Opacity - 10); return;
                case "op+": SetOpacity(S.Opacity + 10); return;
                case "blend": OpenPopup("blend", it); return;
                case "er-": ChangeEraser(-2); return;
                case "er+": ChangeEraser(2); return;
                case "th-": ChangeThickness(-1); return;
                case "th+": ChangeThickness(1); return;
                case "size-": ChangeTextSize(-TextStep); return;
                case "size+": ChangeTextSize(TextStep); return;
            }
            Redraw(true);
        }

        void SetColor(Color c)
        {
            S.DrawColor = Color.FromArgb(255, c);
            ApplyOption("color");
            if (editing != null) { editing.Color = S.DrawColor; Invalidate(sel); }
            Redraw(true);
        }

        /// <summary>S / M / L of the cursor and hand images: 0…2.</summary>
        void SetCursorSize(int i)
        {
            S.CursorSize = Settings.Clamp(i, 0, 2);
            ApplyOption("cursor");
            Redraw(true);
        }

        void ChangeThickness(int d)
        {
            S.Thickness = Settings.Clamp(S.Thickness + d, 1, 40);
            ApplyOption("th");
            Redraw(true);
        }

        bool HasVisibleDrawings
        {
            get { return shapes.Count > 0 && !(shapes[shapes.Count - 1] is EraseAllShape); }
        }

        void EraseAll()
        {
            CommitText();
            if (!HasVisibleDrawings) return;
            SelectObj(null);
            AddShape(new EraseAllShape());
            Redraw(true);
            Invalidate(sel);
        }

        void SetOpacity(int v)
        {
            S.Opacity = Settings.Clamp(v, 10, 100);
            ApplyOption("op");
            if (editing != null) { editing.Opacity = S.Opacity / 100f; Invalidate(sel); }
            Redraw(true);
        }

        void SetBlend(BlendMode m)
        {
            S.Blend = m;
            ApplyOption("blend");
            if (editing != null) { editing.Mode = m; Invalidate(sel); }
            Redraw(true);
        }

        void ShowBlendMenu(Item it)
        {
            var menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
            foreach (BlendMode m in Enum.GetValues(typeof(BlendMode)))
            {
                var mode = m;
                var mi = new ToolStripMenuItem(BlendLabel(m)) { Checked = S.Blend == m };
                mi.Click += delegate { SetBlend(mode); };
                menu.Items.Add(mi);
                if (m == BlendMode.Normal || m == BlendMode.SoftLight || m == BlendMode.Lighten) menu.Items.Add(new ToolStripSeparator());
            }
            menu.Closed += delegate { BeginInvoke((Action)(() => menu.Dispose())); };
            bool up = it.Row == 1 ? (tbAbove || tbInside) : !(tbAbove || tbInside);
            var size = menu.GetPreferredSize(Size.Empty);
            Point at = up ? new Point(it.R.X, it.R.Top - size.Height - 2) : new Point(it.R.X, it.R.Bottom + 2);
            menu.Show(this, at);
        }

        void ChangeEraser(int d)
        {
            S.EraserSize = Settings.Clamp(S.EraserSize + d, 4, 200);
            Redraw(true);
            Invalidate(sel);
        }

        /// <summary>Text size step for − / + and the wheel: 1, with Shift 10.</summary>
        static int TextStep { get { return (ModifierKeys & Keys.Shift) != 0 ? 10 : 1; } }

        void ChangeTextSize(int d)
        {
            S.TextSize = Settings.Clamp(S.TextSize + d, 8, 200);
            if (editing != null) { editing.Size = S.TextSize; Invalidate(sel); }
            Redraw(true);
        }

        void FocusField(string id)
        {
            focusField = id;
            fieldText = (IsValueField(id) ? ValueOf(id) : id == "w" ? sel.Width : id == "h" ? sel.Height : id == "x" ? sel.X + vs.X : sel.Y + vs.Y).ToString();
            fieldFresh = true;
            Redraw();
        }

        void ApplyField()
        {
            if (focusField == null) return;
            int v;
            if (IsValueField(focusField))
            {
                if (int.TryParse(fieldText, out v)) SetValue(focusField, v);   // clamped to the stepper's range
                focusField = null;
                Redraw(true);
                return;
            }
            if ((focusField == "x" || focusField == "y") && int.TryParse(fieldText, out v))
            {
                // move the frame: its top-left corner goes to the typed screen position (kept inside the screens)
                Rectangle c = ClientRectangle;
                int nx = focusField == "x" ? v - vs.X : sel.X, ny = focusField == "y" ? v - vs.Y : sel.Y;
                nx = Math.Max(c.Left, Math.Min(nx, c.Right - sel.Width));
                ny = Math.Max(c.Top, Math.Min(ny, c.Bottom - sel.Height));
                sel = new Rectangle(nx, ny, sel.Width, sel.Height);
                Invalidate();
            }
            else if (int.TryParse(fieldText, out v) && v > 0)
            {
                Rectangle c = ClientRectangle;
                if (focusField == "w")
                {
                    v = Math.Min(v, c.Width);
                    int x = Math.Min(sel.X, c.Right - v);
                    sel = new Rectangle(x, sel.Y, v, sel.Height);
                }
                else
                {
                    v = Math.Min(v, c.Height);
                    int y = Math.Min(sel.Y, c.Bottom - v);
                    sel = new Rectangle(sel.X, y, sel.Width, v);
                }
            }
            focusField = null;
            Redraw(true);
        }

        /// <summary>Stepper values that can be typed: text size, thickness, eraser size, opacity.</summary>
        static bool IsValueField(string id) { return id == "size" || id == "th" || id == "er" || id == "op"; }

        int ValueOf(string id)
        {
            return id == "size" ? S.TextSize : id == "th" ? S.Thickness : id == "er" ? S.EraserSize : S.Opacity;
        }

        void SetValue(string id, int v)
        {
            switch (id)
            {
                case "size": ChangeTextSize(v - S.TextSize); break;   // 8…200
                case "th": ChangeThickness(v - S.Thickness); break;   // 1…40
                case "er": ChangeEraser(v - S.EraserSize); break;     // 4…200
                case "op": SetOpacity(v); break;                      // 10…100
            }
        }

        /// <summary>Resize the frame to a preset size, keeping its top-left corner where possible.</summary>
        void ApplyPresetSize(Size z)
        {
            Rectangle c = ClientRectangle;
            int w = Math.Min(z.Width, c.Width), h = Math.Min(z.Height, c.Height);
            int x = Math.Max(c.Left, Math.Min(sel.X, c.Right - w));
            int y = Math.Max(c.Top, Math.Min(sel.Y, c.Bottom - h));
            sel = new Rectangle(x, y, w, h);
            Invalidate();
            Redraw(true);
        }

        // ---------- fonts (text toolbar) ----------

        void AddFontRow(Popup p, string f)
        {
            string ff = f;
            p.Rows.Add(new PRow { Text = f, Family = f, Checked = string.Equals(S.FontFamily, f, StringComparison.OrdinalIgnoreCase), Click = () => UseFont(ff) });
        }

        string typeAhead = "";
        DateTime typeAheadAt;

        /// <summary>Font menu keys: ↑ ↓ PgUp PgDn move, Enter picks, letters jump to the first font that starts with them.</summary>
        bool FontMenuKey(Keys k)
        {
            var p = popup;
            int first = p.Rows.FindIndex(r => r.Divider) + 1;   // the A–Z list
            int i = p.Hover;
            Func<int, int, int> step = (from, d) =>
            {
                int j = from;
                do { j += d; } while (j >= 0 && j < p.Rows.Count && p.Rows[j].Divider);
                return Math.Max(0, Math.Min(p.Rows.Count - 1, j < 0 ? 0 : j));
            };
            int page = Math.Max(1, p.MaxRows - 1);
            switch (k)
            {
                case Keys.Down: i = i < 0 ? 0 : step(i, 1); break;
                case Keys.Up: i = i < 0 ? 0 : step(i, -1); break;
                case Keys.PageDown: for (int n = 0; n < page; n++) i = step(Math.Max(i, 0), 1); break;
                case Keys.PageUp: for (int n = 0; n < page; n++) i = step(Math.Max(i, 0), -1); break;
                case Keys.Home: i = 0; break;
                case Keys.End: i = p.Rows.Count - 1; break;
                case Keys.Enter:
                    if (i >= 0 && p.Rows[i].Click != null) { var a = p.Rows[i].Click; ClosePopup(); a(); }
                    return true;
                default:
                {
                    char c;
                    if (k >= Keys.A && k <= Keys.Z) c = (char)('a' + (k - Keys.A));
                    else if (k >= Keys.D0 && k <= Keys.D9) c = (char)('0' + (k - Keys.D0));
                    else if (k == Keys.Space) c = ' ';
                    else return false;
                    if ((DateTime.Now - typeAheadAt).TotalSeconds > 1) typeAhead = "";
                    typeAheadAt = DateTime.Now;
                    typeAhead += c;
                    for (int j = first; j < p.Rows.Count; j++)
                        if (p.Rows[j].Text.StartsWith(typeAhead, StringComparison.OrdinalIgnoreCase)) { i = j; break; }
                    break;
                }
            }
            if (i >= 0)
            {
                p.Hover = i;
                ScrollIntoView(p, i);
            }
            return true;
        }

        void ScrollIntoView(Popup p, int i)
        {
            var r = p.Rows[i].R;
            int dy = r.Top < p.View.Top ? r.Top - p.View.Top : r.Bottom > p.View.Bottom ? r.Bottom - p.View.Bottom : 0;
            if (dy != 0) { p.ScrollY += dy; LayoutPopup(); }
            Invalidate(Rectangle.Inflate(p.R, Sc(20), Sc(20)));
        }

        /// <summary>Font menu: the current font, the recent ones, Inter (bundled) — up to 6, only installed ones.</summary>
        List<string> FontMenuFamilies()
        {
            var l = new List<string>();
            Action<string> add = f =>
            {
                f = (f ?? "").Trim();
                if (f.Length > 0 && Res.HasFamily(f) && !l.Exists(x => string.Equals(x, f, StringComparison.OrdinalIgnoreCase))) l.Add(f);
            };
            add(S.FontFamily);
            foreach (var f in (S.RecentFonts ?? "").Split(',')) if (l.Count < 5) add(f);
            add("Inter");
            return l;
        }

        /// <summary>Font for new text (and the text being edited); remembered among the recent fonts.</summary>
        void UseFont(string family)
        {
            if (string.IsNullOrEmpty(family)) return;
            S.FontFamily = family;
            var recent = new List<string> { family };
            foreach (var f in (S.RecentFonts ?? "").Split(','))
            {
                var t = f.Trim();
                if (t.Length > 0 && recent.Count < 5 && !recent.Exists(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase))) recent.Add(t);
            }
            S.RecentFonts = string.Join(",", recent);
            S.TextWeight = Res.NearestWeight(family, S.TextWeight);   // a font may have only Regular and Bold
            if (editing != null) { editing.Family = family; editing.Weight = S.TextWeight; }
            Invalidate(sel);
            Redraw(true);
        }

        void EditPresets()
        {
            CommitText();
            TopMost = false;
            Ds.Sm = compact;
            using (var f = new PresetsForm(S)) { f.TopMost = true; f.ShowDialog(this); }
            TopMost = true;
            Activate();
            Redraw(true);
            Invalidate();
        }

        Bitmap RenderSelection()
        {
            var bmp = new Bitmap(sel.Width, sel.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(Display, new Rectangle(0, 0, sel.Width, sel.Height), sel, GraphicsUnit.Pixel);
            }
            return bmp;
        }

        void Copy()
        {
            if (!hasSel || sel.Width < 1 || sel.Height < 1) return;
            CommitText();
            using (var bmp = RenderSelection())
            {
                try { Clipboard.SetDataObject(bmp, true, 10, 60); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, L.T("Could not copy to clipboard:") + "\n" + ex.Message, "Copixy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            if (S.CaptureSound && !delayedShot) Sounds.Capture();
            Close();
        }

        void Save(bool quick)
        {
            if (!hasSel || sel.Width < 1 || sel.Height < 1) return;
            CommitText();

            string folder = ImageSaver.Folder(S);

            string ext = S.Format == "jpg" ? "jpg" : "png";
            int num;
            string name = S.NextFreeName(folder, ext, out num);
            string path;

            if (S.AskSaveDialog && !quick)
            {
                using (var dlg = new SaveFileDialog())
                {
                    dlg.Title = L.T("Save screenshot");
                    dlg.InitialDirectory = folder;
                    dlg.FileName = name;
                    dlg.Filter = "PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg";
                    dlg.FilterIndex = ext == "jpg" ? 2 : 1;
                    dlg.AddExtension = true;
                    dlg.DefaultExt = ext;
                    dlg.OverwritePrompt = true;
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    path = dlg.FileName;
                    if (dlg.FilterIndex == 2 && !IsJpg(path) && !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) path += ".jpg";
                }
            }
            else path = Path.Combine(folder, name + "." + ext);

            bool jpg = IsJpg(path);
            if (!jpg && !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) { path += "." + ext; jpg = ext == "jpg"; }

            try
            {
                using (var bmp = RenderSelection())
                    ImageSaver.Write(bmp, path, jpg, S.JpgQuality);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.T("Could not save the file:") + "\n" + ex.Message, "Copixy", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (S.AddNumber) S.Counter = num + 1;
            S.Save();
            if (S.CaptureSound && !delayedShot) Sounds.Capture();
            if (onSaved != null) onSaved(path);
            Close();
        }

        // ---------------- delayed area capture (Shift+click Copy / Save, Shift+C, Shift+S) ----------------
        // The capture window steps aside, a frame marks the area and the badge counts down (DelayedRun); meanwhile
        // menus, tooltips or hover states can be opened there. At 0 the area is grabbed again from the live screen,
        // the drawings stay on top of it, and it is copied / saved as usual. Cancelling brings the window back.

        /// <summary>Save button and keys: Shift = after the countdown, Ctrl (click) = without the file dialog.</summary>
        void SaveKeys(bool delayed, bool quick)
        {
            if (delayed) DelayedArea(() => SaveAfterDelay(quick)); else Save(quick);
        }

        bool delayedShot;   // copying / saving after the countdown: the shutter has already sounded at the grab

        void DelayedArea(Action finish)
        {
            if (!hasSel || sel.Width < 1 || sel.Height < 1 || DelayedRun.Running) return;
            CommitText();
            popup = null;
            zoomKey = zoomSticky = false;
            if (cursorHidden) { Cursor.Show(); cursorHidden = false; }
            var area = new Rectangle(vs.X + sel.X, vs.Y + sel.Y, sel.Width, sel.Height);
            Hide();
            DelayedRun.Start(S, area,
                () =>
                {
                    using (var fresh = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb))
                    {
                        using (var g = Graphics.FromImage(fresh)) Native.CopyScreen(g, area);
                        ReplaceShot(fresh, sel.Location);
                    }
                    delayedShot = true;
                    return true;
                },
                finish,
                () =>
                {
                    if (IsDisposed) return;
                    Show();
                    Native.ForceForeground(Handle);
                    Activate();
                    Redraw(true);
                    Invalidate();
                });
        }

        /// <summary>Puts newly grabbed pixels into the screenshot and rebuilds what depends on it (drawings stay).</summary>
        void ReplaceShot(Bitmap fresh, Point at)
        {
            using (var g = Graphics.FromImage(shot))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(fresh, at.X, at.Y);
            }
            using (var g = Graphics.FromImage(dim))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(fresh, at.X, at.Y);
                g.CompositingMode = CompositingMode.SourceOver;
                int alpha = Settings.Clamp(S.DimPercent, 0, 90) * 255 / 100;
                if (alpha > 0)
                    using (var b = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0))) g.FillRectangle(b, at.X, at.Y, fresh.Width, fresh.Height);
            }
            if (EraserShape.Source != null) EraserShape.Source.Dispose();
            EraserShape.Source = new TextureBrush(shot) { WrapMode = WrapMode.Clamp };
            if (canvas != null) RebuildCanvas();
            composedDirty = true;
        }

        /// <summary>Copy after the countdown; if the clipboard was busy the capture window comes back.</summary>
        void CopyAfterDelay()
        {
            Copy();
            if (IsDisposed) { FocusRelay.Run(); return; }   // copied: let the program in front notice the new picture
            delayedShot = false;
            Show();
            Native.ForceForeground(Handle);
            Activate();
            Redraw(true);
            Invalidate();
        }

        /// <summary>Save after the countdown: the file dialog needs a foreground window, so the capture window
        /// comes back invisible under it; if the dialog is cancelled the window is shown again.</summary>
        void SaveAfterDelay(bool quick)
        {
            bool dialog = S.AskSaveDialog && !quick;
            if (dialog)
            {
                Opacity = 0;
                Show();
                Native.ForceForeground(Handle);
            }
            Save(quick);
            if (IsDisposed) return;   // saved: the window has closed
            delayedShot = false;
            Opacity = 1;
            if (!Visible) Show();
            Native.ForceForeground(Handle);
            Activate();
            Redraw(true);
            Invalidate();
        }

        static bool IsJpg(string p)
        {
            return p.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
        }
    }
}
