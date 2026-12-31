# Changelog

## 3.7.0

- "Only while playing": each profile can be set to work only while a chosen game (Fortnite by default, or any open app) is the window in front. Everywhere else your buttons work normally.
- Sniper now works in games: while you hold the button, the mouse drops to its lowest DPI stage, then goes back when you let go. Games ignore the Windows pointer speed the old sniper used.

## 3.6.0

- Updates install and restart by themselves: once an update downloads, the button counts down "Restarting in 5 s" and the app comes back on the same page, in full screen if it was.
- It waits while you're busy: unsaved DPI changes, picking a key, the left/right "Keep it" check, or while you're using another app (like a game) with the window open behind it. Minimized, it restarts minimized; in the tray, it restarts in the tray.
- Checks for updates every hour instead of every 6 hours.

## 3.5.0

- The app takes the colour of your mouse's light: selected options, sliders, switches, the tab underline and buttons all use the active DPI stage's colour, and change when you switch stage.
- The active DPI stage's number is filled with that stage's own colour.
- A soft glow of the lighting effect plays behind the mouse drawing.
- Text on coloured buttons switches between dark and white so it stays readable on any colour.

## 3.4.0

- The mouse drawing plays the effect your X3 is on: Wave flows a rainbow through it, Neon shifts colours, Color cycle steps through colours, YoYo bounces a light up and down, Single flash blinks, Breathing fades in and out. Steady effects show the active DPI stage's colour, and Off turns the light off.
- If you renamed an effect (for example to "Rainbow" or "Static"), the drawing follows the name you gave it.
- Bigger, more detailed drawing: metal sheen, depth in every opening, the ribs inside the shell, a rounded wheel, and the light spilling onto the desk.

## 3.3.1

- Fix: the "Restart to update" button was hidden behind the tabs in 3.2.0 and 3.3.0. It now always shows in the top bar, and the Check now button on the Settings page turns into it when an update is ready.

## 3.3.0

- The mouse drawing now looks like the real T-WOLF X3: silver perforated shell, slotted main buttons, centre wheel channel, side buttons, and the LEDs glowing through the holes in the active DPI stage's colour.
- Left and right click can now be remapped like the side buttons.
- Safety: over X3 Control's own window, left and right always click normally, and a left/right remap is undone after 15 seconds unless you click "Keep it".
- Pointing at a row on the Buttons page lights that button up on the drawing.

## 3.2.0

- New look: graphite and warm white, Bahnschrift numbers, hairlines instead of boxes, and a drawing of the X3 that lights up in the colour of your active DPI stage.
- Tabs across the top, with the connection and battery always visible.
- The window can be resized and maximized, and goes full screen with F11 or the button at the top right (Esc leaves full screen). It remembers its size.
- Hovering a button on the Buttons page highlights it on the mouse drawing.

## 3.1.2

- Fix: the battery level now shows. The mouse answered before the window was ready, so the first reading was lost, and a battery that stays at the same level (like 100%) never sent another one.

## 3.1.1

- Battery: tries every battery request known for this chip, on every channel of the mouse, and remembers the one that answers. 3.1.0 only tried one.
- The log is now kept next to X3Control.exe (when that folder is writable), so it's easy to find.

## 3.1.0

- Battery: shows the mouse's battery level with a battery icon at the top of the Mouse page and in the sidebar.
- Shows when it's charging, and reads the battery on the cable too, not only on the 2.4G receiver.
- Battery level in the tray menu and the tray icon's tooltip.
- Low-battery notification at 15% and again at 5% (turn it off in Settings).
- The log records what the mouse sends back for the battery, to help fix it if it doesn't show.

## 3.0.1

- If GitHub can't be reached, the update check retries after 30 minutes instead of 6 hours, and the log shows why.

## 3.0.0

- Rebuilt from scratch: a neater, compact window and a ~100 KB app.
- Minimize sends it to the taskbar; closing keeps it in the tray (you can turn that off).
- Updates itself from GitHub releases, checked against a SHA-256 checksum.
- Mouse: DPI stages (up to 12,000), stages in use, active stage and polling rate, saved inside the mouse.
- Lighting: 8 effects with rename, and the colour of the current DPI stage.
- Buttons: remap middle, back and forward per profile (Default, Gaming, Work).
- Tray menu: switch DPI stage and profile without opening the window.
