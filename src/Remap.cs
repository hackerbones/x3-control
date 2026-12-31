using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace X3Control
{
    class ActionDef
    {
        public readonly string Id, Label;
        public ActionDef(string id, string label) { Id = id; Label = label; }
        public override string ToString() { return Label; }
    }

    class Mapping
    {
        public string Action = "default";
        public Keys Key = Keys.None;
        public bool IsDefault { get { return Action == "default" || (Action == "key" && Key == Keys.None); } }
    }

    // Software remapping of the middle and side buttons. A low-level mouse hook runs on its own
    // thread, and only while the active profile has a remap, so clicks never wait on the UI.
    static class Remap
    {
        // Internal order: 0 middle, 1 back, 2 forward (as saved by 3.0), then 3 left, 4 right.
        public const int Count = 5, Left = 3, Right = 4;
        public static readonly string[] Buttons = { "Middle (wheel click)", "Back (rear side)", "Forward (front side)", "Left click", "Right click" };
        public static readonly string[] ProfileNames = { "Default", "Gaming", "Work" };

        public static readonly ActionDef[] Actions =
        {
            new ActionDef("default", "Normal"),
            new ActionDef("key", "Keyboard key"),
            new ActionDef("disabled", "Do nothing"),
            new ActionDef("m_left", "Left click"),
            new ActionDef("m_right", "Right click"),
            new ActionDef("m_middle", "Middle click"),
            new ActionDef("m_back", "Back"),
            new ActionDef("m_forward", "Forward"),
            new ActionDef("sniper", "Sniper (lowest DPI while held)"),
            new ActionDef("media_play", "Play / pause"),
            new ActionDef("media_next", "Next track"),
            new ActionDef("media_prev", "Previous track"),
            new ActionDef("vol_up", "Volume up"),
            new ActionDef("vol_down", "Volume down"),
            new ActionDef("vol_mute", "Mute"),
            new ActionDef("copy", "Copy"),
            new ActionDef("paste", "Paste"),
        };

        public static int Active { get; private set; }
        static readonly Mapping[][] profiles = new Mapping[3][];
        static volatile Mapping[] current = new Mapping[Count];
        static readonly uint ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        // ---- "only while playing": a profile can be limited to one game being the window in front
        public const string DefaultGame = "FortniteClient-Win64-Shipping";
        public static string Game { get; private set; }
        static readonly bool[] gameOnly = new bool[3];
        static volatile bool gameInFront;
        static System.Threading.Timer gameWatch;
        public static event Action<bool> GameInFrontChanged;
        public static bool GameOnly { get { return gameOnly[Active]; } }
        public static bool GameInFront { get { return gameInFront; } }

        public static void SetGameOnly(bool on) { gameOnly[Active] = on; Settings.Set("p" + Active + ".gameOnly", on); }
        public static void SetGame(string exe)
        {
            exe = (exe ?? "").Trim();
            if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe = exe.Substring(0, exe.Length - 4);
            if (exe.Length == 0) exe = DefaultGame;
            Game = exe; Settings.Set("game", exe); CheckGame();
        }

        static uint lastPid; static string lastName = "";
        static void CheckGame()
        {
            bool now = false;
            try
            {
                uint pid;
                IntPtr h = Native.GetForegroundWindow();
                if (h != IntPtr.Zero && Native.GetWindowThreadProcessId(h, out pid) != 0)
                {
                    if (pid != lastPid)
                    {
                        lastPid = pid;
                        try { lastName = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { lastName = ""; }
                    }
                    now = string.Equals(lastName, Game, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { }
            if (now != gameInFront) { gameInFront = now; var ev = GameInFrontChanged; if (ev != null) ev(now); }
        }

        // Raised for "sniper": true when the button goes down, false when it comes back up.
        public static event Action<bool> SniperChanged;

        static Thread hookThread;
        static uint hookThreadId;
        static IntPtr hook = IntPtr.Zero;
        static Native.HookProc proc;
        static int savedSpeed = -1;

        public static void Load()
        {
            for (int p = 0; p < 3; p++)
            {
                profiles[p] = new Mapping[Count];
                for (int b = 0; b < Count; b++)
                {
                    var m = new Mapping { Action = Settings.Get("p" + p + ".b" + b + ".a", "default") };
                    int k = Settings.Get("p" + p + ".b" + b + ".k", 0);
                    m.Key = (Keys)k;
                    profiles[p][b] = m;
                }
            }
            Active = Math.Max(0, Math.Min(2, Settings.Get("profile", 0)));
            for (int p = 0; p < 3; p++) gameOnly[p] = Settings.Get("p" + p + ".gameOnly", false);
            Game = Settings.Get("game", DefaultGame);
            if (gameWatch == null) gameWatch = new System.Threading.Timer(_ => CheckGame(), null, 0, 400);
            Apply();
        }

        public static Mapping Get(int b) { return profiles[Active][b]; }

        public static void Set(int b, Mapping m)
        {
            profiles[Active][b] = m;
            Settings.Set("p" + Active + ".b" + b + ".a", m.Action);
            Settings.Set("p" + Active + ".b" + b + ".k", (int)m.Key);
            Apply();
        }

        public static void SetProfile(int p)
        {
            Active = Math.Max(0, Math.Min(2, p));
            Settings.Set("profile", Active);
            Apply();
        }

        static void Apply()
        {
            current = (Mapping[])profiles[Active].Clone();
            bool need = false;
            foreach (Mapping m in current) if (!m.IsDefault) need = true;
            if (need) StartHook(); else StopHook();
        }

        static void StartHook()
        {
            if (hookThread != null) return;
            var ready = new ManualResetEvent(false);
            hookThread = new Thread(() =>
            {
                hookThreadId = Native.GetCurrentThreadId();
                proc = HookCallback;
                hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
                Log.W(hook != IntPtr.Zero ? "Button remapping on" : "Mouse hook failed: " + Marshal.GetLastWin32Error());
                ready.Set();
                Native.MSG msg;
                while (Native.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) { }
                if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
            }) { IsBackground = true, Name = "MouseHook", Priority = ThreadPriority.Highest };
            hookThread.Start();
            ready.WaitOne(2000);
        }

        public static void StopHook()
        {
            if (hookThread == null) return;
            Native.PostThreadMessage(hookThreadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            hookThread.Join(1000);
            hookThread = null;
            Log.W("Button remapping off");
        }

        static IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                var info = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                if ((info.flags & Native.LLMHF_INJECTED) == 0)
                {
                    int msg = wParam.ToInt32(), btn = -1;
                    bool down = false;
                    if (msg == Native.WM_MBUTTONDOWN || msg == Native.WM_MBUTTONUP) { btn = 0; down = msg == Native.WM_MBUTTONDOWN; }
                    else if (msg == Native.WM_LBUTTONDOWN || msg == Native.WM_LBUTTONUP) { btn = Left; down = msg == Native.WM_LBUTTONDOWN; }
                    else if (msg == Native.WM_RBUTTONDOWN || msg == Native.WM_RBUTTONUP) { btn = Right; down = msg == Native.WM_RBUTTONDOWN; }
                    else if (msg == Native.WM_XBUTTONDOWN || msg == Native.WM_XBUTTONUP)
                    {
                        int x = (int)(info.mouseData >> 16);
                        btn = x == 1 ? 1 : x == 2 ? 2 : -1;
                        down = msg == Native.WM_XBUTTONDOWN;
                    }
                    if (btn >= 0)
                    {
                        Mapping m = current[btn];
                        // Left and right always work normally over X3 Control's own windows,
                        // so a remap can always be undone.
                        bool allowed = !gameOnly[Active] || gameInFront;
                        if (m != null && !m.IsDefault && allowed && (btn < Left || !OverOwnWindow(info.x, info.y)))
                        {
                            try { Perform(m, down); } catch { }
                            return new IntPtr(1);
                        }
                    }
                }
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        static bool OverOwnWindow(int x, int y)
        {
            uint pid;
            IntPtr h = Native.WindowFromPoint(new Native.POINT { x = x, y = y });
            return h != IntPtr.Zero && Native.GetWindowThreadProcessId(h, out pid) != 0 && pid == ownPid;
        }

        static void Perform(Mapping m, bool down)
        {
            switch (m.Action)
            {
                case "disabled": return;
                case "key": KeyCombo(m.Key, down); return;
                case "m_left": Mouse(down ? Native.MOUSEEVENTF_LEFTDOWN : Native.MOUSEEVENTF_LEFTUP, 0); return;
                case "m_right": Mouse(down ? Native.MOUSEEVENTF_RIGHTDOWN : Native.MOUSEEVENTF_RIGHTUP, 0); return;
                case "m_middle": Mouse(down ? Native.MOUSEEVENTF_MIDDLEDOWN : Native.MOUSEEVENTF_MIDDLEUP, 0); return;
                case "m_back": Mouse(down ? Native.MOUSEEVENTF_XDOWN : Native.MOUSEEVENTF_XUP, 1); return;
                case "m_forward": Mouse(down ? Native.MOUSEEVENTF_XDOWN : Native.MOUSEEVENTF_XUP, 2); return;
                case "sniper": Sniper(down); return;
            }
            if (!down) return;
            switch (m.Action)
            {
                case "media_play": Tap(Keys.MediaPlayPause); break;
                case "media_next": Tap(Keys.MediaNextTrack); break;
                case "media_prev": Tap(Keys.MediaPreviousTrack); break;
                case "vol_up": Tap(Keys.VolumeUp); break;
                case "vol_down": Tap(Keys.VolumeDown); break;
                case "vol_mute": Tap(Keys.VolumeMute); break;
                case "copy": KeyCombo(Keys.Control | Keys.C, true); KeyCombo(Keys.Control | Keys.C, false); break;
                case "paste": KeyCombo(Keys.Control | Keys.V, true); KeyCombo(Keys.Control | Keys.V, false); break;
            }
        }

        static void Sniper(bool down)
        {
            // games read the mouse directly and ignore the Windows pointer speed, so the app also
            // drops the mouse's own DPI while the button is held (handled by the window)
            var ev = SniperChanged;
            if (ev != null) ThreadPool.QueueUserWorkItem(_ => ev(down));
            if (down)
            {
                int s = 10;
                Native.SystemParametersInfo(Native.SPI_GETMOUSESPEED, 0, ref s, 0);
                if (savedSpeed < 0) savedSpeed = s;
                Native.SystemParametersInfo(Native.SPI_SETMOUSESPEED, 0, new IntPtr(Math.Max(1, savedSpeed / 3)), 0);
            }
            else if (savedSpeed > 0)
            {
                Native.SystemParametersInfo(Native.SPI_SETMOUSESPEED, 0, new IntPtr(savedSpeed), 0);
                savedSpeed = -1;
            }
        }

        static void Mouse(uint flags, uint xbutton)
        {
            var i = new Native.INPUT { type = Native.INPUT_MOUSE };
            i.u.mi.dwFlags = flags; i.u.mi.mouseData = xbutton;
            Native.SendInput(1, new[] { i }, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        static void Tap(Keys k) { Key(k, true); Key(k, false); }

        public static void KeyCombo(Keys combo, bool down)
        {
            Keys key = combo & Keys.KeyCode;
            var mods = new List<Keys>();
            if ((combo & Keys.Control) != 0) mods.Add(Keys.ControlKey);
            if ((combo & Keys.Shift) != 0) mods.Add(Keys.ShiftKey);
            if ((combo & Keys.Alt) != 0) mods.Add(Keys.Menu);
            if (down) { foreach (Keys m in mods) Key(m, true); if (key != Keys.None) Key(key, true); }
            else { if (key != Keys.None) Key(key, false); for (int i = mods.Count - 1; i >= 0; i--) Key(mods[i], false); }
        }

        static readonly HashSet<Keys> Extended = new HashSet<Keys>
        {
            Keys.Insert, Keys.Delete, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown, Keys.Left, Keys.Right, Keys.Up, Keys.Down,
            Keys.RControlKey, Keys.RMenu, Keys.Divide, Keys.NumLock, Keys.LWin, Keys.RWin, Keys.Apps,
            Keys.MediaPlayPause, Keys.MediaNextTrack, Keys.MediaPreviousTrack, Keys.VolumeUp, Keys.VolumeDown, Keys.VolumeMute
        };

        static void Key(Keys k, bool down)
        {
            var i = new Native.INPUT { type = Native.INPUT_KEYBOARD };
            i.u.ki.wVk = (ushort)k;
            i.u.ki.wScan = (ushort)Native.MapVirtualKey((uint)k, 0);
            i.u.ki.dwFlags = (down ? 0 : Native.KEYEVENTF_KEYUP) | (Extended.Contains(k) ? Native.KEYEVENTF_EXTENDEDKEY : 0);
            Native.SendInput(1, new[] { i }, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        public static string KeyName(Keys combo)
        {
            if (combo == Keys.None) return "";
            var parts = new List<string>();
            if ((combo & Keys.Control) != 0) parts.Add("Ctrl");
            if ((combo & Keys.Shift) != 0) parts.Add("Shift");
            if ((combo & Keys.Alt) != 0) parts.Add("Alt");
            Keys k = combo & Keys.KeyCode;
            string n = k.ToString();
            if (k >= Keys.D0 && k <= Keys.D9) n = n.Substring(1);
            else if (k == Keys.Space) n = "Space";
            else if (k == Keys.Oemtilde) n = "`";
            else if (k == Keys.OemMinus) n = "-";
            else if (k == Keys.Oemplus) n = "=";
            parts.Add(n);
            return string.Join(" + ", parts.ToArray());
        }
    }
}
