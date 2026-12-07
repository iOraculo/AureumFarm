using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AureumFarm.Utils
{
    public class ModernCardPanel : Panel
    {
        private Color borderColor = Color.FromArgb(212, 192, 152);
        private int cornerRadius = 10;

        public Color BorderColor
        {
            get { return this.borderColor; }
            set
            {
                if (this.borderColor != value)
                {
                    this.borderColor = value;
                    Invalidate();
                }
            }
        }

        public int CornerRadius
        {
            get { return this.cornerRadius; }
            set
            {
                if (this.cornerRadius != value)
                {
                    this.cornerRadius = Math.Max(0, value);
                    Invalidate();
                }
            }
        }

        public ModernCardPanel()
        {
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = Color.FromArgb(255, 255, 255);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color outerBg = this.Parent != null ? this.Parent.BackColor : ThemeManager.GetCanvasColor(ThemeManager.IsDarkMode);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                e.Graphics.FillRectangle(outerBrush, this.ClientRectangle);
            }

            if (this.Width <= 2 || this.Height <= 2) return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = CreateRoundedRect(rect, this.cornerRadius))
            using (SolidBrush fillBrush = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillPath(fillBrush, path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (this.Width <= 2 || this.Height <= 2) return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = CreateRoundedRect(rect, this.cornerRadius))
            using (Pen pen = new Pen(this.borderColor, 1))
            {
                e.Graphics.DrawPath(pen, path);
            }
        }

        internal static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = Math.Max(2, radius * 2);
            if (diameter > bounds.Width) diameter = bounds.Width;
            if (diameter > bounds.Height) diameter = bounds.Height;

            Rectangle arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class SegmentedTabButton : Control
    {
        private bool isActive;
        private bool isHovered;
        private bool isDarkMode;

        public bool IsActive
        {
            get { return this.isActive; }
            set
            {
                if (this.isActive != value)
                {
                    this.isActive = value;
                    Invalidate();
                }
            }
        }

        public SegmentedTabButton(string text)
        {
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.Text = text;
            this.Cursor = Cursors.Hand;
        }

        public void ApplyTheme(bool darkMode)
        {
            this.isDarkMode = darkMode;
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            this.isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            this.isHovered = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color cardBack = this.Parent != null ? this.Parent.BackColor : ThemeManager.GetCardColor(this.isDarkMode);
            Color idleFill = this.isDarkMode ? Color.FromArgb(42, 29, 8) : Color.FromArgb(242, 232, 204);
            Color hoverFill = this.isDarkMode ? Color.FromArgb(62, 43, 12) : Color.FromArgb(234, 220, 182);
            Color activeFill = this.isDarkMode ? Color.FromArgb(66, 48, 14) : Color.FromArgb(248, 236, 198);
            Color border = this.isActive
                ? (this.isDarkMode ? Color.FromArgb(228, 190, 82) : Color.FromArgb(166, 126, 26))
                : (this.isDarkMode ? Color.FromArgb(108, 80, 26) : Color.FromArgb(196, 174, 128));
            Color textColor = this.isActive
                ? (this.isDarkMode ? Color.FromArgb(255, 240, 194) : Color.FromArgb(72, 50, 8))
                : (this.isDarkMode ? Color.FromArgb(228, 216, 185) : Color.FromArgb(62, 44, 20));

            using (SolidBrush outer = new SolidBrush(cardBack))
            {
                g.FillRectangle(outer, 0, 0, this.Width, this.Height);
            }

            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            int radius = Math.Min(12, Math.Max(6, this.Height / 2));

            using (GraphicsPath pill = ModernCardPanel.CreateRoundedRect(rect, radius))
            using (SolidBrush brush = new SolidBrush(this.isActive ? activeFill : (this.isHovered ? hoverFill : idleFill)))
            using (Pen pen = new Pen(border, 1))
            {
                g.FillPath(brush, pill);
                g.DrawPath(pen, pill);
            }

            TextRenderer.DrawText(
                g,
                this.Text,
                this.isActive ? FontManager.Bold(9F) : FontManager.Regular(9F),
                rect,
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    public class StatusDot : Control
    {
        private bool isConnected;
        private Color? customColor;

        public bool IsConnected
        {
            get { return this.isConnected; }
            set
            {
                if (this.isConnected != value)
                {
                    this.isConnected = value;
                    Invalidate();
                }
            }
        }

        public Color? CustomColor
        {
            get { return this.customColor; }
            set
            {
                if (this.customColor != value)
                {
                    this.customColor = value;
                    Invalidate();
                }
            }
        }

        public StatusDot()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            this.BackColor = Color.Transparent;
            this.DoubleBuffered = true;
            this.Size = new Size(10, 10);
            this.Tag = ThemeManager.PRESERVE_COLORS_TAG;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color dotColor = this.customColor.HasValue
                ? this.customColor.Value
                : (this.isConnected ? Color.FromArgb(46, 204, 113) : Color.FromArgb(158, 140, 102));
            using (SolidBrush brush = new SolidBrush(dotColor))
            {
                e.Graphics.FillEllipse(brush, 1, 1, this.Width - 3, this.Height - 3);
            }
        }
    }

    public class ThemeToggleButton : Control
    {
        private bool isDarkMode;
        private bool isHovered;

        public bool IsDarkMode
        {
            get { return this.isDarkMode; }
            set
            {
                if (this.isDarkMode != value)
                {
                    this.isDarkMode = value;
                    Invalidate();
                }
            }
        }

        public ThemeToggleButton()
        {
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.Cursor = Cursors.Hand;
            this.Size = new Size(34, 26);
            this.Tag = ThemeManager.PRESERVE_COLORS_TAG;
        }

        public void ApplyTheme(bool darkMode)
        {
            this.isDarkMode = darkMode;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            this.isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            this.isHovered = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentBg = this.Parent != null
                ? this.Parent.BackColor
                : (this.isDarkMode ? Color.FromArgb(27, 19, 4) : Color.FromArgb(248, 238, 209));
            Color fill = this.isDarkMode
                ? (this.isHovered ? Color.FromArgb(56, 39, 12) : Color.FromArgb(38, 26, 7))
                : (this.isHovered ? Color.FromArgb(240, 226, 188) : Color.FromArgb(253, 248, 232));
            Color border = this.isDarkMode
                ? (this.isHovered ? Color.FromArgb(244, 217, 122) : Color.FromArgb(128, 96, 30))
                : (this.isHovered ? Color.FromArgb(160, 129, 35) : Color.FromArgb(204, 180, 132));
            Color iconColor = this.isDarkMode ? Color.FromArgb(244, 217, 122) : Color.FromArgb(118, 86, 22);

            using (SolidBrush bgOuter = new SolidBrush(parentBg))
            {
                g.FillRectangle(bgOuter, 0, 0, this.Width, this.Height);
            }

            using (GraphicsPath pill = ModernCardPanel.CreateRoundedRect(new Rectangle(0, 0, this.Width - 1, this.Height - 1), 8))
            using (SolidBrush fillBrush = new SolidBrush(fill))
            using (Pen borderPen = new Pen(border, 1))
            {
                g.FillPath(fillBrush, pill);
                g.DrawPath(borderPen, pill);
            }

            float cx = this.Width / 2.0F;
            float cy = this.Height / 2.0F;

            if (this.isDarkMode)
            {
                using (SolidBrush sunBrush = new SolidBrush(iconColor))
                using (Pen rayPen = new Pen(iconColor, 1.5F))
                {
                    g.FillEllipse(sunBrush, cx - 3.6F, cy - 3.6F, 7.2F, 7.2F);
                    for (int i = 0; i < 8; i++)
                    {
                        double rad = i * Math.PI / 4.0;
                        float x1 = cx + (float)(Math.Cos(rad) * 5.6);
                        float y1 = cy + (float)(Math.Sin(rad) * 5.6);
                        float x2 = cx + (float)(Math.Cos(rad) * 8.2);
                        float y2 = cy + (float)(Math.Sin(rad) * 8.2);
                        g.DrawLine(rayPen, x1, y1, x2, y2);
                    }
                }
            }
            else
            {
                using (SolidBrush moonBrush = new SolidBrush(iconColor))
                using (SolidBrush cutoutBrush = new SolidBrush(fill))
                {
                    g.FillEllipse(moonBrush, cx - 6.0F, cy - 6.0F, 12.0F, 12.0F);
                    g.FillEllipse(cutoutBrush, cx - 2.0F, cy - 7.0F, 10.5F, 10.5F);
                }
            }
        }
    }
}
