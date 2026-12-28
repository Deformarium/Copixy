using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Copixy
{
    enum Tool { None, Line, Polyline, Pencil, Rect, Ellipse, Text, Cursor, Hand, Eraser }

    abstract class Shape
    {
        public Color Color;
        public float Width;
        public BlendMode Mode = BlendMode.Normal;
        public float Opacity = 1f;

        // ---- Object Mode (see ObjectEdit.cs) ----
        static int lastId;
        /// <summary>Stays the same in copies: finds the selected object again after undo / redo.</summary>
        public int Id = ++lastId;
        /// <summary>Drawn in Object Mode: lives in the object layer and can be selected and edited.</summary>
        public bool Obj;
        /// <summary>Rotation in degrees around the centre of Box (rectangles, ellipses, pencil).</summary>
        public float Angle;

        public abstract void Draw(Graphics g);
        /// <summary>An independent copy. Objects are never changed in place once they are in the undo history.</summary>
        public virtual Shape Clone() { return (Shape)MemberwiseClone(); }
        /// <summary>Geometry before the rotation, without the line thickness.</summary>
        public virtual RectangleF Box { get { return RectangleF.Empty; } }
        /// <summary>Fits the shape into a new box; the edges may be swapped (mirrored).</summary>
        public virtual void SetBox(float l, float t, float r, float b) { }
        public virtual void Offset(float dx, float dy) { }
        /// <summary>Outline for hit tests, before the rotation (null: nothing to hit).</summary>
        protected virtual GraphicsPath HitPath() { return null; }
        protected virtual bool HitInside { get { return false; } }

        /// <summary>Is the point on the drawn line (or on the fill), within tol pixels?</summary>
        public bool Hit(PointF p, float tol)
        {
            var c = Center(Box);
            if (Angle != 0) p = Rotate(p, c, -Angle);
            using (var path = HitPath())
            {
                if (path == null) return false;
                if (HitInside && path.IsVisible(p)) return true;
                using (var pen = new Pen(Color.Black, (HitInside ? 0 : Width) + 2 * tol) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    return path.IsOutlineVisible(p, pen);
            }
        }

        public static PointF Center(RectangleF r) { return new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); }

        public static PointF Rotate(PointF p, PointF c, float deg)
        {
            double a = deg * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            double x = p.X - c.X, y = p.Y - c.Y;
            return new PointF((float)(c.X + x * cos - y * sin), (float)(c.Y + x * sin + y * cos));
        }

        /// <summary>Corners of r (top left, top right, bottom right, bottom left), rotated by Angle around c.</summary>
        public PointF[] Corners(RectangleF r, PointF c)
        {
            var q = new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) };
            if (Angle != 0) for (int i = 0; i < 4; i++) q[i] = Rotate(q[i], c, Angle);
            return q;
        }

        public static RectangleF BoundsOf(IList<PointF> pts)
        {
            if (pts.Count == 0) return RectangleF.Empty;
            float l = pts[0].X, t = pts[0].Y, r = l, b = t;
            foreach (var p in pts) { l = Math.Min(l, p.X); t = Math.Min(t, p.Y); r = Math.Max(r, p.X); b = Math.Max(b, p.Y); }
            return RectangleF.FromLTRB(l, t, r, b);
        }

        protected RectangleF RotatedExtent(RectangleF r)
        {
            return Angle == 0 ? r : BoundsOf(Corners(r, Center(Box)));
        }

        /// <summary>Turns the drawing by Angle; the caller restores the state.</summary>
        protected GraphicsState Turn(Graphics g)
        {
            var st = g.Save();
            var c = Center(Box);
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform(Angle);
            g.TranslateTransform(-c.X, -c.Y);
            return st;
        }

        /// <summary>Area the shape may touch (world coordinates).</summary>
        public abstract RectangleF Extent(Graphics g);

        protected static RectangleF Grow(RectangleF r, float d) { r.Inflate(d, d); return r; }

        protected Pen MakePen()
        {
            var p = new Pen(Color, Width);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        /// <summary>Pen of the Line and Polyline tools: flat ends exactly at the clicked points, square dashes.</summary>
        protected Pen MakeLinePen(bool dashed)
        {
            var p = new Pen(Color, Width) { StartCap = LineCap.Flat, EndCap = LineCap.Flat, LineJoin = LineJoin.Round };
            // the same rhythm as the round dashes of the shapes (2 + two half-width caps, 1.2 clear)
            if (dashed) { p.DashCap = DashCap.Flat; p.DashPattern = new float[] { 3f, 1.2f }; }
            return p;
        }

        /// <summary>
        /// Arrowhead with a sharp tip exactly at b. Returns the point where the line has to end (inside the head),
        /// or a itself when the arrow is so short that the head covers it all.
        /// </summary>
        protected PointF DrawArrowHead(Graphics g, PointF a, PointF b)
        {
            const float Slope = 0.55f;   // half width / length
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) return a;
            float ux = dx / len, uy = dy / len;
            float head = Math.Min(len, Math.Max(12f, Width * 3.6f) + Math.Max(1f, Width * 0.5f));
            float half = head * Slope;
            var basePt = new PointF(b.X - ux * head, b.Y - uy * head);
            using (var br = new SolidBrush(Color))
                g.FillPolygon(br, new[]
                {
                    b,
                    new PointF(basePt.X - uy * half, basePt.Y + ux * half),
                    new PointF(basePt.X + uy * half, basePt.Y - ux * half)
                });
            // the flat end of the line stays where the head is wider than the line
            float back = Math.Max(head * 0.6f, Width / 2 / Slope + 1);
            return back >= len ? a : new PointF(b.X - ux * back, b.Y - uy * back);
        }
    }

    class LineShape : Shape
    {
        public PointF A, B;
        public bool Dashed, Arrow;

        public bool IsEmpty { get { return Math.Abs(A.X - B.X) < 1 && Math.Abs(A.Y - B.Y) < 1; } }

        public override RectangleF Box { get { return BoundsOf(new[] { A, B }); } }
        public override void Offset(float dx, float dy) { A = new PointF(A.X + dx, A.Y + dy); B = new PointF(B.X + dx, B.Y + dy); }
        protected override GraphicsPath HitPath() { var p = new GraphicsPath(); p.AddLine(A, B); return p; }

        public override RectangleF Extent(Graphics g)
        {
            var r = RectangleF.FromLTRB(Math.Min(A.X, B.X), Math.Min(A.Y, B.Y), Math.Max(A.X, B.X), Math.Max(A.Y, B.Y));
            return Grow(r, Math.Max(12f, Width * 3.6f) + Width + 4);
        }

        public override void Draw(Graphics g)
        {
            if (IsEmpty) return;
            using (var p = MakeLinePen(Dashed))
            {
                if (!Arrow) { g.DrawLine(p, A, B); return; }
                PointF end = DrawArrowHead(g, A, B);
                if (end != A) g.DrawLine(p, A, end);
            }
        }
    }

    /// <summary>Broken line: click adds a vertex, the last segment follows the mouse, right-click ends.</summary>
    class PolylineShape : Shape
    {
        public List<PointF> Points = new List<PointF>();
        public bool Dashed, Arrow;

        /// <summary>The last point is back at the first one.</summary>
        public bool IsClosed { get { return Points.Count > 3 && Points[0] == Points[Points.Count - 1]; } }

        public override Shape Clone() { var c = (PolylineShape)base.Clone(); c.Points = new List<PointF>(Points); return c; }
        public override RectangleF Box { get { return BoundsOf(Points); } }
        public override void Offset(float dx, float dy) { for (int i = 0; i < Points.Count; i++) Points[i] = new PointF(Points[i].X + dx, Points[i].Y + dy); }
        protected override GraphicsPath HitPath()
        {
            if (Points.Count < 2) return null;
            var p = new GraphicsPath(); p.AddLines(Points.ToArray()); return p;
        }

        public override RectangleF Extent(Graphics g)
        {
            if (Points.Count == 0) return RectangleF.Empty;
            float l = Points[0].X, t = Points[0].Y, r = l, b = t;
            foreach (var p in Points) { l = Math.Min(l, p.X); t = Math.Min(t, p.Y); r = Math.Max(r, p.X); b = Math.Max(b, p.Y); }
            return Grow(RectangleF.FromLTRB(l, t, r, b), Math.Max(12f, Width * 3.6f) + Width + 4);
        }

        public override void Draw(Graphics g)
        {
            if (Points.Count < 2) return;
            var pts = new List<PointF>(Points);
            using (var p = MakeLinePen(Dashed))
            using (var path = new GraphicsPath())
            {
                int last = pts.Count - 1;
                if (Arrow)
                {
                    // the last segment ends in an arrowhead, like the Line tool; one path, so the corners stay joined
                    PointF end = DrawArrowHead(g, pts[last - 1], pts[last]);
                    if (end == pts[last - 1]) pts.RemoveAt(last); else pts[last] = end;
                    if (pts.Count < 2) return;
                }
                path.AddLines(pts.ToArray());
                // back at the first point: join the ends instead of leaving a notch between two flat caps
                if (!Arrow && IsClosed) path.CloseFigure();
                g.DrawPath(p, path);
            }
        }
    }

    class PencilShape : Shape
    {
        public List<PointF> Points = new List<PointF>();

        public override Shape Clone() { var c = (PencilShape)base.Clone(); c.Points = new List<PointF>(Points); return c; }
        public override RectangleF Box { get { return BoundsOf(Points); } }
        public override void Offset(float dx, float dy) { for (int i = 0; i < Points.Count; i++) Points[i] = new PointF(Points[i].X + dx, Points[i].Y + dy); }
        public override void SetBox(float l, float t, float r, float b)
        {
            var o = Box;
            for (int i = 0; i < Points.Count; i++)
            {
                // a perfectly straight stroke has no width (or height) to stretch
                float x = o.Width < 0.01f ? (l + r) / 2 : l + (Points[i].X - o.X) / o.Width * (r - l);
                float y = o.Height < 0.01f ? (t + b) / 2 : t + (Points[i].Y - o.Y) / o.Height * (b - t);
                Points[i] = new PointF(x, y);
            }
        }
        protected override GraphicsPath HitPath()
        {
            if (Points.Count == 0) return null;
            var p = new GraphicsPath();
            if (Points.Count == 1) p.AddLine(Points[0].X, Points[0].Y, Points[0].X + 0.1f, Points[0].Y);
            else p.AddLines(Points.ToArray());
            return p;
        }

        public override RectangleF Extent(Graphics g)
        {
            if (Points.Count == 0) return RectangleF.Empty;
            return Grow(RotatedExtent(Box), Width / 2 + 3);
        }

        public override void Draw(Graphics g)
        {
            if (Points.Count == 0) return;
            if (Angle != 0)
            {
                var st = Turn(g);
                DrawStroke(g);
                g.Restore(st);
            }
            else DrawStroke(g);
        }

        void DrawStroke(Graphics g)
        {
            if (Points.Count == 1)
            {
                using (var b = new SolidBrush(Color))
                    g.FillEllipse(b, Points[0].X - Width / 2, Points[0].Y - Width / 2, Width, Width);
                return;
            }
            using (var p = MakePen())
            using (var path = new GraphicsPath())
            {
                path.AddLines(Points.ToArray());
                g.DrawPath(p, path);
            }
        }
    }

    /// <summary>Eraser: paints with a brush made of the original screenshot, erasing everything drawn before.</summary>
    class EraserShape : PencilShape
    {
        public static Brush Source;   // TextureBrush of the original screenshot (set by the capture window)

        public override void Draw(Graphics g)
        {
            if (Source == null || Points.Count == 0) return;
            if (Points.Count == 1)
            {
                g.FillEllipse(Source, Points[0].X - Width / 2, Points[0].Y - Width / 2, Width, Width);
                return;
            }
            using (var p = new Pen(Source, Width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var path = new GraphicsPath())
            {
                path.AddLines(Points.ToArray());
                g.DrawPath(p, path);
            }
        }
    }

    /// <summary>"Erase all": covers everything drawn before with the original screenshot (undoable).</summary>
    class EraseAllShape : Shape
    {
        public override RectangleF Extent(Graphics g) { return new RectangleF(-100000, -100000, 200000, 200000); }

        public override void Draw(Graphics g)
        {
            if (EraserShape.Source == null) return;
            g.FillRectangle(EraserShape.Source, g.VisibleClipBounds);
        }
    }

    /// <summary>Cursor image placed on the screenshot. Stays an object: it can be moved and deleted.</summary>
    class StampShape : Shape
    {
        // [style][size]: 0 = arrow, 1 = hand with a pointing finger; sizes 24 / 40 / 64 px.
        // Figma renders of "Cursor-Icons" / "Hand-Icons", sizes Md, Lg, xLg: white body, black outline.
        public static readonly string[][] Names =
        {
            new[] { "cursor_Md@1", "cursor_Lg@1", "cursor_xLg@1" },
            new[] { "hand_Md@1", "hand_Lg@1", "hand_xLg@1" },
        };
        public static string NameOf(int style, int size)
        {
            return Names[Math.Max(0, Math.Min(Names.Length - 1, style))][Math.Max(0, Math.Min(2, size))];
        }

        public Point Pos;          // top-left corner
        public int SizeIdx;
        public int Style;          // 0 arrow, 1 hand

        public Bitmap Image { get { return Res.Icon(NameOf(Style, SizeIdx)); } }

        public Rectangle Rect
        {
            get { var b = Image; return b == null ? Rectangle.Empty : new Rectangle(Pos.X, Pos.Y, b.Width, b.Height); }
        }

        /// <summary>Pointer tip relative to the image's top-left corner: the arrow tip, or the fingertip of the hand.</summary>
        public Point HotSpot
        {
            get
            {
                var b = Image;
                if (b == null) return Point.Empty;
                Point p;
                if (!tips.TryGetValue(b, out p)) { p = FindTip(b, Style == 0); tips[b] = p; }
                return p;
            }
        }

        static readonly System.Collections.Generic.Dictionary<Bitmap, Point> tips = new System.Collections.Generic.Dictionary<Bitmap, Point>();

        // Topmost opaque row of the image: its left end is the arrow tip, the middle of its run is the fingertip.
        // The row belongs to the black outline, so the tip itself is one pixel further in.
        static Point FindTip(Bitmap b, bool arrow)
        {
            for (int y = 0; y < b.Height; y++)
            {
                int x0 = -1, x1 = -1;
                for (int x = 0; x < b.Width; x++)
                    if (b.GetPixel(x, y).A > 128) { if (x0 < 0) x0 = x; x1 = x; }
                if (x0 >= 0) return arrow ? new Point(x0 + 1, y + 1) : new Point((x0 + x1 + 1) / 2, y + 1);
            }
            return new Point(b.Width / 2, 0);
        }

        public override RectangleF Box { get { return Rect; } }
        public override void Offset(float dx, float dy) { Pos = new Point(Pos.X + (int)dx, Pos.Y + (int)dy); }

        /// <summary>Another size with the pointer tip where it was.</summary>
        public void Resize(int size)
        {
            var a = HotSpot;
            SizeIdx = size;
            var b = HotSpot;
            Pos = new Point(Pos.X + a.X - b.X, Pos.Y + a.Y - b.Y);
        }

        public override RectangleF Extent(Graphics g) { return Rect; }

        public override void Draw(Graphics g)
        {
            var b = Image;
            if (b == null) return;
            var im = g.InterpolationMode; var po = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(b, Rect, 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
            g.InterpolationMode = im; g.PixelOffsetMode = po;
        }
    }

    class BoxShape : Shape
    {
        public RectangleF R;
        public bool Ellipse;
        public bool Dashed;
        public bool Filled;     // solid shape: no outline, dashes or thickness

        public bool IsEmpty { get { return R.Width < 1 && R.Height < 1; } }

        public override RectangleF Box { get { return R; } }
        public override void Offset(float dx, float dy) { R.Offset(dx, dy); }
        public override void SetBox(float l, float t, float r, float b)
        {
            R = new RectangleF(Math.Min(l, r), Math.Min(t, b), Math.Max(1, Math.Abs(r - l)), Math.Max(1, Math.Abs(b - t)));
        }
        protected override bool HitInside { get { return Filled; } }
        protected override GraphicsPath HitPath()
        {
            var p = new GraphicsPath();
            var r = new RectangleF(R.X, R.Y, Math.Max(1, R.Width), Math.Max(1, R.Height));
            if (Ellipse) p.AddEllipse(r); else p.AddRectangle(r);
            return p;
        }

        public override RectangleF Extent(Graphics g) { return RotatedExtent(Grow(R, Width / 2 + 3)); }

        public override void Draw(Graphics g)
        {
            if (IsEmpty) return;
            if (Angle != 0)
            {
                var st = Turn(g);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawBox(g);
                g.Restore(st);
            }
            else DrawBox(g);
        }

        void DrawBox(Graphics g)
        {
            if (Filled)
            {
                using (var b = new SolidBrush(Color))
                {
                    var sm = g.SmoothingMode;
                    if (Ellipse) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillEllipse(b, R); }
                    else g.FillRectangle(b, R);
                    g.SmoothingMode = sm;
                }
                return;
            }
            using (var p = MakePen())
            {
                p.LineJoin = LineJoin.Miter;
                if (Dashed)
                {
                    p.DashCap = DashCap.Round;
                    p.DashPattern = new float[] { 2f, 2.2f };
                }
                if (Ellipse) g.DrawEllipse(p, R);
                else g.DrawRectangle(p, R.X, R.Y, R.Width, R.Height);
            }
        }
    }

    class TextShape : Shape
    {
        public PointF Pos;
        public string Text = "";
        public string Family;
        public float Size;
        public int Weight;
        /// <summary>Caret position while editing (-1 = end of the text).</summary>
        public int CaretAt = -1;
        public int CaretIndex { get { return CaretAt < 0 || CaretAt > Text.Length ? Text.Length : CaretAt; } }

        static StringFormat fmt;
        public static StringFormat Format
        {
            get
            {
                if (fmt == null)
                {
                    fmt = (StringFormat)StringFormat.GenericTypographic.Clone();
                    fmt.FormatFlags = (fmt.FormatFlags | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap) & ~StringFormatFlags.LineLimit;
                }
                return fmt;
            }
        }

        public Font Font { get { return Res.GetFont(Family, Size, Weight); } }

        public override void Offset(float dx, float dy) { Pos = new PointF(Pos.X + dx, Pos.Y + dy); }

        public override RectangleF Extent(Graphics g) { return Grow(Bounds(g), Size * 0.3f + 4); }

        public float LineHeight(Graphics g)
        {
            try { return Font.GetHeight(g); }
            catch { return Size * 1.21f; }
        }

        public override void Draw(Graphics g)
        {
            if (string.IsNullOrEmpty(Text)) return;
            using (var b = new SolidBrush(Color))
            {
                float lh = LineHeight(g);
                string[] lines = Text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    if (lines[i].Length > 0)
                        FillText(g, lines[i], Font, b, new PointF(Pos.X, Pos.Y + i * lh), Format);
            }
        }

        /// <summary>
        /// Text drawn as a vector outline: anti-aliasing is always on and does not depend
        /// on ClearType settings or the font's hinting tables.
        /// </summary>
        public static void FillText(Graphics g, string text, Font font, Brush brush, PointF origin, StringFormat fmt)
        {
            if (string.IsNullOrEmpty(text)) return;
            var oldSm = g.SmoothingMode;
            var oldPo = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var path = new GraphicsPath())
            {
                path.AddString(text, font.FontFamily, (int)font.Style, font.Size, origin, fmt);
                g.FillPath(brush, path);
            }
            g.SmoothingMode = oldSm;
            g.PixelOffsetMode = oldPo;
        }

        public static void FillText(Graphics g, string text, Font font, Brush brush, RectangleF rect, StringFormat fmt)
        {
            if (string.IsNullOrEmpty(text)) return;
            var oldSm = g.SmoothingMode;
            var oldPo = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var path = new GraphicsPath())
            {
                path.AddString(text, font.FontFamily, (int)font.Style, font.Size, rect, fmt);
                g.FillPath(brush, path);
            }
            g.SmoothingMode = oldSm;
            g.PixelOffsetMode = oldPo;
        }

        /// <summary>Position and height of the caret (at CaretIndex).</summary>
        public RectangleF Caret(Graphics g)
        {
            float lh = LineHeight(g);
            string before = Text.Substring(0, CaretIndex);
            string[] lines = before.Split('\n');
            string last = lines[lines.Length - 1];
            float w = TextWidth(g, last);
            return new RectangleF(Pos.X + w + 1, Pos.Y + (lines.Length - 1) * lh, Math.Max(1.5f, Size / 14f), lh);
        }

        public float TextWidth(Graphics g, string s)
        {
            return string.IsNullOrEmpty(s) ? 0 : g.MeasureString(s, Font, PointF.Empty, Format).Width;
        }

        public RectangleF Bounds(Graphics g)
        {
            float lh = LineHeight(g);
            string[] lines = Text.Split('\n');
            float w = 0;
            foreach (var l in lines)
                if (l.Length > 0) w = Math.Max(w, g.MeasureString(l, Font, PointF.Empty, Format).Width);
            return new RectangleF(Pos.X, Pos.Y, Math.Max(w, Size * 0.6f), lines.Length * lh);
        }
    }
}
