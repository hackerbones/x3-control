using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace X3Control
{
    static class T
    {
        public static float Scale = 1f;
        public static int S(int v) { return (int)Math.Round(v * Scale); }
        public static float Sf(float v) { return v * Scale; }

        public static readonly Color Bg = Color.FromArgb(20, 22, 27), Side = Color.FromArgb(15, 17, 21), Card = Color.FromArgb(28, 31, 38),
            Line = Color.FromArgb(44, 49, 59), Hover = Color.FromArgb(38, 42, 51), Ink = Color.FromArgb(233, 236, 241),
            Mute = Color.FromArgb(141, 150, 165), Acc = Color.FromArgb(255, 90, 54), AccDim = Color.FromArgb(70, 34, 26),
            Ok = Color.FromArgb(76, 211, 138), Warn = Color.FromArgb(245, 185, 66);

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font F(float pt, bool bold = false)
        {
            string k = pt + (bold ? "b" : "");
            Font f;
            if (!fonts.TryGetValue(k, out f)) fonts[k] = f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pt, GraphicsUnit.Point);
            return f;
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

    class Card : Panel
    {
        public string Title = "";
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Bg;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            T.Smooth(g);
            using (var p = T.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(12)))
            using (var b = new SolidBrush(T.Card)) using (var pen = new Pen(T.Line))
            { g.FillPath(b, p); g.DrawPath(pen, p); }
            if (Title.Length > 0) T.Text(g, Title, T.F(10.5f, true), T.Ink, new Rectangle(T.S(18), T.S(12), Width - T.S(36), T.S(24)));
        }
    }

    class FlatButton : Base
    {
        public bool Primary, Selected;
        public FlatButton() { Cursor = Cursors.Hand; Size = new Size(T.S(110), T.S(34)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            T.Smooth(g);
            Color fill = !Enabled ? T.Card : Primary || Selected ? (hover ? ControlPaint.Light(T.Acc, 0.15f) : T.Acc) : hover ? T.Hover : T.Card;
            Color border = Primary || Selected ? fill : T.Line;
            using (var p = T.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(8)))
            using (var b = new SolidBrush(fill)) using (var pen = new Pen(border))
            { g.FillPath(b, p); g.DrawPath(pen, p); }
            Color ink = !Enabled ? T.Mute : Primary || Selected ? Color.White : T.Ink;
            T.Text(g, Text, T.F(9.5f, true), ink, ClientRectangle, TextFormatFlags.HorizontalCenter);
        }
    }

    // Row of options, one selected.
    class Seg : Base
    {
        public string[] Items = new string[0];
        int sel = -1, hot = -1;
        public event Action<int> Picked;
        public Seg() { Cursor = Cursors.Hand; Height = T.S(34); }
        public int Selected { get { return sel; } set { if (sel != value) { sel = value; Invalidate(); } } }

        Rectangle Cell(int i)
        {
            int gap = T.S(6), w = (Width - gap * (Items.Length - 1)) / Math.Max(1, Items.Length);
            return new Rectangle(i * (w + gap), 0, w, Height - 1);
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
            var g = e.Graphics;
            T.Smooth(g);
            for (int i = 0; i < Items.Length; i++)
            {
                Rectangle r = Cell(i);
                bool on = i == sel;
                Color fill = on ? (Enabled ? T.Acc : T.AccDim) : i == hot && Enabled ? T.Hover : T.Card;
                using (var p = T.Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), T.Sf(8)))
                using (var b = new SolidBrush(fill)) using (var pen = new Pen(on ? fill : T.Line))
                { g.FillPath(b, p); g.DrawPath(pen, p); }
                T.Text(g, Items[i], T.F(9.5f, on), on ? Color.White : Enabled ? T.Ink : T.Mute, r, TextFormatFlags.HorizontalCenter);
            }
        }
    }

    class Slider : Base
    {
        public int Min = 0, Max = 100, Step = 1;
        int val;
        bool drag;
        public event Action Changed, Committed;
        public Slider() { Cursor = Cursors.Hand; Height = T.S(26); }
        public int Value { get { return val; } set { int v = Clamp(value); if (v != val) { val = v; Invalidate(); } } }
        int Clamp(int v) { v = Math.Max(Min, Math.Min(Max, v)); return Min + (int)Math.Round((v - Min) / (double)Step) * Step; }
        float Pad { get { return T.Sf(9); } }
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
            var g = e.Graphics;
            T.Smooth(g);
            float cy = Height / 2f, h = T.Sf(4);
            using (var p = T.Round(new RectangleF(Pad, cy - h / 2, Width - 2 * Pad, h), h / 2)) using (var b = new SolidBrush(T.Line)) g.FillPath(b, p);
            float x = X(val);
            Color c = Enabled ? T.Acc : T.Mute;
            using (var p = T.Round(new RectangleF(Pad, cy - h / 2, Math.Max(h, x - Pad), h), h / 2)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
            float r = T.Sf(drag || hover ? 8 : 7);
            using (var b = new SolidBrush(Enabled ? Color.White : T.Mute)) g.FillEllipse(b, x - r, cy - r, 2 * r, 2 * r);
            using (var pen = new Pen(c, T.Sf(2))) g.DrawEllipse(pen, x - r, cy - r, 2 * r, 2 * r);
        }
    }

    class Toggle : Base
    {
        bool on;
        public string Hint = "";
        public event Action Toggled;
        public Toggle() { Cursor = Cursors.Hand; Height = T.S(44); }
        public bool Checked { get { return on; } set { if (on != value) { on = value; Invalidate(); } } }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (!Enabled || e.Button != MouseButtons.Left) return;
            on = !on; Invalidate(); if (Toggled != null) Toggled();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            T.Smooth(g);
            int tw = T.S(38), th = T.S(22), tx = Width - tw - 1, ty = T.S(6);
            using (var p = T.Round(new RectangleF(tx, ty, tw, th), th / 2f)) using (var b = new SolidBrush(on ? T.Acc : T.Line)) g.FillPath(b, p);
            float d = th - T.Sf(6), kx = on ? tx + tw - d - T.Sf(3) : tx + T.Sf(3);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kx, ty + T.Sf(3), d, d);
            T.Text(g, Text, T.F(9.5f), Enabled ? T.Ink : T.Mute, new Rectangle(0, ty - T.S(2), tx - T.S(12), th + T.S(4)));
            if (Hint.Length > 0) T.Text(g, Hint, T.F(8.5f), T.Mute, new Rectangle(0, ty + th, tx - T.S(12), Height - ty - th));
        }
    }

    class Swatch : Base
    {
        public Color Color = Color.Red;
        public bool Selected, Plus;
        public Swatch() { Cursor = Cursors.Hand; Size = new Size(T.S(30), T.S(30)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            T.Smooth(g);
            float pad = T.Sf(Selected ? 1 : 4);
            var r = new RectangleF(pad, pad, Width - 2 * pad - 1, Height - 2 * pad - 1);
            if (Plus)
            {
                using (var pen = new Pen(hover ? T.Ink : T.Mute, T.Sf(1.5f))) { g.DrawEllipse(pen, r); float c = Width / 2f, l = T.Sf(6); g.DrawLine(pen, c - l, c, c + l, c); g.DrawLine(pen, c, c - l, c, c + l); }
                return;
            }
            using (var b = new SolidBrush(Color)) g.FillEllipse(b, r);
            if (Selected || hover) using (var pen = new Pen(Selected ? Color.White : T.Mute, T.Sf(2))) g.DrawEllipse(pen, r);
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
            var g = e.Graphics;
            T.Smooth(g);
            bool f = Focused;
            using (var p = T.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Sf(8)))
            using (var b = new SolidBrush(T.Bg)) using (var pen = new Pen(f ? T.Acc : T.Line, f ? T.Sf(1.5f) : 1))
            { g.FillPath(b, p); g.DrawPath(pen, p); }
            string s = f ? "Press a key..." : Value == Keys.None ? "Click, then press a key" : Remap.KeyName(Value);
            T.Text(g, s, T.F(9.5f, Value != Keys.None && !f), f || Value == Keys.None ? T.Mute : T.Ink, new Rectangle(T.S(12), 0, Width - T.S(24), Height));
        }
    }

    class DarkCombo : ComboBox
    {
        public DarkCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            BackColor = T.Bg; ForeColor = T.Ink;
            Font = T.F(9.5f);
            ItemHeight = T.S(26);
            MaxDropDownItems = 12;
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(hot ? T.Acc : T.Bg)) e.Graphics.FillRectangle(b, e.Bounds);
            var r = e.Bounds; r.X += T.S(8); r.Width -= T.S(8);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, r, hot ? Color.White : T.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    class Label2 : Label
    {
        public Label2(string text, Font f, Color c) { Text = text; Font = f; ForeColor = c; BackColor = Color.Transparent; AutoSize = false; UseMnemonic = false; TextAlign = ContentAlignment.MiddleLeft; }
    }

    // Dark tray menu
    class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? T.Ink : T.Mute; base.OnRenderItemText(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            var r = e.ImageRectangle; float d = T.Sf(8);
            using (var b = new SolidBrush(T.Acc)) g.FillEllipse(b, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
        }
        class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return T.Card; } }
            public override Color MenuItemSelected { get { return T.Hover; } }
            public override Color MenuItemBorder { get { return T.Hover; } }
            public override Color MenuBorder { get { return T.Line; } }
            public override Color ImageMarginGradientBegin { get { return T.Card; } }
            public override Color ImageMarginGradientMiddle { get { return T.Card; } }
            public override Color ImageMarginGradientEnd { get { return T.Card; } }
            public override Color SeparatorDark { get { return T.Line; } }
            public override Color SeparatorLight { get { return T.Card; } }
            public override Color CheckBackground { get { return T.Card; } }
            public override Color CheckSelectedBackground { get { return T.Hover; } }
            public override Color CheckPressedBackground { get { return T.Hover; } }
        }
    }
}

namespace X3Control
{
    // Battery icon with a big percentage and a small line under it.
    class BatteryView : Base
    {
        public int Percent = -1;
        public bool Charging;
        public string Sub = "";

        public static Color LevelColor(int p) { return p < 0 ? T.Mute : p <= 15 ? T.Acc : p <= 30 ? T.Warn : T.Ok; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; T.Smooth(g);
            float bw = T.Sf(34), bh = T.Sf(18), bx = 1, by = (Height - bh) / 2f;
            Color c = LevelColor(Percent);
            using (var pen = new Pen(Percent < 0 ? T.Line : c, T.Sf(1.6f)))
            using (var p = T.Round(new RectangleF(bx, by, bw, bh), T.Sf(4)))
                g.DrawPath(pen, p);
            using (var b = new SolidBrush(Percent < 0 ? T.Line : c))
                g.FillRectangle(b, bx + bw + T.Sf(1), by + bh * 0.3f, T.Sf(2.5f), bh * 0.4f);
            if (Percent >= 0)
            {
                float inner = (bw - T.Sf(5)) * Math.Max(4, Percent) / 100f;
                using (var b = new SolidBrush(c)) using (var p = T.Round(new RectangleF(bx + T.Sf(2.5f), by + T.Sf(2.5f), inner, bh - T.Sf(5)), T.Sf(2)))
                    g.FillPath(b, p);
            }
            if (Charging)
            {
                float cx = bx + bw / 2, cy = by + bh / 2, s = T.Sf(1);
                var bolt = new[] { new PointF(cx + 2 * s, cy - 7 * s), new PointF(cx - 4 * s, cy + 1 * s), new PointF(cx, cy + 1 * s),
                                   new PointF(cx - 2 * s, cy + 7 * s), new PointF(cx + 4 * s, cy - 1 * s), new PointF(cx, cy - 1 * s) };
                using (var b = new SolidBrush(Color.White)) using (var pen = new Pen(T.Bg, T.Sf(1.2f))) { g.DrawPolygon(pen, bolt); g.FillPolygon(b, bolt); }
            }
            int tx = (int)(bx + bw + T.Sf(12));
            string big = Percent >= 0 ? Percent + "%" : "--";
            T.Text(g, big, T.F(15f, true), Percent >= 0 ? T.Ink : T.Mute, new Rectangle(tx, 0, Width - tx, Height / 2 + T.S(4)), TextFormatFlags.Bottom);
            T.Text(g, Sub, T.F(8.5f), T.Mute, new Rectangle(tx, Height / 2 + T.S(4), Width - tx, Height / 2 - T.S(4)), TextFormatFlags.Top);
        }
    }
}
