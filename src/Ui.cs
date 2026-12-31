using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace X3Control
{
    // Graphite and warm white. Selection is an inverted (white) pill; the only colour on screen
    // is functional: the mouse's own LED colour and the battery level.
    static class T
    {
        public static float Scale = 1f;
        public static int S(int v) { return (int)Math.Round(v * Scale); }
        public static float Sf(float v) { return v * Scale; }

        public static readonly Color Bg = Color.FromArgb(15, 16, 18), Panel = Color.FromArgb(22, 23, 26), Raised = Color.FromArgb(30, 32, 36),
            Line = Color.FromArgb(42, 44, 49), Hover = Color.FromArgb(36, 38, 43), Ink = Color.FromArgb(236, 234, 228),
            Mute = Color.FromArgb(138, 141, 148), Dim = Color.FromArgb(84, 87, 93),
            Good = Color.FromArgb(139, 211, 160), Warn = Color.FromArgb(233, 185, 92), Bad = Color.FromArgb(232, 102, 74);

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static HashSet<string> families;
        static bool Has(string fam)
        {
            if (families == null)
            {
                families = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try { using (var c = new InstalledFontCollection()) foreach (FontFamily f in c.Families) families.Add(f.Name); } catch { }
            }
            return families.Contains(fam);
        }

        static Font Get(string key, Func<Font> make) { Font f; if (!fonts.TryGetValue(key, out f)) fonts[key] = f = make(); return f; }

        // Body text: Segoe UI.
        public static Font F(float pt, bool bold = false)
        {
            return Get("f" + pt + bold, () => new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pt, GraphicsUnit.Point));
        }

        // Display text and numbers: Bahnschrift (ships with Windows 10/11), weight 0 light, 1 regular, 2 semibold.
        public static Font D(float pt, int weight = 1)
        {
            return Get("d" + pt + weight, () =>
            {
                string[] names = weight == 0 ? new[] { "Bahnschrift Light", "Bahnschrift" } : weight == 2 ? new[] { "Bahnschrift SemiBold", "Bahnschrift" } : new[] { "Bahnschrift" };
                foreach (string n in names)
                    if (Has(n)) return new Font(n, pt, weight == 2 && n == "Bahnschrift" ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
                return new Font(weight == 2 ? "Segoe UI Semibold" : weight == 0 ? "Segoe UI Light" : "Segoe UI", pt, GraphicsUnit.Point);
            });
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void Text(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags extra = 0)
        {
            TextRenderer.DrawText(g, s, f, r, c, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | extra);
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color fill, Color border)
        {
            using (var p = Round(r, rad))
            {
                if (fill.A > 0) using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (border.A > 0) using (var pen = new Pen(border)) g.DrawPath(pen, p);
            }
        }

        // Accent: the colour of the mouse's light, used for everything that's selected or on.
        public static Color Acc = Color.FromArgb(236, 234, 228), OnAcc = Color.FromArgb(15, 16, 18);

        // Returns true when the accent changed.
        public static bool SetAccent(Color led)
        {
            Color a;
            if (led.R + led.G + led.B < 60) a = Ink;
            else
            {
                // lift pure LED colours a little so they read on the dark background
                float lum = (0.299f * led.R + 0.587f * led.G + 0.114f * led.B) / 255f;
                float mix = lum < 0.35f ? 0.35f : 0.12f;
                a = Color.FromArgb((int)(led.R + (255 - led.R) * mix), (int)(led.G + (255 - led.G) * mix), (int)(led.B + (255 - led.B) * mix));
            }
            if (a.ToArgb() == Acc.ToArgb()) return false;
            Acc = a;
            OnAcc = TextOn(a);
            return true;
        }

        public static Color TextOn(Color c)
        {
            float lum = (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;
            return lum > 0.55f ? Bg : Color.White;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // An LED colour that reads on the dark background (black means "off").
        public static Color Led(Color c) { return c.R + c.G + c.B < 60 ? Dim : Color.FromArgb(c.R, c.G, c.B); }
    }

    class Base : Control
    {
        protected bool hover;
        public Base()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = T.Ink;
            Font = T.F(9.5f);
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    }

    // A panel with an optional hairline on top.
    class Row : Panel
    {
        public bool TopLine = true;
        public Row()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Bg;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (TopLine) using (var pen = new Pen(T.Line)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }

    class FlatButton : Base
    {
        public bool Primary, Selected, AlignLeft;
        public string Prefix = "";
        public FlatButton() { Cursor = Cursors.Hand; Size = new Size(T.S(110), T.S(34)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            bool solid = (Primary || Selected) && Enabled;
            Color fill = solid ? (hover ? T.Mix(T.Acc, Color.White, 0.2f) : T.Acc) : hover && Enabled ? T.Hover : Color.Transparent;
            Color border = solid ? fill : AlignLeft ? (hover && Enabled ? T.Hover : Color.Transparent) : T.Line;
            if (Selected && !Enabled) { fill = T.Raised; border = T.Raised; }
            T.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(6), fill, border);
            Color ink = solid ? T.OnAcc : Enabled ? T.Ink : T.Dim;
            if (AlignLeft)
            {
                int x = T.S(14);
                if (Prefix.Length > 0)
                {
                    T.Text(g, Prefix, T.D(10f), solid ? T.Mix(T.OnAcc, T.Acc, 0.45f) : T.Dim, new Rectangle(x, 0, T.S(22), Height));
                    x += T.S(26);
                }
                T.Text(g, Text, T.F(10f, Selected), ink, new Rectangle(x, 0, Width - x - T.S(8), Height));
            }
            else T.Text(g, Text, T.F(9.5f, true), ink, ClientRectangle, TextFormatFlags.HorizontalCenter);
        }
    }

    // Options in one track; the chosen one is a white pill.
    class Seg : Base
    {
        public string[] Items = new string[0];
        int sel = -1, hot = -1;
        public event Action<int> Picked;
        public Seg() { Cursor = Cursors.Hand; Height = T.S(38); }
        public int Selected { get { return sel; } set { if (sel != value) { sel = value; Invalidate(); } } }

        Rectangle Cell(int i)
        {
            int pad = T.S(3), w = (Width - 2 * pad) / Math.Max(1, Items.Length);
            return new Rectangle(pad + i * w, pad, i == Items.Length - 1 ? Width - 2 * pad - i * w : w, Height - 2 * pad);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < Items.Length; i++) if (Cell(i).Contains(e.Location)) h = i;
            if (h != hot) { hot = h; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (!Enabled || e.Button != MouseButtons.Left) return;
            for (int i = 0; i < Items.Length; i++)
                if (Cell(i).Contains(e.Location)) { sel = i; Invalidate(); if (Picked != null) Picked(i); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            T.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(8), T.Panel, T.Line);
            for (int i = 0; i < Items.Length; i++)
            {
                Rectangle r = Cell(i);
                bool on = i == sel;
                if (on) T.Fill(g, r, T.Sf(6), Enabled ? T.Acc : T.Raised, Color.Empty);
                else if (i == hot && Enabled) T.Fill(g, r, T.Sf(6), T.Hover, Color.Empty);
                T.Text(g, Items[i], T.F(9.5f, on), on ? (Enabled ? T.OnAcc : T.Mute) : Enabled ? (i == hot ? T.Ink : T.Mute) : T.Dim, r, TextFormatFlags.HorizontalCenter);
            }
        }
    }

    class Slider : Base
    {
        public int Min = 0, Max = 100, Step = 1;
        int val;
        bool drag;
        public event Action Changed, Committed;
        public Slider() { Cursor = Cursors.Hand; Height = T.S(28); }
        public int Value { get { return val; } set { int v = Clamp(value); if (v != val) { val = v; Invalidate(); } } }
        int Clamp(int v) { v = Math.Max(Min, Math.Min(Max, v)); return Min + (int)Math.Round((v - Min) / (double)Step) * Step; }
        float Pad { get { return T.Sf(4); } }
        float X(int v) { return Pad + (Width - 2 * Pad) * (v - Min) / (float)Math.Max(1, Max - Min); }
        void SetFrom(int x)
        {
            int v = Clamp(Min + (int)Math.Round((x - Pad) / (Width - 2 * Pad) * (Max - Min)));
            if (v != val) { val = v; Invalidate(); if (Changed != null) Changed(); }
        }
        protected override void OnMouseDown(MouseEventArgs e) { if (Enabled && e.Button == MouseButtons.Left) { drag = true; SetFrom(e.X); } }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) SetFrom(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { if (drag) { drag = false; Invalidate(); if (Committed != null) Committed(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            float cy = Height / 2f, h = T.Sf(2);
            using (var b = new SolidBrush(T.Line)) g.FillRectangle(b, Pad, cy - h / 2, Width - 2 * Pad, h);
            float x = X(val);
            Color c = Enabled ? T.Acc : T.Dim;
            using (var b = new SolidBrush(c)) g.FillRectangle(b, Pad, cy - h / 2, x - Pad, h);
            float tw = T.Sf(drag || hover ? 7 : 6), th = T.Sf(18);
            T.Fill(g, new RectangleF(x - tw / 2, cy - th / 2, tw, th), tw / 2, c, Color.Empty);
        }
    }

    class Toggle : Base
    {
        bool on;
        public string Hint = "";
        public event Action Toggled;
        public Toggle() { Cursor = Cursors.Hand; Height = T.S(60); }
        public bool Checked { get { return on; } set { if (on != value) { on = value; Invalidate(); } } }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (!Enabled || e.Button != MouseButtons.Left) return;
            on = !on; Invalidate(); if (Toggled != null) Toggled();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            int tw = T.S(38), th = T.S(22), tx = Width - tw - 1, ty = (Height - th) / 2;
            T.Fill(g, new RectangleF(tx, ty, tw, th), th / 2f, on ? T.Acc : T.Raised, on ? T.Acc : T.Line);
            float d = th - T.Sf(8), kx = on ? tx + tw - d - T.Sf(4) : tx + T.Sf(4);
            using (var b = new SolidBrush(on ? T.OnAcc : T.Mute)) g.FillEllipse(b, kx, ty + T.Sf(4), d, d);
            int mid = Height / 2;
            T.Text(g, Text, T.F(10f), Enabled ? T.Ink : T.Mute, new Rectangle(0, Hint.Length > 0 ? mid - T.S(21) : 0, tx - T.S(16), Hint.Length > 0 ? T.S(22) : Height));
            if (Hint.Length > 0) T.Text(g, Hint, T.F(8.5f), T.Mute, new Rectangle(0, mid + T.S(1), tx - T.S(16), T.S(20)));
        }
    }

    class Swatch : Base
    {
        public Color Color = Color.Red;
        public bool Selected, Plus;
        public Swatch() { Cursor = Cursors.Hand; Size = new Size(T.S(30), T.S(30)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            float pad = T.Sf(5);
            var r = new RectangleF(pad, pad, Width - 2 * pad - 1, Height - 2 * pad - 1);
            if (Plus)
            {
                using (var pen = new Pen(hover ? T.Ink : T.Mute, T.Sf(1.3f)))
                { g.DrawEllipse(pen, r); float c = Width / 2f, l = T.Sf(5); g.DrawLine(pen, c - l, c, c + l, c); g.DrawLine(pen, c, c - l, c, c + l); }
                return;
            }
            using (var b = new SolidBrush(Enabled ? Color : T.Raised)) g.FillEllipse(b, r);
            if (Selected || hover)
                using (var pen = new Pen(Selected ? T.Ink : T.Mute, T.Sf(1.5f))) g.DrawEllipse(pen, T.Sf(1.5f), T.Sf(1.5f), Width - T.Sf(4), Height - T.Sf(4));
        }
    }

    // Click it, then press a key (with Ctrl/Shift/Alt if you like).
    class KeyBox : Base
    {
        public Keys Value;
        public event Action Captured;
        public KeyBox() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; Height = T.S(34); }
        protected override bool IsInputKey(Keys k) { return true; }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            e.Handled = e.SuppressKeyPress = true;
            Keys k = e.KeyCode;
            if (k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin) return;
            Value = k | (e.Modifiers & (Keys.Control | Keys.Shift | Keys.Alt));
            Invalidate();
            Parent.SelectNextControl(this, true, true, true, true);
            if (Captured != null) Captured();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            bool f = Focused;
            T.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(6), T.Panel, f ? T.Acc : T.Line);
            string s = f ? "Press a key..." : Value == Keys.None ? "Click, then press a key" : Remap.KeyName(Value);
            T.Text(g, s, Value != Keys.None && !f ? T.D(11f) : T.F(9.5f), f || Value == Keys.None ? T.Mute : T.Ink, new Rectangle(T.S(12), 0, Width - T.S(24), Height));
        }
    }

    class DarkCombo : ComboBox
    {
        public DarkCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            BackColor = T.Panel; ForeColor = T.Ink;
            Font = T.F(10f);
            ItemHeight = T.S(28);
            MaxDropDownItems = 12;
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(hot ? T.Acc : T.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
            var r = e.Bounds; r.X += T.S(10); r.Width -= T.S(10);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, r, hot ? T.OnAcc : T.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    class Label2 : Label
    {
        public Label2(string text, Font f, Color c)
        {
            Text = text; Font = f; ForeColor = c; BackColor = Color.Transparent; AutoSize = false; UseMnemonic = false;
            TextAlign = ContentAlignment.MiddleLeft;
        }
    }

    class TabBar : Base
    {
        public string[] Items = new string[0];
        int sel, hot = -1;
        public event Action<int> Picked;
        public TabBar() { Cursor = Cursors.Hand; }
        public int Selected { get { return sel; } set { sel = value; Invalidate(); } }

        Rectangle Cell(int i, Graphics g)
        {
            int x = 0;
            for (int k = 0; k < Items.Length; k++)
            {
                int w = TextRenderer.MeasureText(g, Items[k], T.D(11.5f, 2), Size.Empty, TextFormatFlags.NoPadding).Width + T.S(28);
                if (k == i) return new Rectangle(x, 0, w, Height);
                x += w;
            }
            return Rectangle.Empty;
        }
        // Width the tabs actually need.
        public int ContentWidth
        {
            get
            {
                if (!IsHandleCreated) return T.S(400);
                using (var g = CreateGraphics()) { Rectangle r = Cell(Items.Length - 1, g); return r.Right; }
            }
        }
        int At(Point p) { using (var g = CreateGraphics()) for (int i = 0; i < Items.Length; i++) if (Cell(i, g).Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hot) { hot = h; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { int i = At(e.Location); if (i >= 0) { sel = i; Invalidate(); if (Picked != null) Picked(i); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            for (int i = 0; i < Items.Length; i++)
            {
                Rectangle r = Cell(i, g);
                bool on = i == sel;
                T.Text(g, Items[i], T.D(11.5f, on ? 2 : 1), on || i == hot ? T.Ink : T.Mute, r, TextFormatFlags.HorizontalCenter);
                if (on) using (var b = new SolidBrush(T.Acc)) g.FillRectangle(b, r.X + T.S(14), Height - T.S(3), r.Width - T.S(28), T.S(3));
            }
        }
    }

    // − n +
    class Stepper : Base
    {
        public int Min = 1, Max = 6;
        int val = 1, hot;
        public event Action Changed;
        public Stepper() { Cursor = Cursors.Hand; Size = new Size(T.S(112), T.S(34)); }
        public int Value { get { return val; } set { val = Math.Max(Min, Math.Min(Max, value)); Invalidate(); } }
        protected override void OnMouseMove(MouseEventArgs e) { int h = e.X < Height ? -1 : e.X > Width - Height ? 1 : 0; if (h != hot) { hot = h; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { hot = 0; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (!Enabled) return;
            int d = e.X < Height ? -1 : e.X > Width - Height ? 1 : 0;
            int v = Math.Max(Min, Math.Min(Max, val + d));
            if (v != val) { val = v; Invalidate(); if (Changed != null) Changed(); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            int h = Height;
            for (int s = -1; s <= 1; s += 2)
            {
                var r = new RectangleF(s < 0 ? 0.5f : Width - h + 0.5f, 0.5f, h - 1.5f, h - 1.5f);
                bool can = Enabled && (s < 0 ? val > Min : val < Max);
                T.Fill(g, r, h / 2f, hot == s && can ? T.Hover : Color.Transparent, T.Line);
                using (var pen = new Pen(can ? T.Ink : T.Dim, T.Sf(1.5f)))
                {
                    float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, l = T.Sf(5);
                    g.DrawLine(pen, cx - l, cy, cx + l, cy);
                    if (s > 0) g.DrawLine(pen, cx, cy - l, cx, cy + l);
                }
            }
            T.Text(g, Enabled ? val.ToString() : "-", T.D(13f, 2), Enabled ? T.Ink : T.Dim, new Rectangle(h, 0, Width - 2 * h, h), TextFormatFlags.HorizontalCenter);
        }
    }

    // Full screen toggle: four corner marks pointing out (enter) or in (leave).
    class FullButton : Base
    {
        public bool Full;
        public FullButton() { Cursor = Cursors.Hand; Size = new Size(T.S(36), T.S(36)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            if (hover) T.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(6), T.Hover, Color.Empty);
            float c = Width / 2f, a = T.Sf(7), l = T.Sf(4);
            using (var pen = new Pen(hover ? T.Ink : T.Mute, T.Sf(1.5f)))
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        // corner point, and the direction its two arms go
                        float x = c + sx * (Full ? a - l : a), y = c + sy * (Full ? a - l : a);
                        float dx = Full ? sx * l : -sx * l, dy = Full ? sy * l : -sy * l;
                        g.DrawLine(pen, x, y, x + dx, y);
                        g.DrawLine(pen, x, y, x, y + dy);
                    }
        }
    }

    // Top-down drawing of the T-WOLF X3 as it really looks: a silver perforated shell, two slots in
    // each main button, a centre channel with the wheel, two side buttons on the left, and the LEDs
    // glowing through the holes in the colour of the active DPI stage.
    // Drawn in a 100 x 160 box. Highlight: -1 none, 0 wheel, 1 back, 2 forward, 3 left, 4 right, 9 all.
    class MouseArt : Base
    {
        public Color Led = T.Dim;
        public bool LedOn = true;
        public int Highlight = -1;

        // Which lighting effect to play, and the clock that drives it.
        public enum Fx { Static, Wave, Neon, Cycle, YoYo, Flash, Breathing }
        public Fx Effect = Fx.Static;
        public float Time;
        public bool Animated { get { return LedOn && Effect != Fx.Static; } }

        static Color Hue(float h)
        {
            h = ((h % 360) + 360) % 360;
            float x = 1 - Math.Abs(h / 60 % 2 - 1);
            float r = 0, gg = 0, b = 0;
            if (h < 60) { r = 1; gg = x; } else if (h < 120) { r = x; gg = 1; } else if (h < 180) { gg = 1; b = x; }
            else if (h < 240) { gg = x; b = 1; } else if (h < 300) { r = x; b = 1; } else { r = 1; b = x; }
            return Color.FromArgb((int)(r * 255), (int)(gg * 255), (int)(b * 255));
        }

        static readonly float[] CycleHues = { 0, 30, 60, 120, 180, 240, 290 };

        // Colour and brightness (0..1) of the light at height y (0 top .. 160 bottom) right now.
        void LightAt(float y, out Color c, out float k)
        {
            c = Led; k = 1f;
            float t = Time;
            switch (Effect)
            {
                case Fx.Wave: c = Hue(t * 120 - y * 2.4f); break;
                case Fx.Neon: c = Hue(t * 45 + (float)Math.Sin(t * 0.7) * 40 - y * 0.6f); break;
                case Fx.Cycle:
                    {
                        float step = t / 0.9f; int i = (int)Math.Floor(step);
                        c = Hue(CycleHues[((i % CycleHues.Length) + CycleHues.Length) % CycleHues.Length]);
                        float f = step - i; k = f < 0.15f ? f / 0.15f : f > 0.85f ? (1 - f) / 0.15f : 1f;
                        break;
                    }
                case Fx.YoYo:
                    {
                        float band = 80 + 70 * (float)Math.Sin(t * 2.4);
                        float d = (y - band) / 26f;
                        k = 0.08f + 0.92f * (float)Math.Exp(-d * d);
                        break;
                    }
                case Fx.Flash: { float f = t % 1.3f; k = f < 0.18f ? 1f : 0.04f; break; }
                case Fx.Breathing: { float b = (float)Math.Sin(t * Math.PI / 3); k = 0.06f + 0.94f * b * b; break; }
            }
        }

        float s, ox, oy;
        PointF P(float x, float y) { return new PointF(ox + x * s, oy + y * s); }
        RectangleF R(float x, float y, float w, float h) { return new RectangleF(ox + x * s, oy + y * s, w * s, h * s); }
        GraphicsPath Pill(float x, float y, float w, float h) { return T.Round(R(x, y, w, h), Math.Min(w, h) * s / 2); }
        GraphicsPath Circle(float cx, float cy, float r) { var p = new GraphicsPath(); p.AddEllipse(R(cx - r, cy - r, 2 * r, 2 * r)); return p; }

        GraphicsPath Body()
        {
            var b = new GraphicsPath();
            b.AddBezier(P(50, 0), P(70, 0), P(91, 6), P(93, 30));
            b.AddBezier(P(93, 30), P(95, 58), P(98, 84), P(98, 110));
            b.AddBezier(P(98, 110), P(98, 140), P(82, 159), P(58, 159.5f));
            b.AddBezier(P(58, 159.5f), P(55, 159.5f), P(54, 153), P(50, 153));
            b.AddBezier(P(50, 153), P(46, 153), P(45, 159.5f), P(42, 159.5f));
            b.AddBezier(P(42, 159.5f), P(18, 159), P(2, 140), P(2, 110));
            b.AddBezier(P(2, 110), P(2, 84), P(5, 58), P(7, 30));
            b.AddBezier(P(7, 30), P(9, 6), P(30, 0), P(50, 0));
            b.CloseFigure();
            return b;
        }

        // Everything you can see the inside through.
        GraphicsPath Holes(bool slotsOnly)
        {
            var h = new GraphicsPath();
            Action<GraphicsPath> add = x => h.AddPath(x, false);
            add(Pill(8, 28, 21, 6.5f)); add(Pill(8, 37, 21, 8)); add(Pill(71, 28, 21, 6.5f)); add(Pill(71, 37, 21, 8));
            if (slotsOnly) return h;
            add(Circle(50, 70, 11));
            add(Pill(12, 60, 19, 46)); add(Pill(69, 60, 19, 46));
            add(Pill(38.5f, 86, 23, 48));
            add(Pill(14, 112, 21, 34)); add(Pill(65, 112, 21, 34));
            add(Circle(29, 150, 4.5f)); add(Circle(71, 150, 4.5f));
            return h;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            g.CompositingQuality = CompositingQuality.HighQuality;
            s = Math.Min(Width / 106f, Height / 168f);
            if (s <= 0) return;
            ox = (Width - 100 * s) / 2f; oy = (Height - 162 * s) / 2f;

            // the room lit by the mouse: a wide soft glow behind the drawing, in the effect's colour
            if (LedOn)
            {
                Color ac; float ak;
                LightAt(100, out ac, out ak);
                using (var path = new GraphicsPath())
                {
                    float gw = Math.Min(Width * 1.1f, 190 * s), gh = Math.Min(Height * 1.05f, 220 * s);
                    path.AddEllipse((Width - gw) / 2f, oy + 82 * s - gh / 2f, gw, gh);
                    using (var br = new PathGradientBrush(path) { CenterColor = Color.FromArgb((int)(60 * ak), ac), SurroundColors = new[] { Color.FromArgb(0, ac) } })
                        g.FillPath(br, path);
                }
            }

            // soft shadow, and the LED light spilling onto the desk
            for (int i = 0; i < 4; i++)
                using (var b = new SolidBrush(Color.FromArgb(34, 0, 0, 0))) g.FillEllipse(b, R(10 - i * 2.5f, 148 - i * 0.8f, 80 + i * 5, 12 + i * 1.6f));
            if (LedOn)
            {
                Color fc; float fk;
                LightAt(150, out fc, out fk);
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(R(8, 138, 84, 30));
                    using (var br = new PathGradientBrush(path) { CenterColor = Color.FromArgb((int)(70 * fk), fc), SurroundColors = new[] { Color.FromArgb(0, fc) } })
                        g.FillPath(br, path);
                }
            }

            // side buttons (dark, on the left edge)
            SideButton(g, R(-1.5f, 62, 5, 14), Highlight == 2 || Highlight == 9);
            SideButton(g, R(-1.5f, 80, 5, 14), Highlight == 1 || Highlight == 9);

            using (GraphicsPath body = Body())
            using (GraphicsPath holes = Holes(false))
            {
                // silver shell, lit from the top left
                using (var br = new LinearGradientBrush(R(0, 0, 100, 160), Color.FromArgb(202, 204, 207), Color.FromArgb(120, 123, 128), 65f))
                {
                    var blend = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(214, 216, 219), Color.FromArgb(176, 179, 183), Color.FromArgb(146, 149, 154), Color.FromArgb(118, 121, 126) },
                        Positions = new[] { 0f, 0.35f, 0.7f, 1f }
                    };
                    br.InterpolationColors = blend;
                    g.FillPath(br, body);
                }
                {
                    Region old = g.Clip;
                    g.SetClip(body, CombineMode.Intersect);
                    // brushed-metal sheen down the left of the shell
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(R(8, 0, 40, 150));
                        using (var br = new PathGradientBrush(path) { CenterPoint = P(26, 60), CenterColor = Color.FromArgb(90, 255, 255, 255), SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) } })
                            g.FillPath(br, path);
                    }
                    // the shell curves away at its edges
                    using (var pen = new Pen(Color.FromArgb(55, 20, 22, 26), 7f * s)) g.DrawPath(pen, body);
                    using (var pen = new Pen(Color.FromArgb(40, 20, 22, 26), 3f * s)) g.DrawPath(pen, body);
                    g.Clip = old;
                }

                // the inside, seen through the holes
                using (var dark = new SolidBrush(Color.FromArgb(14, 15, 17))) g.FillPath(dark, holes);
                if (LedOn)
                {
                    Region old = g.Clip;
                    foreach (Hole hole in HoleList())
                    {
                        Color c; float k;
                        LightAt(hole.Y, out c, out k);
                        g.SetClip(hole.Path, CombineMode.Replace);
                        g.IntersectClip(old);
                        // light source sits low in the shell; holes near it glow brighter
                        float near = 1f - Math.Min(1f, Math.Abs(hole.Y - 118) / 110f) * 0.55f;
                        Glow(g, c, hole.X, hole.Y + 4, hole.R * 1.6f, (int)(240 * k * near));
                        hole.Path.Dispose();
                    }
                    g.Clip = old;
                    Color sc; float sk;
                    LightAt(116, out sc, out sk);
                    using (var pen = new Pen(Color.FromArgb((int)(255 * Math.Max(0.15f, sk)), Lighter(sc)), 1.2f * s))
                        for (int i = 0; i < 4; i++) g.DrawLine(pen, P(43.5f + i * 4.3f, 112), P(43.5f + i * 4.3f, 121));
                }
                {
                    // ribs of the inner frame, seen through the big holes
                    Region old = g.Clip;
                    g.SetClip(holes, CombineMode.Intersect);
                    using (var rib = new Pen(Color.FromArgb(70, 0, 0, 0), 0.9f * s))
                    using (var lit = new Pen(Color.FromArgb(28, 255, 255, 255), 0.5f * s))
                        for (float x = 13; x < 90; x += 3.6f)
                        {
                            if (x > 41 && x < 59) continue; // the centre hole shows the LEDs instead
                            g.DrawLine(rib, P(x, 60), P(x - 1.2f, 148));
                            g.DrawLine(lit, P(x + 0.9f, 60), P(x - 0.3f, 148));
                        }
                    // inner shadow along every opening
                    using (var pen = new Pen(Color.FromArgb(140, 0, 0, 0), 2.6f * s)) g.DrawPath(pen, holes);
                    g.Clip = old;
                }
                // light catching the lower lip of each opening
                var keep = g.Save();
                g.TranslateTransform(0, 0.7f * s);
                using (var pen = new Pen(Color.FromArgb(110, 255, 255, 255), 0.7f * s)) g.DrawPath(pen, holes);
                g.Restore(keep);
                using (var pen = new Pen(Color.FromArgb(120, 40, 42, 46), 0.8f * s)) g.DrawPath(pen, holes);

                // main buttons: seams, centre channel, wheel
                using (var seam = new Pen(Color.FromArgb(60, 62, 66), 0.9f * s))
                {
                    g.DrawBezier(seam, P(4, 54), P(14, 56), P(30, 54), P(36.5f, 50));
                    g.DrawBezier(seam, P(63.5f, 50), P(70, 54), P(86, 56), P(96, 54));
                    g.DrawLine(seam, P(36.5f, 1.5f), P(36.5f, 50));
                    g.DrawLine(seam, P(63.5f, 1.5f), P(63.5f, 50));
                }
                using (GraphicsPath strip = T.Round(R(38, 3, 24, 50), 11 * s))
                {
                    using (var br = new LinearGradientBrush(R(38, 3, 24, 50), Color.FromArgb(170, 173, 177), Color.FromArgb(130, 133, 138), 90f)) g.FillPath(br, strip);
                    using (var pen = new Pen(Color.FromArgb(70, 72, 76), 0.8f * s)) g.DrawPath(pen, strip);
                    using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), 0.6f * s)) g.DrawLine(pen, P(39.2f, 10), P(39.2f, 44));
                }
                using (GraphicsPath wheel = T.Round(R(42.5f, 8, 15, 19), 3.5f * s))
                {
                    using (var br = new LinearGradientBrush(R(42.5f, 8, 15, 19), Color.FromArgb(14, 15, 16), Color.FromArgb(14, 15, 16), 90f))
                    {
                        br.InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { Color.FromArgb(12, 12, 13), Color.FromArgb(46, 48, 52), Color.FromArgb(30, 31, 34), Color.FromArgb(10, 10, 11) },
                            Positions = new[] { 0f, 0.38f, 0.62f, 1f }
                        };
                        g.FillPath(br, wheel);
                    }
                    using (var pen = new Pen(Color.FromArgb(62, 64, 68), 0.8f * s))
                    {
                        for (int k = 0; k < 5; k++) { float yy = 10.5f + k * 3.4f; g.DrawLine(pen, P(45f, yy + 2.2f), P(50f, yy)); g.DrawLine(pen, P(50f, yy), P(55f, yy + 2.2f)); }
                    }
                    if (Highlight == 0 || Highlight == 9) Ring(g, wheel);
                }

                // "X3" on the right button
                var st = g.Save();
                g.TranslateTransform(ox + 87 * s, oy + 8 * s);
                g.RotateTransform(90);
                using (var f = new Font(T.D(9f, 2).FontFamily, 8.5f * s, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var br = new SolidBrush(Color.FromArgb(64, 66, 70))) g.DrawString("X3", f, br, 0, 0);
                g.Restore(st);

                if (Highlight == 3 || Highlight == 4)
                {
                    Region old = g.Clip;
                    g.SetClip(body, CombineMode.Intersect);
                    var area = new GraphicsPath();
                    if (Highlight == 3) { area.AddLine(P(0, 0), P(36.5f, 0)); area.AddLine(P(36.5f, 50), P(30, 54)); area.AddBezier(P(30, 54), P(22, 56), P(10, 56), P(0, 54)); }
                    else { area.AddLine(P(63.5f, 0), P(100, 0)); area.AddLine(P(100, 54), P(90, 56)); area.AddBezier(P(90, 56), P(80, 56), P(70, 54), P(63.5f, 50)); }
                    area.CloseFigure();
                    using (var br = new SolidBrush(Color.FromArgb(70, HiColor))) g.FillPath(br, area);
                    using (var pen = new Pen(HiColor, 1.8f * s)) g.DrawPath(pen, area);
                    g.Clip = old;
                }

                using (var pen = new Pen(Color.FromArgb(96, 99, 104), Math.Max(1f, 0.8f * s))) g.DrawPath(pen, body);
            }
        }

        void Glow(Graphics g, Color c, float cx, float cy, float r, int alpha)
        {
            alpha = Math.Max(0, Math.Min(255, alpha));
            if (alpha == 0) return;
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(R(cx - r, cy - r * 1.2f, 2 * r, 2.4f * r));
                using (var br = new PathGradientBrush(path) { CenterColor = Color.FromArgb(alpha, c), SurroundColors = new[] { Color.FromArgb(0, c) } })
                    g.FillPath(br, path);
            }
        }

        class Hole { public GraphicsPath Path; public float X, Y, R; }

        // The same openings as Holes(), one by one, with their centre and size.
        List<Hole> HoleList()
        {
            var l = new List<Hole>();
            Action<float, float, float, float> pill = (x, y, w, h) => l.Add(new Hole { Path = Pill(x, y, w, h), X = x + w / 2, Y = y + h / 2, R = Math.Max(w, h) / 2 });
            Action<float, float, float> circle = (cx, cy, r) => l.Add(new Hole { Path = Circle(cx, cy, r), X = cx, Y = cy, R = r });
            pill(8, 28, 21, 6.5f); pill(8, 37, 21, 8); pill(71, 28, 21, 6.5f); pill(71, 37, 21, 8);
            circle(50, 70, 11);
            pill(12, 60, 19, 46); pill(69, 60, 19, 46);
            pill(38.5f, 86, 23, 48);
            pill(14, 112, 21, 34); pill(65, 112, 21, 34);
            circle(29, 150, 4.5f); circle(71, 150, 4.5f);
            return l;
        }

        // Highlights use the LED colour (white when the LED is off or dark).
        Color HiColor { get { return LedOn && Led.R + Led.G + Led.B > 150 ? Led : Color.White; } }

        static Color Lighter(Color c) { return Color.FromArgb(Math.Min(255, c.R + 120), Math.Min(255, c.G + 120), Math.Min(255, c.B + 120)); }

        void SideButton(Graphics g, RectangleF r, bool on)
        {
            using (var p = T.Round(r, 2 * s))
            {
                if (on) using (var b = new SolidBrush(HiColor)) g.FillPath(b, p);
                else using (var b = new LinearGradientBrush(r, Color.FromArgb(34, 35, 38), Color.FromArgb(78, 80, 85), 0f)) g.FillPath(b, p);
                if (on) Ring(g, p);
            }
        }

        void Ring(Graphics g, GraphicsPath p)
        {
            using (var pen = new Pen(Color.FromArgb(80, HiColor), 4f * s)) g.DrawPath(pen, p);
            using (var pen = new Pen(HiColor, 1.4f * s)) g.DrawPath(pen, p);
        }
    }

    // Battery icon with the level; Compact draws it on one line for the top bar.
    class BatteryView : Base
    {
        public int Percent = -1;
        public bool Charging, Compact;
        public string Sub = "";

        public static Color LevelColor(int p) { return p < 0 ? T.Dim : p <= 15 ? T.Bad : p <= 30 ? T.Warn : T.Good; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            float bw = T.Sf(Compact ? 22 : 30), bh = T.Sf(Compact ? 11 : 15), bx = 1, by = Compact ? (Height - bh) / 2f : T.Sf(7);
            Color c = LevelColor(Percent);
            using (var p = T.Round(new RectangleF(bx, by, bw, bh), T.Sf(3))) using (var pen = new Pen(Percent < 0 ? T.Dim : T.Mute, T.Sf(1.2f))) g.DrawPath(pen, p);
            using (var b = new SolidBrush(Percent < 0 ? T.Dim : T.Mute)) g.FillRectangle(b, bx + bw + T.Sf(1), by + bh * 0.3f, T.Sf(2), bh * 0.4f);
            if (Percent >= 0)
            {
                float inner = (bw - T.Sf(4)) * Math.Max(6, Percent) / 100f;
                using (var b = new SolidBrush(c)) using (var p = T.Round(new RectangleF(bx + T.Sf(2), by + T.Sf(2), inner, bh - T.Sf(4)), T.Sf(1.5f))) g.FillPath(b, p);
            }
            if (Charging)
            {
                float cx = bx + bw / 2, cy = by + bh / 2, k = T.Sf(Compact ? 0.75f : 1f);
                var bolt = new[] { new PointF(cx + 2 * k, cy - 7 * k), new PointF(cx - 4 * k, cy + 1 * k), new PointF(cx, cy + 1 * k),
                                   new PointF(cx - 2 * k, cy + 7 * k), new PointF(cx + 4 * k, cy - 1 * k), new PointF(cx, cy - 1 * k) };
                using (var b = new SolidBrush(T.Ink)) using (var pen = new Pen(T.Bg, T.Sf(1.2f))) { g.DrawPolygon(pen, bolt); g.FillPolygon(b, bolt); }
            }
            int tx = (int)(bx + bw + T.Sf(Compact ? 8 : 12));
            string big = Percent >= 0 ? Percent + "%" : "--";
            if (Compact) { T.Text(g, big, T.D(11f, 1), Percent >= 0 ? T.Ink : T.Dim, new Rectangle(tx, 0, Width - tx, Height)); return; }
            T.Text(g, big, T.D(20f, 2), Percent >= 0 ? T.Ink : T.Dim, new Rectangle(tx, 0, Width - tx, T.S(30)));
            T.Text(g, Sub, T.F(8.5f), T.Mute, new Rectangle(tx, T.S(30), Width - tx, T.S(18)));
        }
    }

    // Dark tray menu
    class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? T.Ink : T.Mute; base.OnRenderItemText(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            var r = e.ImageRectangle; float d = T.Sf(7);
            using (var b = new SolidBrush(T.Acc)) g.FillEllipse(b, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
        }
        class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return T.Panel; } }
            public override Color MenuItemSelected { get { return T.Hover; } }
            public override Color MenuItemBorder { get { return T.Hover; } }
            public override Color MenuBorder { get { return T.Line; } }
            public override Color ImageMarginGradientBegin { get { return T.Panel; } }
            public override Color ImageMarginGradientMiddle { get { return T.Panel; } }
            public override Color ImageMarginGradientEnd { get { return T.Panel; } }
            public override Color SeparatorDark { get { return T.Line; } }
            public override Color SeparatorLight { get { return T.Panel; } }
            public override Color CheckBackground { get { return T.Panel; } }
            public override Color CheckSelectedBackground { get { return T.Hover; } }
            public override Color CheckPressedBackground { get { return T.Hover; } }
        }
    }
}
