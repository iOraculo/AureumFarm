using System;
using System.Drawing;
using System.Windows.Forms;
using AureumFarm.Utils;

namespace AureumFarm.Forms
{
    public sealed class FarmMiniHudForm : Form
    {
        private readonly StatusDot dotStatus;
        private readonly Label lblRate;
        private readonly Label lblShortRate;
        private readonly Label lblDetails;
        private readonly Button btnPause;
        private readonly Button btnClose;

        private readonly Font rateFont;
        private readonly Font shortFont;
        private readonly Font detailFont;
        private readonly Font btnFont;

        private Color borderColor = Color.FromArgb(212, 175, 55);
        private bool isDragging;
        private Point dragStartCursor;
        private Point dragStartLocation;

        public event EventHandler PauseToggleRequested;
        public event EventHandler CloseRequested;
        public event EventHandler PositionChanged;

        public FarmMiniHudForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.Manual;
            this.TopMost = true;
            this.Opacity = 0.92;
            this.DoubleBuffered = true;
            this.ClientSize = new Size(246, 62);
            this.Text = "AureumFarm Mini HUD";

            this.rateFont = FontManager.Get(11F, FontStyle.Bold);
            this.shortFont = FontManager.Get(8.5F, FontStyle.Bold);
            this.detailFont = FontManager.Get(8F, FontStyle.Regular);
            this.btnFont = FontManager.Get(8F, FontStyle.Bold);

            this.dotStatus = new StatusDot
            {
                Location = new Point(10, 13),
                Name = "farmHudDot",
                Cursor = Cursors.SizeAll
            };

            this.lblRate = new Label
            {
                AutoSize = false,
                Font = this.rateFont,
                Location = new Point(24, 6),
                Name = "lblFarmHudRate",
                Size = new Size(122, 22),
                Text = "0 z/h",
                UseMnemonic = false,
                Cursor = Cursors.SizeAll
            };

            this.lblShortRate = new Label
            {
                AutoSize = false,
                Font = this.shortFont,
                Location = new Point(146, 10),
                Name = "lblFarmHudShort",
                Size = new Size(52, 16),
                Text = "(0/h)",
                UseMnemonic = false,
                Cursor = Cursors.SizeAll
            };

            this.btnPause = new Button
            {
                Location = new Point(200, 6),
                Name = "btnFarmHudPause",
                Size = new Size(20, 20),
                FlatStyle = FlatStyle.Flat,
                Font = this.btnFont,
                Text = "âšâš",
                TabStop = false,
                Padding = new Padding(0),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            this.btnPause.FlatAppearance.BorderSize = 0;
            this.btnPause.Click += delegate
            {
                EventHandler h = this.PauseToggleRequested;
                if (h != null) h(this, EventArgs.Empty);
            };

            this.btnClose = new Button
            {
                Location = new Point(222, 6),
                Name = "btnFarmHudClose",
                Size = new Size(18, 20),
                FlatStyle = FlatStyle.Flat,
                Font = this.btnFont,
                Text = "âœ•",
                TabStop = false,
                Padding = new Padding(0),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            this.btnClose.FlatAppearance.BorderSize = 0;
            this.btnClose.Click += delegate
            {
                EventHandler h = this.CloseRequested;
                if (h != null) h(this, EventArgs.Empty);
                Hide();
            };

            this.lblDetails = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = this.detailFont,
                Location = new Point(10, 34),
                Name = "lblFarmHudDetails",
                Size = new Size(226, 20),
                Text = "Ganho: 0 z  |  00:00:00",
                UseMnemonic = false,
                Cursor = Cursors.SizeAll
            };

            this.Controls.Add(this.dotStatus);
            this.Controls.Add(this.lblRate);
            this.Controls.Add(this.lblShortRate);
            this.Controls.Add(this.btnPause);
            this.Controls.Add(this.btnClose);
            this.Controls.Add(this.lblDetails);

            AttachDrag(this);
            AttachDrag(this.dotStatus);
            AttachDrag(this.lblRate);
            AttachDrag(this.lblShortRate);
            AttachDrag(this.lblDetails);

            ApplyTheme(ThemeManager.IsDarkMode);
        }

        private void AttachDrag(Control c)
        {
            c.MouseDown += OnDragMouseDown;
            c.MouseMove += OnDragMouseMove;
            c.MouseUp += OnDragMouseUp;
        }

        private void OnDragMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            this.isDragging = true;
            this.dragStartCursor = Cursor.Position;
            this.dragStartLocation = this.Location;
        }

        private void OnDragMouseMove(object sender, MouseEventArgs e)
        {
            if (!this.isDragging) return;
            Point cur = Cursor.Position;
            this.Location = new Point(
                this.dragStartLocation.X + (cur.X - this.dragStartCursor.X),
                this.dragStartLocation.Y + (cur.Y - this.dragStartCursor.Y));
        }

        private void OnDragMouseUp(object sender, MouseEventArgs e)
        {
            if (!this.isDragging) return;
            this.isDragging = false;
            EventHandler h = this.PositionChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        public void UpdateMetrics(string rateText, string shortText, string detailsText, bool active, bool paused)
        {
            if (this.IsDisposed) return;

            this.lblRate.Text = rateText ?? "0 z/h";
            this.lblShortRate.Text = shortText ?? "(0/h)";
            this.lblDetails.Text = detailsText ?? "";
            this.btnPause.Text = paused ? "â–¶" : "âšâš";

            bool dark = ThemeManager.IsDarkMode;
            Color green = dark ? Color.FromArgb(88, 224, 134) : Color.FromArgb(22, 138, 66);
            Color amber = dark ? Color.FromArgb(245, 190, 74) : Color.FromArgb(182, 108, 12);
            Color muted = dark ? Color.FromArgb(148, 134, 102) : Color.FromArgb(128, 114, 88);

            this.dotStatus.CustomColor = paused ? amber : (active ? green : muted);
            this.lblRate.ForeColor = paused ? amber : green;
        }

        public void ApplyTheme(bool darkMode)
        {
            this.BackColor = darkMode ? Color.FromArgb(24, 17, 5) : Color.FromArgb(255, 251, 240);
            this.borderColor = darkMode ? Color.FromArgb(212, 175, 55) : Color.FromArgb(166, 126, 26);

            Color shortFore = darkMode ? Color.FromArgb(206, 192, 158) : Color.FromArgb(92, 72, 34);
            Color detailFore = darkMode ? Color.FromArgb(236, 224, 192) : Color.FromArgb(46, 33, 12);
            Color btnBg = darkMode ? Color.FromArgb(48, 35, 11) : Color.FromArgb(240, 228, 196);

            this.lblShortRate.ForeColor = shortFore;
            this.lblDetails.ForeColor = detailFore;
            this.btnPause.BackColor = btnBg;
            this.btnPause.ForeColor = detailFore;
            this.btnClose.BackColor = btnBg;
            this.btnClose.ForeColor = detailFore;

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen borderPen = new Pen(this.borderColor, 1.5F))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, this.Width - 1, this.Height - 1);
            }
        }
    }
}

