using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Copixy
{
    // Object Mode. There are two layers: plain drawings (canvas; the eraser works on them) and, above it, objects:
    // text, cursors and the shapes drawn while the tool's Object Mode is on (Shape.Obj).
    // A click on an object selects it, whatever the current tool is (Ctrl: draw or type over it). Line and polyline: drag the anchor points. Rectangle, ellipse and pencil:
    // a dashed frame with handles to resize and rotate. While it is selected the options bar edits it.
    //
    // Undo keeps whole states of the shape list. An object that is in the history is never changed in place:
    // it is replaced by a copy first (BeginEdit).
    //
    // Cursors and hands are selected in the same way; their frame has no handles, the options bar changes the size.
    partial class CaptureForm
    {
        readonly List<Shape[]> undo = new List<Shape[]>();
        readonly List<Shape[]> redo = new List<Shape[]>();

        Shape selObj;             // the selected object (drawn in Object Mode)
        Shape pickObj;            // object under the mouse button with a drawing tool: a click selects it, a drag draws
        Shape dragOrig;           // the object as it was when the drag started
        int dragHandle;           // see HandleAt
        bool dragPushed;          // this drag has already stored an undo state
        bool dragFresh;           // the object was just placed: moving it is a part of placing it
        string editKey;           // last changed property: a series of wheel steps or arrow keys is one undo step
        DateTime editAt;

        const int HandleRotate = 8, HandleAnchor = 100, HandleDelete = 1000;

        // ---------- undo ----------

        void PushUndo()
        {
            undo.Add(shapes.ToArray());
            redo.Clear();
            editKey = null;
        }

        /// <summary>Goes back to a state of the shape list.</summary>
        void Restore(Shape[] state)
        {
            bool sameDrawings = SameDrawings(state);
            InvalidateObj(selObj);
            int id = selObj == null ? 0 : selObj.Id;
            shapes.Clear();
            shapes.AddRange(state);
            hoverObj = null; dragObj = null; editKey = null;
            selObj = id == 0 ? null : VisibleObjects().Find(x => x.Id == id);
            if (selObj != null) LoadProps(selObj);
            if (sameDrawings) MarkDirty(); else RebuildCanvas();
            InvalidateObj(selObj);
        }

        bool SameDrawings(Shape[] state)
        {
            var a = shapes.FindAll(x => !IsObject(x));
            var b = Array.FindAll(state, x => !IsObject(x));
            if (a.Count != b.Length) return false;
            for (int i = 0; i < b.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static Shape[] Pop(List<Shape[]> l)
        {
            var s = l[l.Count - 1];
            l.RemoveAt(l.Count - 1);
            return s;
        }

        void Undo()
        {
            if (editing != null) { CancelText(); return; }
            if (undo.Count == 0) return;
            redo.Add(shapes.ToArray());
            Restore(Pop(undo));
            Redraw(true);
            Invalidate(sel);
        }

        void Redo()
        {
            if (redo.Count == 0) return;
            CommitText();
            if (redo.Count == 0) return;   // the text just finished was a new step
            undo.Add(shapes.ToArray());
            Restore(Pop(redo));
            Redraw(true);
            Invalidate(sel);
        }

        /// <summary>Puts n in the place of o (the same object, changed).</summary>
        Shape Swap(Shape o, Shape n)
        {
            int i = shapes.IndexOf(o);
            if (i >= 0) shapes[i] = n;
            if (selObj == o) selObj = n;
            if (hoverObj == o) hoverObj = n;
            if (dragObj == o) dragObj = n;
            return n;
        }

        /// <summary>Stores an undo state and returns a copy of the object that may be changed.</summary>
        Shape BeginEdit(Shape o)
        {
            PushUndo();
            return Swap(o, o.Clone());
        }

        // ---------- which tool, which object ----------

        static bool IsShapeTool(Tool t)
        {
            return t == Tool.Line || t == Tool.Polyline || t == Tool.Pencil || t == Tool.Rect || t == Tool.Ellipse;
        }

        static Tool ToolOf(Shape s)
        {
            if (s is StampShape) return ((StampShape)s).Style == 1 ? Tool.Hand : Tool.Cursor;
            if (s is LineShape) return Tool.Line;
            if (s is PolylineShape) return Tool.Polyline;
            if (s is BoxShape) return ((BoxShape)s).Ellipse ? Tool.Ellipse : Tool.Rect;
            return Tool.Pencil;
        }

        /// <summary>The tool whose options are on the options bar: the one of the selected object, or the current one.</summary>
        Tool PropTool { get { return selObj != null ? ToolOf(selObj) : tool; } }

        /// <summary>Ctrl held: the tool works over objects instead of selecting them (a caption on a filled rectangle).</summary>
        static bool IgnoreObjects { get { return (ModifierKeys & Keys.Control) != 0; } }

        float HitTol { get { return Math.Max(4f, 5 * scale); } }

        void SelectObj(Shape o)
        {
            if (o == selObj) return;
            InvalidateObj(selObj);
            selObj = o;
            editKey = null;
            if (o != null)
            {
                // the toolbar follows the object: its tool becomes the current one (Move stays: it works with every object)
                if (tool != Tool.None) { ShowTool(ToolOf(o)); S.LastTool = tool; }
                LoadProps(o);
            }
            InvalidateObj(o);
            Redraw(true);
        }

        void ToggleObjectMode()
        {
            if (!IsShapeTool(tool)) return;
            bool on = !S.IsObjectMode(tool);
            S.SetObjectMode(tool, on);
            Redraw(true);
            UpdateCursor(lastMouse);
        }

        // ---------- properties of the selected object ----------

        /// <summary>The options bar shows the object's properties (as it does for a text being edited).</summary>
        void LoadProps(Shape o)
        {
            if (o is StampShape) { S.CursorSize = ((StampShape)o).SizeIdx; return; }
            S.DrawColor = o.Color;
            S.Opacity = (int)Math.Round(o.Opacity * 100);
            S.Blend = o.Mode;
            var b = o as BoxShape; var l = o as LineShape; var p = o as PolylineShape;
            if (b == null || !b.Filled) S.Thickness = Settings.Clamp((int)Math.Round(o.Width), 1, 40);
            if (b != null) { S.Filled = b.Filled; S.Dashed = b.Dashed; }
            if (l != null) { S.Dashed = l.Dashed; S.LineArrow = l.Arrow; }
            if (p != null) { S.Dashed = p.Dashed; S.LineArrow = p.Arrow; }
        }

        /// <summary>Changes the selected object. Steps with the same key that follow quickly are one undo step.</summary>
        void EditSelected(string key, Action<Shape> change)
        {
            if (!IsLive(selObj)) return;
            InvalidateObj(selObj);
            if (key != editKey || (DateTime.Now - editAt).TotalSeconds > 1) BeginEdit(selObj);
            editKey = key;
            editAt = DateTime.Now;
            change(selObj);
            MarkDirty();
            InvalidateObj(selObj);
        }

        /// <summary>Applies one option of the bar (already in the settings) to the selected object.</summary>
        void ApplyOption(string id)
        {
            var st = selObj as StampShape;
            if (st != null ? id != "cursor" || st.SizeIdx == S.CursorSize : id == "cursor") return;   // a cursor image has only a size
            EditSelected(id, o =>
            {
                var b = o as BoxShape; var l = o as LineShape; var p = o as PolylineShape;
                switch (id)
                {
                    case "cursor": ((StampShape)o).Resize(S.CursorSize); break;
                    case "color": o.Color = S.DrawColor; break;
                    case "th": o.Width = S.Thickness; break;
                    case "op": o.Opacity = S.Opacity / 100f; break;
                    case "blend": o.Mode = S.Blend; break;
                    case "filled": if (b != null) { b.Filled = S.Filled; if (!b.Filled) b.Width = S.Thickness; } break;
                    case "arrow": if (l != null) l.Arrow = S.LineArrow; if (p != null) p.Arrow = S.LineArrow; break;
                    case "dashed":
                        if (b != null) b.Dashed = S.Dashed; if (l != null) l.Dashed = S.Dashed; if (p != null) p.Dashed = S.Dashed;
                        break;
                }
            });
        }

        // ---------- frame, handles, anchor points ----------

        static List<PointF> Anchors(Shape o)
        {
            var l = o as LineShape; var p = o as PolylineShape;
            return l != null ? new List<PointF> { l.A, l.B } : p != null ? p.Points : null;
        }

        /// <summary>Corners of the dashed frame: just outside the drawn line, rotated with the object.</summary>
        PointF[] FrameCorners(Shape o)
        {
            var r = o.Box;
            var c = Shape.Center(r);
            var b = o as BoxShape;
            float pad = (o is StampShape || (b != null && b.Filled) ? 0 : o.Width / 2) + Sc(4);
            r.Inflate(pad, pad);
            if (o.Angle == 0) r = Rectangle.Round(r);
            return o.Corners(r, c);
        }

        static PointF Mid(PointF a, PointF b) { return new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2); }
        static float Dist(PointF a, PointF b) { return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

        /// <summary>Resize handles 0…7 clockwise from the top left; those in the middle of a short side are left out (null).</summary>
        PointF?[] ResizeHandles(PointF[] q)
        {
            var h = new PointF?[8];
            for (int i = 0; i < 4; i++)
            {
                h[i * 2] = q[i];
                if (Dist(q[i], q[(i + 1) % 4]) >= Sc(28)) h[i * 2 + 1] = Mid(q[i], q[(i + 1) % 4]);
            }
            return h;
        }

        /// <summary>The round rotation handle above the frame (below it when there is no room on the screen).</summary>
        PointF RotateHandle(PointF[] q, out PointF foot)
        {
            foot = Mid(q[0], q[1]);
            var other = Mid(q[3], q[2]);
            var p = Outwards(other, foot, q);
            if (!ClientRectangle.Contains(Point.Round(p))) { var t = foot; foot = other; p = Outwards(t, foot, q); }
            return p;
        }

        PointF Outwards(PointF from, PointF to, PointF[] q)
        {
            float d = Dist(from, to);
            if (d < 0.01f) return new PointF(to.X, to.Y - Sc(22));
            return new PointF(to.X + (to.X - from.X) / d * Sc(22), to.Y + (to.Y - from.Y) / d * Sc(22));
        }

        /// <summary>What of the selected object is under p: a resize handle 0…7, HandleRotate, HandleAnchor + i, HandleDelete, or −1.</summary>
        int HandleAt(Point p)
        {
            if (selObj == null || !hasSel || IgnoreObjects) return -1;
            int t = Math.Max(5, Sc(7));
            Func<PointF, bool> near = q => Math.Abs(q.X - p.X) <= t && Math.Abs(q.Y - p.Y) <= t;
            var a = Anchors(selObj);
            if (a != null)
            {
                for (int i = a.Count - 1; i >= 0; i--) if (near(a[i])) return HandleAnchor + i;
            }
            else if (!(selObj is StampShape))
            {
                var q = FrameCorners(selObj);
                var h = ResizeHandles(q);
                for (int i = 0; i < 8; i += 2) if (near(h[i].Value)) return i;
                for (int i = 1; i < 8; i += 2) if (h[i].HasValue && near(h[i].Value)) return i;
                PointF foot;
                if (near(RotateHandle(q, out foot))) return HandleRotate;
            }
            return ObjCloseRect(selObj).Contains(p) ? HandleDelete : -1;
        }

        Cursor CursorOfHandle(int h)
        {
            if (h == HandleDelete || h == HandleRotate) return Cursors.Hand;
            if (h >= HandleAnchor) return Cursors.Cross;
            // the arrows turn with the object, in steps of 45°
            int k = h + (int)Math.Round(selObj.Angle / 45);
            return HandleCursor(((k % 8) + 8) % 8);
        }

        /// <summary>The inside of the frame (Move tool: an object can be dragged by any point of it once it is selected).</summary>
        bool InFrame(Shape o, Point p)
        {
            if (Anchors(o) != null) return false;
            var r = o.Box;
            var c = Shape.Center(r);
            r.Inflate(o.Width / 2 + Sc(4), o.Width / 2 + Sc(4));
            return r.Contains(Shape.Rotate(p, c, -o.Angle));
        }

        void InvalidateObj(Shape o)
        {
            if (o != null) Invalidate(Rectangle.Inflate(Rectangle.Union(ObjRect(o), ObjCloseRect(o)), Sc(34), Sc(34)));
        }

        void DrawSelected(Graphics g)
        {
            if (!IsLive(selObj)) return;
            var sm = g.SmoothingMode;
            int w = Math.Max(1, (int)Math.Round(scale));
            var a = Anchors(selObj);
            if (a != null)
            {
                foreach (var p in a) DrawKnob(g, p, true);
            }
            else
            {
                var q = FrameCorners(selObj);
                // black and white dashes; straight frames stay on whole pixels
                g.SmoothingMode = selObj.Angle == 0 ? SmoothingMode.None : SmoothingMode.AntiAlias;
                PointF foot, rot = RotateHandle(q, out foot);
                using (var pw = new Pen(Color.White, w) { DashPattern = new float[] { 4, 4 } })
                using (var pb = new Pen(Color.Black, w) { DashPattern = new float[] { 4, 4 }, DashOffset = 4 })
                {
                    g.DrawPolygon(pw, q); g.DrawPolygon(pb, q);
                    if (!(selObj is StampShape)) { g.DrawLine(pw, foot, rot); g.DrawLine(pb, foot, rot); }
                }
                if (!(selObj is StampShape))
                {
                    foreach (var h in ResizeHandles(q)) if (h.HasValue) DrawKnob(g, h.Value, false);
                    DrawKnob(g, rot, true);
                }
            }
            if (drag == DragMode.None) DrawCloseButton(g, ObjCloseRect(selObj));
            g.SmoothingMode = sm;
        }

        /// <summary>White square (resize) or circle (rotation, anchor point) with a black outline.</summary>
        void DrawKnob(Graphics g, PointF c, bool round)
        {
            int d = Math.Max(9, (int)Math.Round(8.4f * scale)) | 1;   // odd: centred on the pixel; 9 px at 100 %
            if (round) d += 2;   // 11 px
            var r = new Rectangle((int)Math.Round(c.X) - d / 2, (int)Math.Round(c.Y) - d / 2, d - 1, d - 1);
            float w = Math.Max(1, (int)Math.Round(scale));
            using (var p = new Pen(Color.Black, w))
            {
                if (round)
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillEllipse(Brushes.White, r); g.DrawEllipse(p, r);
                }
                else
                {
                    g.SmoothingMode = SmoothingMode.None;
                    g.FillRectangle(Brushes.White, r); g.DrawRectangle(p, r);
                }
            }
        }

        // ---------- mouse ----------

        /// <summary>Button pressed on a handle, an anchor point or × of the selected object.</summary>
        bool PressHandle(Point p)
        {
            int h = HandleAt(p);
            if (h < 0) return false;
            if (h == HandleDelete) { DeleteObject(selObj); return true; }
            drag = DragMode.Handle;
            dragHandle = h;
            dragOrig = selObj;
            dragStart = p;
            dragMoved = dragPushed = dragFresh = false;
            tipShow = false; hover = null;
            InvalidateObj(selObj);
            return true;
        }

        /// <summary>The object as it was at the start of the drag, changed and put back into the list.</summary>
        void DragCopy(Action<Shape> change)
        {
            if (!dragPushed) { PushUndo(); dragPushed = true; }
            var from = drag == DragMode.Handle ? selObj : dragObj;
            InvalidateObj(from);
            var n = dragOrig.Clone();
            change(n);
            Swap(from, n);
            MarkDirty();
            InvalidateObj(n);
        }

        void DragHandle(Point p, bool shift, bool alt)
        {
            float dx = p.X - dragStart.X, dy = p.Y - dragStart.Y;
            if (!dragMoved && dx == 0 && dy == 0) return;
            dragMoved = true;
            DragCopy(n =>
            {
                if (dragHandle >= HandleAnchor) MoveAnchor(n, dragHandle - HandleAnchor, dx, dy, shift);
                else if (dragHandle == HandleRotate) RotateObj(n, p, shift);
                else ResizeObj(n, dragHandle, dx, dy, shift, alt);
            });
        }

        static void MoveAnchor(Shape o, int i, float dx, float dy, bool shift)
        {
            var a = Anchors(o);
            var pl = o as PolylineShape;
            int last = a.Count - 1;
            bool closed = pl != null && pl.IsClosed;
            var b = new PointF(a[i].X + dx, a[i].Y + dy);
            if (shift) b = Snap45(a[i > 0 ? i - 1 : 1], b);
            if (pl == null) { var l = (LineShape)o; if (i == 0) l.A = b; else l.B = b; return; }
            pl.Points[i] = b;
            if (closed && i == 0) pl.Points[last] = b;   // a closed polyline stays closed
            if (closed && i == last) pl.Points[0] = b;
        }

        static PointF Snap45(PointF a, PointF b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
            double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
            return new PointF((float)(a.X + len * Math.Cos(ang)), (float)(a.Y + len * Math.Sin(ang)));
        }

        void RotateObj(Shape o, Point p, bool shift)
        {
            var c = Shape.Center(o.Box);
            double a0 = Math.Atan2(dragStart.Y - c.Y, dragStart.X - c.X), a1 = Math.Atan2(p.Y - c.Y, p.X - c.X);
            double a = o.Angle + (a1 - a0) * 180 / Math.PI;
            a = shift ? Math.Round(a / 15) * 15 : Math.Round(a);
            a = a % 360;
            if (a > 180) a -= 360; else if (a <= -180) a += 360;
            o.Angle = (float)a;
        }

        /// <summary>Resize by a handle. Shift on a corner keeps the proportions, Alt resizes from the centre.</summary>
        static void ResizeObj(Shape o, int h, float dx, float dy, bool shift, bool alt)
        {
            var b = o.Box;
            var c0 = Shape.Center(b);
            var d = Shape.Rotate(new PointF(dx, dy), PointF.Empty, -o.Angle);   // the mouse move along the object's own axes
            bool mL = h == 0 || h == 6 || h == 7, mR = h == 2 || h == 3 || h == 4;
            bool mT = h == 0 || h == 1 || h == 2, mB = h == 4 || h == 5 || h == 6;
            float l = b.Left, t = b.Top, r = b.Right, m = b.Bottom;
            if (mL) { l += d.X; if (alt) r -= d.X; }
            if (mR) { r += d.X; if (alt) l -= d.X; }
            if (mT) { t += d.Y; if (alt) m -= d.Y; }
            if (mB) { m += d.Y; if (alt) t -= d.Y; }
            if (shift && h % 2 == 0 && b.Width > 0 && b.Height > 0)
            {
                float sx = (r - l) / b.Width, sy = (m - t) / b.Height, k = Math.Max(Math.Abs(sx), Math.Abs(sy));
                float nw = b.Width * k * (sx < 0 ? -1 : 1), nh = b.Height * k * (sy < 0 ? -1 : 1);
                if (alt) { l = c0.X - nw / 2; r = c0.X + nw / 2; t = c0.Y - nh / 2; m = c0.Y + nh / 2; }
                else
                {
                    if (mL) l = r - nw; else r = l + nw;
                    if (mT) t = m - nh; else m = t + nh;
                }
            }
            if (o.Angle == 0 && o is BoxShape)
            {
                l = (float)Math.Round(l); t = (float)Math.Round(t); r = (float)Math.Round(r); m = (float)Math.Round(m);
            }
            else if (o.Angle != 0)
            {
                // the object turns around its centre, which has just moved: keep the opposite side where it was
                var c1 = new PointF((l + r) / 2, (t + m) / 2);
                var c = Shape.Rotate(c1, c0, o.Angle);
                l += c.X - c1.X; r += c.X - c1.X; t += c.Y - c1.Y; m += c.Y - c1.Y;
            }
            o.SetBox(l, t, r, m);
        }

        /// <summary>Is any object (text and cursors too) under the eraser? It does not erase them.</summary>
        bool OverObject(Point p)
        {
            var l = VisibleObjects();
            for (int i = l.Count - 1; i >= 0; i--)
                if (l[i].Obj ? l[i].Hit(p, 2) : ObjRect(l[i]).Contains(p)) return true;
            return false;
        }

        /// <summary>
        /// Preview of a plain drawing or of the eraser: under the objects, where it will be when it is finished.
        /// </summary>
        void DrawLiveUnder(Graphics g, Shape s)
        {
            Rectangle b = Rectangle.Intersect(Compositor.Bounds(s), sel);
            if (b.Width <= 0 || b.Height <= 0) return;
            var above = VisibleObjects().FindAll(o => Compositor.Bounds(o).IntersectsWith(b));
            if (above.Count == 0) { DrawLive(g, s); return; }
            above.Insert(0, s);
            DrawTile(g, Canvas, b, above);
        }

        /// <summary>Part b of an image with shapes applied to it.</summary>
        void DrawTile(Graphics g, Bitmap under, Rectangle b, List<Shape> list)
        {
            using (var tile = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb))
            {
                using (var tg = Graphics.FromImage(tile))
                {
                    tg.CompositingMode = CompositingMode.SourceCopy;
                    tg.InterpolationMode = InterpolationMode.NearestNeighbor;
                    tg.PixelOffsetMode = PixelOffsetMode.Half;
                    tg.DrawImage(under, new Rectangle(0, 0, b.Width, b.Height), b, GraphicsUnit.Pixel);
                }
                // asObject: without it Apply skips objects (the text being typed is one too)
                foreach (var s in list) Compositor.Apply(tile, b.Location, s, shot, true);
                var im = g.InterpolationMode; var po = g.PixelOffsetMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(tile, b, new Rectangle(0, 0, b.Width, b.Height), GraphicsUnit.Pixel);
                g.InterpolationMode = im; g.PixelOffsetMode = po;
            }
        }
    }
}
