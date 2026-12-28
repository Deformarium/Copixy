using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Copixy
{
    /// <summary>
    /// Settings window (Figma "Settings UI"): cards in a scrolling body, Help / About / Support links, Reset · Cancel · Save.
    /// Laid out like the Figma auto layout, so translations fit: the label column is as wide as the longest label
    /// (at least 112), the window widens (at least 560) when a row or the footer doesn't fit, long check boxes and
    /// paragraphs wrap. In English everything lands exactly where the design has it.
    /// </summary>
    class SettingsForm : DsWindow
    {
        readonly Settings S;

        DsCheck chkAutoStart, chkUpdates, chkDialog, chkNum, chkDate, chkTime, chkPrecision, chkMesh, chkCoords, chkTips, chkRemember, chkSound, chkDelaySound, chkAllScreens;
        HotkeyBox hotkey, hotkeyDelay, hotkeyFile, hotkeyFileDelay;
        DsTextField txtFolder, txtBase;
        DsRadio rbPng, rbJpg;
        DsDropdown cmbUiSize, cmbTheme, cmbDim, cmbQuality, cmbLang, cmbBadge;
        DsSpin numCounter, numZoom, numZoomSize, numDelay;
        DsCombo cmbNudge;
        DsText lblPreview;
        DsToolPicker tools;
        DsNote toolsWarning;
        DsButton btnSave;
        readonly List<CardDef> cards = new List<CardDef>();

        static readonly int[] Qualities = { 100, 95, 90, 85, 80, 75, 70, 60, 50 };
        static readonly int[] Nudges = { 1, 2, 5, 10, 20, 50, 100 };

        public SettingsForm(Settings s) : base(L.T("Copixy — Settings"), 560, true)
        {
            S = s;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            SuspendLayout();

            // ---------- General ----------
            var c = Card("General");
            chkAutoStart = AddCheck(c, "Start with Windows", 8);
            chkUpdates = AddCheck(c, "Check for updates automatically (once a day, via GitHub)", 4);
            chkCoords = AddCheck(c, "Show coordinates", 4);
            chkTips = AddCheck(c, "Show toolbar tooltips", 4);
            chkSound = AddCheck(c, "Capture sound", 4);
            AddDivider(c, 8);
            hotkey = AddHotkeyRow(c, "Hotkey");
            cmbUiSize = AddDropdownRow(c, "Toolbar size", new[] { L.T("Normal"), L.T("Compact") });
            cmbTheme = AddDropdownRow(c, "Theme", new[] { L.T("As in Windows"), L.T("Light"), L.T("Dark") });
            var dims = new List<string>();
            for (int i = 0; i <= 90; i += 10) dims.Add(i + "%");
            cmbDim = AddDropdownRow(c, "Outside area dim", dims);
            var langs = new List<string> { L.T("As in Windows") };
            langs.AddRange(L.Names);
            cmbLang = AddDropdownRow(c, "Language", langs);

            // ---------- Whole screen ----------
            c = Card("Whole screen");
            hotkeyFile = AddHotkeyRow(c, "To a file");
            hotkeyFileDelay = AddHotkeyRow(c, "To a file, delayed");
            hotkeyDelay = AddHotkeyRow(c, "Copy, delayed");
            chkAllScreens = AddCheck(c, "Capture all monitors (off: only the one with the cursor)", 8);   // one switch for all three hotkeys

            // ---------- Delayed capture ----------
            c = Card("Delayed capture");
            numDelay = new DsSpin(1, 60, 3) { BaseColor = Dk.CardBase };
            AddRow(c, "Delay", 8, It(numDelay, 74, 28), It(Txt("seconds"), -1, 16, 8));
            cmbBadge = AddDropdownRow(c, "Countdown", new[]
            {
                L.T("Bottom right corner"), L.T("Bottom left corner"), L.T("Top right corner"), L.T("Top left corner"),
                L.T("Center of the screen"), L.T("Next to the cursor")
            });
            chkDelaySound = AddCheck(c, "Delayed capture sounds", 8);

            // ---------- Saving ----------
            c = Card("Saving");
            txtFolder = new DsTextField { BaseColor = Dk.CardBase };
            var browse = new DsButton(L.T("Browse"), DsButton.Kind.Outlined);
            browse.Click += delegate { Browse(); };
            AddRow(c, "Folder", 8, It(txtFolder, 234, 28), It(browse, -1, 28, 12));
            rbPng = new DsRadio("PNG", true) { Group = "fmt" };
            rbJpg = new DsRadio("JPG", false) { Group = "fmt" };
            AddRow(c, "Default format", 8, It(rbPng, -1, 24), It(rbJpg, -1, 24, 24));
            var q = new List<string>();
            foreach (int v in Qualities) q.Add(v + "%");
            cmbQuality = AddDropdownRow(c, "JPG quality", q);
            txtBase = new DsTextField { BaseColor = Dk.CardBase };
            AddRow(c, "File name", 8, It(txtBase, 234, 28));
            chkNum = new DsCheck(L.T("Number"), false);
            chkDate = new DsCheck(L.T("Date"), false);
            chkTime = new DsCheck(L.T("Time"), false);
            numCounter = new DsSpin(1, 999999, 1) { BaseColor = Dk.CardBase };
            AddRow(c, "Append", 8, It(chkNum, -1, 24), It(chkDate, -1, 24, 12), It(chkTime, -1, 24, 12),
                It(new DsDivider(), 1, 20, 12), It(Txt("Next #"), -1, 16, 12), It(numCounter, 79, 28, 8));
            lblPreview = AddLine(c, "", 8, t => t.TextTertiary);
            chkDialog = AddCheck(c, "Ask for a file name when saving (Ctrl+click Save skips the dialog)", 8);

            // ---------- Tools ----------
            c = Card("Tools");
            AddPara(c, "Select the tools that will always be visible on the toolbar; the others go under the chevron. " +
                       "Drag and drop the tools to change their order.", 8, 45);
            tools = AddFree(c, new DsToolPicker(), 474, 32, 8);
            toolsWarning = AddFree(c, new DsNote(L.T("Please select at least one tool")), -1, 40, 8);
            toolsWarning.Visible = false;
            tools.Changed += delegate { UpdateTools(); };
            chkRemember = AddCheck(c, "Remember last used tool", 8);

            // ---------- Magnifier ----------
            c = Card("Magnifier");
            numZoom = new DsSpin(2, 16, 6) { BaseColor = Dk.CardBase };
            numZoomSize = new DsSpin(100, 800, 300) { BaseColor = Dk.CardBase, Step = 10 };
            AddRow(c, "Zoom", 8, It(numZoom, 74, 28), It(new DsGlyph("close.sm", 20), 20, 20, 4),
                It(Txt("Size"), -1, 16, 32), It(numZoomSize, 74, 28, 8), It(Txt("px"), -1, 16, 4));

            // ---------- Precision cursor ----------
            c = Card("Precision cursor");
            chkPrecision = AddCheck(c, "Precision cursor: guides and a ×10 area at the cursor (X copies the color)", 8);
            chkMesh = AddCheck(c, "Pixel mesh in the precision area", 4, 24);
            chkPrecision.CheckedChanged += delegate { chkMesh.Enabled = chkPrecision.Checked; };

            // ---------- Nudge ----------
            c = Card("Nudge");
            cmbNudge = new DsCombo { BaseColor = Dk.CardBase };
            foreach (int v in Nudges) cmbNudge.Items.Add(v.ToString());
            AddRow(c, "Nudge amount", 8, It(cmbNudge, 61, 28), It(Txt("px"), -1, 16, 6));
            AddPara(c, "Shift + arrow keys move the capture area by this amount (with Ctrl they resize it). " +
                       "Hold Shift while dragging a side of the area to resize it in steps of this amount.", 8, 0);

            // ---------- footer ----------
            AddFooterLink(L.T("Help"), delegate { using (var f = new HelpForm()) f.ShowDialog(this); });
            AddFooterLink(L.T("About"), delegate
            {
                using (var f = new AboutForm()) f.ShowDialog(this);
                // Opened over a capture (TopMost): get out of the browser's way.
                if (AppInfo.LeaveRequested && TopMost) { DialogResult = DialogResult.Cancel; Close(); }
            });
            AddFooterLink(L.T("Support"), delegate
            {
                using (var f = new SupportForm()) f.ShowDialog(this);
                if (AppInfo.LeaveRequested && TopMost) { DialogResult = DialogResult.Cancel; Close(); }
            });
            var reset = AddButton(L.T("Reset"), DsButton.Kind.Text);   // added left to right: Reset · Cancel · Save
            var cancel = AddButton(L.T("Cancel"), DsButton.Kind.Outlined);
            btnSave = AddButton(L.T("Save"), DsButton.Kind.Fill);
            btnSave.Click += delegate { if (Apply()) { DialogResult = DialogResult.OK; Close(); } };
            cancel.DialogResult = DialogResult.Cancel;
            reset.Click += delegate { Fill(new Settings()); };
            AcceptButton = btnSave;
            CancelButton = cancel;

            EventHandler upd = delegate { UpdatePreview(); };
            txtBase.TextChanged += upd; chkNum.CheckedChanged += upd; chkDate.CheckedChanged += upd; chkTime.CheckedChanged += upd;
            rbPng.CheckedChanged += upd; rbJpg.CheckedChanged += upd; numCounter.ValueChanged += upd;

            Fill(S);
            ResumeLayout(false);
        }

        // ================= auto layout (design px, mirrors the Figma auto layout) =================
        // Card: padding 4 / 12 / 12 / 12, title Label Lg 24 high, then blocks, each with its own gap above
        // (8 between groups, 4 between check boxes). Rows: label column + 12 + items, items centred in the row.

        enum BlockKind { Check, Divider, Row, Para, Line, Free }

        class Item { public Control C; public int W, H, Gap; }

        class Block
        {
            public BlockKind Kind;
            public int Gap, Indent, Trim, W, H;
            public Control C;
            public DsText Label;
            public Item[] Items;
        }

        class CardDef { public DsCard Card; public readonly List<Block> Blocks = new List<Block>(); }

        CardDef Card(string title)
        {
            var c = new CardDef { Card = new DsCard(L.T(title)) { TitleTop = 4 } };
            Body.Controls.Add(c.Card);
            cards.Add(c);
            return c;
        }

        static Item It(Control c, int w, int h, int gap = 0) { return new Item { C = c, W = w, H = h, Gap = gap }; }

        static DsText Txt(string text, Func<Theme, Color> color = null)
        {
            var t = new DsText(L.T(text));
            if (color != null) t.Color = color;
            return t;
        }

        Block Add(CardDef c, Block b)
        {
            c.Blocks.Add(b);
            if (b.C != null) c.Card.Controls.Add(b.C);
            if (b.Label != null) c.Card.Controls.Add(b.Label);
            if (b.Items != null) foreach (var it in b.Items) c.Card.Controls.Add(it.C);
            return b;
        }

        DsCheck AddCheck(CardDef c, string text, int gap, int indent = 0)
        {
            var ch = new DsCheck(L.T(text), false);
            Add(c, new Block { Kind = BlockKind.Check, C = ch, Gap = gap, Indent = indent });
            return ch;
        }

        void AddDivider(CardDef c, int gap) { Add(c, new Block { Kind = BlockKind.Divider, C = new DsDivider(), Gap = gap }); }

        void AddRow(CardDef c, string label, int gap, params Item[] items)
        {
            Add(c, new Block { Kind = BlockKind.Row, Label = Txt(label), Gap = gap, Items = items });
        }

        HotkeyBox AddHotkeyRow(CardDef c, string label)
        {
            var box = new HotkeyBox();
            var field = new DsTextField(box) { BaseColor = Dk.CardBase, LookEditable = true };
            AddRow(c, label, 8, It(field, 234, 28), It(Txt("press new keys", t => t.TextTertiary), -1, 16, 12));
            return box;
        }

        DsDropdown AddDropdownRow(CardDef c, string label, IEnumerable<string> items)
        {
            var d = new DsDropdown();
            d.Items.AddRange(items);
            d.SelectedIndex = 0;
            AddRow(c, label, 8, It(d, 234, 28));
            return d;
        }

        DsText AddPara(CardDef c, string text, int gap, int trim)
        {
            var t = Txt(text, th => th.TextSecondary);
            t.Wrap = true;
            Add(c, new Block { Kind = BlockKind.Para, C = t, Gap = gap, Trim = trim });
            return t;
        }

        DsText AddLine(CardDef c, string text, int gap, Func<Theme, Color> color)
        {
            var t = Txt(text, color);
            Add(c, new Block { Kind = BlockKind.Line, C = t, Gap = gap });
            return t;
        }

        T AddFree<T>(CardDef c, T ctl, int w, int h, int gap) where T : Control
        {
            Add(c, new Block { Kind = BlockKind.Free, C = ctl, W = w, H = h, Gap = gap });
            return ctl;
        }

        /// <summary>Design width of a hugging item (text, check box, radio, button).</summary>
        int FitW(Item it)
        {
            if (it.W >= 0) return it.W;
            var t = it.C as DsText;
            if (t != null) return (int)Math.Ceiling(Dk.TextWidth(this, t.Text, t.TextFont) / k) + 1;
            var ch = it.C as DsCheck;
            if (ch != null) { ch.FitWidth(); return (int)Math.Ceiling(ch.Width / k); }
            var rb = it.C as DsRadio;
            if (rb != null) { rb.FitWidth(); return (int)Math.Ceiling(rb.Width / k); }
            var b = it.C as DsButton;
            if (b != null) return Math.Max(64, (int)Math.Ceiling(Dk.TextWidth(this, b.Text, Dk.Label(this)) / k) + 24);
            return 64;
        }

        int LabelW(DsText t) { return (int)Math.Ceiling(Dk.TextWidth(this, t.Text, t.TextFont) / k) + 1; }

        /// <summary>Measures every row, sets the window width, places all controls and stacks the cards.</summary>
        void Relayout()
        {
            // label column: the longest row label, at least 112
            int labelW = 112;
            foreach (var cd in cards)
                foreach (var b in cd.Blocks)
                    if (b.Kind == BlockKind.Row) labelW = Math.Max(labelW, LabelW(b.Label));

            // the widest row / fixed block decides the window width (at least 560, and the footer must fit)
            int need = 0;
            foreach (var cd in cards)
                foreach (var b in cd.Blocks)
                {
                    if (b.Kind == BlockKind.Row)
                    {
                        int w = labelW + 12;
                        foreach (var it in b.Items) w += it.Gap + FitW(it);
                        need = Math.Max(need, w);
                    }
                    else if (b.Kind == BlockKind.Free && b.W > 0) need = Math.Max(need, b.W);
                }
            SetDesignWidth(Math.Max(560, Math.Max(need + 48, FooterMinWidth())));
            int inner = W - 48;

            int top = 12;
            foreach (var cd in cards)
            {
                int y = 4 + 24;   // padding + title
                foreach (var b in cd.Blocks)
                {
                    if (b.C != null && b.Kind == BlockKind.Free && !b.C.Visible) continue;
                    y += b.Gap;
                    int h;
                    switch (b.Kind)
                    {
                        case BlockKind.Check:
                            b.C.Location = new Point(P(12 + b.Indent), P(y));
                            h = (int)Math.Round(((DsCheck)b.C).FitTo(P(inner - b.Indent)) / k);
                            break;
                        case BlockKind.Divider:
                            b.C.SetBounds(P(12), P(y), P(inner), P(1));
                            h = 1;
                            break;
                        case BlockKind.Row:
                        {
                            int rowH = 0;
                            foreach (var it in b.Items) rowH = Math.Max(rowH, it.H);
                            b.Label.SetBounds(P(12), P(y + (rowH - 16) / 2), P(labelW), P(16));
                            int x = 12 + labelW + 12;
                            foreach (var it in b.Items)
                            {
                                x += it.Gap;
                                int w = FitW(it);
                                it.C.SetBounds(P(x), P(y + (rowH - it.H) / 2), P(w), P(it.H));
                                x += w;
                            }
                            h = rowH;
                            break;
                        }
                        case BlockKind.Para:
                        {
                            var t = (DsText)b.C;
                            t.SetBounds(P(12), P(y), P(inner - b.Trim), P(16));
                            h = 16 * t.Lines;
                            t.Height = P(h);
                            break;
                        }
                        case BlockKind.Line:
                            b.C.SetBounds(P(12), P(y), P(inner), P(16));
                            h = 16;
                            break;
                        default:   // Free
                        {
                            int w = b.W > 0 ? b.W : inner;
                            b.C.SetBounds(P(12), P(y), P(w), P(b.H));
                            var note = b.C as DsNote;
                            h = note != null ? (int)Math.Round(note.FitHeight() / k) : b.H;
                            b.C.Height = P(h);
                            break;
                        }
                    }
                    y += h;
                }
                int cardH = y + 12;
                cd.Card.SetBounds(P(12), P(top), P(W - 24), P(cardH));
                top += cardH + 10;
            }
            int content = top - 10 + 12;
            SetBody(content, MaxView(Math.Min(content, 900)));
        }

        void UpdateTools()
        {
            bool none = tools.ShownCount == 0;
            if (toolsWarning.Visible != none)
            {
                toolsWarning.Visible = none;
                if (IsHandleCreated) Relayout();
                if (none) Scroller.EnsureVisible(toolsWarning);
            }
            btnSave.Enabled = !none;
        }

        /// <summary>Puts the values of the settings into the controls (also used by Reset).</summary>
        void Fill(Settings v)
        {
            chkAutoStart.Checked = v.AutoStart;
            chkUpdates.Checked = v.CheckUpdates;
            hotkey.Set(v.HotKey, v.HotMods, v.HotWin);
            hotkeyDelay.Set(v.DelayKey, v.DelayMods, v.DelayWin);
            hotkeyFile.Set(v.FileKey, v.FileMods, v.FileWin);
            hotkeyFileDelay.Set(v.FileDelayKey, v.FileDelayMods, v.FileDelayWin);
            chkAllScreens.Checked = v.AllScreens;
            numDelay.Value = Settings.Clamp(v.DelaySeconds, 1, 60);
            cmbBadge.SelectedIndex = Settings.Clamp(v.DelayBadge, 0, CountdownBadge.Positions - 1);
            cmbUiSize.SelectedIndex = Settings.Clamp(v.UiSize, 0, 1);
            cmbTheme.SelectedIndex = Settings.Clamp(v.Theme, 0, 2);
            cmbDim.SelectedIndex = Settings.Clamp(v.DimPercent / 10, 0, 9);
            txtFolder.Text = v.SaveFolder;
            rbPng.Checked = v.Format != "jpg";
            rbJpg.Checked = v.Format == "jpg";
            int qi = 0;
            for (int i = 0; i < Qualities.Length; i++) if (Math.Abs(Qualities[i] - v.JpgQuality) < Math.Abs(Qualities[qi] - v.JpgQuality)) qi = i;
            cmbQuality.SelectedIndex = qi;
            txtBase.Text = v.FileBase;
            chkNum.Checked = v.AddNumber;
            chkDate.Checked = v.AddDate;
            chkTime.Checked = v.AddTime;
            numCounter.Value = Math.Max(1, v.Counter);
            chkDialog.Checked = v.AskSaveDialog;
            tools.SetTools(v.OrderedTools(), v.IsToolShown);
            numZoom.Value = Settings.Clamp(v.ZoomFactor, 2, 16);
            numZoomSize.Value = Settings.Clamp(v.ZoomSize, 100, 800);
            chkPrecision.Checked = v.Precision;
            chkMesh.Checked = v.PrecisionMesh;
            chkCoords.Checked = v.ShowCoords;
            chkTips.Checked = v.ShowTips;
            chkSound.Checked = v.CaptureSound;
            chkDelaySound.Checked = v.DelaySound;
            chkRemember.Checked = v.RememberTool;
            chkMesh.Enabled = v.Precision;
            int li = Array.IndexOf(L.Codes, v.Language);
            cmbLang.SelectedIndex = li < 0 ? 0 : li + 1;
            cmbNudge.Text = Settings.Clamp(v.Nudge, 1, 500).ToString();
            UpdatePreview();
            UpdateTools();
        }

        protected override void OnLoad(EventArgs e)
        {
            Relayout();
            base.OnLoad(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
        }

        void UpdatePreview()
        {
            var tmp = S.Clone();
            tmp.FileBase = txtBase.Text;
            tmp.AddNumber = chkNum.Checked;
            tmp.AddDate = chkDate.Checked;
            tmp.AddTime = chkTime.Checked;
            numCounter.Enabled = chkNum.Checked;
            cmbQuality.Enabled = rbJpg.Checked;
            lblPreview.Text = L.T("Example:") + " " + tmp.BuildName(DateTime.Now, numCounter.Value) + (rbJpg.Checked ? ".jpg" : ".png");
        }

        void Browse()
        {
            using (var d = new FolderBrowserDialog { Description = L.T("Folder for screenshots"), ShowNewFolderButton = true })
            {
                if (Directory.Exists(txtFolder.Text)) d.SelectedPath = txtFolder.Text;
                if (d.ShowDialog(this) == DialogResult.OK) txtFolder.Text = d.SelectedPath;
            }
        }

        bool Apply()
        {
            var boxes = new[] { hotkey, hotkeyFile, hotkeyFileDelay, hotkeyDelay };
            for (int i = 0; i < boxes.Length; i++)
            {
                var b = boxes[i];
                if (b.Key == Keys.None) continue;
                string problem = null;
                if (!b.IsReasonable) problem = "Add a modifier (Ctrl, Alt or Win) to a regular key,\notherwise it will stop working in other programs.";
                else if (Array.FindIndex(boxes, 0, i, o => o.Key == b.Key && o.Mods == b.Mods && o.Win == b.Win) >= 0) problem = "The hotkeys must be different.";
                if (problem == null) continue;
                MessageBox.Show(this, L.T(problem), L.T("Hotkey"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Scroller.EnsureVisible(b.Parent);
                b.Focus();
                return false;
            }
            if (tools.ShownCount == 0) { Scroller.EnsureVisible(toolsWarning); return false; }
            string folder = txtFolder.Text.Trim();
            if (folder.Length == 0) folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            int nudge;
            if (!int.TryParse(cmbNudge.Text, out nudge)) nudge = S.Nudge;

            S.AutoStart = chkAutoStart.Checked;
            S.CheckUpdates = chkUpdates.Checked;
            S.Theme = cmbTheme.SelectedIndex;
            S.DimPercent = cmbDim.SelectedIndex * 10;
            Theme.For(S.Theme);
            S.UiSize = Math.Max(0, cmbUiSize.SelectedIndex);
            S.HotKey = hotkey.Key;
            S.HotMods = hotkey.Mods;
            S.HotWin = hotkey.Win;
            S.DelayKey = hotkeyDelay.Key;
            S.DelayMods = hotkeyDelay.Mods;
            S.DelayWin = hotkeyDelay.Win;
            S.FileKey = hotkeyFile.Key;
            S.FileMods = hotkeyFile.Mods;
            S.FileWin = hotkeyFile.Win;
            S.FileDelayKey = hotkeyFileDelay.Key;
            S.FileDelayMods = hotkeyFileDelay.Mods;
            S.FileDelayWin = hotkeyFileDelay.Win;
            S.AllScreens = chkAllScreens.Checked;
            S.DelaySeconds = numDelay.Value;
            S.DelayBadge = Math.Max(0, cmbBadge.SelectedIndex);
            S.SaveFolder = folder;
            S.Format = rbJpg.Checked ? "jpg" : "png";
            S.JpgQuality = Qualities[Math.Max(0, cmbQuality.SelectedIndex)];
            S.AskSaveDialog = chkDialog.Checked;
            S.FileBase = Settings.SanitizeName(txtBase.Text);
            S.AddNumber = chkNum.Checked;
            S.AddDate = chkDate.Checked;
            S.AddTime = chkTime.Checked;
            S.Counter = numCounter.Value;
            S.ZoomFactor = numZoom.Value;
            S.ZoomSize = numZoomSize.Value;
            S.Precision = chkPrecision.Checked;
            S.PrecisionMesh = chkMesh.Checked;
            S.ShowCoords = chkCoords.Checked;
            S.ShowTips = chkTips.Checked;
            S.CaptureSound = chkSound.Checked;
            S.DelaySound = chkDelaySound.Checked;
            S.RememberTool = chkRemember.Checked;
            string lang = cmbLang.SelectedIndex > 0 ? L.Codes[cmbLang.SelectedIndex - 1] : "";
            if (lang != S.Language) { S.Language = lang; L.Init(lang); }   // windows opened from now on use it
            S.ToolOrder = tools.OrderText;
            S.ToolsShown = tools.ShownText;
            S.Nudge = Settings.Clamp(nudge, 1, 500);
            S.Save();
            Settings.ApplyAutoStart(S.AutoStart);
            return true;
        }
    }

    /// <summary>
    /// Drawing tools for the toolbar (Figma Settings → Tools): chips 54 × 32 (r4, Overlay 2) with a check box 24
    /// and the tool icon Sm 20, gap 6. Click toggles; drag and drop reorders; ← → move the focus, Space toggles,
    /// Ctrl + ← → move the focused tool.
    /// </summary>
    class DsToolPicker : Control
    {
        readonly List<Tool> order = new List<Tool>();
        readonly HashSet<Tool> shown = new HashSet<Tool>();
        public event EventHandler Changed;
        int hot = -1, focusIdx, pressIdx = -1, dragIdx = -1;
        Point pressPt;
        float dragX;      // current left of the dragged chip, device px

        static readonly Dictionary<Tool, string> Names = new Dictionary<Tool, string>
        {
            { Tool.Line, "Line" }, { Tool.Polyline, "Polyline" }, { Tool.Pencil, "Pencil" }, { Tool.Rect, "Rectangle" },
            { Tool.Ellipse, "Ellipse" }, { Tool.Text, "Text" }, { Tool.Cursor, "Cursor" }, { Tool.Hand, "Hand" },
        };
        static readonly Dictionary<Tool, string> Icons = new Dictionary<Tool, string>
        {
            { Tool.Line, "line" }, { Tool.Polyline, "polyline" }, { Tool.Pencil, "pencil" }, { Tool.Rect, "rect" },
            { Tool.Ellipse, "ellipse" }, { Tool.Text, "text" }, { Tool.Cursor, "cursor" }, { Tool.Hand, "hand" },
        };
        readonly ToolTip tip = new ToolTip();

        public DsToolPicker()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            TabStop = true;
        }

        public void SetTools(List<Tool> ordered, Predicate<Tool> isShown)
        {
            order.Clear(); order.AddRange(ordered);
            shown.Clear();
            foreach (var t in order) if (isShown(t)) shown.Add(t);
            Invalidate();
            Raise();
        }

        public int ShownCount { get { return shown.Count; } }
        public string OrderText { get { return string.Join(",", order.ConvertAll(t => t.ToString()).ToArray()); } }
        public string ShownText { get { return string.Join(",", order.FindAll(shown.Contains).ConvertAll(t => t.ToString()).ToArray()); } }

        void Raise() { if (Changed != null) Changed(this, EventArgs.Empty); }

        float K { get { return Ds.K(this); } }
        float Step { get { return 60 * K; } }
        RectangleF Chip(int i) { return new RectangleF(i * Step, 0, 54 * K, 32 * K); }
        int IndexAt(float x) { int i = (int)(x / Step); return x >= 0 && i < order.Count && x - i * Step <= 54 * K ? i : -1; }

        void Toggle(int i)
        {
            var t = order[i];
            if (!shown.Remove(t)) shown.Add(t);
            Invalidate(); Raise();
        }

        void MoveTool(int from, int to)
        {
            to = Math.Max(0, Math.Min(order.Count - 1, to));
            if (from == to) return;
            var t = order[from];
            order.RemoveAt(from);
            order.Insert(to, t);
            Invalidate(); Raise();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressIdx >= 0 && dragIdx < 0 && Math.Abs(e.X - pressPt.X) > 4 * K) { dragIdx = pressIdx; Cursor = Cursors.SizeWE; }
            if (dragIdx >= 0)
            {
                dragX = Math.Max(0, Math.Min((order.Count - 1) * Step, dragIdx * Step + e.X - pressPt.X));
                Invalidate();
                return;
            }
            int h = IndexAt(e.X);
            if (h != hot)
            {
                hot = h; Invalidate();
                tip.SetToolTip(this, h >= 0 ? L.T(Names[order[h]]) + " — " + L.T("click to show / hide, drag to reorder") : null);
            }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (dragIdx < 0) { hot = -1; Invalidate(); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            pressIdx = IndexAt(e.X);
            pressPt = e.Location;
            if (pressIdx >= 0) focusIdx = pressIdx;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragIdx >= 0)
            {
                int to = (int)Math.Round(dragX / Step);
                int from = dragIdx;
                dragIdx = -1; Cursor = Cursors.Default;
                MoveTool(from, to);
                focusIdx = Math.Max(0, Math.Min(order.Count - 1, to));
            }
            else if (pressIdx >= 0 && pressIdx == IndexAt(e.X)) Toggle(pressIdx);
            pressIdx = -1;
            Invalidate();
        }

        protected override bool IsInputKey(Keys k)
        {
            Keys kc = k & Keys.KeyCode;
            return kc == Keys.Left || kc == Keys.Right || kc == Keys.Space || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int d = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : 0;
            if (d != 0)
            {
                int to = Math.Max(0, Math.Min(order.Count - 1, focusIdx + d));
                if (e.Control) MoveTool(focusIdx, to);
                focusIdx = to;
                Invalidate();
            }
            else if (e.KeyCode == Keys.Space) Toggle(focusIdx);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        void DrawChip(Graphics g, int i, RectangleF r, bool lifted)
        {
            var t = Ds.T;
            float k = K;
            var tool = order[i];
            if (lifted) Theme.DropShadow(g, Rectangle.Round(r), 4 * k, t.Shadow300, 2 * k, 8 * k);
            Color bg = lifted ? Ds.Over(t.Overlay1, t.SurfaceHigh) : i == hot ? t.Overlay2 : t.Overlay1;
            Theme.Fill(g, r, 4 * k, bg);
            Dk.CheckBox(g, r.X + 4 * k, r.Y + 4 * k, shown.Contains(tool), i == hot, true, k);
            Glyphs.Draw(g, Glyphs.Size(Icons[tool], true), new RectangleF(r.X + 30 * k, r.Y + 6 * k, 20 * k, 20 * k), 20 * k, t.Icon);
            if (Focused && ShowFocusCues && i == focusIdx && !lifted)
                Theme.StrokeInside(g, r, 4 * k, Color.FromArgb(150, t.Primary), Theme.Px(1, k));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (dragIdx < 0)
            {
                for (int i = 0; i < order.Count; i++) DrawChip(g, i, Chip(i), false);
                return;
            }
            // while dragging: the other chips close the gap and open one where the chip would land
            int to = Math.Max(0, Math.Min(order.Count - 1, (int)Math.Round(dragX / Step)));
            int slot = 0;
            for (int i = 0; i < order.Count; i++)
            {
                if (i == dragIdx) continue;
                if (slot == to) slot++;
                DrawChip(g, i, Chip(slot), false);
                slot++;
            }
            var r = Chip(0); r.X = dragX;
            DrawChip(g, dragIdx, r, true);
        }

        protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Text box that records the pressed key combination.</summary>
    class HotkeyBox : TextBox
    {
        public Keys Key { get; private set; }
        public Keys Mods { get; private set; }
        public bool Win { get; private set; }

        [DllImport("user32.dll")]
        static extern short GetKeyState(int vk);

        public HotkeyBox()
        {
            ReadOnly = true;
            ShortcutsEnabled = false;
            Cursor = Cursors.Default;
        }

        public void Set(Keys key, Keys mods, bool win)
        {
            Key = key; Mods = mods; Win = win;
            Text = Settings.HotkeyToText(key, mods, win);
        }

        public bool IsReasonable
        {
            get
            {
                if ((Mods & (Keys.Control | Keys.Alt)) != 0 || Win) return true;
                return (Key >= Keys.F1 && Key <= Keys.F24) || Key == Keys.PrintScreen || Key == Keys.Pause ||
                       Key == Keys.Scroll || Key == Keys.Insert;
            }
        }

        static bool WinDown() { return GetKeyState(0x5B) < 0 || GetKeyState(0x5C) < 0; }

        protected override bool IsInputKey(Keys keyData) { return true; }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode, m = keyData & Keys.Modifiers;
            if ((k == Keys.Tab || k == Keys.Escape || k == Keys.Enter) && m == Keys.None) return base.ProcessCmdKey(ref msg, keyData);
            if ((k == Keys.Back || k == Keys.Delete) && m == Keys.None) { Set(Keys.None, Keys.None, false); return true; }
            if (k == Keys.ShiftKey || k == Keys.ControlKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin)
            {
                string t = "";
                if (WinDown()) t += "Win + ";
                if ((m & Keys.Control) != 0) t += "Ctrl + ";
                if ((m & Keys.Shift) != 0) t += "Shift + ";
                if ((m & Keys.Alt) != 0) t += "Alt + ";
                Text = t + "…";
                return true;
            }
            Set(k, m, WinDown());
            return true;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            // PrintScreen only arrives as KeyUp
            if (e.KeyCode == Keys.PrintScreen) Set(Keys.PrintScreen, e.Modifiers, WinDown());
            else if (e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu || e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin)
                if (Text.EndsWith("…") || Text.EndsWith("+ ")) Set(Key, Mods, Win);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Set(Key, Mods, Win);
        }
    }
}
