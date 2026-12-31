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
            Color fill = solid ? (hover ? Color.White : T.Ink) : hover && Enabled ? T.Hover : Color.Transparent;
            Color border = solid ? fill : AlignLeft ? (hover && Enabled ? T.Hover : Color.Transparent) : T.Line;
            if (Selected && !Enabled) { fill = T.Raised; border = T.Raised; }
            T.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(6), fill, border);
            Color ink = solid ? T.Bg : Enabled ? T.Ink : T.Dim;
            if (AlignLeft)
            {
                int x = T.S(14);
                if (Prefix.Length > 0)
                {
                    T.Text(g, Prefix, T.D(10f), solid ? Color.FromArgb(110, 110, 110) : T.Dim, new Rectangle(x, 0, T.S(22), Height));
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
                if (on) T.Fill(g, r, T.Sf(6), Enabled ? T.Ink : T.Raised, Color.Empty);
                else if (i == hot && Enabled) T.Fill(g, r, T.Sf(6), T.Hover, Color.Empty);
                T.Text(g, Items[i], T.F(9.5f, on), on ? (Enabled ? T.Bg : T.Mute) : Enabled ? (i == hot ? T.Ink : T.Mute) : T.Dim, r, TextFormatFlags.HorizontalCenter);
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
            Color c = Enabled ? T.Ink : T.Dim;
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
            T.Fill(g, new RectangleF(tx, ty, tw, th), th / 2f, on ? T.Ink : T.Raised, on ? T.Ink : T.Line);
            float d = th - T.Sf(8), kx = on ? tx + tw - d - T.Sf(4) : tx + T.Sf(4);
            using (var b = new SolidBrush(on ? T.Bg : T.Mute)) g.FillEllipse(b, kx, ty + T.Sf(4), d, d);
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
            T.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(6), T.Panel, f ? T.Ink : T.Line);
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
            using (var b = new SolidBrush(hot ? T.Ink : T.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
            var r = e.Bounds; r.X += T.S(10); r.Width -= T.S(10);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, r, hot ? T.Bg : T.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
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
                if (on) using (var b = new SolidBrush(T.Ink)) g.FillRectangle(b, r.X + T.S(14), Height - T.S(2), r.Width - T.S(28), T.S(2));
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

    // Top-down drawing of the X3. Its light shows the colour of the active DPI stage.
    class MouseArt : Base
    {
        public Color Led = T.Dim;
        public bool LedOn = true;
        public int Highlight = -1;   // -1 none, 0 wheel, 1 back, 2 forward, 3 all three

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            float s = Math.Min(Width / 112f, Height / 180f);
            if (s <= 0) return;
            float ox = (Width - 112 * s) / 2f + 6 * s, oy = (Height - 180 * s) / 2f + 5 * s;
            Func<float, float, PointF> P = (x, y) => new PointF(ox + x * s, oy + y * s);

            using (var b = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(b, ox + 8 * s, oy + 160 * s, 84 * s, 12 * s);

            var body = new GraphicsPath();
            body.AddBezier(P(50, 2), P(76, 2), P(92, 22), P(94, 62));
            body.AddBezier(P(94, 62), P(97, 110), P(94, 140), P(84, 156));
            body.AddBezier(P(84, 156), P(74, 170), P(26, 170), P(16, 156));
            body.AddBezier(P(16, 156), P(6, 140), P(3, 110), P(6, 62));
            body.AddBezier(P(6, 62), P(8, 22), P(24, 2), P(50, 2));
            body.CloseFigure();
            using (var b = new LinearGradientBrush(new RectangleF(ox, oy, 100 * s, 170 * s), Color.FromArgb(42, 44, 49), Color.FromArgb(24, 25, 28), 90f)) g.FillPath(b, body);
            using (var pen = new Pen(T.Line, Math.Max(1f, 1.2f * s))) g.DrawPath(pen, body);

            var led = new GraphicsPath();
            led.AddBezier(P(24, 146), P(36, 157), P(64, 157), P(76, 146));
            if (LedOn)
            {
                int[] widths = { 16, 10, 6 }; int[] alpha = { 18, 34, 70 };
                for (int i = 0; i < 3; i++) using (var pen = new Pen(Color.FromArgb(alpha[i], Led), widths[i] * s) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(pen, led);
            }
            using (var pen = new Pen(LedOn ? Led : T.Raised, 2.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(pen, led);

            using (var pen = new Pen(Color.FromArgb(12, 13, 15), 1.6f * s))
            {
                g.DrawLine(pen, P(50, 3), P(50, 63));
                g.DrawBezier(pen, P(7, 66), P(30, 58), P(70, 58), P(93, 66));
            }

            Part(g, new RectangleF(ox + 45 * s, oy + 16 * s, 10 * s, 24 * s), 5 * s, Highlight == 0 || Highlight == 3);
            using (var pen = new Pen(Color.FromArgb(70, 0, 0, 0), 1f * s))
                for (int k = 0; k < 4; k++) g.DrawLine(pen, ox + 46.5f * s, oy + (21 + 5 * k) * s, ox + 53.5f * s, oy + (21 + 5 * k) * s);
            T.Fill(g, new RectangleF(ox + 46 * s, oy + 45 * s, 8 * s, 9 * s), 2.5f * s, T.Raised, T.Line);
            Part(g, new RectangleF(ox + 1 * s, oy + 72 * s, 6 * s, 17 * s), 3 * s, Highlight == 2 || Highlight == 3);
            Part(g, new RectangleF(ox + 1 * s, oy + 92 * s, 6 * s, 17 * s), 3 * s, Highlight == 1 || Highlight == 3);
        }

        static void Part(Graphics g, RectangleF r, float rad, bool on) { T.Fill(g, r, rad, on ? T.Ink : T.Raised, on ? T.Ink : T.Line); }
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
            using (var b = new SolidBrush(T.Ink)) g.FillEllipse(b, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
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
