using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Copixy
{
    /// <summary>
    /// Countdown badge of the delayed capture (Figma component "Count_Down", modes Count / Done): a 40 × 40 tile with
    /// viewfinder corners and the seconds left, or a green check when the screenshot is taken.
    /// A layered, click-through-free but never-activated window: menus, tooltips and hover states of other programs stay
    /// open while it is shown, a click on it cancels. Where Windows allows it (10, version 2004 and later) the badge is
    /// excluded from screen capture, otherwise the caller hides it for the moment of the capture.
    /// </summary>
    class CountdownBadge : Form
    {
        public const int Positions = 6;   // bottom right, bottom left, top right, top left, centre of the screen, next to the cursor

        readonly int position;
        readonly Screen screen;           // corners and centre: the monitor the countdown started on
        readonly Timer follow = new Timer { Interval = 15 };
        int value;
        bool done;
        float k = 1f;
        Point lastCursor;

        /// <summary>Clicked: the user wants to cancel the countdown.</summary>
        public event Action Clicked;

        /// <summary>True when Windows keeps the badge out of screenshots (SetWindowDisplayAffinity).</summary>
        public bool ExcludedFromCapture { get; private set; }

        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SZ { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref PT pptDst, ref SZ psize, IntPtr hdcSrc, ref PT pprSrc, int crKey, ref BLEND pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

        const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
        const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;

        public CountdownBadge(int position)
        {
            this.position = Math.Max(0, Math.Min(Positions - 1, position));
            screen = Screen.FromPoint(Cursor.Position);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            follow.Tick += delegate
            {
                var c = Cursor.Position;
                if (c != lastCursor) Render();
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                // WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE
                cp.ExStyle |= 0x80000 | 0x80 | 0x8 | 0x08000000;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void WndProc(ref Message m)
        {
            // a click on the badge must not take the focus away from the menu being captured
            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
            base.WndProc(ref m);
        }

        /// <summary>Shows (or updates) the badge with the seconds left.</summary>
        public void ShowValue(int seconds)
        {
            value = seconds;
            done = false;
            if (!Visible)
            {
                Render();          // size and place first, so it doesn't flash at 0, 0
                Show();
                try { ExcludedFromCapture = SetWindowDisplayAffinity(Handle, WDA_EXCLUDEFROMCAPTURE); }
                catch { ExcludedFromCapture = false; }
                if (position == 5) follow.Start();
            }
            Render();
        }

        /// <summary>The screenshot has been taken: the green check (Figma mode "Done").</summary>
        public void ShowDone()
        {
            done = true;
            follow.Stop();
            if (!Visible) Show();
            Render();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Clicked != null) Clicked();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { follow.Stop(); follow.Dispose(); }
            base.Dispose(disposing);
        }

        // ---------------- placement ----------------

        int Size40 { get { return (int)Math.Round(40 * k); } }
        int ShadowRoom { get { return (int)Math.Ceiling(20 * k); } }   // room for the shadow (0 / 3.33, blur 13.33)

        /// <summary>Top-left corner of the 40 × 40 tile on the screen, for the current position setting.</summary>
        Point TilePos()
        {
            int s = Size40;
            if (position == 5)
            {
                // next to the cursor, below right of it (like a tooltip); flips when it would leave the screen
                var c = Cursor.Position;
                lastCursor = c;
                var b = Screen.FromPoint(c).Bounds;
                int x = c.X + (int)Math.Round(16 * k), y = c.Y + (int)Math.Round(20 * k);
                if (x + s > b.Right) x = c.X - (int)Math.Round(8 * k) - s;
                if (y + s > b.Bottom) y = c.Y - (int)Math.Round(8 * k) - s;
                return new Point(x, y);
            }
            var wa = screen.WorkingArea;
            int inset = (int)Math.Round(24 * k);
            switch (position)
            {
                case 1: return new Point(wa.Left + inset, wa.Bottom - inset - s);
                case 2: return new Point(wa.Right - inset - s, wa.Top + inset);
                case 3: return new Point(wa.Left + inset, wa.Top + inset);
                case 4: var sb = screen.Bounds; return new Point(sb.Left + (sb.Width - s) / 2, sb.Top + (sb.Height - s) / 2);
                default: return new Point(wa.Right - inset - s, wa.Bottom - inset - s);
            }
        }

        Point ScaleProbe()
        {
            if (position == 5) return Cursor.Position;
            var b = screen.Bounds;
            return new Point(b.Left + b.Width / 2, b.Top + b.Height / 2);
        }

        // ---------------- painting ----------------

        /// <summary>Places the window, paints the badge into a 32-bit bitmap and hands it to the layered window.</summary>
        void Render()
        {
            if (IsDisposed) return;
            k = Native.ScaleAt(ScaleProbe());
            int m = ShadowRoom, s = Size40;
            var tile = TilePos();
            var bounds = new Rectangle(tile.X - m, tile.Y - m, s + m * 2, s + m * 2);
            if (!IsHandleCreated) { Bounds = bounds; var h = Handle; }   // the window must exist before UpdateLayeredWindow
            using (var bmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    PaintBadge(g, new Rectangle(m, m, s, s));
                }
                IntPtr screenDc = GetDC(IntPtr.Zero), memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(memDc, hBmp);
                var size = new SZ { W = bounds.Width, H = bounds.Height };
                var src = new PT();
                var dst = new PT { X = bounds.X, Y = bounds.Y };
                var blend = new BLEND { Op = 0, Flags = 0, Alpha = 255, Format = 1 };   // AC_SRC_OVER, AC_SRC_ALPHA
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);   // ULW_ALPHA
                SelectObject(memDc, old);
                DeleteObject(hBmp);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
            // keep it above everything that opened since (menus, tooltips), without activating it
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);   // HWND_TOPMOST, NOSIZE | NOMOVE | NOACTIVATE
        }

        /// <summary>Figma "Count_Down": Surface/High tile, radius 3.33, 1 px Border/Focus/Overlay 2 outside,
        /// drop shadow 0 / 3.33, blur 13.33, black 15 %; viewfinder corners; the digit in Tahoma Bold 22 / 28 or the check.</summary>
        void PaintBadge(Graphics g, Rectangle r)
        {
            var t = Theme.Current;
            float rad = 3.333f * k;
            Theme.DropShadow(g, r, rad, Color.FromArgb(38, 0, 0, 0), 3.333f * k, 13.333f * k);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Theme.Fill(g, r, rad, t.SurfaceHigh);
            Theme.StrokeOutside(g, r, rad, t.CoordBorder, Theme.Px(1, k));
            PaintCorners(g, r, t);

            if (done)
            {
                // Check-Done-Default (24 × 24 at 8, 8): M 0 4 L 6 10 L 16 0 at 4, 7, stroke 4, round caps
                using (var p = new Pen(Color.FromArgb(0x10, 0x96, 0x00), 4 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(p, new[] { P(r, 12, 19), P(r, 18, 25), P(r, 28, 15) });
            }
            else
            {
                var f = Res.GetFont("Lato", 22 * k, 700);   // the DS UI font = Tahoma, Bold
                Theme.UiText(g, value.ToString(), f, t.TextPrimary,
                    new Rectangle(r.X, r.Y + (int)Math.Round(6 * k), r.Width, (int)Math.Round(28 * k)), StringAlignment.Center);
            }
        }

        PointF P(Rectangle r, float x, float y) { return new PointF(r.X + x * k, r.Y + y * k); }

        /// <summary>The four 8 × 8 corner brackets (stroke 2), filled with the brand gradient top to bottom,
        /// with a 1.32 px white outline outside, the whole group at 50 % opacity.</summary>
        void PaintCorners(Graphics g, Rectangle r, Theme t)
        {
            using (var layer = new Bitmap(r.Width + 8, r.Height + 8, PixelFormat.Format32bppArgb))
            {
                var o = new Rectangle(4, 4, r.Width, r.Height);   // the tile inside the layer
                using (var lg = Graphics.FromImage(layer))
                using (var lines = new GraphicsPath())
                {
                    lg.SmoothingMode = SmoothingMode.AntiAlias;
                    lg.PixelOffsetMode = PixelOffsetMode.Half;
                    lines.StartFigure(); lines.AddLines(new[] { P(o, 11, 3), P(o, 3, 3), P(o, 3, 11) });
                    lines.StartFigure(); lines.AddLines(new[] { P(o, 29, 3), P(o, 37, 3), P(o, 37, 11) });
                    lines.StartFigure(); lines.AddLines(new[] { P(o, 3, 29), P(o, 3, 37), P(o, 11, 37) });
                    lines.StartFigure(); lines.AddLines(new[] { P(o, 37, 29), P(o, 37, 37), P(o, 29, 37) });
                    using (var white = new Pen(Color.White, (2 + 1.32f * 2) * k) { LineJoin = LineJoin.Miter })
                        lg.DrawPath(white, lines);
                    var top = P(o, 0, 2); var bottom = P(o, 0, 38);
                    using (var grad = new LinearGradientBrush(new PointF(top.X, top.Y - 0.01f), new PointF(bottom.X, bottom.Y + 0.01f), t.BadgeCornerTop, t.BadgeCornerBottom))
                    using (var stroke = new Pen(grad, 2 * k) { LineJoin = LineJoin.Miter })
                        lg.DrawPath(stroke, lines);
                }
                using (var ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(new ColorMatrix { Matrix33 = 0.5f });
                    g.DrawImage(layer, new Rectangle(r.X - 4, r.Y - 4, layer.Width, layer.Height), 0, 0, layer.Width, layer.Height, GraphicsUnit.Pixel, ia);
                }
            }
        }
    }

    /// <summary>
    /// Marks the area of a delayed area capture: a dashed black / white line just outside the area, 50 % opacity.
    /// Click-through (WS_EX_TRANSPARENT) and never activated, so whatever is under it can be used; kept out of
    /// screenshots like the badge.
    /// </summary>
    class AreaFrame : Form
    {
        readonly Rectangle area;      // screen pixels
        public bool ExcludedFromCapture { get; private set; }

        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SZ { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref PT pptDst, ref SZ psize, IntPtr hdcSrc, ref PT pprSrc, int crKey, ref BLEND pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

        public AreaFrame(Rectangle area)
        {
            this.area = area;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                // WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE
                cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8 | 0x08000000;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void ShowFrame()
        {
            float k = Native.ScaleAt(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2));
            int w = Math.Max(1, (int)Math.Round(k));   // 1 px at 100 %
            var b = Rectangle.Inflate(area, w, w);     // the line runs just outside the captured pixels
            Bounds = b;
            var h = Handle;
            using (var bmp = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    var r = new Rectangle(0, 0, b.Width, b.Height);
                    using (var white = new SolidBrush(Color.White)) FillRing(g, white, r, w);
                    // black dashes over the white line: 4 on, 4 off (scaled), walking around the frame
                    int dash = Math.Max(2, (int)Math.Round(4 * k));
                    using (var black = new SolidBrush(Color.Black))
                    {
                        for (int x = 0; x < r.Width; x += dash * 2)
                        {
                            g.FillRectangle(black, x, 0, Math.Min(dash, r.Width - x), w);
                            g.FillRectangle(black, x, r.Height - w, Math.Min(dash, r.Width - x), w);
                        }
                        for (int y = 0; y < r.Height; y += dash * 2)
                        {
                            g.FillRectangle(black, 0, y, w, Math.Min(dash, r.Height - y));
                            g.FillRectangle(black, r.Width - w, y, w, Math.Min(dash, r.Height - y));
                        }
                    }
                }
                IntPtr screenDc = GetDC(IntPtr.Zero), memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(memDc, hBmp);
                var size = new SZ { W = b.Width, H = b.Height };
                var src = new PT();
                var dst = new PT { X = b.X, Y = b.Y };
                var blend = new BLEND { Op = 0, Flags = 0, Alpha = 128, Format = 1 };   // 50 % of the whole window
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
                SelectObject(memDc, old);
                DeleteObject(hBmp);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
            Show();
            try { ExcludedFromCapture = SetWindowDisplayAffinity(Handle, 0x11); } catch { ExcludedFromCapture = false; }
        }

        static void FillRing(Graphics g, Brush b, Rectangle r, int w)
        {
            g.FillRectangle(b, r.X, r.Y, r.Width, w);
            g.FillRectangle(b, r.X, r.Bottom - w, r.Width, w);
            g.FillRectangle(b, r.X, r.Y, w, r.Height);
            g.FillRectangle(b, r.Right - w, r.Y, w, r.Height);
        }
    }

    /// <summary>
    /// The delayed capture itself, shared by the hotkey (whole screen) and Shift+click Copy / Save (the selected area):
    /// counts down in the badge (and frames the area), then grabs the screen with both kept out of the picture,
    /// shows the check for a moment and finishes. The hotkey again = right away, Esc or a click on the badge = cancel.
    /// </summary>
    static class DelayedRun
    {
        static CountdownBadge badge;
        static AreaFrame frame;
        static Timer timer;
        static int left;
        static bool taking, tickSound, endSound;
        static Func<bool> grab;
        static Action finish, cancel;

        public static bool Running { get { return badge != null; } }

        /// <param name="area">screen rectangle to frame, or null (whole screen)</param>
        /// <param name="grabNow">takes the screenshot; false = failed (the run just ends)</param>
        /// <param name="whenDone">right after the grab: copy, save …</param>
        /// <param name="whenCancelled">the user cancelled (may be null)</param>
        /// <param name="set">where the badge is, how long it counts, which sounds are on</param>
        public static void Start(Settings set, Rectangle? area, Func<bool> grabNow, Action whenDone, Action whenCancelled)
        {
            End();
            grab = grabNow; finish = whenDone; cancel = whenCancelled;
            left = Math.Max(1, Math.Min(60, set.DelaySeconds));
            tickSound = set.DelaySound;
            endSound = set.DelaySound || set.CaptureSound;
            if (area.HasValue && area.Value.Width > 0 && area.Value.Height > 0)
            {
                frame = new AreaFrame(area.Value);
                frame.ShowFrame();
            }
            badge = new CountdownBadge(set.DelayBadge);
            badge.Clicked += Cancel;
            EscapeKey.Hold(Cancel);
            badge.ShowValue(left);
            if (tickSound) Sounds.Tick();
            timer = new Timer { Interval = 1000 };
            timer.Tick += delegate
            {
                left--;
                if (left <= 0) Now();
                else if (badge != null)
                {
                    badge.ShowValue(left);
                    if (tickSound) Sounds.Tick();
                }
            };
            timer.Start();
        }

        /// <summary>Takes the screenshot right away (the hotkey pressed again during the countdown).</summary>
        public static void Now()
        {
            if (badge == null || taking) return;
            taking = true;
            StopTimer();
            EscapeKey.Release();   // from here on Esc belongs to the other windows again (the Save dialog)
            bool hidden = badge.ExcludedFromCapture && (frame == null || frame.ExcludedFromCapture);
            if (hidden) Grab();
            else
            {
                // older Windows: badge and frame would be in the screenshot, so take them away for that moment
                badge.Hide();
                if (frame != null) frame.Hide();
                After(80, Grab);
            }
        }

        public static void Cancel()
        {
            if (badge == null || taking) return;   // once the screenshot is taken it is too late to cancel
            var c = cancel;
            End();
            if (c != null) c();
        }

        static void Grab()
        {
            if (badge == null) return;
            bool ok;
            try { ok = grab(); } catch { ok = false; }
            if (!ok) { End(); return; }
            if (endSound) Sounds.Capture();
            if (frame != null) { frame.Close(); frame.Dispose(); frame = null; }
            // copy / save right away (the clipboard must hold the new picture as soon as the countdown is over),
            // then the green check for a moment
            var f = finish;
            finish = null;
            var b = badge;
            b.ShowDone();
            After(350, () => { if (badge == b) End(); });   // started first: a Save dialog must not keep the check up
            if (f != null) { try { f(); } catch { } }
        }

        static void StopTimer()
        {
            if (timer == null) return;
            timer.Stop();
            timer.Dispose();
            timer = null;
        }

        static void End()
        {
            StopTimer();
            EscapeKey.Release();
            if (frame != null) { frame.Close(); frame.Dispose(); frame = null; }
            if (badge != null) { var b = badge; badge = null; b.Close(); b.Dispose(); }
            taking = false;
            grab = null; finish = null; cancel = null;
        }

        public static void After(int ms, Action a)
        {
            var t = new Timer { Interval = ms };
            t.Tick += delegate { t.Stop(); t.Dispose(); a(); };
            t.Start();
        }
    }

    /// <summary>
    /// Esc during the countdown. The badge never has the focus, so Esc is taken as a global hotkey, only while the
    /// countdown runs; the program in front doesn't see it (an open menu stays open).
    /// </summary>
    class EscapeKey : NativeWindow
    {
        const int Id = 0x5C03;
        static EscapeKey window;
        static bool held;
        static Action pressed;
        static Timer wait;

        public static void Hold(Action onPressed)
        {
            StopWait();
            pressed = onPressed;
            if (held) return;
            if (window == null) { window = new EscapeKey(); window.CreateHandle(new CreateParams { Caption = "" }); }
            held = Native.RegisterHotKey(window.Handle, Id, Native.MOD_NOREPEAT, (uint)Keys.Escape);
        }

        /// <summary>Gives Esc back. While it is still down it is kept: its auto-repeat would close the capture window
        /// that comes back after cancelling.</summary>
        public static void Release()
        {
            pressed = null;
            if (!held || wait != null) return;
            if (!IsDown()) { Unregister(); return; }
            wait = new Timer { Interval = 30 };
            wait.Tick += delegate { if (!IsDown()) { StopWait(); Unregister(); } };
            wait.Start();
        }

        static bool IsDown() { return (Native.GetAsyncKeyState((int)Keys.Escape) & 0x8000) != 0; }

        static void Unregister()
        {
            held = false;
            Native.UnregisterHotKey(window.Handle, Id);
        }

        static void StopWait()
        {
            if (wait == null) return;
            wait.Stop();
            wait.Dispose();
            wait = null;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && (int)m.WParam == Id)
            {
                var p = pressed;
                if (p != null) p();
                return;
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>
    /// Some programs (Photoshop) look at the clipboard only when their window is activated. After a delayed capture
    /// they never lost the focus, so they would still offer the previous picture, or none. This takes the focus with
    /// an invisible window for a moment and gives it back, the way the normal capture window does.
    /// Call it after the picture is on the clipboard.
    /// </summary>
    class FocusRelay : Form
    {
        FocusRelay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Opacity = 0;
            Bounds = new Rectangle(Cursor.Position, new Size(1, 1));
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; }   // WS_EX_TOOLWINDOW: not in Alt+Tab
        }

        public static void Run()
        {
            IntPtr previous = Native.GetForegroundWindow();
            if (previous == IntPtr.Zero) return;
            var f = new FocusRelay();
            f.Show();
            Native.ForceForeground(f.Handle);
            DelayedRun.After(80, () =>
            {
                // only if the user hasn't switched to another window meanwhile
                if (Native.GetForegroundWindow() == f.Handle) Native.SetForegroundWindow(previous);
                f.Close();
                f.Dispose();
            });
        }
    }
}
