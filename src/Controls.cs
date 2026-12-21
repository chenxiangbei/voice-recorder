using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Shenglu.Storage;

namespace Shenglu
{
    public class DarkCombo : Control
    {
        private readonly List<string> items = new List<string>();
        private int selectedIndex = -1;
        private bool hover;
        private bool open;
        private ComboPopup popup;

        public event EventHandler SelectedIndexChanged;

        public List<string> Items { get { return items; } }

        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                int v = (value < 0 || value >= items.Count) ? -1 : value;
                if (v == selectedIndex) return;
                selectedIndex = v;
                Invalidate();
                EventHandler handler = SelectedIndexChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public string SelectedItem
        {
            get { return selectedIndex >= 0 && selectedIndex < items.Count ? items[selectedIndex] : null; }
        }

        public DarkCombo()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Font = new Font("Microsoft YaHei UI", 9.5f);
            Cursor = Cursors.Hand;
            TabStop = true;
            Height = Theme.S(30);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) OpenPopup();
            base.OnMouseDown(e);
        }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled && popup != null) popup.Close(); Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down))
            {
                e.Handled = true;
                OpenPopup();
            }
            base.OnKeyDown(e);
        }

        private void OpenPopup()
        {
            if (open || items.Count == 0) return;
            open = true;
            Focus();
            popup = new ComboPopup(this);
            Point screen = PointToScreen(new Point(0, Height + Theme.S(4)));
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            if (screen.Y + popup.Height > wa.Bottom)
            {
                screen.Y = PointToScreen(new Point(0, 0)).Y - popup.Height - Theme.S(4);
            }
            if (screen.X + popup.Width > wa.Right) screen.X = wa.Right - popup.Width;
            popup.Location = screen;
            popup.FormClosed += delegate
            {
                open = false;
                popup = null;
                Invalidate();
            };
            Form ownerForm = FindForm();
            popup.Show(ownerForm);
            popup.Activate();
            Invalidate();
        }

        internal void SelectFromPopup(int index)
        {
            if (popup != null) popup.Close();
            SelectedIndex = index;
        }

        internal Form DebugOpenPopupForTest()
        {
            OpenPopup();
            return popup;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color bg = Enabled ? Theme.Elevated : Theme.Mix(Theme.Elevated, BackColor, 0.5f);
            Color border = (hover || open) && Enabled ? Theme.BorderStrong : Theme.Border;
            Color fg = Enabled ? Theme.Text : Theme.TextFaint;
            if (Focused && Enabled) border = Color.FromArgb(150, Theme.Accent);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundRect(r, Theme.F(10f)))
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, path);
                using (Pen p = new Pen(border, 1f)) g.DrawPath(p, path);
            }
            float cx = Width - Theme.S(17f);
            float cy = Height / 2f;
            using (Pen p = new Pen(fg, Theme.F(1.6f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLines(p, new PointF[]
                {
                    new PointF(cx - Theme.F(4.5f), cy - Theme.F(2f)),
                    new PointF(cx, cy + Theme.F(2.5f)),
                    new PointF(cx + Theme.F(4.5f), cy - Theme.F(2f))
                });
            }
            Rectangle tr = new Rectangle(Theme.S(12), 0, Width - Theme.S(36), Height);
            TextRenderer.DrawText(g, SelectedItem ?? "", Font, tr, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private class ComboPopup : Form
        {
            private readonly DarkCombo owner;
            private int hoverIndex;
            private const int PadRows = 6;

            public ComboPopup(DarkCombo ownerCombo)
            {
                owner = ownerCombo;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Color.FromArgb(28, 28, 34);
                DoubleBuffered = true;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                KeyPreview = true;
                int rowH = Theme.S(32);
                Size = new Size(owner.Width, owner.items.Count * rowH + Theme.S(PadRows * 2));
                hoverIndex = owner.selectedIndex >= 0 ? owner.selectedIndex : 0;
                Cursor = Cursors.Hand;
            }

            private int RowHeight { get { return Theme.S(32); } }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                Activate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(BackColor);
                int rowH = RowHeight;
                for (int i = 0; i < owner.items.Count; i++)
                {
                    Rectangle row = new Rectangle(Theme.S(4), Theme.S(PadRows) + i * rowH, Width - Theme.S(8), rowH);
                    if (i == hoverIndex)
                    {
                        using (GraphicsPath hp = Theme.RoundRect(new RectangleF(row.X, row.Y, row.Width, row.Height), Theme.F(8f)))
                        using (SolidBrush b = new SolidBrush(Theme.ElevatedHover))
                        {
                            g.FillPath(b, hp);
                        }
                    }
                    Color fg = i == owner.selectedIndex ? Theme.Accent : Theme.Text;
                    if (i == hoverIndex) fg = Theme.Text;
                    Rectangle tr = new Rectangle(row.X + Theme.S(10), row.Y, row.Width - Theme.S(20), row.Height);
                    TextRenderer.DrawText(g, owner.items[i], owner.Font, tr, fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                using (Pen p = new Pen(Theme.BorderStrong, 1f))
                {
                    g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
                }
                if (owner.selectedIndex >= 0 && owner.selectedIndex < owner.items.Count)
                {
                    float cx = Width - Theme.S(16f);
                    float cy = Theme.S(PadRows) + owner.selectedIndex * rowH + rowH / 2f;
                    using (Pen p = new Pen(Theme.Accent, Theme.F(1.8f)))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx - Theme.F(4f), cy),
                            new PointF(cx - Theme.F(1f), cy + Theme.F(3f)),
                            new PointF(cx + Theme.F(4.5f), cy - Theme.F(3f))
                        });
                    }
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int idx = (e.Y - Theme.S(PadRows)) / RowHeight;
                if (idx < 0) idx = 0;
                if (idx >= owner.items.Count) idx = owner.items.Count - 1;
                if (idx != hoverIndex)
                {
                    hoverIndex = idx;
                    Invalidate();
                }
                base.OnMouseMove(e);
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    int idx = (e.Y - Theme.S(PadRows)) / RowHeight;
                    if (idx >= 0 && idx < owner.items.Count) owner.SelectFromPopup(idx);
                }
                base.OnMouseClick(e);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    Close();
                }
                else if (e.KeyCode == Keys.Up)
                {
                    e.Handled = true;
                    if (hoverIndex > 0) hoverIndex--;
                    Invalidate();
                }
                else if (e.KeyCode == Keys.Down)
                {
                    e.Handled = true;
                    if (hoverIndex < owner.items.Count - 1) hoverIndex++;
                    Invalidate();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    owner.SelectFromPopup(hoverIndex);
                }
                base.OnKeyDown(e);
            }

            protected override void OnDeactivate(EventArgs e)
            {
                Close();
                base.OnDeactivate(e);
            }
        }
    }

    public enum ButtonKind { Primary, Normal, Ghost, DangerSolid, DangerGhost }

    public class RoundButton : Control
    {
        private ButtonKind kind;
        private bool hover;
        private bool pressed;

        public RoundButton(string text, ButtonKind kind)
        {
            this.kind = kind;
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Font = Theme.FontButton;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public ButtonKind Kind
        {
            get { return kind; }
            set { kind = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { pressed = true; Focus(); Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            g.Clear(parentBg);

            Color bg = Theme.Elevated;
            Color border = Theme.Border;
            Color fg = Theme.Text;
            switch (kind)
            {
                case ButtonKind.Primary:
                    bg = hover ? Theme.AccentHot : Theme.Accent;
                    border = bg;
                    fg = Color.White;
                    break;
                case ButtonKind.Normal:
                    bg = hover ? Theme.ElevatedHover : Theme.Elevated;
                    border = hover ? Theme.BorderStrong : Theme.Border;
                    break;
                case ButtonKind.Ghost:
                    bg = hover ? Theme.Elevated : Color.Transparent;
                    border = Color.Transparent;
                    fg = hover ? Theme.Text : Theme.TextDim;
                    break;
                case ButtonKind.DangerSolid:
                    bg = hover ? Color.FromArgb(251, 130, 130) : Theme.Danger;
                    border = bg;
                    fg = Color.White;
                    break;
                case ButtonKind.DangerGhost:
                    bg = hover ? Color.FromArgb(42, 248, 113, 113) : Color.Transparent;
                    border = Color.FromArgb(90, 248, 113, 113);
                    fg = Color.FromArgb(252, 165, 165);
                    break;
            }
            if (!Enabled)
            {
                bg = Theme.Mix(bg, parentBg, 0.55f);
                fg = Theme.Mix(fg, parentBg, 0.55f);
                border = Theme.Mix(border, parentBg, 0.55f);
            }

            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float radius = Math.Min(Height / 2f, Theme.F(13f));
            using (GraphicsPath path = Theme.RoundRect(r, radius))
            {
                if (bg.A > 0)
                {
                    using (SolidBrush brush = new SolidBrush(bg)) g.FillPath(brush, path);
                }
                if (border.A > 0)
                {
                    using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
                }
                if (Focused && Enabled)
                {
                    using (Pen pen = new Pen(Color.FromArgb(130, Theme.Accent), Theme.F(1.6f))) g.DrawPath(pen, path);
                }
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            Rectangle textRect = new Rectangle(Theme.S(8), pressed ? 1 : 0, Width - Theme.S(16), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, fg, flags);
        }
    }

    public class CardPanel : Panel
    {
        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            g.Clear(parentBg);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundRect(r, Theme.F(16f)))
            {
                using (SolidBrush brush = new SolidBrush(Theme.Card)) g.FillPath(brush, path);
                using (Pen pen = new Pen(Theme.Border, 1f)) g.DrawPath(pen, path);
            }
        }
    }

    public enum PillState { Idle, Recording, Paused }

    public class StatusPill : Control
    {
        private PillState state = PillState.Idle;
        private string text = "待机中";
        private float pulse;

        public StatusPill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Size = new Size(Theme.S(104), Theme.S(26));
        }

        public void SetState(string newText, PillState newState)
        {
            text = newText;
            state = newState;
            int w = TextRenderer.MeasureText(text, Theme.FontBold).Width + Theme.S(34);
            Size = new Size(w, Theme.S(26));
            Invalidate();
        }

        public void Tick()
        {
            if (state != PillState.Recording) return;
            pulse = (float)((Math.Sin(Environment.TickCount / 170.0) + 1.0) / 2.0);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color bg = Theme.Elevated;
            Color border = Theme.Border;
            Color fg = Theme.TextDim;
            if (state == PillState.Recording)
            {
                bg = Color.FromArgb(46, Theme.Accent);
                border = Color.FromArgb(95, Theme.Accent);
                fg = Theme.Accent;
            }
            else if (state == PillState.Paused)
            {
                bg = Color.FromArgb(28, Theme.Warn);
                border = Color.FromArgb(80, Theme.Warn);
                fg = Theme.Warn;
            }
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundRect(r, (Height - 1f) / 2f))
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, path);
                using (Pen p = new Pen(border, 1f)) g.DrawPath(p, path);
            }
            float dotR = Theme.F(3.3f);
            float dotX = Theme.S(12f);
            float dotY = Height / 2f;
            Color dotColor = fg;
            if (state == PillState.Recording)
            {
                dotColor = Color.FromArgb((int)(100 + 155 * pulse), 255, 107, 61);
            }
            using (SolidBrush b = new SolidBrush(dotColor))
            {
                if (state == PillState.Paused)
                {
                    g.FillRectangle(b, dotX - Theme.F(0.5f), dotY - dotR, Theme.F(2.4f), dotR * 2f);
                    g.FillRectangle(b, dotX + Theme.F(3f), dotY - dotR, Theme.F(2.4f), dotR * 2f);
                }
                else
                {
                    g.FillEllipse(b, dotX, dotY - dotR, dotR * 2f, dotR * 2f);
                }
            }
            Rectangle tr = new Rectangle(Theme.S(23), 0, Width - Theme.S(23) - Theme.S(6), Height);
            TextRenderer.DrawText(g, text, Theme.FontBold, tr, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    public enum BannerKind { Error, Success }

    public class BannerPanel : Control
    {
        private BannerKind kind = BannerKind.Error;

        public BannerPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Font = Theme.FontBody;
            Cursor = Cursors.Hand;
        }

        public void SetMessage(string message, BannerKind k)
        {
            Text = message;
            kind = k;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color bg, border, fg;
            if (kind == BannerKind.Error)
            {
                bg = Color.FromArgb(46, 248, 113, 113);
                border = Color.FromArgb(110, 248, 113, 113);
                fg = Color.FromArgb(254, 202, 202);
            }
            else
            {
                bg = Color.FromArgb(34, 52, 211, 153);
                border = Color.FromArgb(96, 52, 211, 153);
                fg = Color.FromArgb(167, 243, 208);
            }
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundRect(r, Theme.F(10f)))
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, path);
                using (Pen p = new Pen(border, 1f)) g.DrawPath(p, path);
            }
            float cx = Theme.S(17f);
            float cy = Height / 2f;
            float rr = Theme.F(6f);
            using (Pen p = new Pen(fg, Theme.F(1.4f)))
            {
                g.DrawEllipse(p, cx - rr, cy - rr, rr * 2f, rr * 2f);
                if (kind == BannerKind.Error)
                {
                    g.DrawLine(p, cx, cy - rr * 0.45f, cx, cy + rr * 0.15f);
                    g.DrawLine(p, cx, cy + rr * 0.5f, cx, cy + rr * 0.52f);
                }
                else
                {
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - rr * 0.42f, cy + rr * 0.02f),
                        new PointF(cx - rr * 0.1f, cy + rr * 0.34f),
                        new PointF(cx + rr * 0.46f, cy - rr * 0.32f)
                    });
                }
            }
            Rectangle tr = new Rectangle(Theme.S(32), 0, Width - Theme.S(44), Height);
            TextRenderer.DrawText(g, Text, Font, tr, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public class LevelMeter : Control
    {
        private double level;

        public LevelMeter()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        public double Level
        {
            get { return level; }
            set
            {
                if (Math.Abs(value - level) < 0.003) return;
                level = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float h = Height;
            float radius = h / 2f;
            using (GraphicsPath track = Theme.RoundRect(new RectangleF(0, 0, Width, h), radius))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(18, 255, 255, 255)))
            {
                g.FillPath(b, track);
            }
            if (level > 0.005)
            {
                float w = (float)(Width * Math.Min(1.0, level));
                if (w < h) w = h;
                using (GraphicsPath lit = Theme.RoundRect(new RectangleF(0, 0, w, h), radius))
                using (LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(0, 0, Width, h), Color.White, Color.Black, LinearGradientMode.Horizontal))
                {
                    ColorBlend cb = new ColorBlend(5);
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(45, 212, 191), Color.FromArgb(52, 211, 153), Color.FromArgb(251, 191, 36), Theme.Accent, Theme.Danger
                    };
                    cb.Positions = new float[] { 0f, 0.3f, 0.64f, 0.85f, 1f };
                    lg.InterpolationColors = cb;
                    g.FillPath(lg, lit);
                }
            }
        }
    }

    public class WaveformPanel : Control
    {
        private const int BarCount = 120;
        private readonly double[] targets = new double[BarCount];
        private readonly double[] display = new double[BarCount];

        public WaveformPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        public void PushLevel(double rms)
        {
            double v = Math.Min(1.0, Math.Pow(Math.Max(0.0, rms) * 7.0, 0.55));
            Array.Copy(targets, 1, targets, 0, BarCount - 1);
            targets[BarCount - 1] = v;
        }

        public void Clear()
        {
            Array.Clear(targets, 0, BarCount);
            Array.Clear(display, 0, BarCount);
            Invalidate();
        }

        public void Tick(bool active)
        {
            bool moving = false;
            for (int i = 0; i < BarCount; i++)
            {
                display[i] += (targets[i] - display[i]) * 0.28;
                if (display[i] < 0.003) display[i] = 0;
                else moving = true;
            }
            if (moving || active) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float slot = Width / (float)BarCount;
            float barW = Math.Max(2f, slot * 0.52f);
            float mid = Height / 2f;
            float maxH = Height * 0.9f;
            for (int i = 0; i < BarCount; i++)
            {
                double v = display[i];
                float x = i * slot + (slot - barW) / 2f;
                float radius = Math.Min(barW / 2f, Theme.F(3f));
                if (v > 0.015)
                {
                    float h = Math.Max(4f, (float)(v * maxH));
                    int alpha = (int)(150 + Math.Min(105, v * 140));
                    RectangleF br = new RectangleF(x, mid - h / 2f, barW, h);
                    using (GraphicsPath path = Theme.RoundRect(br, radius))
                    using (LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(x, mid - h / 2f - 1f, barW, h + 2f), Color.FromArgb(alpha, 255, 174, 124), Color.FromArgb(alpha, 255, 100, 52), LinearGradientMode.Vertical))
                    {
                        g.FillPath(lg, path);
                    }
                }
                else
                {
                    using (GraphicsPath path = Theme.RoundRect(new RectangleF(x, mid - 1.5f, barW, 3f), 1.5f))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
                    {
                        g.FillPath(b, path);
                    }
                }
            }
        }
    }

    public class RecordingRow : Control
    {
        public RecordingItem Item { get; private set; }
        public bool IsCurrent { get; set; }
        public bool IsPlaying { get; set; }
        public double Progress { get; set; }
        public long PositionMs { get; set; }

        public event EventHandler PlayClicked;
        public event EventHandler RenameClicked;
        public event EventHandler SaveAsClicked;
        public event EventHandler RevealClicked;
        public event EventHandler DeleteClicked;
        public event Action<double> SeekRequested;

        private int hoverZone = -1;

        public RecordingRow(RecordingItem item)
        {
            Item = item;
            Height = Theme.S(86);
            Width = Theme.S(800);
            Margin = new Padding(0, 0, 0, Theme.S(8));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        private Rectangle PlayRect()
        {
            int d = Theme.S(40);
            return new Rectangle(Theme.S(14), (Height - d) / 2, d, d);
        }

        private Rectangle ActionRect(int i)
        {
            int b = Theme.S(32);
            int gap = Theme.S(4);
            int x = Width - Theme.S(14) - (4 - i) * b - (3 - i) * gap;
            return new Rectangle(x, (Height - b) / 2, b, b);
        }

        private Rectangle NameRect()
        {
            int x = Theme.S(68);
            int right = ActionRect(0).Left - Theme.S(10);
            return new Rectangle(x, Theme.S(11), Math.Max(10, right - x), Theme.S(22));
        }

        private Rectangle MetaRect()
        {
            Rectangle n = NameRect();
            return new Rectangle(n.X, Theme.S(37), n.Width, Theme.S(18));
        }

        private Rectangle ProgressRect()
        {
            Rectangle n = NameRect();
            return new Rectangle(n.X, Height - Theme.S(15), n.Width, Theme.S(6));
        }

        private int HitTest(Point pt)
        {
            if (PlayRect().Contains(pt)) return 0;
            for (int i = 0; i < 4; i++)
            {
                if (ActionRect(i).Contains(pt)) return i + 1;
            }
            if (IsCurrent && ProgressRect().Contains(pt)) return 5;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int z = HitTest(e.Location);
            if (z != hoverZone)
            {
                hoverZone = z;
                Cursor = z >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverZone != -1)
            {
                hoverZone = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks >= 2 && NameRect().Contains(e.Location))
            {
                Raise(RenameClicked);
                return;
            }
            int z = HitTest(e.Location);
            if (z == 0) Raise(PlayClicked);
            else if (z == 1) Raise(RenameClicked);
            else if (z == 2) Raise(SaveAsClicked);
            else if (z == 3) Raise(RevealClicked);
            else if (z == 4) Raise(DeleteClicked);
            else if (z == 5)
            {
                Rectangle gr = ProgressRect();
                double ratio = gr.Width > 0 ? (double)(e.X - gr.X) / gr.Width : 0;
                if (ratio < 0) ratio = 0;
                if (ratio > 1) ratio = 1;
                Action<double> handler = SeekRequested;
                if (handler != null) handler(ratio);
            }
        }

        private void Raise(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Card);

            RectangleF bgRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath bgPath = Theme.RoundRect(bgRect, Theme.F(12f)))
            {
                Color fill = hoverZone >= 0 ? Theme.RowHover : Theme.Row;
                if (IsCurrent) fill = Theme.Mix(Theme.Row, Theme.Accent, 0.07f);
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, bgPath);
                Color bc = IsCurrent ? Color.FromArgb(125, Theme.Accent) : (hoverZone >= 0 ? Theme.BorderStrong : Theme.Border);
                using (Pen p = new Pen(bc, 1f)) g.DrawPath(p, bgPath);
            }

            // 播放按钮
            Rectangle pr = PlayRect();
            bool activePlaying = IsCurrent && IsPlaying;
            Color pbg = activePlaying ? Theme.Accent : (hoverZone == 0 ? Theme.ElevatedHover : Theme.Elevated);
            using (SolidBrush b = new SolidBrush(pbg)) g.FillEllipse(b, pr);
            if (activePlaying)
            {
                int bw = Theme.S(4);
                int bh = Theme.S(14);
                int gap = Theme.S(4);
                int cx = pr.X + pr.Width / 2;
                int cy = pr.Y + pr.Height / 2;
                using (SolidBrush b = new SolidBrush(Color.White))
                {
                    g.FillRectangle(b, cx - gap / 2f - bw, cy - bh / 2f, bw, bh);
                    g.FillRectangle(b, cx + gap / 2f, cy - bh / 2f, bw, bh);
                }
            }
            else
            {
                float cx = pr.X + pr.Width / 2f;
                float cy = pr.Y + pr.Height / 2f;
                float s = Theme.F(15f);
                PointF[] tri = new PointF[]
                {
                    new PointF(cx - s * 0.30f, cy - s * 0.50f),
                    new PointF(cx - s * 0.30f, cy + s * 0.50f),
                    new PointF(cx + s * 0.54f, cy)
                };
                using (SolidBrush b = new SolidBrush(IsCurrent ? Theme.Accent : Theme.Text)) g.FillPolygon(b, tri);
            }

            // 标题
            Rectangle nr = NameRect();
            TextRenderer.DrawText(g, Item.Name, Theme.FontRowTitle, nr, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // 元信息
            Rectangle mr = MetaRect();
            string meta = string.Format("{0}  ·  {1}  ·  {2}  ·  {3}  ·  {4}",
                Theme.FormatDuration(Item.DurationMs, false),
                Theme.FormatRate(Item.SampleRate),
                Item.Channels == 2 ? "立体声" : "单声道",
                Theme.FormatBytes(Item.SizeBytes),
                Item.Created.ToString("MM-dd HH:mm"));
            TextRenderer.DrawText(g, meta, Theme.FontSmall, mr, Theme.TextDim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (IsCurrent)
            {
                int baseW = TextRenderer.MeasureText(g, meta, Theme.FontSmall, new Size(4000, 80), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                string tm = string.Format("  ·  {0} / {1}", Theme.FormatDuration(PositionMs, false), Theme.FormatDuration(Item.DurationMs, false));
                if (baseW + Theme.S(18) < mr.Width)
                {
                    TextRenderer.DrawText(g, tm, Theme.FontSmall, new Point(mr.X + baseW + Theme.S(2), mr.Y + Theme.S(2)), Theme.Accent,
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
            }

            // 播放进度
            if (IsCurrent)
            {
                Rectangle gr = ProgressRect();
                float rad = gr.Height / 2f;
                using (GraphicsPath track = Theme.RoundRect(new RectangleF(gr.X, gr.Y, gr.Width, gr.Height), rad))
                using (SolidBrush tb = new SolidBrush(Theme.Elevated))
                {
                    g.FillPath(tb, track);
                }
                double p = Math.Max(0, Math.Min(1, Progress));
                float w = (float)(gr.Width * p);
                if (w > 1f)
                {
                    if (w < gr.Height) w = gr.Height;
                    using (GraphicsPath fill = Theme.RoundRect(new RectangleF(gr.X, gr.Y, w, gr.Height), rad))
                    using (SolidBrush fb = new SolidBrush(Theme.Accent))
                    {
                        g.FillPath(fb, fill);
                    }
                }
            }

            // 右侧操作按钮
            for (int i = 0; i < 4; i++)
            {
                Rectangle ar = ActionRect(i);
                bool h = hoverZone == i + 1;
                if (h)
                {
                    Color hb = i == 3 ? Color.FromArgb(44, Theme.Danger) : Theme.Elevated;
                    using (GraphicsPath hp = Theme.RoundRect(new RectangleF(ar.X, ar.Y, ar.Width, ar.Height), Theme.F(8f)))
                    using (SolidBrush b = new SolidBrush(hb))
                    {
                        g.FillPath(b, hp);
                    }
                }
                Color ic = h ? (i == 3 ? Theme.Danger : Theme.Text) : Theme.TextDim;
                DrawIcon(g, i, ar, ic);
            }
        }

        private void DrawIcon(Graphics g, int which, Rectangle r, Color color)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float u = Theme.Dpi;
            using (Pen p = new Pen(color, Theme.F(1.7f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                if (which == 0)
                {
                    // 重命名（铅笔）
                    g.DrawLine(p, cx + 3.5f * u, cy - 6.5f * u, cx - 4.5f * u, cy + 1.5f * u);
                    g.DrawLine(p, cx - 4.5f * u, cy + 1.5f * u, cx - 5.6f * u, cy + 4.6f * u);
                    g.DrawLine(p, cx - 5.6f * u, cy + 4.6f * u, cx - 2.5f * u, cy + 3.5f * u);
                    g.DrawLine(p, cx + 3.5f * u, cy - 6.5f * u, cx + 5.6f * u, cy - 4.4f * u);
                    g.DrawLine(p, cx + 5.6f * u, cy - 4.4f * u, cx - 2.5f * u, cy + 3.5f * u);
                }
                else if (which == 1)
                {
                    // 另存为（下载）
                    g.DrawLine(p, cx, cy - 6.5f * u, cx, cy + 1f * u);
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - 4f * u, cy - 2.6f * u),
                        new PointF(cx, cy + 1.2f * u),
                        new PointF(cx + 4f * u, cy - 2.6f * u)
                    });
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - 6f * u, cy + 2.6f * u),
                        new PointF(cx - 6f * u, cy + 5.6f * u),
                        new PointF(cx + 6f * u, cy + 5.6f * u),
                        new PointF(cx + 6f * u, cy + 2.6f * u)
                    });
                }
                else if (which == 2)
                {
                    // 在文件夹中显示
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - 7f * u, cy + 5f * u),
                        new PointF(cx - 7f * u, cy - 4.5f * u),
                        new PointF(cx - 2f * u, cy - 4.5f * u),
                        new PointF(cx + 0.2f * u, cy - 2.2f * u),
                        new PointF(cx + 7f * u, cy - 2.2f * u),
                        new PointF(cx + 7f * u, cy + 5f * u),
                        new PointF(cx - 7f * u, cy + 5f * u)
                    });
                }
                else
                {
                    // 删除（垃圾桶）
                    g.DrawLine(p, cx - 6f * u, cy - 4.8f * u, cx + 6f * u, cy - 4.8f * u);
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - 2.2f * u, cy - 4.8f * u),
                        new PointF(cx - 2.2f * u, cy - 6.6f * u),
                        new PointF(cx + 2.2f * u, cy - 6.6f * u),
                        new PointF(cx + 2.2f * u, cy - 4.8f * u)
                    });
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - 4.6f * u, cy - 4.8f * u),
                        new PointF(cx - 3.8f * u, cy + 6.2f * u),
                        new PointF(cx + 3.8f * u, cy + 6.2f * u),
                        new PointF(cx + 4.6f * u, cy - 4.8f * u)
                    });
                    g.DrawLine(p, cx - 1.5f * u, cy - 1.8f * u, cx - 1.5f * u, cy + 3.4f * u);
                    g.DrawLine(p, cx + 1.5f * u, cy - 1.8f * u, cx + 1.5f * u, cy + 3.4f * u);
                }
            }
        }
    }
}
