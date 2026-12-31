using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace X3Control
{
    class NavItem : Base
    {
        public bool Selected;
        public NavItem(string text) { Text = text; Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            if (Selected || hover)
                using (var p = T.Round(new RectangleF(0, 0, Width - 1, Height - 1), T.Sf(8))) using (var b = new SolidBrush(Selected ? T.Card : T.Hover)) g.FillPath(b, p);
            if (Selected) using (var b = new SolidBrush(T.Acc)) g.FillRectangle(b, 0, T.S(9), T.S(3), Height - T.S(18));
            T.Text(g, Text, T.F(10f, Selected), Selected ? T.Ink : T.Mute, new Rectangle(T.S(16), 0, Width - T.S(20), Height));
        }
    }

    class MainForm : Form
    {
        static readonly string[] FxDefault = { "Wave", "Neon", "Color cycle", "YoYo", "Single flash", "Breathing", "Off", "Effect 8" };
        static readonly Color[] Palette =
        {
            Color.FromArgb(255, 0, 0), Color.FromArgb(255, 90, 0), Color.FromArgb(255, 200, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(0, 255, 200),
            Color.FromArgb(0, 120, 255), Color.FromArgb(0, 0, 255), Color.FromArgb(160, 0, 255), Color.FromArgb(255, 0, 160), Color.FromArgb(255, 255, 255)
        };

        readonly MouseService mouse = new MouseService();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        readonly Panel side = new Panel(), content = new Panel();
        readonly NavItem[] nav = new NavItem[4];
        readonly Panel[] pages = new Panel[4];
        bool startHidden, reallyExit, loading;

        // sidebar status
        readonly Label2 lblConn = new Label2("", T.F(9.5f, true), T.Ink), lblConn2 = new Label2("", T.F(8.5f), T.Mute);
        readonly Base dot = new Base();
        readonly Panel updBox = new Panel();
        readonly Label2 lblUpd = new Label2("", T.F(8.5f), T.Ink);
        readonly FlatButton btnUpd = new FlatButton { Text = "Restart", Primary = true };

        // mouse page
        readonly FlatButton[] stageBtn = new FlatButton[6];
        readonly Slider[] stageSl = new Slider[6];
        readonly Label2[] stageVal = new Label2[6];
        readonly Seg segCount = new Seg { Items = new[] { "1", "2", "3", "4", "5", "6" } };
        readonly Seg segRate = new Seg { Items = new[] { "125 Hz", "250 Hz", "500 Hz", "1000 Hz" } };
        readonly FlatButton btnSave = new FlatButton { Text = "Save to mouse", Primary = true }, btnUndo = new FlatButton { Text = "Undo" };
        readonly Label2 lblMouseStatus = new Label2("", T.F(9f), T.Mute), lblMouseSub = new Label2("", T.F(9.5f), T.Mute);
        int[] eDpi = new int[6];
        int eCount, eIndex, eRate;
        bool dirty;

        // lighting page
        readonly FlatButton[] fxBtn = new FlatButton[8];
        readonly Swatch[] sw = new Swatch[11];
        readonly Card colorCard = new Card();
        readonly Label2 lblLightStatus = new Label2("", T.F(9f), T.Mute);

        // buttons page
        readonly Seg segProfile = new Seg { Items = Remap.ProfileNames };
        readonly DarkCombo[] actBox = new DarkCombo[3];
        readonly KeyBox[] keyBox = new KeyBox[3];

        // settings page
        readonly Toggle tStartup = new Toggle { Text = "Start with Windows", Hint = "Starts quietly in the tray so your remaps work straight away." };
        readonly Toggle tTray = new Toggle { Text = "Keep running in the tray when I close the window", Hint = "Minimize always sends it to the taskbar." };
        readonly Toggle tAuto = new Toggle { Text = "Install updates automatically", Hint = "Checks GitHub every few hours. Updates install when the window is closed." };
        readonly Label2 lblUpdStatus = new Label2("", T.F(9f), T.Mute), lblAbout = new Label2("", T.F(9f), T.Mute);
        readonly System.Windows.Forms.Timer updTimer = new System.Windows.Forms.Timer();
        bool checking;

        public MainForm(bool hidden)
        {
            startHidden = hidden;
            using (var g = CreateGraphics()) T.Scale = g.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            Text = "X3 Control";
            BackColor = T.Bg; ForeColor = T.Ink; Font = T.F(9.5f);
            ClientSize = new Size(T.S(780), T.S(548));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            DoubleBuffered = true;

            BuildSide();
            BuildMousePage();
            BuildLightPage();
            BuildButtonsPage();
            BuildSettingsPage();
            BuildTray();
            ShowPage(Math.Max(0, Math.Min(3, Settings.Get("page", 0))));

            mouse.ConnectionChanged += c => Post(OnConnection);
            mouse.ConfigChanged += c => Post(() => OnConfig(c));
            mouse.BatteryChanged += (p, ch) => Post(() => { battery = p; charging = ch; UpdateStatus(); CheckLowBattery(); });
            OnConnection();

            updTimer.Interval = 8000;
            updTimer.Tick += delegate { updTimer.Interval = 6 * 3600 * 1000; CheckUpdate(false); };
            updTimer.Start();
        }

        int battery = -1; bool charging, warnedLow, warnedCritical;
        readonly BatteryView batt = new BatteryView(), battSide = new BatteryView();
        readonly Toggle tLowBatt = new Toggle { Text = "Warn me when the battery is low", Hint = "Shows a notification at 15% and again at 5%." };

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

        void Post(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { } }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !IsHandleCreated) { CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            Native.DarkTitle(Handle);
            base.OnHandleCreated(e);
            BeginInvoke(new Action(OnConnection)); // catch up on anything the mouse thread reported before the window existed
        }

        static T2 Add<T2>(Control parent, T2 c, int x, int y, int w, int h) where T2 : Control
        {
            c.Bounds = new Rectangle(T.S(x), T.S(y), T.S(w), T.S(h));
            parent.Controls.Add(c);
            return c;
        }

        // ------------------------------------------------------------ sidebar
        void BuildSide()
        {
            side.Bounds = new Rectangle(0, 0, T.S(184), ClientSize.Height);
            side.BackColor = T.Side;
            side.Paint += (s, e) =>
            {
                var g = e.Graphics; T.Smooth(g);
                float x = T.Sf(22), y = T.Sf(24), w = T.Sf(18), h = T.Sf(26);
                using (var b = new SolidBrush(Color.FromArgb(70, 76, 90))) using (var p = T.Round(new RectangleF(x, y, w, h), w / 2)) g.FillPath(b, p);
                using (var b = new SolidBrush(T.Acc)) g.FillRectangle(b, x + w / 2 - T.Sf(1.5f), y + T.Sf(4), T.Sf(3), T.Sf(7));
                T.Text(g, "X3 Control", T.F(12f, true), T.Ink, new Rectangle(T.S(50), T.S(22), T.S(130), T.S(30)));
                using (var pen = new Pen(T.Line)) g.DrawLine(pen, side.Width - 1, 0, side.Width - 1, side.Height);
            };
            Controls.Add(side);
            string[] names = { "Mouse", "Lighting", "Buttons", "Settings" };
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                nav[i] = Add(side, new NavItem(names[i]), 12, 76 + i * 42, 160, 38);
                nav[i].Click += delegate { ShowPage(n); };
            }
            dot.Paint += (s, e) => { T.Smooth(e.Graphics); using (var b = new SolidBrush(mouse.Connected ? T.Ok : T.Mute)) e.Graphics.FillEllipse(b, 1, 1, dot.Width - 3, dot.Height - 3); };
            Add(side, battSide, 20, 420, 156, 40);
            Add(side, dot, 20, 474, 10, 10);
            Add(side, lblConn, 36, 466, 140, 24);
            Add(side, lblConn2, 20, 490, 156, 40);

            updBox.BackColor = T.Side;
            updBox.Visible = false;
            Add(side, updBox, 12, 326, 160, 82);
            updBox.Paint += (s, e) =>
            {
                T.Smooth(e.Graphics);
                using (var p = T.Round(new RectangleF(0.5f, 0.5f, updBox.Width - 1.5f, updBox.Height - 1.5f), T.Sf(10))) using (var b = new SolidBrush(T.Card)) using (var pen = new Pen(T.Acc))
                { e.Graphics.FillPath(b, p); e.Graphics.DrawPath(pen, p); }
            };
            Add(updBox, lblUpd, 12, 8, 140, 34);
            Add(updBox, btnUpd, 12, 44, 136, 30);
            btnUpd.Click += delegate { InstallUpdate(); };
        }

        void ShowPage(int i)
        {
            for (int k = 0; k < 4; k++) { nav[k].Selected = k == i; nav[k].Invalidate(); if (pages[k] != null) pages[k].Visible = k == i; }
            Settings.Set("page", i);
        }

        Panel NewPage(int i, string title, Label2 sub)
        {
            var p = new Panel { Bounds = new Rectangle(T.S(184), 0, ClientSize.Width - T.S(184), ClientSize.Height), BackColor = T.Bg, Visible = false };
            Controls.Add(p);
            Add(p, new Label2(title, T.F(16f, true), T.Ink), 24, 18, 400, 34);
            if (sub != null) Add(p, sub, 24, 52, i == 0 ? 380 : 548, 22);
            pages[i] = p;
            return p;
        }

        // ------------------------------------------------------------ mouse page
        void BuildMousePage()
        {
            Panel p = NewPage(0, "Mouse", lblMouseSub);
            Add(p, batt, 412, 20, 160, 52);
            var card = Add(p, new Card { Title = "DPI stages" }, 24, 84, 548, 300);
            Add(card, new Label2("Click a number to make that stage active", T.F(8.5f), T.Mute), 260, 14, 270, 22).TextAlign = ContentAlignment.MiddleRight;
            for (int k = 0; k < 6; k++)
            {
                int n = k;
                stageBtn[k] = Add(card, new FlatButton { Text = (k + 1).ToString() }, 18, 46 + k * 34, 30, 28);
                stageBtn[k].Click += delegate { if (n < eCount) { eIndex = n; MarkDirty(); } };
                stageSl[k] = Add(card, new Slider { Min = 100, Max = 12000, Step = 50 }, 58, 47 + k * 34, 370, 26);
                stageSl[k].Changed += delegate { eDpi[n] = stageSl[n].Value; stageVal[n].Text = eDpi[n] + " DPI"; MarkDirty(); };
                stageVal[k] = Add(card, new Label2("", T.F(9.5f, true), T.Ink), 438, 46 + k * 34, 92, 28);
                stageVal[k].TextAlign = ContentAlignment.MiddleRight;
            }
            Add(card, new Label2("Stages in use", T.F(9f), T.Mute), 18, 254, 110, 30);
            Add(card, segCount, 130, 254, 300, 30);
            segCount.Picked += i => { eCount = i + 1; if (eIndex >= eCount) eIndex = eCount - 1; MarkDirty(); };

            var card2 = Add(p, new Card { Title = "Polling rate" }, 24, 394, 548, 86);
            Add(card2, segRate, 18, 42, 412, 30);
            Add(card2, new Label2("1000 Hz is best for games", T.F(8.5f), T.Mute), 380, 14, 150, 22).TextAlign = ContentAlignment.MiddleRight;
            segRate.Picked += i => { eRate = i; MarkDirty(); };

            Add(p, lblMouseStatus, 24, 496, 300, 34);
            Add(p, btnUndo, 334, 496, 90, 34).Click += delegate { dirty = false; LoadEditor(mouse.Config); };
            Add(p, btnSave, 432, 496, 140, 34).Click += delegate { SaveMouse(); };
        }

        void MarkDirty() { dirty = true; RefreshEditor(); }

        void LoadEditor(MouseConfig c)
        {
            if (c == null) { RefreshEditor(); return; }
            eDpi = (int[])c.Dpis.Clone(); eCount = c.Count; eIndex = c.Index; eRate = c.Rate;
            for (int k = 0; k < 6; k++) if (eDpi[k] < 100 || eDpi[k] > 12000) eDpi[k] = Math.Max(100, Math.Min(12000, eDpi[k]));
            RefreshEditor();
        }

        void RefreshEditor()
        {
            bool on = mouse.Connected && mouse.Config != null;
            for (int k = 0; k < 6; k++)
            {
                bool used = on && k < eCount;
                stageBtn[k].Enabled = used; stageBtn[k].Selected = used && k == eIndex; stageBtn[k].Invalidate();
                stageSl[k].Enabled = used; stageSl[k].Value = eDpi[k];
                stageVal[k].Text = on ? eDpi[k] + " DPI" : "";
                stageVal[k].ForeColor = used ? (k == eIndex ? T.Acc : T.Ink) : T.Mute;
            }
            segCount.Enabled = segRate.Enabled = on;
            segCount.Selected = on ? eCount - 1 : -1;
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
                if (res == null) { dirty = false; SetStatus(lblMouseStatus, "Saved in the mouse", T.Ok); mouse.Refresh(); }
                else { SetStatus(lblMouseStatus, res, T.Acc); btnSave.Enabled = true; }
            }));
        }

        static void SetStatus(Label2 l, string s, Color c) { l.Text = s; l.ForeColor = c; }

        // ------------------------------------------------------------ lighting page
        void BuildLightPage()
        {
            Panel p = NewPage(1, "Lighting", new Label2("Effects are saved inside the mouse, so they stay with no app running.", T.F(9.5f), T.Mute));
            var card = Add(p, new Card { Title = "Effect" }, 24, 84, 548, 146);
            Add(card, new Label2("Right-click to rename", T.F(8.5f), T.Mute), 330, 14, 200, 22).TextAlign = ContentAlignment.MiddleRight;
            for (int i = 0; i < 8; i++)
            {
                int n = i;
                fxBtn[i] = Add(card, new FlatButton { Text = FxName(i) }, 18 + (i % 4) * 128, 46 + (i / 4) * 44, 120, 36);
                fxBtn[i].MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) Rename(n); else if (e.Button == MouseButtons.Left) SetEffect(n); };
            }
            Add(p, colorCard, 24, 240, 548, 110);
            colorCard.Title = "Colour";
            for (int i = 0; i < 11; i++)
            {
                int n = i;
                sw[i] = Add(colorCard, new Swatch { Plus = i == 10, Color = i < 10 ? Palette[i] : Color.Empty }, 18 + i * 40, 50, 32, 32);
                sw[i].Click += delegate
                {
                    if (n < 10) { SetColor(Palette[n]); return; }
                    using (var d = new ColorDialog { FullOpen = true, Color = mouse.Config != null ? mouse.Config.Colors[mouse.Config.Index] : Color.Red })
                        if (d.ShowDialog(this) == DialogResult.OK) SetColor(d.Color);
                };
            }
            Add(p, lblLightStatus, 24, 362, 548, 40);
        }

        string FxName(int i) { string n = Settings.Get("fx." + i, "").Trim(); return n.Length > 0 ? n : FxDefault[i]; }

        void Rename(int i)
        {
            using (var f = new Form { Text = "Rename effect " + (i + 1), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, BackColor = T.Bg, ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(T.S(320), T.S(112)) })
            {
                f.HandleCreated += delegate { Native.DarkTitle(f.Handle); };
                var tb = Add(f, new TextBox { Text = FxName(i), MaxLength = 16, BackColor = T.Card, ForeColor = T.Ink, BorderStyle = BorderStyle.FixedSingle, Font = T.F(10f) }, 16, 18, 288, 30);
                Action save = () => { string v = tb.Text.Trim(); Settings.Set("fx." + i, v == FxDefault[i] ? "" : v); fxBtn[i].Text = FxName(i); fxBtn[i].Invalidate(); f.Close(); };
                tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; save(); } };
                Add(f, new FlatButton { Text = "Save", Primary = true }, 116, 64, 90, 32).Click += delegate { save(); };
                Add(f, new FlatButton { Text = "Cancel" }, 214, 64, 90, 32).Click += delegate { f.Close(); };
                f.ShowDialog(this);
            }
        }

        void SetEffect(int n)
        {
            if (!mouse.Connected) return;
            SetStatus(lblLightStatus, "Sending " + FxName(n) + "...", T.Mute);
            mouse.Run(y => y.SetEffect(n), res => Post(() =>
            {
                SetStatus(lblLightStatus, res == null ? FxName(n) + " is on. Wrong name? Right-click the button to rename it." : res, res == null ? T.Ok : T.Acc);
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
                SetStatus(lblLightStatus, res == null ? "Saved for DPI stage " + (stage + 1) + "." : res, res == null ? T.Ok : T.Warn);
                mouse.Refresh();
            }));
        }

        void RefreshLight()
        {
            MouseConfig c = mouse.Config;
            for (int i = 0; i < 8; i++) { fxBtn[i].Enabled = c != null; fxBtn[i].Selected = c != null && c.Light == i; fxBtn[i].Invalidate(); }
            for (int i = 0; i < 11; i++)
            {
                sw[i].Enabled = c != null;
                sw[i].Selected = c != null && i < 10 && Palette[i].ToArgb() == Color.FromArgb(c.Colors[c.Index].R, c.Colors[c.Index].G, c.Colors[c.Index].B).ToArgb();
                sw[i].Invalidate();
            }
            colorCard.Title = c == null ? "Colour" : "Colour of DPI stage " + (c.Index + 1);
            colorCard.Invalidate();
            const string off = "Connect your mouse to change its lights.", on = "Tap an effect to send it to the mouse. The colour applies to the DPI stage you're on.";
            if (c == null) SetStatus(lblLightStatus, off, T.Mute);
            else if (lblLightStatus.Text == off || lblLightStatus.Text == "") SetStatus(lblLightStatus, on, T.Mute);
        }

        // ------------------------------------------------------------ buttons page
        void BuildButtonsPage()
        {
            Panel p = NewPage(2, "Buttons", new Label2("Remaps work while X3 Control runs in the tray. Left, right and DPI keep their jobs.", T.F(9.5f), T.Mute));
            Add(p, new Label2("Profile", T.F(9f), T.Mute), 24, 88, 70, 34);
            Add(p, segProfile, 94, 88, 330, 34);
            segProfile.Picked += i => { Remap.SetProfile(i); LoadButtons(); RefreshTray(); };
            var card = Add(p, new Card(), 24, 136, 548, 214);
            for (int b = 0; b < 3; b++)
            {
                int n = b, y = 22 + b * 64;
                Add(card, new Label2(Remap.Buttons[b], T.F(10f, true), T.Ink), 18, y, 170, 34);
                actBox[b] = Add(card, new DarkCombo(), 192, y + 3, 168, 30);
                actBox[b].Items.AddRange(Remap.Actions);
                actBox[b].SelectedIndexChanged += delegate { if (!loading) SaveButton(n); };
                keyBox[b] = Add(card, new KeyBox(), 372, y, 158, 34);
                keyBox[b].Captured += delegate { SaveButton(n); };
            }
            Add(p, new Label2("Tip: for Fortnite, binding the side buttons in Fortnite's own keybinds is the most reliable.", T.F(9f), T.Mute), 24, 362, 548, 40);
            LoadButtons();
        }

        void LoadButtons()
        {
            loading = true;
            segProfile.Selected = Remap.Active;
            for (int b = 0; b < 3; b++)
            {
                Mapping m = Remap.Get(b);
                actBox[b].SelectedItem = Remap.Actions.First(a => a.Id == m.Action || (a.Id == "default" && !Remap.Actions.Any(x => x.Id == m.Action)));
                keyBox[b].Value = m.Key;
                keyBox[b].Visible = m.Action == "key";
                keyBox[b].Invalidate();
            }
            loading = false;
        }

        void SaveButton(int b)
        {
            var a = (ActionDef)actBox[b].SelectedItem;
            var m = new Mapping { Action = a.Id, Key = a.Id == "key" ? keyBox[b].Value : Keys.None };
            Remap.Set(b, m);
            keyBox[b].Visible = a.Id == "key";
            if (a.Id == "key" && m.Key == Keys.None) keyBox[b].Focus();
        }

        // ------------------------------------------------------------ settings page
        void BuildSettingsPage()
        {
            Panel p = NewPage(3, "Settings", null);
            var app = Add(p, new Card { Title = "App" }, 24, 66, 548, 198);
            tLowBatt.Checked = Settings.Get("lowBatteryWarn", true);
            tLowBatt.Toggled += delegate { Settings.Set("lowBatteryWarn", tLowBatt.Checked); CheckLowBattery(); };
            Add(app, tStartup, 18, 42, 512, 48);
            Add(app, tTray, 18, 92, 512, 48);
            Add(app, tLowBatt, 18, 142, 512, 48);
            tStartup.Checked = Startup.Enabled;
            tStartup.Toggled += delegate { Startup.Enabled = tStartup.Checked; };
            tTray.Checked = Settings.Get("closeToTray", true);
            tTray.Toggled += delegate { Settings.Set("closeToTray", tTray.Checked); };

            var upd = Add(p, new Card { Title = "Updates" }, 24, 274, 548, 146);
            Add(upd, tAuto, 18, 42, 512, 48);
            tAuto.Checked = Settings.Get("autoUpdate", true);
            tAuto.Toggled += delegate { Settings.Set("autoUpdate", tAuto.Checked); };
            Add(upd, lblUpdStatus, 18, 98, 280, 34);
            SetStatus(lblUpdStatus, "You're on version " + Updater.CurrentText + ".", T.Mute);
            Add(upd, new FlatButton { Text = "Release notes" }, 300, 98, 110, 32).Click += delegate { Open("https://github.com/" + Updater.Repo + "/releases"); };
            Add(upd, new FlatButton { Text = "Check now" }, 420, 98, 110, 32).Click += delegate { CheckUpdate(true); };

            var about = Add(p, new Card { Title = "About" }, 24, 430, 548, 100);
            Add(about, lblAbout, 18, 38, 340, 50);
            Add(about, new FlatButton { Text = "Open log folder" }, 390, 46, 140, 32).Click += delegate { Open(Path.GetDirectoryName(Log.FilePath)); };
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
                        SetStatus(lblUpdStatus, "Version " + r.Latest.ToString(3) + " is ready.", T.Ok);
                        if (!Visible && !manual) { ApplyUpdate(true); return; }
                        lblUpd.Text = "Update " + r.Latest.ToString(3) + " ready";
                        btnUpd.Text = "Restart now";
                        updBox.Visible = true;
                    }
                    else if (r.Latest != null && r.Latest > Updater.Current)
                    {
                        SetStatus(lblUpdStatus, "Version " + r.Latest.ToString(3) + " is available.", T.Ink);
                        lblUpd.Text = "Update " + r.Latest.ToString(3) + " available";
                        btnUpd.Text = "Install";
                        updBox.Visible = true;
                    }
                    else SetStatus(lblUpdStatus, "You're up to date (" + Updater.CurrentText + ").", manual ? T.Ok : T.Mute);
                });
            });
        }

        void InstallUpdate()
        {
            if (Updater.Ready != null) { ApplyUpdate(false); return; }
            btnUpd.Enabled = false; lblUpd.Text = "Downloading...";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Updater.Result r = Updater.Check(true);
                Post(() =>
                {
                    btnUpd.Enabled = true;
                    if (r.Downloaded) ApplyUpdate(false);
                    else { lblUpd.Text = r.Error ?? "Couldn't download"; SetStatus(lblUpdStatus, r.Error ?? "", T.Warn); }
                });
            });
        }

        void ApplyUpdate(bool hidden)
        {
            Remap.StopHook();
            if (Updater.Apply(hidden)) { reallyExit = true; BeginInvoke(new Action(Close)); }
            else { lblUpd.Text = "Update failed - see log"; Remap.Load(); }
        }

        // ------------------------------------------------------------ status
        void OnConnection()
        {
            if (!mouse.Connected) { dirty = false; battery = -1; charging = false; }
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

        void UpdateStatus()
        {
            // Always take the latest values from the mouse thread: events that fire before the
            // window exists are lost, and the battery only raises an event when it changes.
            battery = mouse.Connected ? mouse.BatteryPercent : -1;
            charging = battery >= 0 && mouse.Charging;
            MouseConfig c = mouse.Config;
            dot.Invalidate();
            if (mouse.Connected)
            {
                lblConn.Text = "X3 connected";
                lblConn2.Text = (mouse.Cable ? "Cable" : "2.4G receiver") + (c != null ? "\n" + c.CurrentDpi + " DPI · " + c.RateHz + " Hz" : "");
                lblMouseSub.Text = c != null ? "Stage " + (c.Index + 1) + " of " + c.Count + " · " + c.CurrentDpi + " DPI · " + c.RateHz + " Hz" : "Reading settings...";
            }
            else
            {
                lblConn.Text = "Not connected";
                lblConn2.Text = mouse.Note ?? "";
                lblMouseSub.Text = "Plug in the cable or receiver. If it's wireless, move the mouse to wake it.";
            }
            batt.Percent = battSide.Percent = mouse.Connected ? battery : -1;
            batt.Charging = battSide.Charging = mouse.Connected && battery >= 0 && charging;
            string state = !mouse.Connected ? "Not connected" : battery < 0 ? "Reading battery..." :
                charging ? (battery >= 100 ? "Fully charged" : "Charging") : mouse.Cable ? "On cable" : battery <= 15 ? "Low - charge soon" : "On battery";
            batt.Sub = battSide.Sub = state;
            battSide.Visible = mouse.Connected;
            batt.Invalidate(); battSide.Invalidate();
            lblAbout.Text = "X3 Control " + Updater.CurrentText + "\n" + (mouse.Connected && mouse.Firmware.Length > 0 ? "Mouse firmware: " + mouse.Firmware : "T-WOLF X3 · YJX chip");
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
            string tip = "X3 Control" + (mouse.Connected && c != null ? " - " + c.CurrentDpi + " DPI" : "") + (mouse.Connected && battery >= 0 ? " - battery " + battery + "%" + (charging ? " charging" : "") : "");
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        public void ShowMain()
        {
            startHidden = false;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!reallyExit && e.CloseReason == CloseReason.UserClosing && tTray.Checked)
            {
                e.Cancel = true;
                Hide();
                if (Updater.Ready != null) { ApplyUpdate(true); return; }
                if (!Settings.Get("trayHint", false))
                {
                    Settings.Set("trayHint", true);
                    tray.ShowBalloonTip(4000, "X3 Control is still running", "It's in the tray by the clock. Right-click it to exit.", ToolTipIcon.Info);
                }
                return;
            }
            Remap.StopHook();
            tray.Visible = false;
            mouse.Dispose();
            base.OnFormClosing(e);
        }
    }
}
