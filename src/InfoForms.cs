using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Copixy
{
    /// <summary>Product information shown in the About window.</summary>
    static class AppInfo
    {
        public const string Name = "Copixy";
        public const string Creator = "Deformarium";
        /// <summary>Project website. Leave empty to hide the link in About.</summary>
        public const string Website = "https://github.com/Deformarium/copixy";
        public const string Donate = "https://boosty.to/deformarium/donate";

        // Set when a web link was opened from Help/About: the windows above the
        // browser (About, Settings over a capture, the capture itself) step aside.
        public static bool LeaveRequested;

        public static void OpenLink(string url, Form from)
        {
            try { Process.Start(url); } catch { return; }
            LeaveRequested = true;
            if (from != null) from.Close();
        }
        public const string Description =
            "Lightweight screenshot tool for Windows with annotations, a precision magnifier and pixel-exact area selection.";

        public static string Version
        {
            get
            {
                var v = typeof(AppInfo).Assembly.GetName().Version;
                // "1.0" for x.y.0, "1.0.1" for patch releases
                return v.Build > 0 ? v.Major + "." + v.Minor + "." + v.Build : v.Major + "." + v.Minor;
            }
        }
    }

    static class FormDpi
    {
        public static float Scale(Control c)
        {
            using (var g = c.CreateGraphics()) return g.DpiX / 96f;
        }
    }

    /// <summary>Keyboard and mouse shortcuts (Figma "Help UI"): fixed "Shortcuts" title and column titles, cards in a scrolling body.</summary>
    class HelpForm : DsWindow
    {
        int y = 12;

        public HelpForm() : base(L.T("Copixy — Help"), 560, true)
        {
            BandH = 32;
            SuspendLayout();
            Label(Body, L.T("Action"), 24, y + 4, 244, 16, t => t.TextSecondary).Weight = 700;
            Label(Body, L.T("Shortcut"), 280, y + 4, 256, 16, t => t.TextSecondary).Weight = 700;
            y += 24 + 8;

            Section("Capture",
                "Take a screenshot", "Hotkey (PrtSc by default)",
                "Take a screenshot", "Click the tray icon",
                "Whole screen to a file", "Hotkey (Ctrl + PrtSc by default)",
                "Whole screen to a file after the countdown", "Hotkey (Ctrl + Shift + PrtSc by default)",
                "Whole screen to the clipboard after the countdown", "Hotkey (Shift + PrtSc by default)",
                "Copy the area after the countdown", "Shift+C or Shift + click Copy",
                "Save the area after the countdown", "Shift+S or Shift + click Save",
                "The same without the dialog", "Ctrl+Shift+S or Ctrl + Shift + click Save",
                "Capture right away during the countdown", "Press the hotkey again",
                "Cancel the countdown", "Esc, click the countdown or the tray icon",
                "Close capture", "Esc");

            Section("Selecting an area",
                "Square selection", "Shift + drag",
                "Grow from the center", "Alt + drag",
                "Select the whole monitor", "Click without dragging",
                "Move the frame", "Drag inside the frame (Move)",
                "Move the frame with any tool", "Hold Space + drag",
                "Nudge the frame by 1 px", "Arrow keys",
                "Nudge by the nudge amount", "Shift + arrow keys",
                "Resize the frame", "Ctrl + arrow keys (Shift: nudge amount)",
                "Resize in nudge steps", "Shift + drag a side of the frame",
                "Keep a square while resizing", "Shift + drag a corner",
                "Exact size", "Type in the W / H fields, Enter",
                "Exact position", "Click x / y above the frame, type, Enter");

            Section("Tools",
                "Move", "M or V",
                "Line", "L",
                "Polyline", "N",
                "Finish a polyline", "Right-click or Enter",
                "Pencil", "P",
                "Rectangle", "R",
                "Ellipse", "O",
                "Text", "T",
                "Cursor", "C",
                "Hand (pointing cursor)", "H",
                "Eraser", "E",
                "More tools (not shown on the toolbar)", "Chevron next to the tools — the picked one takes the last place",
                "Choose the visible tools", "Settings → Tools",
                "Drop the current tool", "Right-click");

            Section("Drawing",
                "Object Mode on / off", "B",
                "Dashed on / off", "D",
                "Arrowhead on / off (line, polyline)", "A",
                "Filled rectangle / ellipse on / off", "F",
                "Snap to 45° / square / circle", "Shift while drawing",
                "Draw from the center", "Alt while drawing",
                "Opacity 10…90 % / 100 %", "1…9 / 0",
                "Thickness, text or eraser size", "Mouse wheel",
                "Erase all drawings", "Delete",
                "Delete the hovered text or cursor", "Delete, or click ×");

            Section("Objects",
                "Select an object", "Click it with any tool except the eraser",
                "Draw or type over an object", "Hold Ctrl",
                "Move the object", "Drag it, or arrow keys (Shift: nudge amount)",
                "Resize or rotate", "Drag the handles of the frame",
                "Change a line or polyline", "Drag its anchor points",
                "Change the size of a cursor or hand", "Click it and pick a size, or mouse wheel",
                "Keep proportions / turn by 15° / snap to 45°", "Shift while dragging",
                "Resize from the center", "Alt while dragging",
                "Delete the object", "Delete, or click ×",
                "Deselect", "Esc, or click an empty place");

            Section("Text",
                "New line", "Enter",
                "Finish editing", "Esc, Ctrl+Enter, or click away",
                "Paste", "Ctrl+V",
                "Move the caret", "Arrow keys, Home / End",
                "Move by word / to the start or end", "Ctrl + ← → / Ctrl + Home, End",
                "Delete before / after the caret", "Backspace / Delete",
                "Delete a word", "Ctrl+Backspace, Ctrl+Delete",
                "Edit existing text", "Click it",
                "Move text", "Drag it");

            Section("Magnifier",
                "Show while held", "Hold Z",
                "Turn on", "Magnifier button on the toolbar",
                "Turn off", "Right-click, Esc, or pick a tool");

            Section("Precision cursor (on / off in Settings)",
                "Guides and a ×10 area", "While selecting an area",
                "×10 area at the frame", "Point at a frame edge or corner",
                "Copy the color under the cursor", "X (before the area is selected)",
                "Hide it for a while", "Turn on the magnifier");

            Section("Copy and save",
                "Copy to clipboard", "Ctrl+C, Enter or double-click",
                "Save", "Ctrl+S",
                "Save without the dialog", "Ctrl + click Save",
                "Undo", "Ctrl+Z",
                "Redo", "Ctrl+Y or Ctrl+Shift+Z");

            var close = AddButton(L.T("Close"), DsButton.Kind.Fill);
            close.DialogResult = DialogResult.OK;
            AcceptButton = close;
            CancelButton = close;
            SetBody(y - 8 + 12, MaxView(780));   // Figma Help UI: 913 high = 48 + 32 + 780 + 53
            ResumeLayout(false);
        }

        /// <summary>
        /// Card: title Label Md 13 Bold, rows Body Sm 12 in two columns (action at 12, shortcut at 268), 12 px between rows.
        /// Texts are translated; a longer translation wraps and the row grows.
        /// </summary>
        void Section(string name, params string[] rows)
        {
            var card = new DsCard(null);
            Body.Controls.Add(card);
            var t = Paragraph(card, L.T(name), 12, 12, 512);
            t.Px = 13; t.Weight = 700; t.LineH = 20;
            t.Height = P(20) * t.Lines;
            int cy = 40 + (t.Lines - 1) * 20;
            for (int i = 0; i + 1 < rows.Length; i += 2)
            {
                var a = Paragraph(card, L.T(rows[i]), 12, cy, 244);
                var b = Paragraph(card, L.T(rows[i + 1]), 268, cy, 256);
                int lines = Math.Max(a.Lines, b.Lines);
                cy += lines * 16 + 12;   // rows 12 apart (Figma has 8; 12 reads closer to the design on Windows)
            }
            int h = cy - 12 + 12;
            card.SetBounds(P(12), P(y), P(536), P(h));
            y += h + 8;
        }

        protected override void PaintBand(Graphics g)
        {
            Theme.UiText(g, L.T("Shortcuts"), Dk.LabelLg(this), Ds.T.TextSecondary, new Rectangle(P(24), P(48 + 8), P(512), P(24)), StringAlignment.Near);
        }
    }

    /// <summary>About (Figma "About Copixy UI"): logo, version, description, links, manual update check.</summary>
    class AboutForm : DsWindow
    {
        DsText status;
        DsLink statusLink;
        DsDivider divider;
        DsText fonts;   // two lines
        string releaseUrl;
        bool checking;

        int statusExtra;   // design px added under "Check for updates" for the status line

        public AboutForm() : base(L.T("About Copixy"), 560, false)
        {
            SuspendLayout();
            var logo = Put(Body, new LogoBox(), 24, 20, 130, 64);
            Label(Body, L.F("Version {0}", AppInfo.Version) + (Settings.IsPortable ? " " + L.T("(portable)") : ""), 24, 96, 512, 16, t => t.TextSecondary);
            // texts flow down: a longer translation wraps and pushes the rest down (gap 12)
            int y = 124;
            y = Flow(Paragraph(Body, L.T(AppInfo.Description), 24, y, 512), y);
            y = Flow(Paragraph(Body, L.F("Created by {0}", AppInfo.Creator), 24, y, 512), y);
            y = Flow(Paragraph(Body, L.F("© {0} {1}. All rights reserved.", DateTime.Now.Year, AppInfo.Creator), 24, y, 512, t => t.TextSecondary), y);

            if (!string.IsNullOrEmpty(AppInfo.Website))
            {
                var site = LinkAt("https://github.com/Deformarium/Copixy", y);
                site.Click += delegate { AppInfo.OpenLink(AppInfo.Website, this); };
                y += 32;
            }
            if (!string.IsNullOrEmpty(AppInfo.Donate))
            {
                var donate = LinkAt(L.T("Support Copixy"), y);
                donate.Click += delegate
                {
                    using (var f = new SupportForm()) f.ShowDialog(this);
                    if (AppInfo.LeaveRequested) Close();   // Boosty was opened from Support
                };
                y += 32;
            }
            var check = LinkAt(L.T("Check for updates"), y);
            check.Click += delegate { CheckNow(); };
            y += 32;

            // result of the check: plain text (wraps), or a link to the download page
            status = Paragraph(Body, "", 24, y - 8, 512, t => t.TextSecondary);
            status.Visible = false;
            statusLink = LinkAt("", y - 10);
            statusLink.Visible = false;
            statusLink.Click += delegate { if (releaseUrl != null) AppInfo.OpenLink(releaseUrl, this); };

            divider = Put(Body, new DsDivider(), 24, y, 512, 1);
            // UI: the system Tahoma (part of Windows, not bundled), bundled Lato as its fallback; Inter for the text tool
            fonts = Paragraph(Body, L.T("Interface font: Tahoma (part of Windows), Lato as a fallback.") + "\n" +
                                    L.T("Bundled fonts: Lato and Inter (text tool) — SIL Open Font License 1.1"), 24, y + 13, 512, t => t.TextSecondary);

            var ok = AddButton(L.T("OK"), DsButton.Kind.Fill);
            ok.DialogResult = DialogResult.OK;
            AcceptButton = ok;
            CancelButton = ok;
            SetBody(y + 13 + (int)Math.Round(fonts.Height / k) + 8 + 12, 0);
            ResumeLayout(false);
            logo.TabStop = false;
        }

        /// <summary>Y under a wrapped paragraph plus the 12 px gap.</summary>
        static int Flow(DsText t, int y) { return y + 16 * t.Lines + 12; }

        DsLink LinkAt(string text, int y)
        {
            var l = new DsLink(text);
            Body.Controls.Add(l);
            l.FitWidth();
            l.Location = new Point(P(24), P(y));
            return l;
        }

        /// <summary>Shows a line under "Check for updates" and makes room for it.</summary>
        void ShowStatus(string text, Func<Theme, Color> color, bool asLink)
        {
            bool wasShown = status.Visible || statusLink.Visible;
            status.Visible = !asLink;
            statusLink.Visible = asLink;
            int lines = 1;
            if (asLink) { statusLink.Text = text; statusLink.FitWidth(); }
            else
            {
                status.Text = text; status.Color = color;
                lines = Math.Max(1, status.Lines);
                status.Height = P(16) * lines;
                status.Invalidate();
            }
            int extra = 24 + (lines - 1) * 16;   // one line: 24 more (as in the design); each extra line +16
            if (extra != statusExtra || !wasShown)
            {
                int dy = P(extra) - P(statusExtra);
                statusExtra = extra;
                divider.Top += dy; fonts.Top += dy;
                int bodyDesign = (int)Math.Round((fonts.Bottom + P(8 + 12)) / k);
                SetBody(bodyDesign, 0);
            }
        }

        void CheckNow()
        {
            if (checking) return;
            checking = true;
            ShowStatus(L.T("Checking for updates…"), t => t.TextSecondary, false);
            Updater.CheckAsync(r =>
            {
                if (IsDisposed) return;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        checking = false;
                        if (IsDisposed) return;
                        if (r.Ok && r.Newer)
                        {
                            releaseUrl = r.Url;
                            ShowStatus(L.F("Copixy {0} is available — open the download page", r.Version), null, true);
                        }
                        else if (r.Ok)
                            ShowStatus(L.F("You have the latest version ({0}).", AppInfo.Version), t => t.TextSecondary, false);
                        else
                        {
                            string text;
                            switch (r.Kind)
                            {
                                case Updater.Problem.Network: text = L.T("No connection to GitHub. Check your internet connection and try again."); break;
                                case Updater.Problem.NoRelease: text = L.T("No published release found on GitHub."); break;
                                case Updater.Problem.RateLimited: text = L.T("GitHub is limiting requests right now. Try again in an hour."); break;
                                default: text = L.T("GitHub returned an unexpected answer. Try again later."); break;
                            }
                            ShowStatus(text, t => t.WarnText, false);
                        }
                    });
                }
                catch (InvalidOperationException) { }   // the window was closed meanwhile
            });
        }

        /// <summary>Copixy logo 130 × 64 (light / dark), rendered for the screen scale.</summary>
        class LogoBox : Control
        {
            public LogoBox()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var b = Res.Scaled(Ds.T.Dark ? "dlg-logo-dark" : "dlg-logo", Height);
                if (b == null) return;
                var g = e.Graphics;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int w = b.Height == Height ? b.Width : (int)Math.Round(b.Width * Height / (float)b.Height);
                g.DrawImage(b, new Rectangle(0, 0, w, Height));
            }
        }
    }
}
