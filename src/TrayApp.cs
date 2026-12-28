using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Copixy
{
    /// <summary>Background app: tray icon, global hotkey, starting a capture.</summary>
    class TrayApp : ApplicationContext
    {
        readonly Settings S;
        readonly NotifyIcon tray;
        readonly HotkeyWindow hotkeys;
        readonly SynchronizationContext ui;
        readonly ToolStripMenuItem captureItem, delayItem, fileItem, fileDelayItem;
        CaptureForm capture;
        SettingsForm settingsForm;
        string lastSavedPath;
        string balloonUrl;               // if set, clicking the balloon opens this page
        readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer();
        bool checkingUpdates;
        bool hotkeyOk;
        string busyHotkeys = "";         // the other hotkeys that another program holds
        bool balloonIsSaved;             // the balloon is about a saved file: a click opens its folder

        public TrayApp(EventWaitHandle wakeEvent, bool fromAutostart)
        {
            S = Settings.Load();
            L.Init(S.Language);
            Theme.For(S.Theme);
            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            hotkeys = new HotkeyWindow();
            hotkeys.Pressed += id =>
            {
                if (id == HotkeyWindow.DelayId) StartDelayed(false);
                else if (id == HotkeyWindow.FileDelayId) StartDelayed(true);
                else if (id == HotkeyWindow.FileId) ScreenToFile(0);
                else BeginCapture(0);
            };

            menu = new ContextMenuStrip();
            captureItem = MenuItem("Take screenshot", delegate { BeginCapture(200); });
            captureItem.Font = new Font(captureItem.Font, FontStyle.Bold);
            menu.Items.Add(captureItem);
            menu.Items.Add(fileItem = MenuItem("Whole screen to a file", delegate { ScreenToFile(250); }));
            menu.Items.Add(fileDelayItem = new ToolStripMenuItem("", null, delegate { StartDelayed(true); }));
            menu.Items.Add(delayItem = new ToolStripMenuItem("", null, delegate { StartDelayed(false); }));
            menu.Items.Add(MenuItem("Open screenshots folder", delegate { OpenFolder(); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(MenuItem("Check for updates…", delegate { CheckForUpdates(true); }));
            menu.Items.Add(MenuItem("Settings…", delegate { ShowSettings(null); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(MenuItem("Exit", delegate { ExitThread(); }));

            tray = new NotifyIcon
            {
                Icon = Res.AppIcon(SystemInformation.SmallIconSize.Width),
                Text = "Copixy",
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                if (DelayedRun.Running) DelayedRun.Cancel();   // a click on the tray icon during the countdown cancels it
                else BeginCapture(200);
            };
            tray.BalloonTipClicked += delegate
            {
                if (balloonUrl != null)
                {
                    try { Process.Start(balloonUrl); } catch { }
                    return;
                }
                if (balloonIsSaved && lastSavedPath != null && File.Exists(lastSavedPath))
                    try { Process.Start("explorer.exe", "/select,\"" + lastSavedPath + "\""); } catch { }
            };

            // update check: first ~1 minute after start, then re-evaluated every hour (actual check at most once a day)
            updateTimer.Interval = 60 * 1000;
            updateTimer.Tick += delegate
            {
                updateTimer.Interval = 60 * 60 * 1000;
                if (S.CheckUpdates && DateTime.UtcNow.Ticks - S.LastUpdateCheck >= TimeSpan.TicksPerDay)
                    CheckForUpdates(false);
            };
            updateTimer.Start();

            RegisterHotkey();
            Settings.ApplyAutoStart(S.AutoStart);

            // a second launch of the exe (shortcut, pinned icon) signals us to take a screenshot
            var t = new Thread(() =>
            {
                while (true)
                {
                    wakeEvent.WaitOne();
                    ui.Post(_ => BeginCapture(0), null);
                }
            }) { IsBackground = true };
            t.Start();

            if (Settings.FirstRun || !hotkeyOk)
                ShowStartupBalloon();
            else if (busyHotkeys.Length > 0) ShowHotkeyBalloon(busyHotkeys);
        }

        ContextMenuStrip menu;

        /// <summary>Menu item whose English text (kept in Tag) is translated now and after a language change.</summary>
        static ToolStripMenuItem MenuItem(string en, EventHandler click)
        {
            return new ToolStripMenuItem(L.T(en), null, click) { Tag = en };
        }

        void ApplyTexts()
        {
            foreach (ToolStripItem it in menu.Items)
            {
                var en = it.Tag as string;
                if (en != null) it.Text = L.T(en);
            }
            ApplyDelayTexts();
        }

        void ApplyDelayTexts()
        {
            delayItem.Text = L.F("Whole screen to the clipboard in {0} s", S.DelaySeconds);
            fileDelayItem.Text = L.F("Whole screen to a file in {0} s", S.DelaySeconds);
        }

        void ShowHotkeyBalloon(string keys)
        {
            balloonUrl = null;
            balloonIsSaved = false;
            tray.ShowBalloonTip(4000, "Copixy", L.F("Hotkey {0} is used by another program. Choose another one.", keys), ToolTipIcon.Warning);
        }

        void ShowStartupBalloon()
        {
            string msg = hotkeyOk
                ? L.F("Running in the system tray. Capture: {0} or click the tray icon.", S.HotkeyText)
                : L.F("Could not register {0} — it may be used by another program. Choose another one in Settings.", S.HotkeyText);
            balloonUrl = null;
            balloonIsSaved = false;
            tray.ShowBalloonTip(4000, "Copixy", msg, hotkeyOk ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }

        void RegisterHotkey()
        {
            hotkeyOk = hotkeys.Register(HotkeyWindow.MainId, S.HotKey, S.HotMods, S.HotWin);
            var busy = new System.Collections.Generic.List<string>();
            if (!hotkeys.Register(HotkeyWindow.FileId, S.FileKey, S.FileMods, S.FileWin)) busy.Add(S.FileHotkeyText);
            if (!hotkeys.Register(HotkeyWindow.FileDelayId, S.FileDelayKey, S.FileDelayMods, S.FileDelayWin)) busy.Add(S.FileDelayHotkeyText);
            if (!hotkeys.Register(HotkeyWindow.DelayId, S.DelayKey, S.DelayMods, S.DelayWin)) busy.Add(S.DelayHotkeyText);
            busyHotkeys = string.Join(", ", busy.ToArray());
            captureItem.ShortcutKeyDisplayString = S.HotkeyText;
            delayItem.ShortcutKeyDisplayString = S.DelayKey == Keys.None ? "" : S.DelayHotkeyText;
            fileItem.ShortcutKeyDisplayString = S.FileKey == Keys.None ? "" : S.FileHotkeyText;
            fileDelayItem.ShortcutKeyDisplayString = S.FileDelayKey == Keys.None ? "" : S.FileDelayHotkeyText;
            ApplyDelayTexts();
            tray.Text = "Copixy — " + S.HotkeyText;
        }

        void BeginCapture(int delayMs)
        {
            if (DelayedRun.Running) { DelayedRun.Now(); return; }   // a hotkey during the countdown: capture right away
            if (capture != null && !capture.IsDisposed)
            {
                capture.Activate();
                return;
            }
            if (settingsForm != null) return;
            if (delayMs <= 0) { DoCapture(); return; }
            // let the tray menu/tooltip disappear first
            var timer = new System.Windows.Forms.Timer { Interval = delayMs };
            timer.Tick += delegate { timer.Stop(); timer.Dispose(); DoCapture(); };
            timer.Start();
        }

        void DoCapture()
        {
            if (capture != null && !capture.IsDisposed) return;
            var bmp = GrabScreen(SystemInformation.VirtualScreen);
            if (bmp != null) OpenCapture(bmp);
        }

        /// <summary>Copies a part of the virtual screen; null (and a balloon) when that fails.</summary>
        Bitmap GrabScreen(Rectangle vs)
        {
            try
            {
                var bmp = new Bitmap(vs.Width, vs.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(bmp))
                    Native.CopyScreen(g, vs);
                return bmp;
            }
            catch (Exception ex)
            {
                balloonUrl = null;
                balloonIsSaved = false;
                tray.ShowBalloonTip(3000, "Copixy", L.T("Screen capture failed:") + " " + ex.Message, ToolTipIcon.Error);
                return null;
            }
        }

        void OpenCapture(Bitmap bmp)
        {
            capture = new CaptureForm(S, bmp, SystemInformation.VirtualScreen, owner => ShowSettings(owner), OnSaved);
            capture.FormClosed += delegate { capture = null; };
            capture.Show();
        }

        // ================= the whole screen without the capture window =================
        // To a file at once (Ctrl+PrtSc) or after the countdown (Ctrl+Shift+PrtSc), to the clipboard after the
        // countdown (Shift+PrtSc); also in the tray menu. During the countdown menus, tooltips and hover states can be
        // opened. The area version (Shift+click Copy / Save in the capture window) lives in CaptureForm; both run
        // through DelayedRun.

        /// <summary>The monitor with the cursor, or all of them (Settings → Whole screen).</summary>
        Rectangle WholeScreen()
        {
            return S.AllScreens ? SystemInformation.VirtualScreen : Screen.FromPoint(Cursor.Position).Bounds;
        }

        /// <summary>A capture must not start: one is open, or the settings are. A running countdown is finished right away.</summary>
        bool Busy()
        {
            if (DelayedRun.Running) { DelayedRun.Now(); return true; }
            if (capture != null && !capture.IsDisposed) { capture.Activate(); return true; }
            return settingsForm != null;
        }

        /// <param name="delayMs">from the tray menu: let it disappear first</param>
        void ScreenToFile(int delayMs)
        {
            if (Busy()) return;
            if (delayMs > 0) { DelayedRun.After(delayMs, () => ScreenToFile(0)); return; }
            var bmp = GrabScreen(WholeScreen());
            if (bmp == null) return;
            if (S.CaptureSound) Sounds.Capture();
            SaveScreen(bmp);
        }

        void StartDelayed(bool toFile)
        {
            if (Busy()) return;
            Bitmap bmp = null;
            // the monitor is chosen at the end of the countdown: the cursor may have moved to another one
            DelayedRun.Start(S, null,
                () => { bmp = GrabScreen(WholeScreen()); return bmp != null; },
                () => { if (toFile) SaveScreen(bmp); else CopyScreen(bmp); },
                null);
        }

        static Bitmap Flat(Bitmap bmp)
        {
            var flat = new Bitmap(bmp.Width, bmp.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(flat)) g.DrawImageUnscaled(bmp, 0, 0);
            return flat;
        }

        void SaveScreen(Bitmap bmp)
        {
            try
            {
                string path;
                using (bmp)
                using (var flat = Flat(bmp)) path = ImageSaver.Auto(S, flat);
                OnSaved(path);
            }
            catch (Exception ex) { ShowError("Could not save the file:", ex); }
        }

        void CopyScreen(Bitmap bmp)
        {
            try
            {
                using (bmp)
                using (var flat = Flat(bmp)) Clipboard.SetDataObject(flat, true, 10, 60);
                FocusRelay.Run();   // so the program in front notices the new picture
                balloonUrl = null;
                balloonIsSaved = false;
                tray.ShowBalloonTip(2500, "Copixy", L.T("Screenshot copied to the clipboard"), ToolTipIcon.None);
            }
            catch (Exception ex) { ShowError("Could not copy to clipboard:", ex); }
        }

        void ShowError(string text, Exception ex)
        {
            balloonUrl = null;
            balloonIsSaved = false;
            tray.ShowBalloonTip(3000, "Copixy", L.T(text) + " " + ex.Message, ToolTipIcon.Error);
        }

        void OnSaved(string path)
        {
            lastSavedPath = path;
            balloonUrl = null;
            balloonIsSaved = true;
            tray.ShowBalloonTip(2500, L.T("Saved"), Path.GetFileName(path) + "\n" + L.T("Click to open the folder."), ToolTipIcon.None);
        }

        /// <summary>Asks GitHub for the latest release. manual = user clicked the menu item (always report the result).</summary>
        void CheckForUpdates(bool manual)
        {
            if (checkingUpdates) return;
            checkingUpdates = true;
            Updater.CheckAsync(r => ui.Post(_ =>
            {
                checkingUpdates = false;
                if (r.Ok)
                {
                    S.LastUpdateCheck = DateTime.UtcNow.Ticks;
                    if (r.Newer && (manual || r.Version != S.LastNotifiedVersion))
                    {
                        S.LastNotifiedVersion = r.Version;
                        balloonUrl = r.Url;
                        tray.ShowBalloonTip(8000, L.F("Copixy {0} is available", r.Version),
                            L.F("You have version {0}. Click here to open the download page.", AppInfo.Version), ToolTipIcon.Info);
                    }
                    else if (manual)
                    {
                        balloonUrl = null;
                        balloonIsSaved = false;
                        tray.ShowBalloonTip(4000, L.T("Copixy is up to date"), L.F("You have the latest version ({0}).", AppInfo.Version), ToolTipIcon.Info);
                    }
                    S.Save();
                }
                else if (manual)
                {
                    balloonUrl = Updater.ReleasesPage;
                    string text;
                    switch (r.Kind)
                    {
                        case Updater.Problem.Network:
                            text = L.T("No connection to GitHub. Check your internet connection and try again."); break;
                        case Updater.Problem.NoRelease:
                            text = L.T("No published release found on GitHub. Click here to open the releases page."); break;
                        case Updater.Problem.RateLimited:
                            text = L.T("GitHub is limiting requests right now. Try again in an hour."); break;
                        default:
                            text = L.T("GitHub returned an unexpected answer. Click here to open the releases page."); break;
                    }
                    tray.ShowBalloonTip(6000, L.T("Couldn't check for updates"), text, ToolTipIcon.Warning);
                }
            }, null));
        }

        void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(S.SaveFolder);
                Process.Start("explorer.exe", "\"" + S.SaveFolder + "\"");
            }
            catch { }
        }

        void ShowSettings(IWin32Window owner)
        {
            if (settingsForm != null) { settingsForm.Activate(); return; }
            DelayedRun.Cancel();
            hotkeys.UnregisterAll();   // so the hotkeys can be pressed in the input boxes
            using (settingsForm = new SettingsForm(S))
            {
                if (owner == null) settingsForm.StartPosition = FormStartPosition.CenterScreen;
                if (owner != null) { settingsForm.TopMost = true; settingsForm.ShowDialog(owner); }
                else settingsForm.ShowDialog();
            }
            settingsForm = null;
            ApplyTexts();   // the language may have changed
            if (AppInfo.LeaveRequested)
            {
                AppInfo.LeaveRequested = false;
                // A link was opened from About: end the capture so the browser is visible.
                var c = capture;
                if (c != null && !c.IsDisposed)
                    c.BeginInvoke((MethodInvoker)delegate { if (!c.IsDisposed) c.Close(); });
            }
            RegisterHotkey();
            if (!hotkeyOk) ShowHotkeyBalloon(S.HotkeyText);
            else if (busyHotkeys.Length > 0) ShowHotkeyBalloon(busyHotkeys);
        }

        protected override void ExitThreadCore()
        {
            if (capture != null && !capture.IsDisposed) capture.Close();
            DelayedRun.Cancel();
            updateTimer.Stop();
            updateTimer.Dispose();
            hotkeys.UnregisterAll();
            hotkeys.DestroyHandle();
            tray.Visible = false;
            tray.Dispose();
            S.Save();
            base.ExitThreadCore();
        }
    }

    /// <summary>Invisible window that receives the global hotkeys (RegisterHotKey): capture and the whole-screen ones.</summary>
    class HotkeyWindow : NativeWindow
    {
        public const int MainId = 0x5C01, DelayId = 0x5C02, FileId = 0x5C04, FileDelayId = 0x5C05;   // 0x5C03: EscapeKey
        readonly System.Collections.Generic.HashSet<int> registered = new System.Collections.Generic.HashSet<int>();
        public event Action<int> Pressed;

        public HotkeyWindow() { CreateHandle(new CreateParams { Caption = "" }); }

        /// <summary>Registers the hotkey under this id (replacing the old one); a hotkey of None counts as success.</summary>
        public bool Register(int id, Keys key, Keys mods, bool win)
        {
            Unregister(id);
            if (key == Keys.None) return true;
            uint m = Native.MOD_NOREPEAT;
            if ((mods & Keys.Control) != 0) m |= Native.MOD_CONTROL;
            if ((mods & Keys.Shift) != 0) m |= Native.MOD_SHIFT;
            if ((mods & Keys.Alt) != 0) m |= Native.MOD_ALT;
            if (win) m |= Native.MOD_WIN;
            bool ok = Native.RegisterHotKey(Handle, id, m, (uint)key);
            if (ok) registered.Add(id);
            return ok;
        }

        public void Unregister(int id)
        {
            if (registered.Remove(id)) Native.UnregisterHotKey(Handle, id);
        }

        public void UnregisterAll()
        {
            foreach (int id in new System.Collections.Generic.List<int>(registered)) Native.UnregisterHotKey(Handle, id);
            registered.Clear();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && registered.Contains((int)m.WParam))
            {
                if (Pressed != null) Pressed((int)m.WParam);
                return;
            }
            base.WndProc(ref m);
        }
    }
}
