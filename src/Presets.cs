using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Copixy
{
    /// <summary>Screenshot area size presets ("Screenshot Area Sizes" in the UI).</summary>
    static class AreaPresets
    {
        public static readonly Size[] Defaults =
        {
            new Size(1920, 1080), new Size(1280, 720), new Size(2560, 1440), new Size(3840, 2160),
            new Size(1024, 768), new Size(800, 600), new Size(1440, 900), new Size(1680, 1050), new Size(1920, 1200),
        };

        public static List<Size> List(Settings s)
        {
            var l = new List<Size>();
            if (!string.IsNullOrEmpty(s.AreaPresets))
                foreach (var part in s.AreaPresets.Split(';'))
                {
                    var wh = part.Split('x');
                    int w, h;
                    if (wh.Length == 2 && int.TryParse(wh[0], out w) && int.TryParse(wh[1], out h) && w > 0 && h > 0)
                        l.Add(new Size(w, h));
                }
            if (l.Count == 0 && string.IsNullOrEmpty(s.AreaPresets)) l.AddRange(Defaults);
            return l;
        }

        public static void Store(Settings s, List<Size> list)
        {
            var parts = new List<string>();
            foreach (var z in list) parts.Add(z.Width + "x" + z.Height);
            s.AreaPresets = parts.Count == 0 ? "none" : string.Join(";", parts.ToArray());
        }

        /// <summary>Aspect ratio as "16:9", with the usual names for near matches (1366×768 → 16:9).</summary>
        public static string Ratio(int w, int h)
        {
            if (w <= 0 || h <= 0) return "";
            int[][] common = { new[] { 16, 9 }, new[] { 16, 10 }, new[] { 4, 3 }, new[] { 3, 2 }, new[] { 5, 4 }, new[] { 21, 9 }, new[] { 1, 1 }, new[] { 9, 16 }, new[] { 3, 4 } };
            double r = (double)w / h;
            int g = Gcd(w, h);
            int a = w / g, b = h / g;
            foreach (var c in common)
                if (Math.Abs(r - (double)c[0] / c[1]) < 0.01) return c[0] + ":" + c[1];
            if (a <= 32 && b <= 32) return a + ":" + b;
            return (r >= 1 ? r.ToString("0.##") + ":1" : "1:" + (1 / r).ToString("0.##"));
        }

        static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return Math.Max(1, a); }
    }

    /// <summary>"Screenshot Area Sizes" dialog (Figma: "Edit Screenshot Area sizes Presets popup dialog").</summary>
    class PresetsForm : DsDialog
    {
        readonly Settings S;
        readonly Panel rowsHost;
        readonly List<Row> rows = new List<Row>();
        readonly DsButton addBtn;

        class Row { public DsTextField W, H, R; public DsIconButton Del; }

        // Figma "Edit Screenshot Area sizes Presets popup dialog", Md / Sm: width 472 / 460, padding 16 / 12,
        // columns W 120 · × 16 · H 120 · ratio 120 · delete 32 / 28 (gaps 8), rows 32 / 28 with 6 between,
        // labels Lato 14 / 13 in a 20 px row, then 6
        static int DW { get { return (int)Ds.Z(472, 460); } }
        static int P { get { return DsDialog.Pad; } }
        static int FieldH { get { return (int)Ds.Z(32, 28); } }
        static int DelS { get { return (int)Ds.Z(32, 28); } }
        static int RowH { get { return FieldH + 6; } }
        static int RowsTop { get { return P + 20 + 6; } }

        public PresetsForm(Settings s) : base(L.T("Screenshot Area Sizes"), DW)
        {
            S = s;
            // column labels
            Body.Controls.Add(new DsLabel(L.T("Width")) { Location = new Point(P, P), Size = new Size(120, 20) });
            Body.Controls.Add(new DsLabel(L.T("Height")) { Location = new Point(P + 152, P), Size = new Size(120, 20) });
            Body.Controls.Add(new DsLabel(L.T("Aspect ratio")) { Location = new Point(P + 280, P), Size = new Size(120, 20) });

            rowsHost = new Panel { Location = new Point(0, RowsTop - Pad), Size = new Size(DW, 266), AutoScroll = false, BackColor = Color.Transparent };
            rowsHost.MouseWheel += (o, e) => Scroll(e.Delta > 0 ? -1 : 1);
            Body.Controls.Add(rowsHost);

            addBtn = new DsButton(L.T("Add new size"), DsButton.Kind.Outlined) { Glyph = "plus" };
            using (var g = CreateGraphics())
            {
                float k0 = g.DpiX / 96f;
                int tw = (int)Math.Ceiling(g.MeasureString(L.T("Add new size"), Res.GetFont("Lato", Ds.Z(Ds.MdText, Ds.SmText) * k0, 700), PointF.Empty, StringFormat.GenericTypographic).Width / k0);
                addBtn.Size = new Size(12 + (int)Ds.Z(20, 16) + 8 + tw + 12, FieldH);   // Figma: 135 / 126
            }
            addBtn.Click += delegate { AddRow(new Size(0, 0), true); };
            Body.Controls.Add(addBtn);

            foreach (var z in AreaPresets.List(s)) AddRow(z, false);
            LayoutRows();

            var reset = AddFooterButton(L.T("Reset"), DsButton.Kind.Text, true);
            reset.Click += delegate
            {
                foreach (var r in rows) { rowsHost.Controls.Remove(r.W); rowsHost.Controls.Remove(r.H); rowsHost.Controls.Remove(r.R); rowsHost.Controls.Remove(r.Del); }
                rows.Clear();
                foreach (var z in AreaPresets.Defaults) AddRow(z, false);
                LayoutRows();
            };
            var cancel = AddFooterButton(L.T("Cancel"), DsButton.Kind.Outlined, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            var apply = AddFooterButton(L.T("Apply"), DsButton.Kind.Fill, false);
            apply.Click += delegate { Save(); DialogResult = DialogResult.OK; Close(); };
            AcceptButton = apply;
            CancelButton = cancel;
            fitted = true;
            LayoutRows();
        }

        bool fitted;
        int top;                       // first visible row when the list is longer than MaxRows
        const int MaxRows = 10, Pad = 2;

        void Scroll(int d)
        {
            int max = Math.Max(0, rows.Count - MaxRows);
            int t = Math.Max(0, Math.Min(max, top + d));
            if (t != top) { top = t; LayoutRows(); }
        }

        void AddRow(Size z, bool focus)
        {
            var r = new Row
            {
                W = new DsTextField { Numeric = true, Text = z.Width > 0 ? z.Width.ToString() : "", Size = new Size(120, FieldH) },
                H = new DsTextField { Numeric = true, Text = z.Height > 0 ? z.Height.ToString() : "", Size = new Size(120, FieldH) },
                R = new DsTextField { ReadOnly = true, Size = new Size(120, FieldH) },
                Del = new DsIconButton(Ds.Sm ? "delete.sm" : "delete") { Size = new Size(DelS, DelS), GlyphSize = Ds.Z(24, 20), Tip = L.T("Delete this size") },
            };
            EventHandler upd = delegate { int w, h; r.R.Text = int.TryParse(r.W.Text, out w) && int.TryParse(r.H.Text, out h) ? AreaPresets.Ratio(w, h) : ""; };
            r.W.TextChanged += upd; r.H.TextChanged += upd; upd(null, null);
            r.Del.Click += delegate
            {
                rows.Remove(r);
                rowsHost.Controls.Remove(r.W); rowsHost.Controls.Remove(r.H); rowsHost.Controls.Remove(r.R); rowsHost.Controls.Remove(r.Del);
                LayoutRows();
            };
            rows.Add(r);
            rowsHost.Controls.Add(r.W); rowsHost.Controls.Add(r.H); rowsHost.Controls.Add(r.R); rowsHost.Controls.Add(r.Del);
            LayoutRows();
            if (focus) { r.W.FocusInput(); rowsHost.ScrollControlIntoView(r.W); }
        }

        void LayoutRows()
        {
            // the "×" glyphs are recreated per layout
            for (int i = rowsHost.Controls.Count - 1; i >= 0; i--) if (rowsHost.Controls[i] is DsGlyph) rowsHost.Controls.RemoveAt(i);
            // design px → current (auto-scaled) px
            float k = rowsHost.Width / (float)DW;
            Func<int, int> D = v => (int)Math.Round(v * k);
            top = Math.Max(0, Math.Min(top, rows.Count - MaxRows));
            int visible = Math.Min(rows.Count, MaxRows);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                bool show = i >= top && i < top + MaxRows;
                r.W.Visible = r.H.Visible = r.R.Visible = r.Del.Visible = show;
                if (!show) continue;
                int y = D(Pad + (i - top) * RowH);
                r.W.Location = new Point(D(P), y);
                rowsHost.Controls.Add(new DsGlyph("times", 16) { Location = new Point(D(P + 128), y + D((FieldH - 16) / 2)), Size = new Size(D(16), D(16)) });
                r.H.Location = new Point(D(P + 152), y);
                r.R.Location = new Point(D(P + 280), y);
                r.Del.Bounds = new Rectangle(D(P + 408), y + D((FieldH - DelS) / 2), D(DelS), D(DelS));
            }
            int listH = Math.Max(0, visible * RowH - 6);
            rowsHost.Height = D(listH + Pad * 2);   // room for the 2 px Active ring of the first/last row
            addBtn.Location = new Point(D(DW - P) - addBtn.Width, rowsHost.Bottom - D(Pad) + D(16));
            if (fitted) SetBodyHeight((int)Math.Round((addBtn.Bottom + D(P)) / k));
        }

        void Save()
        {
            var l = new List<Size>();
            foreach (var r in rows)
            {
                int w, h;
                if (int.TryParse(r.W.Text, out w) && int.TryParse(r.H.Text, out h) && w > 0 && h > 0) l.Add(new Size(w, h));
            }
            AreaPresets.Store(S, l);
            S.Save();
        }
    }
}
