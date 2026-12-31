# X3 Control

A small control app for the **T-WOLF X3** gaming mouse on Windows 10/11, made by [@hackerbones](https://github.com/hackerbones).

**[Download X3Control.exe](https://github.com/hackerbones/x3-control/releases/latest/download/X3Control.exe)**

Put it in its own folder (for example `D:\x3control`) and run it. Nothing to install, and it uses the .NET Framework that comes with Windows.
It's not code-signed yet, so the first time Windows SmartScreen may warn you: click **More info → Run anyway**.

## What it does

- **Mouse**: DPI stages (100–12,000), how many stages the DPI button cycles through, the active stage, and polling rate. Saved inside the mouse.
- **Lighting**: 8 effects (right-click to rename one) and the colour of the current DPI stage.
- **Buttons**: remap left, right, middle, back and forward to a key, a click, media keys or a slow "sniper" mode, per profile (Default, Gaming, Work). Remaps run while the app is in the tray.
- **Battery**: battery level and charging state on the Mouse page, in the sidebar and in the tray, with a low-battery notification.
- **Window**: resizable, and full screen with F11 or the button at the top right (Esc to leave).
- **Tray**: switch DPI stage or profile from the tray icon. Minimize goes to the taskbar; closing keeps it running in the tray.
- **Updates**: checks this repo's releases every few hours, downloads the new exe, verifies its SHA-256, and swaps it in when the window is closed.

Settings and the log live in `%APPDATA%\X3Control`.

## How the mouse is reached

The X3 uses a YJX chip: USB `A8A4:2255` with the cable, `A8A5:2255` through the 2.4G receiver. X3 Control talks to its vendor HID channel in either of the two message formats this chip family uses (`F0` report or `55` frame), and confirms every change by reading the settings back from the mouse. Protocol notes came from open-source projects for mice with the same chip.

## Shipping an update

1. Change the code.
2. Bump `<Version>` in `X3Control.csproj` and add a section to `CHANGELOG.md`.
3. Push to `main`. The **Build and release** workflow builds the exe, publishes release `vX.Y.Z` with `X3Control.exe` and `X3Control.exe.sha256`, and every installed copy picks it up.

Build locally on Windows with `dotnet build -c Release -o out`.

## Layout

| File | What's in it |
|---|---|
| `src/Yjx.cs` | Mouse protocol: detect, read/write settings, effects, battery |
| `src/Hid.cs` | Windows HID enumeration and timed reads/writes |
| `src/MouseService.cs` | Background thread that keeps the connection and polls settings |
| `src/Remap.cs` | Button remapping (low-level mouse hook on its own thread) |
| `src/Updater.cs` | GitHub release check, download, checksum, swap |
| `src/MainForm.cs`, `src/Ui.cs` | Window, pages, tray, and the dark controls |
