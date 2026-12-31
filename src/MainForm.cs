using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace X3Control
{
    // DPI stage number with the stage's LED colour; white pill when it's the active stage.
    class StageChip : Base
    {
        public int Number;
        public Color Led = T.Dim;
        public bool Selected;
        public StageChip() { Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            bool on = Selected && Enabled;
            Color fill = Led.R + Led.G + Led.B < 120 ? T.Ink : Led;
            if (on) T.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Height / 2f, fill, Color.Empty);
            else if (hover && Enabled) T.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Height / 2f, T.Hover, Color.Empty);
            float d = T.Sf(7);
            using (var b = new SolidBrush(on ? T.TextOn(fill) : Enabled ? Led : T.Raised)) g.FillEllipse(b, T.Sf(11), (Height - d) / 2f, d, d);
            T.Text(g, Number.ToString(), T.D(12f, 2), on ? T.TextOn(fill) : Enabled ? T.Ink : T.Dim, new Rectangle(T.S(22), 0, Width - T.S(28), Height), TextFormatFlags.HorizontalCenter);
        }
    }

    // Connection line in the top bar: a dot and a few words.
    class StatusText : Base
    {
        public bool On;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            Size sz = TextRenderer.MeasureText(g, Text, T.F(9.5f), Size.Empty, TextFormatFlags.NoPadding);
            int x = Width - sz.Width;
            float d = T.Sf(7);
            using (var b = new SolidBrush(On ? T.Good : T.Dim)) g.FillEllipse(b, x - T.Sf(14), (Height - d) / 2f, d, d);
            T.Text(g, Text, T.F(9.5f), On ? T.Ink : T.Mute, new Rectangle(x, 0, sz.Width + 2, Height));
        }
    }

    class MainForm : Form
    {
        static readonly string[] FxDefault = { "Wave", "Neon", "Color cycle", "YoYo", "Single flash", "Breathing", "Off", "Effect 8" };
        // Indexed like Remap (0 middle, 1 back, 2 forward, 3 left, 4 right); shown in Order.
        static readonly string[] BtnNames = { "Middle", "Back", "Forward", "Left", "Right" };
        static readonly string[] BtnSubs = { "Wheel click", "Rear side button", "Front side button", "Main left button", "Main right button" };
        static readonly int[] Order = { 3, 4, 0, 1, 2 };
        static readonly Color[] Palette =
        {
            Color.FromArgb(255, 0, 0), Color.FromArgb(255, 90, 0), Color.FromArgb(255, 200, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(0, 255, 200),
            Color.FromArgb(0, 120, 255), Color.FromArgb(0, 0, 255), Color.FromArgb(160, 0, 255), Color.FromArgb(255, 0, 160), Color.FromArgb(255, 255, 255)
        };

        readonly MouseService mouse = new MouseService();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        readonly Panel top = new Panel();
        readonly TabBar tabs = new TabBar { Items = new[] { "Mouse", "Lighting", "Buttons", "Settings" } };
        readonly Panel[] pages = new Panel[4];
        readonly MouseArt[] arts = new MouseArt[3];
        bool startHidden, reallyExit, loading;
        int page;

        // top bar
        readonly StatusText status = new StatusText();
        readonly BatteryView battTop = new BatteryView { Compact = true };
        readonly FullButton btnFull = new FullButton();
        readonly FlatButton btnUpd = new FlatButton { Text = "Restart to update", Primary = true };

        // mouse page
        readonly Label2 hdrStages = new Label2("DPI stages", T.D(13f, 2), T.Ink), lblInUse = new Label2("In use", T.F(9f), T.Mute);
        readonly Stepper stepCount = new Stepper();
        readonly Row[] stageRow = new Row[6];
        readonly StageChip[] stageChip = new StageChip[6];
        readonly Slider[] stageSl = new Slider[6];
        readonly Label2[] stageVal = new Label2[6];
        readonly Row pollRow = new Row();
        readonly Label2 hdrPoll = new Label2("Polling rate", T.D(13f, 2), T.Ink), lblPollHint = new Label2("1000 Hz is best for games", T.F(9f), T.Mute);
        readonly Seg segRate = new Seg { Items = new[] { "125 Hz", "250 Hz", "500 Hz", "1000 Hz" } };
        readonly FlatButton btnSave = new FlatButton { Text = "Save to mouse", Primary = true }, btnUndo = new FlatButton { Text = "Undo" };
        readonly Label2 lblMouseStatus = new Label2("", T.F(9.5f), T.Mute);
        readonly Label2 lblDpiBig = new Label2("--", T.D(40f, 2), T.Ink), lblDpiSub = new Label2("", T.F(9.5f), T.Mute);
        readonly BatteryView batt = new BatteryView();
        int[] eDpi = new int[6];
        int eCount, eIndex, eRate;
        bool dirty;

        // lighting page
        readonly Label2 hdrFx = new Label2("Effect", T.D(13f, 2), T.Ink), lblFxHint = new Label2("Right-click a name to rename it", T.F(9f), T.Mute);
        readonly FlatButton[] fxBtn = new FlatButton[8];
        readonly Row colorRow = new Row();
        readonly Label2 hdrColor = new Label2("Colour", T.D(13f, 2), T.Ink);
        readonly Swatch[] sw = new Swatch[11];
        readonly Label2 lblLightStatus = new Label2("", T.F(9.5f), T.Mute);
        readonly Label2 lblFxBig = new Label2("", T.D(24f, 2), T.Ink), lblFxSub = new Label2("", T.F(9.5f), T.Mute);

        // buttons page
        readonly Label2 hdrProfile = new Label2("Profile", T.D(13f, 2), T.Ink);
        readonly Seg segProfile = new Seg { Items = Remap.ProfileNames };
        readonly Row[] btnRow = new Row[Remap.Count];
        readonly Label2[] btnName = new Label2[Remap.Count], btnSub = new Label2[Remap.Count];
        readonly DarkCombo[] actBox = new DarkCombo[Remap.Count];
        readonly KeyBox[] keyBox = new KeyBox[Remap.Count];
        // "Only while playing" for the active profile
        readonly Row gameRow = new Row();
        readonly Toggle tGame = new Toggle { Text = "Only while playing" };
        readonly DarkCombo gameBox = new DarkCombo();
        class GameItem { public string Exe, Label; public override string ToString() { return Label; } }
        int sniperRestore = -1;

        // After left or right is remapped, it's undone unless confirmed in time.
        readonly Row confirmRow = new Row();
        readonly Label2 lblConfirm = new Label2("", T.F(9.5f), T.Ink);
        readonly FlatButton btnKeep = new FlatButton { Text = "Keep it", Primary = true }, btnRevert = new FlatButton { Text = "Undo" };
        readonly System.Windows.Forms.Timer confirmTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        int pendingBtn = -1, pendingLeft;
        Mapping pendingPrev;
        readonly Label2 lblTip = new Label2("For Fortnite, binding the side buttons in Fortnite's own keybinds is the most reliable.", T.F(9f), T.Mute);
        readonly Label2 lblBtnBig = new Label2("", T.D(24f, 2), T.Ink), lblBtnSub = new Label2("Remaps work while X3 Control runs in the tray. The DPI button keeps its job.", T.F(9.5f), T.Mute);

        // settings page
        readonly Label2 hdrGeneral = new Label2("General", T.D(13f, 2), T.Ink), hdrUpdates = new Label2("Updates", T.D(13f, 2), T.Ink), hdrAbout = new Label2("About", T.D(13f, 2), T.Ink);
        readonly Toggle tStartup = new Toggle { Text = "Start with Windows", Hint = "Starts quietly in the tray so your remaps work straight away." };
        readonly Toggle tTray = new Toggle { Text = "Keep running in the tray when I close the window", Hint = "Minimize always sends it to the taskbar." };
        readonly Toggle tLowBatt = new Toggle { Text = "Warn me when the battery is low", Hint = "Shows a notification at 15% and again at 5%." };
        readonly Toggle tAuto = new Toggle { Text = "Install updates automatically", Hint = "Checks GitHub every hour, then installs and restarts by itself." };
        readonly Row[] setRow = new Row[6];
        readonly Label2 lblUpdStatus = new Label2("", T.F(9.5f), T.Mute), lblAbout = new Label2("", T.F(9.5f), T.Mute);
        readonly FlatButton btnNotes = new FlatButton { Text = "Release notes" }, btnCheck = new FlatButton { Text = "Check now" }, btnLog = new FlatButton { Text = "Open log folder" };
        readonly System.Windows.Forms.Timer updTimer = new System.Windows.Forms.Timer();
        bool checking;

        int battery = -1; bool charging, warnedLow, warnedCritical;
        readonly System.Windows.Forms.Timer animTimer = new System.Windows.Forms.Timer { Interval = 33 };
        readonly Stopwatch animClock = new Stopwatch();

        // full screen
        bool full;
        FormWindowState preFullState;
        Rectangle preFullBounds;

        bool startFull;

        public MainForm(bool hidden, bool full = false, int startPage = -1, bool minimized = false)
        {
            startHidden = hidden;
            startFull = full && !hidden;
            if (startPage >= 0 && startPage <= 3) Settings.SetQuiet("page", startPage);
            using (var g = CreateGraphics()) T.Scale = g.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            Text = "X3 Control";
            BackColor = T.Bg; ForeColor = T.Ink; Font = T.F(9.5f);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimumSize = SizeFromClientSize(new Size(T.S(900), T.S(600)));
            ClientSize = new Size(Math.Max(T.S(900), Settings.Get("win.w", T.S(1000))), Math.Max(T.S(600), Settings.Get("win.h", T.S(640))));
            StartPosition = FormStartPosition.CenterScreen;
            if (Settings.Get("win.max", false)) WindowState = FormWindowState.Maximized;
            if (minimized && !hidden) { WindowState = FormWindowState.Minimized; startFull = false; }
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            DoubleBuffered = true;

            BuildTop();
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                pages[i] = new Panel { BackColor = T.Bg, Visible = false };
                pages[i].Resize += delegate { LayoutPage(n); };
                Controls.Add(pages[i]);
                if (i < 3) { arts[i] = new MouseArt { Highlight = i == 2 ? 9 : -1 }; pages[i].Controls.Add(arts[i]); }
            }
            BuildMousePage();
            BuildLightPage();
            BuildButtonsPage();
            BuildSettingsPage();
            BuildTray();
            DoLayout();
            ShowPage(Math.Max(0, Math.Min(3, Settings.Get("page", 0))));

            mouse.ConnectionChanged += c => Post(OnConnection);
            mouse.ConfigChanged += c => Post(() => OnConfig(c));
            mouse.BatteryChanged += (p, ch) => Post(() => { UpdateStatus(); CheckLowBattery(); });
            OnConnection();

            animTimer.Tick += delegate
            {
                // only the drawing on screen is animated, and nothing while the window is hidden
                if (!Visible || WindowState == FormWindowState.Minimized || page > 2) return;
                arts[page].Time = (float)animClock.Elapsed.TotalSeconds;
                arts[page].Invalidate();
            };

            updTimer.Interval = 8000;
            updTimer.Tick += delegate { updTimer.Interval = 3600 * 1000; CheckUpdate(false); };
            restartTimer.Tick += delegate { RestartTick(); };
            updTimer.Start();
        }

        void Post(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { } }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !IsHandleCreated) { CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (startFull && !full) { startFull = false; ToggleFull(); }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            Native.DarkTitle(Handle);
            base.OnHandleCreated(e);
            BeginInvoke(new Action(() => { DoLayout(); OnConnection(); })); // catch up on anything the mouse thread reported before the window existed
        }

        static void Place(Control c, int x, int y, int w, int h) { c.Bounds = new Rectangle(x, y, Math.Max(0, w), Math.Max(0, h)); }
        static int Clamp(int v, int lo, int hi) { return Math.Max(lo, Math.Min(hi, v)); }

        // ------------------------------------------------------------ layout
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            DoLayout();
            if (!full && WindowState != FormWindowState.Minimized && IsHandleCreated)
            {
                if (WindowState == FormWindowState.Normal) { Settings.SetQuiet("win.w", ClientSize.Width); Settings.SetQuiet("win.h", ClientSize.Height); }
                Settings.SetQuiet("win.max", WindowState == FormWindowState.Maximized);
            }
        }

        void DoLayout()
        {
            if (top == null || pages[0] == null) return;
            int W = ClientSize.Width, H = ClientSize.Height, th = T.S(64);
            Place(top, 0, 0, W, th);
            foreach (Panel p in pages) Place(p, 0, th, W, H - th);
            LayoutTop();
        }

        // Content box and the two columns every page uses.
        void Cols(Panel p, out int x, out int y, out int w, out int h, out int L, out int rx, out int R)
        {
            int pad = T.S(p.Width > T.S(1300) ? 56 : 36);
            w = Math.Min(p.Width - 2 * pad, T.S(1240));
            x = (p.Width - w) / 2;
            y = T.S(28);
            h = p.Height - y - T.S(28);
            L = Clamp((int)(w * 0.38), T.S(280), T.S(520));
            int gap = T.S(p.Width > T.S(1300) ? 72 : 48);
            rx = x + L + gap;
            R = w - L - gap;
        }

        void LayoutPage(int i)
        {
            Panel p = pages[i];
            if (p.Width <= 0 || p.Height <= 0) return;
            p.SuspendLayout();
            if (i == 0) LayoutMouse(p); else if (i == 1) LayoutLight(p); else if (i == 2) LayoutButtons(p); else LayoutSettings(p);
            p.ResumeLayout();
            p.Invalidate(true);
        }

        void LayoutArt(MouseArt art, Label2 big, Label2 sub, BatteryView b, int x, int y, int L, int h)
        {
            int readout = b != null ? T.S(150) : T.S(100);
            Place(art, x, y, L, h - readout);
            int ry = y + h - readout + T.S(10);
            Place(big, x, ry, L, T.S(big.Font.Size > 30 ? 64 : 44));
            ry += big.Height;
            Place(sub, x, ry, L, T.S(24));
            if (b != null) Place(b, x + (L - T.S(150)) / 2, ry + T.S(36), T.S(150), T.S(50));
        }

        // ------------------------------------------------------------ top bar
        void BuildTop()
        {
            top.BackColor = T.Bg;
            top.Paint += (s, e) =>
            {
                var g = e.Graphics; T.Smooth(g);
                Size a = TextRenderer.MeasureText(g, "X3", T.D(17f, 2), Size.Empty, TextFormatFlags.NoPadding);
                T.Text(g, "X3", T.D(17f, 2), T.Ink, new Rectangle(T.S(28), 0, a.Width + 2, top.Height));
                T.Text(g, "Control", T.D(17f, 0), T.Mute, new Rectangle(T.S(28) + a.Width + T.S(6), 0, T.S(120), top.Height));
                using (var pen = new Pen(T.Line)) g.DrawLine(pen, 0, top.Height - 1, top.Width, top.Height - 1);
            };
            Controls.Add(top);
            top.Controls.Add(tabs);
            tabs.Picked += i => ShowPage(i);
            top.Controls.Add(status);
            top.Controls.Add(battTop);
            top.Controls.Add(btnFull);
            top.Controls.Add(btnUpd);
            btnUpd.Visible = false;
            btnUpd.Click += delegate { InstallUpdate(); };
            btnFull.Click += delegate { ToggleFull(); };
        }

        void LayoutTop()
        {
            int W = top.Width, h = top.Height;
            int tabsRight = T.S(170) + tabs.ContentWidth;
            Place(tabs, T.S(170), 0, tabs.ContentWidth, h);
            int x = W - T.S(24) - T.S(36);
            Place(btnFull, x, (h - T.S(36)) / 2, T.S(36), T.S(36));
            if (battTop.Visible) { x -= T.S(16) + T.S(68); Place(battTop, x, (h - T.S(30)) / 2, T.S(68), T.S(30)); }
            // The update button always gets its space; the connection text gives way if the window is narrow.
            int updW = btnUpd.Visible ? T.S(160) : 0;
            int statusW = Math.Max(0, Math.Min(T.S(190), x - T.S(14) - updW - (updW > 0 ? T.S(16) : 0) - tabsRight - T.S(16)));
            x -= T.S(14) + statusW;
            Place(status, x, 0, statusW, h);
            status.Visible = statusW >= T.S(110);
            if (btnUpd.Visible) { x -= T.S(16) + updW; Place(btnUpd, Math.Max(tabsRight + T.S(8), x), (h - T.S(32)) / 2, updW, T.S(32)); btnUpd.BringToFront(); }
        }

        void ShowPage(int i)
        {
            page = i;
            tabs.Selected = i;
            for (int k = 0; k < 4; k++) pages[k].Visible = k == i;
            LayoutPage(i);
            Settings.Set("page", i);
        }

        // ------------------------------------------------------------ full screen
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!(ActiveControl is KeyBox))
            {
                if (keyData == Keys.F11) { ToggleFull(); return true; }
                if (keyData == Keys.Escape && full) { ToggleFull(); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void ToggleFull()
        {
            SuspendLayout();
            if (!full)
            {
                preFullState = WindowState;
                preFullBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                full = true;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                full = false;
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = preFullBounds;
                WindowState = preFullState;
            }
            btnFull.Full = full;
            btnFull.Invalidate();
            ResumeLayout();
            DoLayout();
        }

        // ------------------------------------------------------------ mouse page
        void BuildMousePage()
        {
            Panel p = pages[0];
            p.Controls.AddRange(new Control[] { lblDpiBig, lblDpiSub, batt, hdrStages, lblInUse, stepCount, pollRow, lblMouseStatus, btnUndo, btnSave });
            lblDpiBig.TextAlign = lblDpiSub.TextAlign = ContentAlignment.MiddleCenter;
            lblInUse.TextAlign = ContentAlignment.MiddleRight;
            stepCount.Changed += delegate { eCount = stepCount.Value; if (eIndex >= eCount) eIndex = eCount - 1; MarkDirty(); };
            for (int k = 0; k < 6; k++)
            {
                int n = k;
                stageRow[k] = new Row();
                p.Controls.Add(stageRow[k]);
                stageChip[k] = new StageChip { Number = k + 1 };
                stageChip[k].Click += delegate { if (n < eCount) { eIndex = n; MarkDirty(); } };
                stageSl[k] = new Slider { Min = 100, Max = 12000, Step = 50 };
                stageSl[k].Changed += delegate { eDpi[n] = stageSl[n].Value; stageVal[n].Text = eDpi[n].ToString(); MarkDirty(); };
                stageVal[k] = new Label2("", T.D(15f, 1), T.Ink) { TextAlign = ContentAlignment.MiddleRight };
                stageRow[k].Controls.AddRange(new Control[] { stageChip[k], stageSl[k], stageVal[k] });
            }
            pollRow.Controls.AddRange(new Control[] { hdrPoll, lblPollHint, segRate });
            lblPollHint.TextAlign = ContentAlignment.MiddleRight;
            segRate.Picked += i => { eRate = i; MarkDirty(); };
            btnUndo.Click += delegate { dirty = false; LoadEditor(mouse.Config); SetStatus(lblMouseStatus, "", T.Mute); };
            btnSave.Click += delegate { SaveMouse(); };
        }

        void LayoutMouse(Panel p)
        {
            int x, y, w, h, L, rx, R;
            Cols(p, out x, out y, out w, out h, out L, out rx, out R);
            LayoutArt(arts[0], lblDpiBig, lblDpiSub, batt, x, y, L, h);

            Place(hdrStages, rx, y, T.S(200), T.S(36));
            Place(stepCount, rx + R - T.S(112), y + T.S(1), T.S(112), T.S(34));
            Place(lblInUse, rx + R - T.S(112) - T.S(80), y, T.S(70), T.S(36));

            int footer = T.S(52), pollH = T.S(100);
            int rowsTop = y + T.S(50), rowsBottom = y + h - footer - pollH - T.S(10);
            int rowH = Clamp((rowsBottom - rowsTop) / 6, T.S(40), T.S(68));
            for (int k = 0; k < 6; k++)
            {
                Place(stageRow[k], rx, rowsTop + k * rowH, R, rowH);
                Place(stageChip[k], 0, (rowH - T.S(30)) / 2, T.S(50), T.S(30));
                Place(stageSl[k], T.S(66), (rowH - T.S(28)) / 2, R - T.S(66) - T.S(110), T.S(28));
                Place(stageVal[k], R - T.S(96), 0, T.S(96), rowH);
            }
            int py = rowsTop + 6 * rowH;
            Place(pollRow, rx, py, R, pollH);
            Place(hdrPoll, 0, T.S(14), T.S(200), T.S(30));
            Place(lblPollHint, R - T.S(220), T.S(14), T.S(220), T.S(30));
            Place(segRate, 0, T.S(52), R, T.S(40));

            int fy = Math.Min(y + h - T.S(40), py + pollH + T.S(20));
            Place(lblMouseStatus, rx, fy, R - T.S(250), T.S(40));
            Place(btnUndo, rx + R - T.S(236), fy + T.S(2), T.S(96), T.S(36));
            Place(btnSave, rx + R - T.S(132), fy + T.S(2), T.S(132), T.S(36));
        }

        void MarkDirty() { dirty = true; RefreshEditor(); }

        void LoadEditor(MouseConfig c)
        {
            if (c == null) { RefreshEditor(); return; }
            eDpi = (int[])c.Dpis.Clone(); eCount = c.Count; eIndex = c.Index; eRate = c.Rate;
            for (int k = 0; k < 6; k++) eDpi[k] = Math.Max(100, Math.Min(12000, eDpi[k]));
            RefreshEditor();
        }

        void RefreshEditor()
        {
            MouseConfig c = mouse.Config;
            bool on = mouse.Connected && c != null;
            for (int k = 0; k < 6; k++)
            {
                bool used = on && k < eCount;
                stageChip[k].Enabled = used; stageChip[k].Selected = used && k == eIndex;
                stageChip[k].Led = on ? T.Led(c.Colors[k]) : T.Dim;
                stageChip[k].Invalidate();
                stageSl[k].Enabled = used; stageSl[k].Value = eDpi[k];
                stageVal[k].Text = on ? eDpi[k].ToString() : "";
                stageVal[k].ForeColor = used ? T.Ink : T.Dim;
            }
            stepCount.Enabled = segRate.Enabled = on;
            if (on) stepCount.Value = eCount;
            segRate.Selected = on ? eRate : -1;
            btnSave.Enabled = btnUndo.Enabled = on && dirty;
            if (!on) SetStatus(lblMouseStatus, "", T.Mute);
            else if (dirty) SetStatus(lblMouseStatus, "Unsaved changes", T.Warn);
        }

        void SaveMouse()
        {
            int[] d = (int[])eDpi.Clone(); int r = eRate, c = eCount, i = eIndex;
            btnSave.Enabled = false;
            SetStatus(lblMouseStatus, "Saving to the mouse...", T.Mute);
            mouse.Run(y => y.WriteConfig(-1, r, c, i, d), res => Post(() =>
            {
                if (res == null) { dirty = false; SetStatus(lblMouseStatus, "Saved in the mouse", T.Good); mouse.Refresh(); }
                else { SetStatus(lblMouseStatus, res, T.Bad); btnSave.Enabled = true; }
            }));
        }

        static void SetStatus(Label2 l, string s, Color c) { l.Text = s; l.ForeColor = c; }

        // ------------------------------------------------------------ lighting page
        void BuildLightPage()
        {
            Panel p = pages[1];
            p.Controls.AddRange(new Control[] { lblFxBig, lblFxSub, hdrFx, lblFxHint, colorRow, lblLightStatus });
            lblFxBig.TextAlign = lblFxSub.TextAlign = ContentAlignment.MiddleCenter;
            lblFxHint.TextAlign = ContentAlignment.MiddleRight;
            for (int i = 0; i < 8; i++)
            {
                int n = i;
                fxBtn[i] = new FlatButton { Text = FxName(i), AlignLeft = true, Prefix = (i + 1).ToString("00") };
                fxBtn[i].MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) Rename(n); else if (e.Button == MouseButtons.Left) SetEffect(n); };
                p.Controls.Add(fxBtn[i]);
            }
            colorRow.Controls.Add(hdrColor);
            for (int i = 0; i < 11; i++)
            {
                int n = i;
                sw[i] = new Swatch { Plus = i == 10, Color = i < 10 ? Palette[i] : Color.Empty };
                sw[i].Click += delegate
                {
                    if (n < 10) { SetColor(Palette[n]); return; }
                    using (var d = new ColorDialog { FullOpen = true, Color = mouse.Config != null ? mouse.Config.Colors[mouse.Config.Index] : Color.Red })
                        if (d.ShowDialog(this) == DialogResult.OK) SetColor(d.Color);
                };
                colorRow.Controls.Add(sw[i]);
            }
        }

        void LayoutLight(Panel p)
        {
            int x, y, w, h, L, rx, R;
            Cols(p, out x, out y, out w, out h, out L, out rx, out R);
            LayoutArt(arts[1], lblFxBig, lblFxSub, null, x, y, L, h);
            Place(hdrFx, rx, y, T.S(200), T.S(36));
            Place(lblFxHint, rx + R - T.S(260), y, T.S(260), T.S(36));
            int gap = T.S(8), colW = (R - gap) / 2, bh = Clamp((h - T.S(300)) / 4, T.S(42), T.S(56));
            for (int i = 0; i < 8; i++)
                Place(fxBtn[i], rx + (i % 2) * (colW + gap), y + T.S(50) + (i / 2) * (bh + gap), colW, bh);
            int cy = y + T.S(50) + 4 * (bh + gap) + T.S(20);
            Place(colorRow, rx, cy, R, T.S(110));
            Place(hdrColor, 0, T.S(16), R, T.S(30));
            int step = Clamp((R + T.S(8)) / 11, T.S(34), T.S(48));
            for (int i = 0; i < 11; i++) Place(sw[i], i * step - T.S(2), T.S(58), T.S(34), T.S(34));
            Place(lblLightStatus, rx, cy + T.S(116), R, T.S(40));
        }

        string FxName(int i) { string n = Settings.Get("fx." + i, "").Trim(); return n.Length > 0 ? n : FxDefault[i]; }

        void Rename(int i)
        {
            using (var f = new Form { Text = "Rename effect " + (i + 1), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, BackColor = T.Bg, ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(T.S(340), T.S(120)) })
            {
                f.HandleCreated += delegate { Native.DarkTitle(f.Handle); };
                var tb = new TextBox { Text = FxName(i), MaxLength = 16, BackColor = T.Panel, ForeColor = T.Ink, BorderStyle = BorderStyle.FixedSingle, Font = T.F(11f) };
                Place(tb, T.S(18), T.S(20), T.S(304), T.S(30));
                f.Controls.Add(tb);
                Action save = () => { string v = tb.Text.Trim(); Settings.Set("fx." + i, v == FxDefault[i] ? "" : v); fxBtn[i].Text = FxName(i); fxBtn[i].Invalidate(); RefreshLight(); f.Close(); };
                tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; save(); } };
                var ok = new FlatButton { Text = "Save", Primary = true }; Place(ok, T.S(130), T.S(70), T.S(92), T.S(34)); ok.Click += delegate { save(); };
                var no = new FlatButton { Text = "Cancel" }; Place(no, T.S(230), T.S(70), T.S(92), T.S(34)); no.Click += delegate { f.Close(); };
                f.Controls.Add(ok); f.Controls.Add(no);
                f.ShowDialog(this);
            }
        }

        void SetEffect(int n)
        {
            if (!mouse.Connected) return;
            SetStatus(lblLightStatus, "Sending " + FxName(n) + "...", T.Mute);
            mouse.Run(y => y.SetEffect(n), res => Post(() =>
            {
                SetStatus(lblLightStatus, res == null ? FxName(n) + " is on. Wrong name? Right-click it to rename." : res, res == null ? T.Good : T.Bad);
                mouse.Refresh();
            }));
        }

        void SetColor(Color c)
        {
            if (mouse.Config == null) return;
            int stage = mouse.Config.Index;
            SetStatus(lblLightStatus, "Saving colour...", T.Mute);
            mouse.Run(y => y.SetStageColor(stage, c), res => Post(() =>
            {
                SetStatus(lblLightStatus, res == null ? "Saved for DPI stage " + (stage + 1) + "." : res, res == null ? T.Good : T.Warn);
                mouse.Refresh();
            }));
        }

        void RefreshLight()
        {
            MouseConfig c = mouse.Config;
            for (int i = 0; i < 8; i++) { fxBtn[i].Enabled = c != null; fxBtn[i].Selected = c != null && c.Light == i; fxBtn[i].Invalidate(); }
            Color cur = c != null ? Color.FromArgb(c.Colors[c.Index].R, c.Colors[c.Index].G, c.Colors[c.Index].B) : Color.Empty;
            for (int i = 0; i < 11; i++)
            {
                sw[i].Enabled = c != null;
                sw[i].Selected = c != null && i < 10 && Palette[i].ToArgb() == cur.ToArgb();
                sw[i].Invalidate();
            }
            hdrColor.Text = c == null ? "Colour" : "Colour of DPI stage " + (c.Index + 1);
            const string off = "Connect your mouse to change its lights.", on = "Pick an effect to send it to the mouse. The colour applies to the DPI stage you're on.";
            if (c == null) SetStatus(lblLightStatus, off, T.Mute);
            else if (lblLightStatus.Text == off || lblLightStatus.Text == "") SetStatus(lblLightStatus, on, T.Mute);
            lblFxBig.Text = c == null ? "--" : c.Light < 8 ? FxName(c.Light) : "Effect " + (c.Light + 1);
            lblFxSub.Text = c == null ? "Not connected" : "Effect " + (c.Light + 1) + " · stored in the mouse";
            RefreshArt();
        }

        void RefreshArt()
        {
            MouseConfig c = mouse.Config;
            Color led = c != null ? T.Led(c.Colors[c.Index]) : T.Dim;
            bool lit = c != null;
            MouseArt.Fx fx = MouseArt.Fx.Static;
            if (c != null && c.Light < 8) lit = !EffectFor(c.Light, out fx);
            foreach (MouseArt a in arts) { a.Led = led; a.LedOn = lit; a.Effect = fx; a.Invalidate(); }
            // the whole app takes the colour of the mouse's light
            if (T.SetAccent(lit ? led : Color.Black)) { top.Invalidate(true); foreach (Panel p in pages) p.Invalidate(true); }
            bool anim = lit && fx != MouseArt.Fx.Static;
            if (anim && !animTimer.Enabled) { animClock.Restart(); animTimer.Start(); }
            else if (!anim && animTimer.Enabled) animTimer.Stop();
        }

        // What the drawing should play for an effect: from the name you gave it if it says,
        // otherwise from the effect's number. Returns true when the effect is "Off".
        bool EffectFor(int i, out MouseArt.Fx fx)
        {
            string n = FxName(i).ToLowerInvariant();
            fx = MouseArt.Fx.Static;
            if (n.Contains("off") || n.Contains("dark")) return true;
            if (n.Contains("wave") || n.Contains("rainbow") || n.Contains("spectrum") || n.Contains("flow")) fx = MouseArt.Fx.Wave;
            else if (n.Contains("neon")) fx = MouseArt.Fx.Neon;
            else if (n.Contains("cycle") || n.Contains("cycling")) fx = MouseArt.Fx.Cycle;
            else if (n.Contains("yoyo") || n.Contains("yo-yo") || n.Contains("bounce")) fx = MouseArt.Fx.YoYo;
            else if (n.Contains("flash") || n.Contains("blink")) fx = MouseArt.Fx.Flash;
            else if (n.Contains("breath") || n.Contains("pulse") || n.Contains("fade")) fx = MouseArt.Fx.Breathing;
            else if (n.Contains("static") || n.Contains("solid") || n.Contains("steady")) fx = MouseArt.Fx.Static;
            else
            {
                MouseArt.Fx[] byNumber = { MouseArt.Fx.Wave, MouseArt.Fx.Neon, MouseArt.Fx.Cycle, MouseArt.Fx.YoYo, MouseArt.Fx.Flash, MouseArt.Fx.Breathing, MouseArt.Fx.Static, MouseArt.Fx.Static };
                if (i == 6 && FxName(i) == FxDefault[6]) return true;
                fx = byNumber[i];
            }
            return false;
        }

        // ------------------------------------------------------------ buttons page
        void BuildButtonsPage()
        {
            Panel p = pages[2];
            p.Controls.AddRange(new Control[] { lblBtnBig, lblBtnSub, hdrProfile, segProfile, lblTip, confirmRow, gameRow });
            gameRow.Controls.AddRange(new Control[] { tGame, gameBox });
            tGame.Toggled += delegate { Remap.SetGameOnly(tGame.Checked); UpdateGameHint(); };
            gameBox.DropDown += delegate { FillGames(); };
            gameBox.SelectedIndexChanged += delegate { if (!loading && gameBox.SelectedItem is GameItem) { Remap.SetGame(((GameItem)gameBox.SelectedItem).Exe); UpdateGameHint(); } };
            Remap.GameInFrontChanged += on => Post(UpdateGameHint);
            Remap.SniperChanged += down => Post(() => Sniper(down));
            FillGames();
            lblBtnBig.TextAlign = lblBtnSub.TextAlign = ContentAlignment.MiddleCenter;
            lblTip.Text = "Over X3 Control's own window, left and right click always work normally, so you can change them back.";
            segProfile.Picked += i => { CancelConfirm(true); Remap.SetProfile(i); LoadButtons(); RefreshTray(); };
            for (int b = 0; b < Remap.Count; b++)
            {
                int n = b;
                btnRow[b] = new Row();
                btnName[b] = new Label2(BtnNames[b], T.D(13f, 2), T.Ink);
                btnSub[b] = new Label2(BtnSubs[b], T.F(8.5f), T.Mute);
                actBox[b] = new DarkCombo();
                actBox[b].Items.AddRange(Remap.Actions);
                actBox[b].SelectedIndexChanged += delegate { if (!loading) SaveButton(n); };
                keyBox[b] = new KeyBox();
                keyBox[b].Captured += delegate { SaveButton(n); };
                btnRow[b].Controls.AddRange(new Control[] { btnName[b], btnSub[b], actBox[b], keyBox[b] });
                foreach (Control c in new Control[] { btnRow[b], btnName[b], btnSub[b], actBox[b], keyBox[b] })
                {
                    c.MouseEnter += delegate { arts[2].Highlight = n; arts[2].Invalidate(); };
                    c.MouseLeave += delegate { arts[2].Highlight = 9; arts[2].Invalidate(); };
                }
                p.Controls.Add(btnRow[b]);
            }
            confirmRow.Controls.AddRange(new Control[] { lblConfirm, btnKeep, btnRevert });
            confirmRow.Visible = false;
            btnKeep.Click += delegate { CancelConfirm(false); };
            btnRevert.Click += delegate { CancelConfirm(true); };
            confirmTimer.Tick += delegate
            {
                if (--pendingLeft <= 0) CancelConfirm(true);
                else lblConfirm.Text = ConfirmText();
            };
            LoadButtons();
        }

        string ConfirmText()
        {
            return BtnNames[pendingBtn] + " click now does \"" + ((ActionDef)actBox[pendingBtn].SelectedItem).Label + "\". Keep it? Undoing in " + pendingLeft + " s.";
        }

        void StartConfirm(int b, Mapping prev)
        {
            if (pendingBtn >= 0 && pendingBtn != b) CancelConfirm(false);
            if (pendingBtn != b) pendingPrev = prev;
            pendingBtn = b; pendingLeft = 15;
            lblConfirm.Text = ConfirmText();
            confirmRow.Visible = true; lblTip.Visible = false;
            confirmTimer.Stop(); confirmTimer.Start();
        }

        void CancelConfirm(bool revert)
        {
            if (pendingBtn < 0) return;
            confirmTimer.Stop();
            int b = pendingBtn;
            pendingBtn = -1;
            if (revert && pendingPrev != null) { Remap.Set(b, pendingPrev); LoadButtons(); }
            pendingPrev = null;
            confirmRow.Visible = false; lblTip.Visible = true;
        }

        void LayoutButtons(Panel p)
        {
            int x, y, w, h, L, rx, R;
            Cols(p, out x, out y, out w, out h, out L, out rx, out R);
            LayoutArt(arts[2], lblBtnBig, lblBtnSub, null, x, y, L, h);
            lblBtnSub.Height = T.S(44);
            Place(hdrProfile, rx, y, T.S(200), T.S(36));
            Place(segProfile, rx, y + T.S(46), R, T.S(40));
            int gy = y + T.S(96), gh = T.S(62);
            int comboW = Clamp(R * 30 / 100, T.S(150), T.S(240));
            Place(gameRow, rx, gy, R, gh);
            Place(tGame, 0, 0, R - comboW - T.S(16), gh);
            Place(gameBox, R - comboW, (gh - T.S(30)) / 2, comboW, T.S(30));
            int ry = gy + gh, tipH = T.S(48);
            int rowH = Clamp((y + h - ry - tipH) / Order.Length, T.S(50), T.S(96));
            int nameW = Clamp(R * 30 / 100, T.S(120), T.S(220)), gap = T.S(10);
            int restW = R - nameW;
            comboW = restW * 52 / 100;
            for (int k = 0; k < Order.Length; k++)
            {
                int b = Order[k];
                Place(btnRow[b], rx, ry + k * rowH, R, rowH);
                Place(btnName[b], 0, rowH / 2 - T.S(23), nameW, T.S(26));
                Place(btnSub[b], 0, rowH / 2 + T.S(3), nameW, T.S(20));
                Place(actBox[b], nameW, (rowH - T.S(30)) / 2, comboW - gap, T.S(30));
                Place(keyBox[b], nameW + comboW, (rowH - T.S(34)) / 2, restW - comboW, T.S(34));
            }
            int ty = ry + Order.Length * rowH + T.S(6);
            Place(lblTip, rx, ty, R, tipH);
            Place(confirmRow, rx, ty, R, tipH);
            Place(lblConfirm, 0, 0, R - T.S(210), tipH);
            Place(btnRevert, R - T.S(200), (tipH - T.S(34)) / 2, T.S(84), T.S(34));
            Place(btnKeep, R - T.S(108), (tipH - T.S(34)) / 2, T.S(108), T.S(34));
        }

        void LoadButtons()
        {
            loading = true;
            segProfile.Selected = Remap.Active;
            for (int b = 0; b < Remap.Count; b++)
            {
                Mapping m = Remap.Get(b);
                actBox[b].SelectedItem = Remap.Actions.FirstOrDefault(a => a.Id == m.Action) ?? Remap.Actions[0];
                keyBox[b].Value = m.Key;
                keyBox[b].Visible = m.Action == "key";
                keyBox[b].Invalidate();
            }
            lblBtnBig.Text = Remap.ProfileNames[Remap.Active] + " profile";
            tGame.Checked = Remap.GameOnly;
            SelectGame();
            loading = false;
            UpdateGameHint();
        }

        static string GameLabel(string exe)
        {
            return string.Equals(exe, Remap.DefaultGame, StringComparison.OrdinalIgnoreCase) ? "Fortnite" : exe;
        }

        // Fortnite first, then every app that has a window open right now.
        void FillGames()
        {
            bool was = loading; loading = true;
            gameBox.Items.Clear();
            gameBox.Items.Add(new GameItem { Exe = Remap.DefaultGame, Label = "Fortnite" });
            var names = new System.Collections.Generic.SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.Equals(Remap.Game, Remap.DefaultGame, StringComparison.OrdinalIgnoreCase)) names.Add(Remap.Game);
            try
            {
                string me = Process.GetCurrentProcess().ProcessName;
                foreach (Process pr in Process.GetProcesses())
                {
                    try
                    {
                        if (pr.MainWindowHandle != IntPtr.Zero && pr.MainWindowTitle.Length > 0 && pr.ProcessName != me &&
                            !string.Equals(pr.ProcessName, Remap.DefaultGame, StringComparison.OrdinalIgnoreCase) && pr.ProcessName != "explorer")
                            names.Add(pr.ProcessName);
                    }
                    catch { }
                    finally { pr.Dispose(); }
                }
            }
            catch { }
            foreach (string n in names) gameBox.Items.Add(new GameItem { Exe = n, Label = n });
            SelectGame();
            loading = was;
        }

        void SelectGame()
        {
            foreach (object o in gameBox.Items)
                if (string.Equals(((GameItem)o).Exe, Remap.Game, StringComparison.OrdinalIgnoreCase)) { gameBox.SelectedItem = o; return; }
        }

        void UpdateGameHint()
        {
            string g = GameLabel(Remap.Game);
            tGame.Hint = !tGame.Checked ? "This profile's remaps work in every app" :
                Remap.GameInFront ? "On now - " + g + " is in front" : "Only when " + g + " is in front";
            tGame.Invalidate();
            gameBox.Enabled = tGame.Checked;
        }

        // Sniper: drop the mouse's own DPI to its lowest stage while the button is held (works in every game).
        void Sniper(bool down)
        {
            MouseConfig c = mouse.Config;
            if (!mouse.Connected || c == null) return;
            if (down)
            {
                int low = 0;
                for (int k = 1; k < c.Count; k++) if (c.Dpis[k] < c.Dpis[low]) low = k;
                if (sniperRestore < 0) sniperRestore = c.Index;
                if (low != c.Index) mouse.Run(y => y.WriteConfig(-1, -1, -1, low, null), null);
            }
            else if (sniperRestore >= 0)
            {
                int back = sniperRestore;
                sniperRestore = -1;
                mouse.Run(y => y.WriteConfig(-1, -1, -1, back, null), r => mouse.Refresh());
            }
        }

        void SaveButton(int b)
        {
            var a = (ActionDef)actBox[b].SelectedItem;
            Mapping prev = Remap.Get(b);
            var m = new Mapping { Action = a.Id, Key = a.Id == "key" ? keyBox[b].Value : Keys.None };
            Remap.Set(b, m);
            keyBox[b].Visible = a.Id == "key";
            if (a.Id == "key" && m.Key == Keys.None) keyBox[b].Focus();
            if (b == Remap.Left || b == Remap.Right)
            {
                if (m.IsDefault) { if (pendingBtn == b) CancelConfirm(false); }
                else StartConfirm(b, prev);
            }
        }

        // ------------------------------------------------------------ settings page
        void BuildSettingsPage()
        {
            Panel p = pages[3];
            p.Controls.AddRange(new Control[] { hdrGeneral, hdrUpdates, hdrAbout });
            for (int i = 0; i < 6; i++) { setRow[i] = new Row(); p.Controls.Add(setRow[i]); }
            setRow[0].Controls.Add(tStartup); setRow[1].Controls.Add(tTray); setRow[2].Controls.Add(tLowBatt);
            setRow[3].Controls.Add(tAuto);
            setRow[4].Controls.AddRange(new Control[] { lblUpdStatus, btnNotes, btnCheck });
            setRow[5].Controls.AddRange(new Control[] { lblAbout, btnLog });

            tStartup.Checked = Startup.Enabled;
            tStartup.Toggled += delegate { Startup.Enabled = tStartup.Checked; };
            tTray.Checked = Settings.Get("closeToTray", true);
            tTray.Toggled += delegate { Settings.Set("closeToTray", tTray.Checked); };
            tLowBatt.Checked = Settings.Get("lowBatteryWarn", true);
            tLowBatt.Toggled += delegate { Settings.Set("lowBatteryWarn", tLowBatt.Checked); CheckLowBattery(); };
            tAuto.Checked = Settings.Get("autoUpdate", true);
            tAuto.Toggled += delegate { Settings.Set("autoUpdate", tAuto.Checked); };
            SetStatus(lblUpdStatus, "You're on version " + Updater.CurrentText + ".", T.Mute);
            btnNotes.Click += delegate { Open("https://github.com/" + Updater.Repo + "/releases"); };
            btnCheck.Click += delegate { if (btnUpd.Visible) InstallUpdate(); else CheckUpdate(true); };
            btnLog.Click += delegate { Open(Path.GetDirectoryName(Log.FilePath)); };
        }

        void LayoutSettings(Panel p)
        {
            int pad = T.S(36), w = Math.Min(p.Width - 2 * pad, T.S(780)), x = (p.Width - w) / 2, y = T.S(22);
            int rh = Clamp((p.Height - T.S(170)) / 6, T.S(56), T.S(66)), hh = T.S(40);
            Action<Label2> head = l => { Place(l, x, y, w, hh); y += hh; };
            Action<int> row = i => { Place(setRow[i], x, y, w, rh); y += rh; };
            head(hdrGeneral); row(0); row(1); row(2);
            y += T.S(10); head(hdrUpdates); row(3); row(4);
            y += T.S(10); head(hdrAbout); row(5);
            foreach (Toggle t in new[] { tStartup, tTray, tLowBatt, tAuto }) Place(t, 0, 0, w, rh);
            Place(lblUpdStatus, 0, 0, w - T.S(300), rh);
            Place(btnNotes, w - T.S(290), (rh - T.S(34)) / 2, T.S(116), T.S(34));
            Place(btnCheck, w - T.S(164), (rh - T.S(34)) / 2, T.S(164), T.S(34));
            Place(lblAbout, 0, 0, w - T.S(170), rh);
            Place(btnLog, w - T.S(148), (rh - T.S(34)) / 2, T.S(148), T.S(34));
        }

        static void Open(string target) { try { Process.Start(target); } catch { } }

        // ------------------------------------------------------------ updates
        void CheckUpdate(bool manual)
        {
            if (checking) return;
            checking = true;
            bool download = manual || tAuto.Checked;
            if (manual) SetStatus(lblUpdStatus, "Checking GitHub...", T.Mute);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Updater.Result r = Updater.Check(download);
                Post(() =>
                {
                    checking = false;
                    if (r.Error != null) { if (manual) SetStatus(lblUpdStatus, r.Error, T.Warn); else updTimer.Interval = 30 * 60 * 1000; return; }
                    if (r.Downloaded)
                    {
                        SetStatus(lblUpdStatus, "Version " + r.Latest.ToString(3) + " is ready.", T.Good);
                        if (!Visible && !manual) { ApplyUpdate(true); return; }
                        ShowUpdateButton("Restart to update");
                        if (manual || tAuto.Checked) StartAutoRestart();
                    }
                    else if (r.Latest != null && r.Latest > Updater.Current)
                    {
                        SetStatus(lblUpdStatus, "Version " + r.Latest.ToString(3) + " is available.", T.Ink);
                        ShowUpdateButton("Install " + r.Latest.ToString(3));
                    }
                    else SetStatus(lblUpdStatus, "You're up to date (" + Updater.CurrentText + ").", manual ? T.Good : T.Mute);
                });
            });
        }

        void ShowUpdateButton(string text)
        {
            btnUpd.Text = text; btnUpd.Visible = true; btnUpd.Enabled = true;
            btnCheck.Text = text; btnCheck.Primary = true; btnCheck.Enabled = true; btnCheck.Invalidate();
            LayoutTop();
            LayoutPage(3);
        }

        void InstallUpdate()
        {
            if (Updater.Ready != null) { ApplyUpdate(false); return; }
            btnUpd.Enabled = btnCheck.Enabled = false; btnUpd.Text = btnCheck.Text = "Downloading...";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Updater.Result r = Updater.Check(true);
                Post(() =>
                {
                    if (r.Downloaded) ApplyUpdate(false);
                    else { ShowUpdateButton("Try update again"); SetStatus(lblUpdStatus, r.Error ?? "Couldn't download the update.", T.Warn); }
                });
            });
        }

        // ---- restart by itself once an update is downloaded
        readonly System.Windows.Forms.Timer restartTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        int restartLeft;

        void StartAutoRestart() { restartLeft = 5; restartTimer.Start(); RestartTick(); }

        // Don't pull the window away while you're in the middle of something.
        bool Busy
        {
            // includes: you're using another app (a game) while this window is open behind it
            get { return dirty || pendingBtn >= 0 || ActiveControl is KeyBox || ActiveForm != this || MouseButtons != MouseButtons.None; }
        }

        void RestartTick()
        {
            if (Updater.Ready == null) { restartTimer.Stop(); return; }
            if (!Visible) { restartTimer.Stop(); ApplyUpdate(true); return; }
            if (WindowState == FormWindowState.Minimized) { restartTimer.Stop(); ApplyUpdate(false, true); return; }
            if (Busy)
            {
                restartLeft = Math.Max(restartLeft, 3);
                SetUpdateText(dirty ? "Update waits for Save" : ActiveForm != this ? "Restarts when you're back" : "Update ready");
                return;
            }
            if (restartLeft <= 0) { restartTimer.Stop(); ApplyUpdate(false); return; }
            SetUpdateText("Restarting in " + restartLeft + " s");
            restartLeft--;
        }

        void SetUpdateText(string t)
        {
            if (btnUpd.Text == t) return;
            btnUpd.Text = btnCheck.Text = t;
            btnUpd.Invalidate(); btnCheck.Invalidate();
        }

        void ApplyUpdate(bool hidden, bool minimized = false)
        {
            restartTimer.Stop();
            Remap.StopHook();
            if (Updater.Apply(hidden, (full ? "--full " : "") + (minimized ? "--minimized " : "") + "--page=" + page)) { reallyExit = true; BeginInvoke(new Action(Close)); }
            else { ShowUpdateButton("Update failed"); Remap.Load(); }
        }

        // ------------------------------------------------------------ status
        void OnConnection()
        {
            if (!mouse.Connected) dirty = false;
            LoadEditor(mouse.Config);
            RefreshLight();
            UpdateStatus();
        }

        void OnConfig(MouseConfig c)
        {
            if (!dirty) LoadEditor(c); else RefreshEditor();
            RefreshLight();
            UpdateStatus();
        }

        void CheckLowBattery()
        {
            if (battery < 0) return;
            if (charging || battery > 25) { warnedLow = warnedCritical = false; return; }
            if (!tLowBatt.Checked) return;
            if (battery <= 5 && !warnedCritical) { warnedCritical = warnedLow = true; Warn("Mouse battery at " + battery + "%", "Plug in the cable now - the X3 is about to turn off."); }
            else if (battery <= 15 && !warnedLow) { warnedLow = true; Warn("Mouse battery low: " + battery + "%", "Plug in the cable soon to charge your X3."); }
        }

        void Warn(string title, string text)
        {
            Log.W("Low battery warning: " + battery + "%");
            tray.ShowBalloonTip(6000, title, text, ToolTipIcon.Warning);
        }

        void UpdateStatus()
        {
            // Always take the latest values from the mouse thread: events that fire before the
            // window exists are lost, and the battery only raises an event when it changes.
            battery = mouse.Connected ? mouse.BatteryPercent : -1;
            charging = battery >= 0 && mouse.Charging;
            MouseConfig c = mouse.Config;

            status.On = mouse.Connected;
            status.Text = mouse.Connected ? "X3 · " + (mouse.Cable ? "cable" : "2.4G receiver") : (mouse.Note ?? "Not connected");
            status.Invalidate();

            battTop.Percent = batt.Percent = battery;
            battTop.Charging = batt.Charging = charging;
            bool showTop = mouse.Connected;
            if (battTop.Visible != showTop) { battTop.Visible = showTop; LayoutTop(); }
            batt.Visible = mouse.Connected;
            batt.Sub = battery < 0 ? "Reading battery..." : charging ? (battery >= 100 ? "Fully charged" : "Charging") :
                mouse.Cable ? "On cable" : battery <= 15 ? "Low - charge soon" : "Battery";
            battTop.Invalidate(); batt.Invalidate();

            if (mouse.Connected && c != null)
            {
                lblDpiBig.Text = c.CurrentDpi.ToString();
                lblDpiSub.Text = "DPI  ·  stage " + (c.Index + 1) + " of " + c.Count + "  ·  " + c.RateHz + " Hz";
            }
            else
            {
                lblDpiBig.Text = "--";
                lblDpiSub.Text = mouse.Connected ? "Reading settings..." : "Plug in the cable or receiver, or move the mouse to wake it.";
            }
            lblAbout.Text = "X3 Control " + Updater.CurrentText + (mouse.Connected && mouse.Firmware.Length > 0 ? "   ·   firmware " + mouse.Firmware : "");
            RefreshArt();
            RefreshTray();
        }

        // ------------------------------------------------------------ tray / window
        void BuildTray()
        {
            trayMenu.Renderer = new DarkRenderer();
            trayMenu.Font = T.F(9.5f);
            trayMenu.Opening += delegate { RefreshTray(); };
            tray.Icon = Icon ?? SystemIcons.Application;
            tray.Text = "X3 Control";
            tray.ContextMenuStrip = trayMenu;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowMain(); };
            tray.Visible = true;
            RefreshTray();
        }

        void RefreshTray()
        {
            if (trayMenu.Visible) return;
            trayMenu.Items.Clear();
            trayMenu.Items.Add("Open X3 Control", null, delegate { ShowMain(); }).Font = T.F(9.5f, true);
            if (mouse.Connected && battery >= 0)
                trayMenu.Items.Add(new ToolStripMenuItem("Battery " + battery + "%" + (charging ? " (charging)" : "")) { Enabled = false });
            trayMenu.Items.Add(new ToolStripSeparator());
            MouseConfig c = mouse.Config;
            if (c != null)
            {
                for (int k = 0; k < c.Count; k++)
                {
                    int n = k;
                    var it = new ToolStripMenuItem(c.Dpis[k] + " DPI") { Checked = k == c.Index };
                    it.Click += delegate { mouse.Run(y => y.WriteConfig(-1, -1, -1, n, null), r => mouse.Refresh()); };
                    trayMenu.Items.Add(it);
                }
                trayMenu.Items.Add(new ToolStripSeparator());
            }
            for (int p = 0; p < 3; p++)
            {
                int n = p;
                var it = new ToolStripMenuItem(Remap.ProfileNames[p] + " profile") { Checked = p == Remap.Active };
                it.Click += delegate { Remap.SetProfile(n); LoadButtons(); };
                trayMenu.Items.Add(it);
            }
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Exit", null, delegate { reallyExit = true; Close(); });
            string tip = "X3 Control" + (mouse.Connected && c != null ? " - " + c.CurrentDpi + " DPI" : "") +
                (mouse.Connected && battery >= 0 ? " - battery " + battery + "%" + (charging ? " charging" : "") : "");
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        public void ShowMain()
        {
            startHidden = false;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = full ? FormWindowState.Normal : Settings.Get("win.max", false) ? FormWindowState.Maximized : FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!reallyExit && e.CloseReason == CloseReason.UserClosing && tTray.Checked)
            {
                e.Cancel = true;
                if (full) ToggleFull();
                Hide();
                if (Updater.Ready != null) { ApplyUpdate(true); return; }
                if (!Settings.Get("trayHint", false))
                {
                    Settings.Set("trayHint", true);
                    tray.ShowBalloonTip(4000, "X3 Control is still running", "It's in the tray by the clock. Right-click it to exit.", ToolTipIcon.Info);
                }
                return;
            }
            Settings.Save();
            Remap.StopHook();
            tray.Visible = false;
            mouse.Dispose();
            base.OnFormClosing(e);
        }
    }
}
