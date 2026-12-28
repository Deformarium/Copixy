# Copixy

A small, fast screenshot tool for Windows 10/11 with annotations, a precision magnifier and pixel-exact area selection.

- Small: one `Copixy.exe` (under 2 MB). Install it with the setup, or use the portable version — no installation at all.
- In 10 languages: English, Deutsch, Español, Français, Italiano, Polski, Português (Brasil), Русский, Türkçe, Українська — picked from Windows or in Settings.
- Runs on .NET Framework 4.8, which is built into Windows 10/11.
- Light and dark theme (or as in Windows), two toolbar sizes.
- Lives in the system tray. No telemetry: the only network request is an optional daily update check against GitHub (can be turned off in Settings).

<p align="center">
  <img src="docs/screenshots/01_Main.jpg" width="800" alt="Copixy: area selection with the toolbar attached to the frame">
</p>

## Download

Latest version — pick one:

- **[⬇ Copixy-Setup.exe](../../releases/latest/download/Copixy-Setup.exe)** — installer: Start menu shortcut, optional *Start with Windows*,
  uninstall from Windows Settings → Apps. Installs for the current user, no admin rights needed.
- **[⬇ Copixy-Portable.zip](../../releases/latest/download/Copixy-Portable.zip)** — portable: unzip anywhere (a USB stick, a tools folder);
  settings are kept in a `Data` folder next to the exe, nothing is written to the user profile.
- **[⬇ Copixy.exe](../../releases/latest/download/Copixy.exe)** — just the program file: run it from anywhere, settings go to `%APPDATA%\Copixy`.

All versions and release notes: **[Releases](../../releases)**.

Requirements: Windows 10 or 11 (64-bit or 32-bit) — .NET Framework 4.8 is already part of them.

> On first run Windows SmartScreen may show "Windows protected your PC" because the files are not code-signed yet
> (see [Code signing policy](#code-signing-policy)). Click **More info → Run anyway**.

<a href="https://alternativeto.net/software/copixy/about/?utm_source=badge&utm_medium=referral" target="_blank"><img src="https://alternativeto.net/static/badges/badge-compact-color.svg" alt="Copixy | AlternativeTo" width="183" height="59"></a>

## Screenshots

**Start** — press PrtSc: guides and x / y coordinates follow the cursor, the Precision Area shows the pixels around it ×10
with the color under the cursor (press X to copy its HEX code).

<img src="docs/screenshots/08_Start.jpg" width="800" alt="Before selecting: precision cursor guides, coordinates, zoomed Precision Area and the color code under the cursor">

**Annotate** — arrows, lines, polylines, highlighter, shapes (outlined, dashed or filled), text and cursor stamps;
any color, thickness, opacity and blend mode.

<img src="docs/screenshots/05_Features.jpg" width="800" alt="Annotations: filled rectangles, arrow, text, highlighter, dashed circle and cursor stamps">

**Drawing tools** — keep the tools you use on the toolbar, the rest wait under the chevron ▾. The options bar below
holds color, thickness, opacity and blend mode of the current tool.

<img src="docs/screenshots/02_Tools.jpg" width="800" alt="Toolbar with the ellipse tool, its options bar and the tools menu">

**Magnifier** — hold Z (or use the toolbar button) for pixel-exact selection.

<img src="docs/screenshots/03_Zoom.jpg" width="800" alt="Magnifier with crosshair and pixel coordinates">

**Area sizes** — pick a ready size from the list next to the W × H fields or add your own.

<img src="docs/screenshots/04_Sizes.jpg" width="800" alt="Area size presets menu">

**Dark theme** — follows Windows or set it in Settings.

<img src="docs/screenshots/07_DarkTheme.jpg" width="800" alt="Toolbar, options bar and tools menu in the dark theme">

**Settings** — hotkey, autostart, theme, language, saving and file naming, toolbar tools, magnifier, precision cursor.

<img src="docs/screenshots/06_Settings.jpg" width="800" alt="Settings window">

## Support

Copixy is free and has no ads. If it saves you time, you can support its development:

**[☕ Support on Boosty](https://boosty.to/deformarium/donate)** — one-time or monthly, by bank card.

Or send crypto directly:

| Coin | Network | Address |
|---|---|---|
| Bitcoin (BTC) | Bitcoin | `bc1q9msyefzusdugtema6jrttt7uu3n3963s0qwkdn` |
| USDT | TRON (TRC20) | `TSsUZhbw1hKHczPmtw62SPCKcV1nggNahJ` |
| SOL, USDT, USDC | Solana | `CWW3miZCCtF2LFaFUxA8NVG7azju3pwPTzqQSt9Lo3gm` |

Send each coin only on the network shown — a transfer on another network will be lost.
The same addresses (with QR codes) are in the app: **Settings → Support**. If an address in your copy of the app differs from this page, don't send — download Copixy from this repository.

## Getting started
Run `Copixy.exe` — it goes to the system tray. Take a screenshot by:
- pressing the hotkey (**PrtSc** by default, configurable in Settings);
- clicking the tray icon;
- launching the exe again (desktop shortcut, pinned taskbar icon).

**The whole screen, without the capture window** — also in the tray menu:

| | At once | After the countdown |
|---|---|---|
| To a file | Ctrl+PrtSc | Ctrl+Shift+PrtSc |
| To the clipboard | — | Shift+PrtSc |

Files go to the save folder with the usual name and format, without a dialog; click the notification to open the folder.
The monitor with the cursor is captured; check *Capture all monitors* in Settings → Whole screen to get all of them as one picture with these hotkeys (which can be changed there too).

**Delayed capture** — for menus, tooltips and hover states that disappear as soon as you press a key:
- *a selected area*: select it as usual, then **Shift+click Copy or Save** (or press
  **Shift+C** / **Shift+S**; Ctrl+Shift+S saves without the file dialog). The capture window steps aside,
  a dashed frame marks the area and a small countdown (3 s by default) runs in a corner of the screen.
  Open the menu or point at the button; at zero the area is captured again from the live screen, your drawings
  stay on top, and it is copied or saved;
- *the whole screen*: press **Shift+PrtSc** (to the clipboard) or **Ctrl+Shift+PrtSc** (to a file), or pick it in the tray menu.

Press the hotkey again to capture right away; press Esc, or click the countdown or the tray icon, to cancel
(the capture window comes back). The countdown and the frame never get into the screenshot. The delay (1–60 s), where the
countdown is shown (a corner, the centre of the screen or next to the cursor) and its sound are in Settings → Delayed capture.

> On Windows 11, PrtSc is often taken by the Snipping Tool. If Copixy shows a warning on startup, turn off
> *Settings → Accessibility → Keyboard → Use the Print screen key to open screen capture*, or pick another hotkey.

## Selecting an area
Capture starts with the tool you used last (Move the first time; the eraser is not remembered), or always with the first drawing tool on the toolbar if *Remember last used tool* is off in Settings → Tools: select an area, then draw, copy or save it right away.
- Drag to draw a frame with handles on the corners and sides.
- Resize by any corner, handle or side; drag inside the frame to move it.
- **Shift** — square. **Alt** — grow from the center. **Shift+Alt** — square from the center.
  Works both when creating the frame and when resizing by a corner.
- Click without dragging — select the whole monitor.
- Exact size — width and height fields on the toolbar: click, type a number, press Enter (Tab switches fields, ↑/↓ — ±1).
- Coordinates — before the area exists, x / y of the cursor are shown just up-left of it; afterwards x / y of the frame's top-left corner sit just above the frame (the W × H badge moves to its top-right). Click x or y, type a number, press Enter to move the frame there (can be turned off in Settings → General → Show coordinates).
- **Magnifier** for precise aiming: a square (×6, 300 px by default) around the cursor.
  Hold **Z** — release to hide it. Or click the magnifier button on the toolbar (right of the eraser) — it stays on until you right-click, press Esc or pick another tool; the current tool keeps working.
- **Precision cursor** (on / off in Settings): while you select an area, dashed guides run through the cursor and a 100×100 px Precision Area (×10) follows it; once the area is selected, the Precision Area appears over the frame edges and handles, next to the cursor on the outer side of that edge, with the edge locked in its centre: the picture moves only along the frame or with the edge while you drag it. Before the area is selected it also shows the hex color under the cursor — press **X** to copy it. While the magnifier is on, the precision cursor is hidden so the two never overlap.
- **Space + drag** — move the frame with any tool active.
- Arrow keys — move the frame by 1 px (by the nudge amount with Shift, 10 px by default); Ctrl+arrows — resize.
- Shift + drag a side of the frame — resize in steps of the nudge amount (Shift + drag a corner keeps a square).

## Toolbar
Sticks to the bottom-right corner of the frame (Copy is the rightmost button). If it doesn't fit on screen it jumps
above the frame and/or to the left; if there's no room above or below, it goes inside the frame.

| Action | Key |
|---|---|
| Move — back to moving the frame | M (or V) |
| Move the frame with any tool | hold Space + drag |
| Drawing tools: the ones checked in Settings → Tools are on the toolbar, in your order; the rest are in the chevron ▾ menu next to them; a tool picked from the menu (or by its key) takes the place of the last tool before the chevron, and the replaced tool moves into the menu. Move and the eraser are always on the toolbar, side by side | — |
| Line / Pencil / Rectangle / Ellipse / Text | L / P / R / O / T |
| Polyline — click to add points, the last segment follows the mouse; right-click, Enter or double-click to finish | N |
| Filled — solid rectangle or ellipse (dashes and thickness are off) | F |
| Dashed — toggle for line, polyline, rectangle and ellipse | D |
| Arrowhead — toggle for line and polyline | A |
| Cursor — drop a cursor image (S 24 / M 40 / L 64 px); drag to move, click to select and change the size (options bar or mouse wheel), × to delete | C |
| Hand — drop a pointing-hand cursor (S / M / L); the same | H |
| Object Mode — draw objects that can be moved, resized, rotated and edited (see below) | B |
| Eraser — erases plain drawings; objects, text and the screenshot stay intact | E |
| Erase all — remove all drawings at once (in eraser options) | Delete |
| Magnifier | hold Z, or toolbar button |
| Copy the color under the cursor (Precision cursor, before the area) | X |
| Color: 8 presets + any color via the picker | — |
| Screenshot area sizes: ▾ next to the W × H fields — pick a preset or edit the list (sizes are typed in, the aspect ratio is calculated) | — |
| Line thickness (shared by all shapes), eraser size | mouse wheel, − / +, or click the number and type it |
| Opacity 10–100 % (lines, pencil, shapes, text) | 1…9 = 10…90 %, 0 = 100 %; or click the number and type it |
| Blend mode: Normal, Multiply, Screen, Overlay, Soft light, Darken, Lighten, Difference | toolbar menu |
| Text font — the text options bar lists every installed font (each shown in its own face), recently used ones on top; type the first letters to jump | — |
| Text weight (Light → Bold, the ones the font has) | options bar menu |
| Text size 8–200 — step 1, with Shift 10 | mouse wheel, − / +, or click the number and type it |
| Undo / Redo | Ctrl+Z / Ctrl+Y |
| Copy to clipboard | Ctrl+C, Enter, double-click |
| Save (PNG or JPG) | Ctrl+S; Ctrl+click — without the dialog |
| Copy after a countdown (for menus and tooltips) | Shift+C or Shift+click Copy |
| Save after a countdown | Shift+S or Shift+click Save; Ctrl+Shift+S or Ctrl+Shift+click — without the dialog |
| Settings | — |
| Close | Esc, right-click |

While drawing, **Shift** snaps lines to 45° and makes squares/circles; **Alt** draws shapes from the center.
To move the frame again, press Move (M), click the active tool again, or right-click.

**Object Mode** (the button on the options bar of every drawing tool, or **B**; on by default, each tool remembers its own state).
What you draw stays an object above the plain drawings:
- click it to select it (an unfilled shape by its line). This works with every tool except the eraser, and for text and cursors too:
  over an object the cursor turns into a hand. With a drawing tool, dragging still draws a new shape;
- hold **Ctrl** to ignore the objects, for example to type a caption on a filled rectangle or to start a polyline on a line;
- line and polyline: drag the anchor points; rectangle, ellipse and pencil: a dashed frame with handles to resize and a round one
  to rotate. **Shift** keeps the proportions, turns by 15° and snaps lines to 45°; **Alt** resizes from the center;
- drag the object or use the arrow keys to move it; × or Delete removes it; Esc drops the selection;
- while it is selected, the options bar changes its color, thickness, opacity, blend mode, dashes, arrowhead and fill;
- the eraser doesn't touch objects (*Erase all* removes everything). Moves, changes and deletions can be undone.

With Object Mode off the tool makes a plain drawing, as before: it can't be selected, and the eraser works on it.

**Text:** click inside the frame and type; Enter — new line; Esc, Ctrl+Enter or a click elsewhere — done.
Text stays an object: drag it (in Text, Cursor or Move mode), click it with any tool to edit (its font, size, weight, color, opacity and
blend mode can be changed then too), use × or Delete to remove it.

## Updates
Copixy checks GitHub for a new release about a minute after start and then at most once a day.
When a newer version is available, a tray notification appears — click it to open the download page.
You can also check manually: tray menu → **Check for updates…**. Updates are never installed automatically.
To turn the check off, uncheck *Check for updates automatically* in Settings.

## Settings
Open from the tray menu (*Settings…*) or the gear button on the toolbar.
- Start with Windows.
- Check for updates automatically (once a day).
- Toolbar size: Normal or Compact (28 px buttons instead of 32, smaller menus and dialogs).
- Theme: as in Windows, Light or Dark.
- Language: as in Windows or any of the 10 languages.
- Show coordinates.
- Show toolbar tooltips.
- Capture sound: a shutter when a screenshot is copied or saved (off by default).
- Outside area dim: how much the screen outside the selection is darkened, 0–90 %.
- Hotkey.
- Whole screen: hotkeys to a file (Ctrl+PrtSc), to a file after the countdown (Ctrl+Shift+PrtSc) and to the clipboard after the countdown (Shift+PrtSc); Backspace in a field turns a hotkey off. Capture all monitors: applies to all three (off by default: only the monitor with the cursor).
- Delayed capture: delay 1–60 s (3 by default), where the countdown is shown (a corner of the screen, the centre or next to the cursor), delayed capture sounds: a tick every second and a shutter when the screenshot is taken (on by default).
- Save folder, default format (PNG/JPG), JPG quality.
- File name: base name + number / date / time, next number, live example.
- Tools: which drawing tools are always visible on the toolbar (the others go under the chevron) and their order — drag and drop to reorder. At least one tool stays visible.
- Remember last used tool (on by default); off — every capture starts with the first drawing tool on the toolbar.
- Magnifier: zoom (2–16×) and size (100–800 px).
- Precision cursor on / off, with an optional pixel mesh.
- Nudge amount: Shift + arrow keys move (Ctrl: resize) the frame by it; Shift + dragging a side resizes in steps of it.
- Reset puts all the settings back to their defaults (nothing is saved until you press Save).

The Settings window also has **Help** (all shortcuts), **About** and **Support** (Boosty and crypto wallets with QR codes) links.

Settings are stored in `%APPDATA%\Copixy\settings.ini` (portable version: `Data\settings.ini` next to `Copixy.exe`).

## Translations
The UI language follows Windows; change it in Settings → General → Language. Translations are plain text files in
[`resources/lang`](resources/lang): pairs of lines, `@ English text` and `= translation`. To fix a translation or add a
language, edit or copy a file and open a pull request (a new language also needs its code in `src/Loc.cs`).

## Portable mode
The portable zip contains `portable.txt` next to `Copixy.exe`. While that file is there, Copixy keeps `settings.ini` and the fonts it unpacks
in a `Data` folder beside the exe instead of `%APPDATA%\Copixy` and `%LOCALAPPDATA%\Copixy`, and *About* shows "(portable)".
Delete `portable.txt` to go back to the normal locations. If the folder can't be written to (e.g. it's inside Program Files),
Copixy falls back to the normal locations. *Start with Windows* still works and points to that copy of the exe.

## Uninstall
- Installed: Windows Settings → Apps → Copixy → Uninstall. Removes the program, its shortcuts and the autostart entry, and asks whether
  to delete the settings too. Screenshots are never deleted.
- Portable or single exe: exit Copixy (tray menu → Exit), turn off *Start with Windows* first if it's on, then delete the files
  (and `%APPDATA%\Copixy` for the single exe).

## Building from source
Run `build.cmd`. It builds `Copixy.exe` with the C# compiler that ships with Windows (`csc.exe` from .NET Framework) — no Visual Studio needed.

`release.cmd` builds everything that goes into a release into `dist\`: `Copixy.exe`, `Copixy-Portable.zip` and `Copixy-Setup.exe`.
The installer needs [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`); its script is `installer\Copixy.iss`.
The version is taken from `AssemblyFileVersion` in `src\Program.cs`. The [GitHub Actions workflow](.github/workflows/build.yml) runs the same script.

Embedded resources: icons, logos and hand cursors from `resources\icons` (except `app_*` and `Copixy-Logo-220`), cursor images from `resources\cursors`,
fonts from `resources\fonts`, translations from `resources\lang`, sounds from `resources\sounds`, and the app icon `resources\app.ico`.

Icons come in sets per button: `name_xSm.png` (16), `_Sm` (20), `_Md` (24), `_Lg` (32), `_xLg` (40), `_2xLg` (48).
The base toolbar icon size is 24 px at 100 % scaling; for other display scales the closest pre-rendered size is used.

## Code signing policy

Releases are currently **unsigned**. Code signing through the SignPath Foundation program is planned; signed releases will use
free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Signed files are built only by [GitHub Actions](../../actions/workflows/build.yml) from the source code in this repository — never on a local machine.
- Every signing request is approved manually.

Team roles:

- Committers and reviewers: [Deformarium](https://github.com/Deformarium)
- Approvers: [Deformarium](https://github.com/Deformarium)

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

- **Update check** (optional, on by default, can be turned off in Settings): once a day Copixy sends one request to the GitHub API (`api.github.com`) to read the number of the latest release. Nothing about you or your screenshots is sent; GitHub sees the request like any web request (your IP address). See the [GitHub General Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).
- Links in Help / About / Support (GitHub, Boosty) open in your browser only when you click them.
- Screenshots stay on your computer: in the clipboard or in the files you save.

## Licenses

- Copixy is released under the [MIT License](LICENSE).
- Toolbar icons, app icon and logo — original artwork by Deformarium, part of this project (MIT).
- Font: [Inter](https://rsms.me/inter) — [SIL Open Font License 1.1](resources/fonts/OFL.txt) (embedded, Latin + Cyrillic subset).
- UI font: Tahoma, part of Windows (not distributed with Copixy); fallback **CopixyLabel** — a modified version (Latin + Cyrillic subset) of [Lato](https://www.latofonts.com) by Łukasz Dziedzic, renamed because "Lato" is a Reserved Font Name — [SIL Open Font License 1.1](resources/fonts/OFL-CopixyLabel.txt).
- Bitcoin, Tether (USDT), Solana and Boosty logos are trademarks of their respective owners and are used only to identify the payment options.
