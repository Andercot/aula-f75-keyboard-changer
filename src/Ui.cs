// Custom dark-theme controls and the keyboard view.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AulaF75
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(16, 16, 22);
        public static readonly Color Card = Color.FromArgb(26, 26, 34);
        public static readonly Color Raised = Color.FromArgb(40, 40, 52);
        public static readonly Color RaisedHover = Color.FromArgb(56, 56, 72);
        public static readonly Color Border = Color.FromArgb(46, 46, 60);
        public static readonly Color Text = Color.FromArgb(236, 236, 246);
        public static readonly Color Dim = Color.FromArgb(140, 140, 162);
        public static readonly Color Accent = Color.FromArgb(124, 92, 255);
        public static readonly Color AccentHover = Color.FromArgb(146, 120, 255);
        public static readonly Color Bound = Color.FromArgb(255, 138, 48);
        public static readonly Color Good = Color.FromArgb(62, 214, 140);
        public static readonly Color Bad = Color.FromArgb(255, 96, 96);

        public static readonly Font F8 = new Font("Segoe UI", 8f);
        public static readonly Font F9 = new Font("Segoe UI", 9f);
        public static readonly Font F9B = new Font("Segoe UI Semibold", 9f);
        public static readonly Font F10B = new Font("Segoe UI Semibold", 10.5f);
        public static readonly Font Title = new Font("Segoe UI Semibold", 15f);
        public static readonly Font Key = new Font("Segoe UI Semibold", 9f);
        public static readonly Font KeySub = new Font("Segoe UI", 7f);

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static int Lum(Color c) { return (c.R * 299 + c.G * 587 + c.B * 114) / 1000; }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);

        public static void DarkTitle(IntPtr h)
        {
            try { int one = 1; if (DwmSetWindowAttribute(h, 20, ref one, 4) != 0) DwmSetWindowAttribute(h, 19, ref one, 4); } catch { }
        }

        public static void DarkScroll(IntPtr h)
        {
            try { SetWindowTheme(h, "DarkMode_Explorer", null); } catch { }
        }

        // The app icon (icon.ico, embedded at build time), at the requested size.
        public static Icon AppIcon(Size size)
        {
            try
            {
                using (System.IO.Stream st = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("AulaF75.icon"))
                    if (st != null) return new Icon(st, size);
            }
            catch { }
            return MakeIcon();
        }

        public static Icon MakeIcon()
        {
            Bitmap b = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF r = new RectangleF(1, 5, 30, 22);
                using (GraphicsPath p = Round(r, 6))
                using (LinearGradientBrush br = new LinearGradientBrush(r, Accent, Color.FromArgb(0, 200, 255), 0f))
                    g.FillPath(br, p);
                Color[] dots = { Color.White, Color.FromArgb(220, 255, 255, 255), Color.FromArgb(190, 255, 255, 255) };
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < 4; i++)
                        using (SolidBrush sb = new SolidBrush(dots[(i + row) % 3]))
                            g.FillRectangle(sb, 5 + i * 6, 10 + row * 6, 4, 4);
                using (SolidBrush sb = new SolidBrush(Color.White)) g.FillRectangle(sb, 9, 22, 14, 2);
            }
            return Icon.FromHandle(b.GetHicon());
        }
    }

    static class Hsv
    {
        public static Color ToRgb(float h, float s, float v)
        {
            h = ((h % 360) + 360) % 360;
            float c = v * s, x = c * (1 - Math.Abs((h / 60f) % 2 - 1)), m = v - c;
            float r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            return Color.FromArgb((int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255), (int)Math.Round((b + m) * 255));
        }

        public static void FromRgb(Color c, out float h, out float s, out float v)
        {
            float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max; s = max == 0 ? 0 : d / max;
            if (d == 0) h = 0;
            else if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }
    }

    abstract class DarkControl : Control
    {
        protected DarkControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            ForeColor = Theme.Text;
            Font = Theme.F9;
        }

        protected Graphics Begin(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            return g;
        }
    }

    class FlatButton : DarkControl
    {
        public Color Swatch = Color.Empty;
        public bool Primary;
        public float Radius = 8;
        bool toggled, hover;

        public FlatButton() { Cursor = Cursors.Hand; Size = new Size(100, 30); }

        public bool Toggled { get { return toggled; } set { toggled = value; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Begin(e);
            RectangleF r = new RectangleF(1, 1, Width - 2.5f, Height - 2.5f);
            Color fill, text = Theme.Text;
            if (Swatch != Color.Empty) fill = Swatch;
            else if (!Enabled) { fill = Theme.Card; text = Color.FromArgb(80, 80, 96); }
            else if (toggled || Primary) fill = hover ? Theme.AccentHover : Theme.Accent;
            else fill = hover ? Theme.RaisedHover : Theme.Raised;
            using (GraphicsPath p = Theme.Round(r, Radius))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                if (Swatch != Color.Empty)
                {
                    using (Pen pen = new Pen(toggled ? Color.White : hover ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(70, 255, 255, 255), toggled ? 2.5f : 1f))
                        g.DrawPath(pen, p);
                    text = Theme.Lum(fill) > 150 ? Color.Black : Color.White;
                }
                else if (!Enabled)
                    using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
            if (!string.IsNullOrEmpty(Text))
                TextRenderer.DrawText(g, Text, Font, new Rectangle(4, 0, Width - 8, Height), text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    class ToggleSwitch : DarkControl
    {
        bool on;
        public event EventHandler CheckedChanged;
        public ToggleSwitch() { Cursor = Cursors.Hand; Size = new Size(240, 24); }

        public bool Checked
        {
            get { return on; }
            set { if (on != value) { on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); } }
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Begin(e);
            RectangleF track = new RectangleF(1, (Height - 20) / 2f, 36, 20);
            using (GraphicsPath p = Theme.Round(track, 10))
            using (SolidBrush b = new SolidBrush(on ? Theme.Accent : Theme.Raised))
                g.FillPath(b, p);
            float kx = on ? track.Right - 18 : track.X + 2;
            using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, kx, track.Y + 2, 16, 16);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(46, 0, Width - 46, Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    class Slider : DarkControl
    {
        int val = 100;
        bool drag;
        public int Minimum = 0, Maximum = 100;
        public event EventHandler ValueChanged;
        public Slider() { Cursor = Cursors.Hand; Size = new Size(200, 24); }

        public int Value
        {
            get { return val; }
            set
            {
                int v = Math.Max(Minimum, Math.Min(Maximum, value));
                if (v != val) { val = v; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
            }
        }

        void Set(int x) { Value = Minimum + (int)Math.Round((x - 8) / (float)(Width - 16) * (Maximum - Minimum)); }
        protected override void OnMouseDown(MouseEventArgs e) { drag = true; Set(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) Set(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Begin(e);
            float cy = Height / 2f, x0 = 8, x1 = Width - 8;
            float t = (val - Minimum) / (float)Math.Max(1, Maximum - Minimum);
            float kx = x0 + (x1 - x0) * t;
            using (GraphicsPath p = Theme.Round(new RectangleF(x0, cy - 3, x1 - x0, 6), 3))
            using (SolidBrush b = new SolidBrush(Theme.Raised)) g.FillPath(b, p);
            if (kx - x0 > 1)
                using (GraphicsPath p = Theme.Round(new RectangleF(x0, cy - 3, kx - x0, 6), 3))
                using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
            using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, kx - 8, cy - 8, 16, 16);
        }
    }

    // Saturation/value square + hue strip.
    class ColorPicker : DarkControl
    {
        float h = 0, s = 1, v = 1;
        int drag;
        public event EventHandler ColorChanged;   // while dragging
        public event EventHandler BeginChange;    // mouse down
        public event EventHandler EndChange;      // mouse up

        public ColorPicker() { Cursor = Cursors.Cross; Size = new Size(236, 190); }

        Rectangle SvRect { get { return new Rectangle(0, 0, Width - 1, Height - 26); } }
        Rectangle HueRect { get { return new Rectangle(0, Height - 16, Width - 1, 14); } }

        public Color Value
        {
            get { return Hsv.ToRgb(h, s, v); }
            set
            {
                float hh, ss, vv;
                Hsv.FromRgb(value, out hh, out ss, out vv);
                if (ss > 0.01f && vv > 0.01f) h = hh;
                s = ss; v = vv;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            drag = SvRect.Contains(e.Location) ? 1 : e.Y >= HueRect.Y - 6 ? 2 : 0;
            if (drag != 0) { if (BeginChange != null) BeginChange(this, EventArgs.Empty); Track(e.Location); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag != 0) Track(e.Location); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (drag != 0) { drag = 0; if (EndChange != null) EndChange(this, EventArgs.Empty); }
            base.OnMouseUp(e);
        }

        static float Clamp(float x) { return x < 0 ? 0 : x > 1 ? 1 : x; }

        void Track(Point p)
        {
            if (drag == 1)
            {
                Rectangle r = SvRect;
                s = Clamp((p.X - r.X) / (float)r.Width);
                v = 1 - Clamp((p.Y - r.Y) / (float)r.Height);
            }
            else
            {
                Rectangle r = HueRect;
                h = Clamp((p.X - r.X) / (float)r.Width) * 359.9f;
            }
            Invalidate();
            if (ColorChanged != null) ColorChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Begin(e);
            Rectangle sv = SvRect;
            using (GraphicsPath p = Theme.Round(sv, 10))
            {
                g.SetClip(p);
                using (SolidBrush b = new SolidBrush(Hsv.ToRgb(h, 1, 1))) g.FillRectangle(b, sv);
                Rectangle br = new Rectangle(sv.X - 1, sv.Y - 1, sv.Width + 2, sv.Height + 2);
                using (LinearGradientBrush b = new LinearGradientBrush(br, Color.White, Color.FromArgb(0, 255, 255, 255), 0f)) g.FillRectangle(b, sv);
                using (LinearGradientBrush b = new LinearGradientBrush(br, Color.FromArgb(0, 0, 0, 0), Color.Black, 90f)) g.FillRectangle(b, sv);
                g.ResetClip();
            }
            float mx = sv.X + s * sv.Width, my = sv.Y + (1 - v) * sv.Height;
            using (Pen p = new Pen(Color.FromArgb(120, 0, 0, 0), 4f)) g.DrawEllipse(p, mx - 7, my - 7, 14, 14);
            using (Pen p = new Pen(Color.White, 2f)) g.DrawEllipse(p, mx - 7, my - 7, 14, 14);

            Rectangle hr = HueRect;
            using (GraphicsPath p = Theme.Round(hr, 7))
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(hr.X - 1, hr.Y, hr.Width + 2, hr.Height), Color.Red, Color.Red, 0f))
            {
                ColorBlend cb = new ColorBlend();
                cb.Colors = new Color[] { Color.Red, Color.Yellow, Color.Lime, Color.Cyan, Color.Blue, Color.Magenta, Color.Red };
                cb.Positions = new float[] { 0, 1 / 6f, 2 / 6f, 3 / 6f, 4 / 6f, 5 / 6f, 1 };
                b.InterpolationColors = cb;
                g.FillPath(b, p);
            }
            float hx = hr.X + h / 360f * hr.Width;
            RectangleF knob = new RectangleF(hx - 4, hr.Y - 2, 8, hr.Height + 4);
            using (GraphicsPath p = Theme.Round(knob, 3))
            {
                using (SolidBrush b = new SolidBrush(Hsv.ToRgb(h, 1, 1))) g.FillPath(b, p);
                using (Pen pen = new Pen(Color.White, 2f)) g.DrawPath(pen, p);
            }
        }
    }

    class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            using (GraphicsPath p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 14))
            {
                using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
        }
    }

    class ListHeader { public string Text; public ListHeader(string t) { Text = t; } public override string ToString() { return Text; } }
    class ListEntry
    {
        public string Text, Hint; public object Tag;
        public ListEntry(string t, string h, object tag) { Text = t; Hint = h; Tag = tag; }
        public override string ToString() { return Text; }
    }

    class DarkList : ListBox
    {
        int hover = -1;
        public event Action<ListEntry> EntryClicked;

        public DarkList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 26;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
            Font = Theme.F9;
            IntegralHeight = false;
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkScroll(Handle); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = IndexFromPoint(e.Location);
            if (i != hover) { hover = i; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = IndexFromPoint(e.Location);
            if (i >= 0 && i < Items.Count)
            {
                ListEntry le = Items[i] as ListEntry;
                if (le == null) ClearSelected();
                else if (EntryClicked != null) EntryClicked(le);
            }
            base.OnMouseClick(e);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, e.Bounds);
            if (e.Index < 0 || e.Index >= Items.Count) return;
            object o = Items[e.Index];
            ListHeader hd = o as ListHeader;
            if (hd != null)
            {
                TextRenderer.DrawText(g, hd.Text.ToUpperInvariant(), Theme.F8, new Rectangle(e.Bounds.X + 6, e.Bounds.Y + 6, e.Bounds.Width - 8, e.Bounds.Height - 6),
                    Theme.Dim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                return;
            }
            ListEntry le = (ListEntry)o;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            if (sel || e.Index == hover)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF r = new RectangleF(e.Bounds.X + 2, e.Bounds.Y + 1, e.Bounds.Width - 6, e.Bounds.Height - 2);
                using (GraphicsPath p = Theme.Round(r, 6))
                using (SolidBrush b = new SolidBrush(sel ? Theme.Accent : Theme.Raised)) g.FillPath(b, p);
            }
            int hintW = 0;
            if (!string.IsNullOrEmpty(le.Hint))
            {
                hintW = TextRenderer.MeasureText(le.Hint, Theme.F8).Width + 8;
                TextRenderer.DrawText(g, le.Hint, Theme.F8, new Rectangle(e.Bounds.Right - hintW - 6, e.Bounds.Y, hintW, e.Bounds.Height),
                    sel ? Color.White : Theme.Dim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
            TextRenderer.DrawText(g, le.Text, Font, new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 18 - hintW, e.Bounds.Height),
                Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // Small dialog: program, file or website for a "run" bind.
    class RunDialog : Form
    {
        TextBox tb;
        public string Value { get { return tb.Text.Trim(); } }

        public RunDialog()
        {
            Text = "Программа или сайт";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
            BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Theme.F9;
            ClientSize = new Size(470, 150);

            Label l = new Label();
            l.Text = "Программа, файл или адрес сайта (например, https://youtube.com):";
            l.Location = new Point(16, 16); l.Size = new Size(440, 20); l.ForeColor = Theme.Text;
            Controls.Add(l);

            Panel box = new Panel(); box.BackColor = Theme.Raised; box.Location = new Point(16, 44); box.Size = new Size(340, 30);
            tb = new TextBox(); tb.BorderStyle = BorderStyle.None; tb.BackColor = Theme.Raised; tb.ForeColor = Theme.Text;
            tb.Location = new Point(8, 7); tb.Width = 324;
            box.Controls.Add(tb);
            Controls.Add(box);

            FlatButton browse = new FlatButton(); browse.Text = "Обзор…"; browse.Location = new Point(364, 44); browse.Size = new Size(90, 30);
            browse.Click += delegate
            {
                OpenFileDialog d = new OpenFileDialog();
                d.Filter = "Программы и ярлыки|*.exe;*.lnk;*.bat;*.cmd|Все файлы|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) tb.Text = d.FileName;
            };
            Controls.Add(browse);

            FlatButton ok = new FlatButton(); ok.Text = "Готово"; ok.Primary = true; ok.Location = new Point(258, 100); ok.Size = new Size(96, 32);
            ok.Click += delegate { if (Value != "") DialogResult = DialogResult.OK; };
            FlatButton cancel = new FlatButton(); cancel.Text = "Отмена"; cancel.Location = new Point(362, 100); cancel.Size = new Size(92, 32);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(ok); Controls.Add(cancel);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(Handle); }
    }

    // ------------------------------------------------------------- keyboard
    class KeyboardView : Control
    {
        public const int U = 52, M = 18;
        public MainForm Main;
        int hoverKey = -1, hoverKnob = -1;
        bool banding, painting;
        Point bandStart;
        Rectangle band = Rectangle.Empty;
        KeyDef pressKey;
        bool pressAdditive;

        public KeyboardView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(M * 2 + 16 * U, M * 2 + (int)(6.25f * U));
        }

        public static Rectangle KeyRect(KeyDef k)
        {
            return new Rectangle(M + (int)(k.X * U) + 3, M + (int)(k.Y * U) + 3, (int)(k.W * U) - 6, U - 7);
        }

        static PointF KnobCenter { get { return new PointF(M + 15.45f * U, M + 0.5f * U); } }
        static float KnobR { get { return 0.6f * U; } }

        public static int KnobZoneAt(Point p)
        {
            PointF c = KnobCenter;
            float dx = p.X - c.X, dy = p.Y - c.Y, d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (d > KnobR) return -1;
            if (d < KnobR * 0.42f) return F75Layout.KnobPress;
            return dx < 0 ? F75Layout.KnobLeft : F75Layout.KnobRight;
        }

        KeyDef KeyAt(Point p)
        {
            foreach (KeyDef k in F75Layout.Keys) if (KeyRect(k).Contains(p)) return k;
            return null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);

            bool picking = Main.BindMode && Main.BindSource >= 0;
            RectangleF plate = new RectangleF(1, 1, Width - 3, Height - 3);
            using (GraphicsPath p = Theme.Round(plate, 16))
            {
                using (LinearGradientBrush b = new LinearGradientBrush(plate, Color.FromArgb(34, 34, 44), Color.FromArgb(20, 20, 27), 90f)) g.FillPath(b, p);
                using (Pen pen = new Pen(picking ? Theme.Accent : Color.FromArgb(52, 52, 66), picking ? 2f : 1f)) g.DrawPath(pen, p);
            }

            DrawKnob(g);
            for (int i = 0; i < F75Layout.Keys.Count; i++) DrawKey(g, F75Layout.Keys[i], i == hoverKey);

            if (band != Rectangle.Empty)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(40, Theme.Accent))) g.FillRectangle(b, band);
                using (Pen pen = new Pen(Theme.Accent, 1.5f)) g.DrawRectangle(pen, band);
            }
        }

        void DrawKey(Graphics g, KeyDef k, bool hover)
        {
            Rectangle r = KeyRect(k);
            RectangleF rf = r;
            bool rgb = !Main.BindMode;
            Color face, text;
            string sub = null;
            bool glow = false, sel = false;
            if (rgb && Main.Calibrating)
            {
                int n;
                bool done = Main.CalMap.TryGetValue(k, out n);
                face = done ? Color.FromArgb(38, 160, 100) : Color.FromArgb(50, 50, 64);
                text = Color.White;
                if (done) sub = "✓ " + n;
            }
            else if (rgb)
            {
                Color c = Main.ShownLeds[k.Led];
                bool off = c.R + c.G + c.B < 40;
                face = off ? Color.FromArgb(36, 36, 46) : c;
                text = off ? Theme.Dim : (Theme.Lum(c) > 150 ? Color.FromArgb(22, 22, 28) : Color.White);
                glow = !off;
                sel = !Main.FxMode && Main.Selected.Contains(k);
            }
            else
            {
                Bind b = null;
                bool bound = k.Vk != 0 && Main.Binds.TryGetValue(k.Vk, out b);
                bool src = k.Vk != 0 && k.Vk == Main.BindSource;
                face = src ? Theme.Accent : bound ? Theme.Bound : k.Vk == 0 ? Color.FromArgb(30, 30, 38) : Color.FromArgb(50, 50, 64);
                text = k.Vk == 0 ? Color.FromArgb(90, 90, 108) : Color.White;
                if (bound) sub = "→ " + b.Describe();
                sel = src;
            }

            using (GraphicsPath sp = Theme.Round(new RectangleF(rf.X, rf.Y + 3, rf.Width, rf.Height), 8))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillPath(sb, sp);
            using (GraphicsPath p = Theme.Round(rf, 8))
            {
                if (glow) using (Pen gp = new Pen(Color.FromArgb(60, face), 7f)) g.DrawPath(gp, p);
                using (SolidBrush fb = new SolidBrush(face)) g.FillPath(fb, p);
                g.SetClip(p);
                RectangleF top = new RectangleF(rf.X, rf.Y, rf.Width, rf.Height * 0.6f);
                using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(top.X, top.Y - 1, top.Width, top.Height + 2),
                    Color.FromArgb(50, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillRectangle(lb, top);
                g.ResetClip();
                if (sel)
                {
                    using (Pen op = new Pen(Color.FromArgb(170, Theme.Accent), 6f)) g.DrawPath(op, p);
                    using (Pen ip = new Pen(Color.White, 2.5f)) g.DrawPath(ip, p);
                }
                else if (hover)
                    using (Pen hp = new Pen(Color.FromArgb(200, 255, 255, 255), 1.8f)) g.DrawPath(hp, p);
                else
                    using (Pen bp = new Pen(Color.FromArgb(70, 0, 0, 0), 1f)) g.DrawPath(bp, p);
            }

            string label = k.Label;
            if (label == "" && !rgb) label = "Пробел";
            StringFormat cf = new StringFormat();
            cf.Alignment = StringAlignment.Center; cf.LineAlignment = StringAlignment.Center;
            cf.Trimming = StringTrimming.EllipsisCharacter; cf.FormatFlags = StringFormatFlags.NoWrap;
            using (SolidBrush tb = new SolidBrush(text))
            {
                if (sub == null) g.DrawString(label, Theme.Key, tb, rf, cf);
                else
                {
                    g.DrawString(label, Theme.Key, tb, new RectangleF(rf.X + 2, rf.Y + 3, rf.Width - 4, rf.Height / 2), cf);
                    g.DrawString(sub, Theme.KeySub, tb, new RectangleF(rf.X + 2, rf.Y + rf.Height / 2 - 2, rf.Width - 4, rf.Height / 2), cf);
                }
            }
        }

        void DrawKnob(Graphics g)
        {
            PointF c = KnobCenter; float R = KnobR;
            RectangleF rr = new RectangleF(c.X - R, c.Y - R, 2 * R, 2 * R);
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillEllipse(sb, rr.X, rr.Y + 3, rr.Width, rr.Height);
            using (LinearGradientBrush b = new LinearGradientBrush(rr, Color.FromArgb(84, 84, 100), Color.FromArgb(32, 32, 42), 70f)) g.FillEllipse(b, rr);
            using (Pen pen = new Pen(Color.FromArgb(56, 56, 70), 1.2f))
                for (int i = 0; i < 36; i++)
                {
                    double a = i * Math.PI * 2 / 36;
                    g.DrawLine(pen, c.X + (float)Math.Cos(a) * (R - 5), c.Y + (float)Math.Sin(a) * (R - 5), c.X + (float)Math.Cos(a) * (R - 1.5f), c.Y + (float)Math.Sin(a) * (R - 1.5f));
                }

            StringFormat cf = new StringFormat(); cf.Alignment = StringAlignment.Center; cf.LineAlignment = StringAlignment.Center;
            // The knob is handled inside the keyboard (backlight brightness), Windows never sees it.
            using (SolidBrush tb = new SolidBrush(Theme.Dim)) g.DrawString("ручка", Theme.KeySub, tb, rr, cf);
            return;

            float ri = R * 0.42f;
            RectangleF inner = new RectangleF(c.X - ri, c.Y - ri, 2 * ri, 2 * ri);
            int[] zones = { F75Layout.KnobLeft, F75Layout.KnobRight, F75Layout.KnobPress };
            foreach (int z in zones)
            {
                Color? fill = null;
                if (z == Main.BindSource) fill = Theme.Accent;
                else if (Main.Binds.ContainsKey(z)) fill = Color.FromArgb(210, Theme.Bound);
                else if (z == hoverKnob) fill = Color.FromArgb(60, 255, 255, 255);
                if (fill == null) continue;
                using (GraphicsPath outer = new GraphicsPath())
                using (GraphicsPath cen = new GraphicsPath())
                {
                    outer.AddEllipse(rr.X + 2, rr.Y + 2, rr.Width - 4, rr.Height - 4);
                    cen.AddEllipse(inner);
                    using (Region reg = new Region(z == F75Layout.KnobPress ? cen : outer))
                    using (SolidBrush b = new SolidBrush(fill.Value))
                    {
                        if (z != F75Layout.KnobPress)
                        {
                            reg.Exclude(cen);
                            reg.Intersect(z == F75Layout.KnobLeft ? new RectangleF(rr.X, rr.Y, R, 2 * R) : new RectangleF(c.X, rr.Y, R, 2 * R));
                        }
                        g.FillRegion(b, reg);
                    }
                }
            }
            using (Pen pen = new Pen(Color.FromArgb(120, 0, 0, 0), 1.2f))
            {
                g.DrawEllipse(pen, inner);
                g.DrawLine(pen, c.X, rr.Y + 2, c.X, inner.Y);
                g.DrawLine(pen, c.X, inner.Bottom, c.X, rr.Bottom - 2);
            }
            using (SolidBrush tb = new SolidBrush(Color.White))
            {
                g.DrawString("↺", Theme.F9B, tb, new RectangleF(rr.X, c.Y - 10, R - ri, 20), cf);
                g.DrawString("↻", Theme.F9B, tb, new RectangleF(c.X + ri, c.Y - 10, R - ri, 20), cf);
                g.FillEllipse(tb, c.X - 3, c.Y - 3, 6, 6);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (Main.FxMode) return;
            int zone = KnobZoneAt(e.Location);
            KeyDef k = KeyAt(e.Location);
            if (Main.BindMode)
            {
                if (e.Button == MouseButtons.Right)
                {
                    if (zone >= 0) Main.DeleteBind(zone);
                    else if (k != null && k.Vk != 0) Main.DeleteBind(k.Vk);
                    return;
                }
                if (e.Button != MouseButtons.Left) return;
                if (zone >= 0) Main.OnBindTargetClicked(zone, null);
                else if (k != null) Main.OnBindTargetClicked(k.Vk, k);
                return;
            }
            if (Main.Calibrating)
            {
                if (e.Button == MouseButtons.Left && k != null) Main.OnCalibrateClick(k);
                return;
            }
            if (e.Button == MouseButtons.Right) { if (k != null) Main.EyeDrop(k); return; }
            if (e.Button != MouseButtons.Left) return;
            if (Main.BrushMode)
            {
                painting = true;
                Main.BeginStroke();
                if (k != null) Main.PaintKey(k);
                return;
            }
            banding = true;
            bandStart = e.Location;
            band = Rectangle.Empty;
            pressKey = k;
            pressAdditive = (ModifierKeys & (Keys.Control | Keys.Shift)) != 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            KeyDef k = KeyAt(e.Location);
            int hk = k == null ? -1 : F75Layout.Keys.IndexOf(k);
            int hz = KnobZoneAt(e.Location);
            if (hk != hoverKey || hz != hoverKnob) { hoverKey = hk; hoverKnob = hz; Invalidate(); }
            Cursor = (k != null || (hz >= 0 && Main.BindMode)) ? Cursors.Hand : Cursors.Default;

            if (painting && k != null) Main.PaintKey(k);
            if (banding)
            {
                int dx = Math.Abs(e.X - bandStart.X), dy = Math.Abs(e.Y - bandStart.Y);
                if (dx > 5 || dy > 5 || band != Rectangle.Empty)
                {
                    band = Rectangle.FromLTRB(Math.Min(e.X, bandStart.X), Math.Min(e.Y, bandStart.Y), Math.Max(e.X, bandStart.X), Math.Max(e.Y, bandStart.Y));
                    Invalidate();
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (painting) { painting = false; Main.EndStroke(); }
            if (banding)
            {
                banding = false;
                if (band != Rectangle.Empty)
                {
                    List<KeyDef> hit = new List<KeyDef>();
                    foreach (KeyDef k in F75Layout.Keys) if (KeyRect(k).IntersectsWith(band)) hit.Add(k);
                    band = Rectangle.Empty;
                    Main.SelectKeys(hit, pressAdditive);
                }
                else Main.OnRgbKeyClicked(pressKey, pressAdditive);
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverKey = -1; hoverKnob = -1; Invalidate();
        }
    }
}
