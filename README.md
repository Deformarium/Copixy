# Copixy

A small, fast screenshot tool for Windows 10/11: pixel-exact selection, annotations you can edit afterwards, and delayed capture for menus and tooltips.

- **Edit what you have drawn.** Arrows, lines, shapes and pencil strokes stay objects: move, resize, rotate or recolor them at any time.
- **Catch what disappears.** A countdown gives you time to open a menu, a tooltip or a hover state.
- **Aim to the pixel.** Guides, coordinates, a zoomed area at the cursor, a magnifier, exact sizes typed in or picked from a list.
- **One hotkey for the whole screen,** straight to a file or to the clipboard.
- **Small and private.** One `Copixy.exe` (under 2 MB) in the system tray, installed or portable, on the .NET Framework that Windows already has. No ads, no telemetry: the only network request is an optional daily update check.
- **In 10 languages:** English, Deutsch, Español, Français, Italiano, Polski, Português (Brasil), Русский, Türkçe, Українська.

<p align="center">
  <img src="docs/screenshots/01_Main.jpg" alt="Copixy: a selected area with the toolbar attached; a red arrow is selected and shows its anchor points">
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

## What it can do

### Start and aim
Press **PrtSc**: guides and x / y coordinates follow the cursor, and the Precision Area shows the pixels around it ×10
with the color under the cursor. Press **X** to copy its HEX code.

<img src="docs/screenshots/02_Start.jpg" alt="Before selecting: dashed guides, coordinates, the zoomed Precision Area and the color code under the cursor">

### Annotate
Arrows, lines, polylines, pencil, rectangles and ellipses (outlined, dashed or filled), text in any installed font, cursor and hand images.
Any color, thickness and opacity, and blend modes: *Multiply* turns the pencil into a highlighter.

<img src="docs/screenshots/03_Features.jpg" alt="Annotations: arrow, polyline, highlighter, dashed and filled shapes, text, cursor and hand images">

### Edit what you have drawn
With **Object Mode** (on by default) a drawing stays an object. Click it with any tool: drag the points of a line or an arrow,
resize and rotate the rest with the handles of the frame, change the color, thickness and other options. Undo covers all of it.
Prefer plain drawing that the eraser rubs out? Switch the mode off, for each tool separately. [More about Object Mode](#object-mode)

### Delayed capture
Select an area and press **Shift+C** (copy) or **Shift+S** (save). A dashed frame marks the area while the countdown runs;
open the menu you need, and at zero Copixy captures it. Your drawings stay on top. [More about delayed capture](#delayed-capture)

<img src="docs/screenshots/04_Delayed.jpg" alt="Delayed capture: an open menu, a dashed frame around the area and the countdown next to the cursor">

### The whole screen with one hotkey
**Ctrl+PrtSc** saves the screen to a file at once, without a window or a dialog. There are hotkeys with a countdown too, to a file and to the clipboard.
[All three hotkeys](#the-whole-screen)

### Magnifier
Hold **Z**, or use the toolbar button, to see the pixels around the cursor while you select or draw.

<img src="docs/screenshots/05_Zoom.jpg" alt="Magnifier with a crosshair and pixel coordinates">

### Exact sizes
Type the width and height, or pick a ready size from the list. The list is yours to edit.

<img src="docs/screenshots/06_Sizes.jpg" alt="The list of area sizes under the width and height fields">

### Your toolbar
Keep the tools you use on the toolbar, in your order; the rest wait under the chevron ▾. The bar below holds the options of the current tool.

<img src="docs/screenshots/07_Tools.jpg" alt="Toolbar, options bar and the menu with the other drawing tools">

### Light and dark theme
Follows Windows, or set it in Settings.

<img src="docs/screenshots/08_DarkTheme.jpg" alt="Toolbar and text options in the dark theme">

## What you can customize

Open **Settings** from the tray menu or with the gear button on the toolbar.

| Group | What you can change |
|---|---|
| **General** | Start with Windows; automatic update check; toolbar size (Normal or Compact); theme (as in Windows, Light, Dark); language; capture hotkey |
| **On screen** | Coordinates on / off; toolbar tooltips on / off; how much the screen outside the area is darkened (0–90 %) |
| **Whole screen** | A hotkey for each action: to a file, to a file after the countdown, to the clipboard after the countdown; only the monitor with the cursor, or all monitors in one picture |
| **Delayed capture** | Delay of 1–60 s; where the countdown is shown: a corner of the screen, the center or next to the cursor |
| **Sounds** | Countdown ticks and the shutter at the end (on by default); a shutter for every screenshot (off by default) |
| **Saving** | Folder; PNG or JPG; JPG quality; ask for a file name or save at once; file name made of your text, a number, the date and the time, with a live example |
| **Tools** | Which drawing tools are on the toolbar and in what order (drag and drop); start with the tool used last or always with the first one |
| **Magnifier** | Zoom 2–16× and size 100–800 px of the magnifier on the Z key |
| **Precision cursor** | Guides and the ×10 area at the cursor on / off; pixel mesh in that area |
| **Nudge amount** | The step for Shift + arrow keys and for Shift + dragging a side |

Good to know:
- **Backspace** in a hotkey field turns that hotkey off.
- The tool options (color, thickness, font, blend mode and so on) are remembered too.
- **Reset** puts everything back to the defaults; nothing is saved until you press Save.
- The Settings window also has **Help** with all shortcuts, **About** and **Support**.
- Settings are stored in `%APPDATA%\Copixy\settings.ini` (portable version: `Data\settings.ini` next to `Copixy.exe`).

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
- pressing the hotkey (**PrtSc** by default);
- clicking the tray icon;
- launching the exe again (desktop shortcut, pinned taskbar icon).

Select an area, draw on it if you like, then copy (**Ctrl+C**, Enter or double-click) or save (**Ctrl+S**).

> On Windows 11, PrtSc is often taken by the Snipping Tool. If Copixy shows a warning on startup, turn off
> *Settings → Accessibility → Keyboard → Use the Print screen key to open screen capture*, or pick another hotkey.

### The whole screen
Without the capture window; also in the tray menu:

| | At once | After the countdown |
|---|---|---|
| To a file | Ctrl+PrtSc | Ctrl+Shift+PrtSc |
| To the clipboard | — | Shift+PrtSc |

Files go to the save folder with the usual name and format; click the notification to open the folder.
The monitor with the cursor is captured. To get all monitors in one picture, check *Capture all monitors* in Settings → Whole screen.

### Delayed capture
For menus, tooltips and hover states that disappear as soon as you press a key.

- **A selected area:** select it as usual, then press **Shift+C** to copy or **Shift+S** to save (or Shift+click the Copy / Save button;
  Ctrl+Shift+S saves without the file dialog). The capture window steps aside, a dashed frame marks the area and a small countdown runs
  (3 s by default). At zero the area is captured again from the live screen, and your drawings stay on top.
- **The whole screen:** Shift+PrtSc or Ctrl+Shift+PrtSc.
- Press the whole-screen hotkey again to capture right away. Press **Esc**, or click the countdown or the tray icon, to cancel: the capture window comes back.
- The countdown and the frame never get into the screenshot.

## Selecting an area
Capture starts with the tool you used last, or always with the first drawing tool on the toolbar (*Remember last used tool* in Settings → Tools). The eraser is not remembered.
So you can select an area and draw, copy or save right away.

- Drag to draw a frame with handles on the corners and sides.
- Resize by any corner, handle or side; drag inside the frame to move it.
- **Shift** — square. **Alt** — grow from the center. **Shift+Alt** — square from the center.
  Works both when creating the frame and when resizing by a corner.
- Click without dragging — select the whole monitor.
- Exact size — width and height fields on the toolbar: click, type a number, press Enter (Tab switches fields, ↑/↓ — ±1).
- Coordinates — before the area exists, x / y of the cursor are shown just up-left of it; afterwards x / y of the frame's top-left corner sit just above the frame (the W × H badge moves to its top-right). Click x or y, type a number, press Enter to move the frame there (can be turned off in Settings → General → Show coordinates).
- **Magnifier** for precise aiming: a square (×6, 300 px by default) around the cursor.
  Hold **Z** — release to hide it. Or click the magnifier button on the toolbar (right of the eraser) — it stays on until you right-click, press Esc or pick another tool; the current tool keeps working.
- **Precision cursor** (on / off in Settings): while you select an area, dashed guides run through the cursor and a 100×100 px Precision Area (×10, its size is fixed) follows it; once the area is selected, the Precision Area appears over the frame edges and handles, next to the cursor on the outer side of that edge, with the edge locked in its centre: the picture moves only along the frame or with the edge while you drag it. Before the area is selected it also shows the hex color under the cursor — press **X** to copy it. While the magnifier is on, the precision cursor is hidden so the two never overlap.
- **Space + drag** — move the frame with any tool active.
- Arrow keys — move the frame by 1 px (by the nudge amount with Shift, 10 px by default); Ctrl+arrows — resize.
- Shift + drag a side of the frame — resize in steps of the nudge amount (Shift + drag a corner keeps a square).

## Toolbar and shortcuts
The toolbar sticks to the bottom-right corner of the frame (Copy is the rightmost button). If it doesn't fit on the screen, it jumps
above the frame and/or to the left; if there's no room above or below, it goes inside the frame.

**Tools**

| Tool | Key |
|---|---|
| Line, Pencil, Rectangle, Ellipse, Text | L, P, R, O, T |
| Polyline: click to add points; right-click, Enter or double-click to finish | N |
| Cursor and Hand images, three sizes (24, 40, 64 px) | C, H |
| Move: drag the frame | M or V |
| Move the frame with any tool | hold Space + drag |
| Eraser: erases plain drawings; objects, text and the screenshot stay intact | E |
| Erase all drawings and objects (in the eraser options) | Delete, when nothing is selected or under the cursor |
| Magnifier | hold Z, or the toolbar button |
| Copy the color under the cursor (before an area is selected) | X |

Tools that are not on the toolbar are in the chevron ▾ menu. A tool picked from the menu or by its key takes the last place before the chevron, and the tool it replaces moves into the menu.
To move the frame again, press M, click the active tool once more or right-click.

**Options**

| Option | Key |
|---|---|
| Object Mode | B |
| Arrowhead (line, polyline) | A |
| Dashed (line, polyline, rectangle, ellipse) | D |
| Filled (rectangle, ellipse) | F |
| Color | 8 presets, or any color with the picker |
| Thickness, eraser size, cursor size | mouse wheel, or − / + on the options bar; click a number to type it |
| Opacity 10–100 % | 1…9 = 10…90 %, 0 = 100 % |
| Blend mode: Normal, Multiply, Screen, Overlay, Soft light, Darken, Lighten, Difference | options bar |
| Text: any installed font (type the first letters to jump in the list), weight, size 8–200 | options bar; mouse wheel for the size, with Shift in steps of 10 |

While drawing, **Shift** snaps lines to 45° and makes squares and circles; **Alt** draws shapes from the center.

**Copy, save, close**

| Action | Key |
|---|---|
| Copy to the clipboard | Ctrl+C, Enter, double-click |
| Save (PNG or JPG) | Ctrl+S |
| Save without the dialog | Ctrl+click Save |
| Copy after the countdown | Shift+C, or Shift+click Copy |
| Save after the countdown | Shift+S, or Shift+click Save |
| Save after the countdown without the dialog | Ctrl+Shift+S, or Ctrl+Shift+click Save |
| Undo / Redo | Ctrl+Z / Ctrl+Y |
| Close | Esc, right-click |

### Object Mode
The button is on the options bar of every drawing tool; the key is **B**. It is on by default, and each tool remembers its own state.
What you draw stays an object above the plain drawings.

- **Select:** click an object with any tool except the eraser; the cursor turns into a hand over it. An unfilled shape is picked by its line.
  With a drawing tool, dragging still draws a new shape.
- **Draw or type over an object:** hold **Ctrl**, for example to put a caption on a filled rectangle or to start a polyline on a line.
- **Change the shape:** drag the anchor points of a line or polyline. Rectangles, ellipses and pencil strokes get a dashed frame with handles to resize
  and a round one to rotate. **Shift** keeps the proportions, turns by 15° and snaps lines to 45°; **Alt** resizes from the center.
- **Change the look:** while an object is selected, the options bar changes its color, thickness, opacity, blend mode, dashes, arrowhead and fill.
- **Move** it by dragging or with the arrow keys; **delete** it with × or Delete; Esc drops the selection.
- Cursor and hand images are selected the same way, to change their size.
- The eraser doesn't touch objects. Moves, changes and deletions can be undone.

With Object Mode off the tool makes a plain drawing: it can't be selected, and the eraser works on it.

### Text
Click inside the frame and type. Enter starts a new line; Esc, Ctrl+Enter or a click elsewhere finishes.
Text stays an object: click it with any tool to edit it, including its font, size, weight, color, opacity and blend mode;
drag it with Text, Cursor, Hand or Move; remove it with × or Delete.

## Updates
Copixy checks GitHub for a new release about a minute after start and then at most once a day.
When a newer version is available, a tray notification appears — click it to open the download page.
You can also check manually: tray menu → **Check for updates…**. Updates are never installed automatically.
To turn the check off, uncheck *Check for updates automatically* in Settings.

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
