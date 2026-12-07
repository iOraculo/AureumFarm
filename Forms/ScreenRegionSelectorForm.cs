using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AureumFarm.Utils;

namespace AureumFarm.Forms
{
    public sealed class ScreenRegionSelectorForm : Form
    {
        private readonly string instructionText;
        private readonly Font bannerFont;
        private readonly Font sizeFont;
        private bool isDragging;
        private Point startPoint;
        private Point currentPoint;
        private Rectangle selectedScreenRect = Rectangle.Empty;

        public Rectangle SelectedScreenRectangle
        {
            get { return this.selectedScreenRect; }
        }

        public ScreenRegionSelectorForm(string instructionText)
        {
            this.instructionText = instructionText ?? "Arraste sobre o numero de Zeny na tela (ESC para cancelar)";
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.Bounds = SystemInformation.VirtualScreen;
            this.TopMost = true;
            this.ShowInTaskbar = false;
            this.DoubleBuffered = true;
            this.Cursor = Cursors.Cross;
            this.BackColor = Color.Black;
            this.Opacity = 0.34;
            this.KeyPreview = true;

            this.bannerFont = FontManager.Get(10F, FontStyle.Bold);
            this.sizeFont = FontManager.Get(8.5F, FontStyle.Bold);

            this.KeyDown += OnSelectorKeyDown;
            this.MouseDown += OnSelectorMouseDown;
            this.MouseMove += OnSelectorMouseMove;
            this.MouseUp += OnSelectorMouseUp;
        }

        private void OnSelectorKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                this.selectedScreenRect = Rectangle.Empty;
                this.DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        private void OnSelectorMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                this.selectedScreenRect = Rectangle.Empty;
                this.DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            this.isDragging = true;
            this.startPoint = e.Location;
            this.currentPoint = e.Location;
            Invalidate();
        }

        private void OnSelectorMouseMove(object sender, MouseEventArgs e)
        {
            if (!this.isDragging) return;
            this.currentPoint = e.Location;
            Invalidate();
        }

        private void OnSelectorMouseUp(object sender, MouseEventArgs e)
        {
            if (!this.isDragging || e.Button != MouseButtons.Left) return;
            this.isDragging = false;
            Rectangle localRect = NormalizeRect(this.startPoint, e.Location);
            if (localRect.Width < 8 || localRect.Height < 6)
            {
                Invalidate();
                return;
            }

            Point screenOrigin = this.Bounds.Location;
            this.selectedScreenRect = new Rectangle(
                screenOrigin.X + localRect.X,
                screenOrigin.Y + localRect.Y,
                localRect.Width,
                localRect.Height);
            this.DialogResult = DialogResult.OK;
            Close();
        }

        private static Rectangle NormalizeRect(Point a, Point b)
        {
            int x = Math.Min(a.X, b.X);
            int y = Math.Min(a.Y, b.Y);
            int w = Math.Abs(a.X - b.X);
            int h = Math.Abs(a.Y - b.Y);
            return new Rectangle(x, y, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle banner = new Rectangle((this.Width - 520) / 2, 18, 520, 32);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(220, 20, 14, 4)))
            using (Pen borderPen = new Pen(Color.FromArgb(244, 217, 122), 1.5F))
            {
                g.FillRectangle(bg, banner);
                g.DrawRectangle(borderPen, banner);
                TextRenderer.DrawText(
                    g,
                    this.instructionText,
                    this.bannerFont,
                    banner,
                    Color.FromArgb(255, 244, 200),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            if (this.isDragging)
            {
                Rectangle sel = NormalizeRect(this.startPoint, this.currentPoint);
                if (sel.Width > 1 && sel.Height > 1)
                {
                    using (SolidBrush selFill = new SolidBrush(Color.FromArgb(65, 244, 217, 122)))
                    using (Pen selPen = new Pen(Color.FromArgb(244, 217, 122), 2F))
                    {
                        g.FillRectangle(selFill, sel);
                        g.DrawRectangle(selPen, sel);
                    }

                    string dim = string.Format("{0} x {1}", sel.Width, sel.Height);
                    Rectangle labelRect = new Rectangle(sel.X, Math.Max(54, sel.Y - 22), 86, 18);
                    using (SolidBrush lb = new SolidBrush(Color.FromArgb(220, 20, 14, 4)))
                    {
                        g.FillRectangle(lb, labelRect);
                    }
                    TextRenderer.DrawText(
                        g,
                        dim,
                        this.sizeFont,
                        labelRect,
                        Color.FromArgb(88, 224, 134),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }
    }
}

