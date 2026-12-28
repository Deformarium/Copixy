using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Copixy
{
    class Settings
    {
        // General
        public bool AutoStart = false;
        public int UiSize = 0;                   // toolbar size: 0 Normal, 1 Compact
        public int Theme = 0;                    // 0 as in Windows, 1 Light, 2 Dark
        public int DimPercent = 50;              // darkening of the area outside the selection: 0..90 %
        public string AreaPresets = "";          // "1920x1080;1280x720;..." (empty = defaults)
        public bool CheckUpdates = true;         // check GitHub for a newer release once a day
        public long LastUpdateCheck = 0;         // DateTime.UtcNow.Ticks of the last successful check
        public string LastNotifiedVersion = "";  // newest version already announced automatically

        /// <summary>Multiplier applied on top of the monitor DPI scale for the capture UI.</summary>
        // Compact toolbars use the Figma "Size=XSm" components (20 px buttons, 16 px icons) — see CaptureForm.compact
        public Keys HotKey = Keys.PrintScreen;   // key
        public Keys HotMods = Keys.None;         // Control | Shift | Alt (Win is stored separately)
        public bool HotWin = false;
        // the whole screen without the capture window: to a file at once / after the countdown, to the clipboard after the countdown
        public bool AllScreens = false;          // false: the monitor with the cursor
        public Keys FileKey = Keys.PrintScreen;
        public Keys FileMods = Keys.Control;
        public bool FileWin = false;
        public Keys FileDelayKey = Keys.PrintScreen;
        public Keys FileDelayMods = Keys.Control | Keys.Shift;
        public bool FileDelayWin = false;
        public Keys DelayKey = Keys.PrintScreen;
        public Keys DelayMods = Keys.Shift;
        public bool DelayWin = false;
        // the countdown: length and where its badge is shown
        public int DelaySeconds = 3;      // 1..60
        public int DelayBadge = 0;        // 0 bottom right, 1 bottom left, 2 top right, 3 top left, 4 centre of the screen, 5 next to the cursor
        public bool DelaySound = true;    // a tick every second, the shutter at the end

        // Saving
        public string Format = "png";            // png | jpg
        public int JpgQuality = 90;
        public string SaveFolder = DefaultFolder();
        public bool AskSaveDialog = true;
        public string FileBase = "Screenshot";
        public bool AddNumber = true;
        public bool AddDate = true;
        public bool AddTime = false;
        public int Counter = 1;

        // Drawing
        public string FontFamily = "Inter";
        /// <summary>Fonts picked on the text toolbar, most recent first (comma-separated, up to 5).</summary>
        public string RecentFonts = "";
        public int Thickness = 4;
        public int TextSize = 28;
        public int TextWeight = 600;
        public int ColorArgb = unchecked((int)0xFFFF2722);   // red, the first palette swatch
        public bool LineArrow = false;
        /// <summary>Tools with Object Mode switched off (names of the Tool enum, comma-separated); it is on by default.</summary>
        public string ObjectModeOff = "";
        public bool Dashed = false;
        public int EraserSize = 24;
        public int CursorSize = 1;             // 0 S, 1 M, 2 L
        public bool Filled;                    // rectangles and ellipses are solid
        public int Opacity = 100;              // 10..100 %
        public BlendMode Blend = BlendMode.Normal;

        // Magnifier (hold Z)
        public int ZoomFactor = 6;
        public int ZoomSize = 300;
        /// <summary>Precision cursor: dashed guides and a 100×100 ×10 area at the cursor (hidden while the magnifier is on).</summary>
        public bool Precision = true;
        /// <summary>Pixel mesh in the Precision Area.</summary>
        public bool PrecisionMesh = false;
        /// <summary>Coordinates badge (x / y) at the top-left of the frame; click to type them.</summary>
        public bool ShowCoords = true;
        public bool ShowTips = true;      // tooltips of the capture toolbar
        public bool CaptureSound = false; // the shutter when a screenshot is copied or saved
        /// <summary>UI language: "" = as in Windows, or a code from <see cref="L.Codes"/>.</summary>
        public string Language = "";

        // Drawing tools on the main toolbar: their order, and which of them are always visible
        // (the rest go under the chevron). Names of the Tool enum, comma-separated.
        public const string DefaultToolOrder = "Line,Polyline,Pencil,Rect,Ellipse,Text,Cursor,Hand";
        public string ToolOrder = DefaultToolOrder;
        public string ToolsShown = "Line";
        /// <summary>A capture starts with LastTool; off = with the first visible drawing tool.</summary>
        public bool RememberTool = true;
        /// <summary>The tool picked last: the next capture starts with it (None = Move). The eraser is never stored.</summary>
        public Tool LastTool = Tool.None;
        /// <summary>Nudge amount, px: Shift + arrow keys move (Ctrl: resize) the area by it; Shift + dragging a side resizes in steps of it.</summary>
        public int Nudge = 10;

        /// <summary>The tool a new capture starts with.</summary>
        public Tool StartTool()
        {
            if (RememberTool) return LastTool;
            var shown = OrderedTools().FindAll(IsToolShown);
            return shown.Count > 0 ? shown[0] : Tool.None;
        }

        /// <summary>All drawing tools in the user's order (unknown names dropped, missing ones appended).</summary>
        public List<Tool> OrderedTools()
        {
            var all = new List<Tool>();
            foreach (var n in DefaultToolOrder.Split(',')) all.Add((Tool)Enum.Parse(typeof(Tool), n));
            var res = new List<Tool>();
            foreach (var n in (ToolOrder ?? "").Split(','))
            {
                Tool t;
                if (TryTool(n, out t) && all.Contains(t) && !res.Contains(t)) res.Add(t);
            }
            foreach (var t in all) if (!res.Contains(t)) res.Add(t);
            return res;
        }

        public bool IsToolShown(Tool t)
        {
            foreach (var n in (ToolsShown ?? "").Split(',')) { Tool x; if (TryTool(n, out x) && x == t) return true; }
            return false;
        }

        /// <summary>Does this tool draw objects (which can be selected and edited) instead of plain drawings?</summary>
        public bool IsObjectMode(Tool t)
        {
            return Array.IndexOf((ObjectModeOff ?? "").Split(','), t.ToString()) < 0;
        }

        public void SetObjectMode(Tool t, bool on)
        {
            var off = new List<string>((ObjectModeOff ?? "").Split(','));
            off.RemoveAll(x => x.Length == 0 || x == t.ToString());
            if (!on) off.Add(t.ToString());
            ObjectModeOff = string.Join(",", off.ToArray());
        }

        static bool TryTool(string n, out Tool t)
        {
            t = Tool.None;
            n = (n ?? "").Trim();
            if (n.Length == 0) return false;
            try { t = (Tool)Enum.Parse(typeof(Tool), n, true); return true; } catch { return false; }
        }

        public Color DrawColor { get { return Color.FromArgb(ColorArgb); } set { ColorArgb = value.ToArgb(); } }

        // ---------- portable mode ----------
        // A file "portable.txt" next to Copixy.exe (the portable zip ships one) keeps the settings and the extracted fonts
        // in a "Data" folder beside the exe instead of %APPDATA% / %LOCALAPPDATA%. If that folder can't be written
        // (e.g. the exe sits in Program Files), Copixy falls back to the normal locations.

        public const string PortableMarker = "portable.txt";
        static bool? portable;
        static string portableDir;

        public static string ExeDir { get { return Path.GetDirectoryName(Application.ExecutablePath); } }

        public static bool IsPortable
        {
            get
            {
                if (portable == null)
                {
                    portable = false;
                    try
                    {
                        if (File.Exists(Path.Combine(ExeDir, PortableMarker)))
                        {
                            string d = Path.Combine(ExeDir, "Data");
                            Directory.CreateDirectory(d);
                            string probe = Path.Combine(d, ".write-test");
                            File.WriteAllText(probe, "");
                            File.Delete(probe);
                            portableDir = d;
                            portable = true;
                        }
                    }
                    catch { portable = false; }
                }
                return portable.Value;
            }
        }

        /// <summary>Folder for the extracted bundled fonts: Data\fonts when portable, else %LOCALAPPDATA%\Copixy\fonts.</summary>
        public static string FontsDir
        {
            get
            {
                return IsPortable ? Path.Combine(portableDir, "fonts")
                    : Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Copixy"), "fonts");
            }
        }

        public static string AppDataDir
        {
            get
            {
                if (IsPortable) return portableDir;
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string d = Path.Combine(appData, "Copixy");
                Directory.CreateDirectory(d);
                // one-time migration of settings from when the app was called Screenshoter
                try
                {
                    string oldIni = Path.Combine(Path.Combine(appData, "Screenshoter"), "settings.ini");
                    string newIni = Path.Combine(d, "settings.ini");
                    if (!File.Exists(newIni) && File.Exists(oldIni)) File.Copy(oldIni, newIni);
                }
                catch { }
                return d;
            }
        }

        static string FilePath { get { return Path.Combine(AppDataDir, "settings.ini"); } }

        static string DefaultFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        }

        public static bool FirstRun { get; private set; }

        public static Settings Load()
        {
            var s = new Settings();
            if (!File.Exists(FilePath)) { FirstRun = true; return s; }
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
            }
            catch { return s; }

            s.AutoStart = B(d, "AutoStart", s.AutoStart);
            bool? reg = AutoStartRegistered();
            if (reg != null) s.AutoStart = reg.Value;   // the registry wins: the installer can switch autostart on
            s.UiSize = Clamp(I(d, "UiSize", s.UiSize), 0, 1);
            s.CheckUpdates = B(d, "CheckUpdates", s.CheckUpdates);
            s.Theme = Clamp(I(d, "Theme", s.Theme), 0, 2);
            s.DimPercent = Clamp(I(d, "DimPercent", s.DimPercent), 0, 90) / 10 * 10;
            { string v; if (d.TryGetValue("AreaPresets", out v)) s.AreaPresets = v; }
            { string v; long t; if (d.TryGetValue("LastUpdateCheck", out v) && long.TryParse(v, out t)) s.LastUpdateCheck = t; }
            { string v; if (d.TryGetValue("LastNotifiedVersion", out v)) s.LastNotifiedVersion = v; }
            s.HotKey = (Keys)I(d, "HotKey", (int)s.HotKey);
            s.HotMods = (Keys)I(d, "HotMods", (int)s.HotMods);
            s.HotWin = B(d, "HotWin", s.HotWin);
            s.DelayKey = (Keys)I(d, "DelayKey", (int)s.DelayKey);
            s.DelayMods = (Keys)I(d, "DelayMods", (int)s.DelayMods);
            s.DelayWin = B(d, "DelayWin", s.DelayWin);
            s.AllScreens = B(d, "AllScreens", s.AllScreens);
            s.FileKey = (Keys)I(d, "FileKey", (int)s.FileKey);
            s.FileMods = (Keys)I(d, "FileMods", (int)s.FileMods);
            s.FileWin = B(d, "FileWin", s.FileWin);
            s.FileDelayKey = (Keys)I(d, "FileDelayKey", (int)s.FileDelayKey);
            s.FileDelayMods = (Keys)I(d, "FileDelayMods", (int)s.FileDelayMods);
            s.FileDelayWin = B(d, "FileDelayWin", s.FileDelayWin);
            // the hotkeys added in 2.2 give way to the ones the user already has
            var used = new List<string> { s.HotkeyText, s.DelayHotkeyText };
            if (used.Contains(s.FileHotkeyText)) s.FileKey = Keys.None;
            used.Add(s.FileHotkeyText);
            if (used.Contains(s.FileDelayHotkeyText)) s.FileDelayKey = Keys.None;
            s.DelaySeconds = Clamp(I(d, "DelaySeconds", s.DelaySeconds), 1, 60);
            s.DelayBadge = Clamp(I(d, "DelayBadge", s.DelayBadge), 0, 5);
            s.Format = Str(d, "Format", s.Format) == "jpg" ? "jpg" : "png";
            s.JpgQuality = Clamp(I(d, "JpgQuality", s.JpgQuality), 1, 100);
            s.SaveFolder = Str(d, "SaveFolder", s.SaveFolder);
            s.AskSaveDialog = B(d, "AskSaveDialog", s.AskSaveDialog);
            s.FileBase = Str(d, "FileBase", s.FileBase);
            s.AddNumber = B(d, "AddNumber", s.AddNumber);
            s.AddDate = B(d, "AddDate", s.AddDate);
            s.AddTime = B(d, "AddTime", s.AddTime);
            s.Counter = Math.Max(1, I(d, "Counter", s.Counter));
            s.FontFamily = Str(d, "FontFamily", s.FontFamily);
            s.RecentFonts = Str(d, "RecentFonts", s.RecentFonts);
            s.Thickness = Clamp(I(d, "Thickness", s.Thickness), 1, 40);
            s.TextSize = Clamp(I(d, "TextSize", s.TextSize), 8, 200);
            s.TextWeight = Clamp(I(d, "TextWeight", s.TextWeight), 300, 700);
            s.ColorArgb = I(d, "Color", s.ColorArgb);
            int old = Array.IndexOf(Copixy.Theme.OldAccents, s.ColorArgb);
            if (old >= 0) s.ColorArgb = Copixy.Theme.Accents[old].ToArgb();   // red, orange, yellow, blue, green, purple → the new ones
            s.LineArrow = B(d, "LineArrow", s.LineArrow);
            s.ObjectModeOff = Str(d, "ObjectModeOff", s.ObjectModeOff);
            s.Dashed = B(d, "Dashed", s.Dashed);
            s.EraserSize = Clamp(I(d, "EraserSize", s.EraserSize), 4, 200);
            s.Opacity = Clamp(I(d, "Opacity", s.Opacity), 10, 100);
            s.CursorSize = Clamp(I(d, "CursorSize", s.CursorSize), 0, 2);
            s.Filled = B(d, "Filled", s.Filled);
            try { s.Blend = (BlendMode)Enum.Parse(typeof(BlendMode), Str(d, "Blend", "Normal"), true); } catch { s.Blend = BlendMode.Normal; }
            s.ZoomFactor = Clamp(I(d, "ZoomFactor", s.ZoomFactor), 2, 16);
            s.ZoomSize = Clamp(I(d, "ZoomSize", s.ZoomSize), 100, 800);
            s.Precision = B(d, "Precision", s.Precision);
            s.PrecisionMesh = B(d, "PrecisionMesh", s.PrecisionMesh);
            s.ShowCoords = B(d, "ShowCoords", s.ShowCoords);
            s.ShowTips = B(d, "ShowTips", s.ShowTips);
            s.CaptureSound = B(d, "CaptureSound", s.CaptureSound);
            s.DelaySound = B(d, "DelaySound", s.DelaySound);
            string lang;
            s.Language = d.TryGetValue("Language", out lang) ? lang.Trim() : "";
            s.ToolOrder = Str(d, "ToolOrder", s.ToolOrder);
            s.ToolsShown = Str(d, "ToolsShown", s.ToolsShown);
            if (s.OrderedTools().FindIndex(s.IsToolShown) < 0) s.ToolsShown = "Line";   // at least one visible
            s.RememberTool = B(d, "RememberTool", s.RememberTool);
            if (!TryTool(Str(d, "LastTool", ""), out s.LastTool) || s.LastTool == Tool.Eraser) s.LastTool = Tool.None;
            s.Nudge = Clamp(I(d, "Nudge", s.Nudge), 1, 500);
            return s;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("AutoStart=" + AutoStart);
            sb.AppendLine("UiSize=" + UiSize);
            sb.AppendLine("CheckUpdates=" + CheckUpdates);
            sb.AppendLine("Theme=" + Theme);
            sb.AppendLine("DimPercent=" + DimPercent);
            sb.AppendLine("AreaPresets=" + AreaPresets);
            sb.AppendLine("LastUpdateCheck=" + LastUpdateCheck);
            sb.AppendLine("LastNotifiedVersion=" + LastNotifiedVersion);
            sb.AppendLine("HotKey=" + (int)HotKey);
            sb.AppendLine("HotMods=" + (int)HotMods);
            sb.AppendLine("HotWin=" + HotWin);
            sb.AppendLine("DelayKey=" + (int)DelayKey);
            sb.AppendLine("DelayMods=" + (int)DelayMods);
            sb.AppendLine("DelayWin=" + DelayWin);
            sb.AppendLine("AllScreens=" + AllScreens);
            sb.AppendLine("FileKey=" + (int)FileKey);
            sb.AppendLine("FileMods=" + (int)FileMods);
            sb.AppendLine("FileWin=" + FileWin);
            sb.AppendLine("FileDelayKey=" + (int)FileDelayKey);
            sb.AppendLine("FileDelayMods=" + (int)FileDelayMods);
            sb.AppendLine("FileDelayWin=" + FileDelayWin);
            sb.AppendLine("DelaySeconds=" + DelaySeconds);
            sb.AppendLine("DelayBadge=" + DelayBadge);
            sb.AppendLine("Format=" + Format);
            sb.AppendLine("JpgQuality=" + JpgQuality);
            sb.AppendLine("SaveFolder=" + SaveFolder);
            sb.AppendLine("AskSaveDialog=" + AskSaveDialog);
            sb.AppendLine("FileBase=" + FileBase);
            sb.AppendLine("AddNumber=" + AddNumber);
            sb.AppendLine("AddDate=" + AddDate);
            sb.AppendLine("AddTime=" + AddTime);
            sb.AppendLine("Counter=" + Counter);
            sb.AppendLine("FontFamily=" + FontFamily);
            sb.AppendLine("RecentFonts=" + RecentFonts);
            sb.AppendLine("Thickness=" + Thickness);
            sb.AppendLine("TextSize=" + TextSize);
            sb.AppendLine("TextWeight=" + TextWeight);
            sb.AppendLine("Color=" + ColorArgb.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("LineArrow=" + LineArrow);
            sb.AppendLine("ObjectModeOff=" + ObjectModeOff);
            sb.AppendLine("Dashed=" + Dashed);
            sb.AppendLine("EraserSize=" + EraserSize);
            sb.AppendLine("Opacity=" + Opacity);
            sb.AppendLine("CursorSize=" + CursorSize);
            sb.AppendLine("Filled=" + Filled);
            sb.AppendLine("Blend=" + Blend);
            sb.AppendLine("ZoomFactor=" + ZoomFactor);
            sb.AppendLine("ZoomSize=" + ZoomSize);
            sb.AppendLine("Precision=" + Precision);
            sb.AppendLine("PrecisionMesh=" + PrecisionMesh);
            sb.AppendLine("ShowCoords=" + ShowCoords);
            sb.AppendLine("ShowTips=" + ShowTips);
            sb.AppendLine("CaptureSound=" + CaptureSound);
            sb.AppendLine("DelaySound=" + DelaySound);
            sb.AppendLine("Language=" + Language);
            sb.AppendLine("ToolOrder=" + ToolOrder);
            sb.AppendLine("ToolsShown=" + ToolsShown);
            sb.AppendLine("LastTool=" + LastTool);
            sb.AppendLine("RememberTool=" + RememberTool);
            sb.AppendLine("Nudge=" + Nudge);
            try { File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8); } catch { }
        }

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        // ---------- file name ----------

        public string BuildName(DateTime t, int number)
        {
            var parts = new List<string>();
            string b = SanitizeName(FileBase);
            if (b.Length > 0) parts.Add(b);
            if (AddDate) parts.Add(t.ToString("yyyy-MM-dd"));
            if (AddTime) parts.Add(t.ToString("HH-mm-ss"));
            if (AddNumber) parts.Add(number.ToString("000"));
            if (parts.Count == 0) parts.Add("Screenshot");
            return string.Join("_", parts.ToArray());
        }

        /// <summary>A free file name (without extension) in the save folder; usedNumber is the number that was used.</summary>
        public string NextFreeName(string folder, string ext, out int usedNumber)
        {
            DateTime now = DateTime.Now;
            int n = Counter;
            string name = BuildName(now, n);
            int guard = 0;
            while (File.Exists(Path.Combine(folder, name + "." + ext)) && guard++ < 100000)
            {
                if (AddNumber) { n++; name = BuildName(now, n); }
                else name = BuildName(now, n) + "_" + (guard + 1);
            }
            usedNumber = n;
            return name;
        }

        public static string SanitizeName(string s)
        {
            if (s == null) return "";
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c.ToString(), "");
            return s.Trim();
        }

        // ---------- hotkey ----------

        public string HotkeyText { get { return HotkeyToText(HotKey, HotMods, HotWin); } }
        public string DelayHotkeyText { get { return HotkeyToText(DelayKey, DelayMods, DelayWin); } }

        public string FileHotkeyText { get { return HotkeyToText(FileKey, FileMods, FileWin); } }
        public string FileDelayHotkeyText { get { return HotkeyToText(FileDelayKey, FileDelayMods, FileDelayWin); } }

        public static string HotkeyToText(Keys key, Keys mods, bool win)
        {
            if (key == Keys.None) return "None";
            var sb = new StringBuilder();
            if (win) sb.Append("Win + ");
            if ((mods & Keys.Control) != 0) sb.Append("Ctrl + ");
            if ((mods & Keys.Shift) != 0) sb.Append("Shift + ");
            if ((mods & Keys.Alt) != 0) sb.Append("Alt + ");
            sb.Append(KeyName(key));
            return sb.ToString();
        }

        public static string KeyName(Keys k)
        {
            switch (k)
            {
                case Keys.PrintScreen: return "PrtSc";
                case Keys.Scroll: return "ScrollLock";
                case Keys.Pause: return "Pause";
                case Keys.Insert: return "Insert";
                case Keys.Delete: return "Delete";
                case Keys.Home: return "Home";
                case Keys.End: return "End";
                case Keys.PageUp: return "PageUp";
                case Keys.PageDown: return "PageDown";
                case Keys.Oemtilde: return "~";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
            }
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            return k.ToString();
        }

        // ---------- autostart ----------

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        /// <summary>True / false when the Run key could be read; null when the registry is not accessible.</summary>
        public static bool? AutoStartRegistered()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                    return k != null && k.GetValue("Copixy") != null;
            }
            catch { return null; }
        }

        public static void ApplyAutoStart(bool enable)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enable) k.SetValue("Copixy", "\"" + Application.ExecutablePath + "\" --tray");
                    else if (k.GetValue("Copixy") != null) k.DeleteValue("Copixy", false);
                    // remove the old autostart entry from the previous app name
                    if (k.GetValue("Screenshoter") != null) k.DeleteValue("Screenshoter", false);
                }
            }
            catch { }
        }

        // ---------- helpers ----------
        static bool B(Dictionary<string, string> d, string k, bool def) { string v; bool r; return d.TryGetValue(k, out v) && bool.TryParse(v, out r) ? r : def; }
        static int I(Dictionary<string, string> d, string k, int def) { string v; int r; return d.TryGetValue(k, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : def; }
        static string Str(Dictionary<string, string> d, string k, string def) { string v; return d.TryGetValue(k, out v) && v.Length > 0 ? v : def; }
        public static int Clamp(int v, int a, int b) { return v < a ? a : v > b ? b : v; }
    }
}
