using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using AureumFarm.Model;

using AureumFarm.Utils;

namespace AureumFarm.Forms
{
    public sealed class AureumFarmForm : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        private GameClient activeClient;
        
        private readonly ToolTip farmToolTip;
        private readonly FarmSessionTracker tracker;
        private FarmCaptureConfig captureConfig;
        private List<FarmSessionRecord> savedSessions = new List<FarmSessionRecord>();

        private readonly Font regularFont;
        private readonly Font boldFont;
        private readonly Font smallFont;
        private readonly Font smallBoldFont;
        private readonly Font heroRateFont;
        private readonly Font timerFont;
        private readonly Font charNameFont;
        private readonly Font zenyHeroFont;

        // Top tabs & header buttons
        private SegmentedTabButton btnSubMonitor;
        private SegmentedTabButton btnSubHistory;
        private Button btnToggleHud;
        private Button btnSaveSession;
        private Button btnSettings;

        private Panel panelMonitor;
        private Panel panelHistory;

        // 1. Hero Stats Card
        private ModernCardPanel cardStats;
        private Label lblZphBig;
        private Label lblZphShort;
        private Label lblStateBadge;
        private Label lblTimerBig;
        private Panel pnlStatsDivider;
        private Label lblSubStats;

        // 2. Visual Action Row
        private Button btnStartStop;
        private Button btnPauseResume;
        private Button btnResetFarm;
        private Button btnAddLoot;
        private Button btnManualZeny;
        private Label lblInterval;
        private NumericUpDown numIntervalSec;
        private CheckBox chkPauseInTown;

        // 3. Clean Player & Zeny Card
        private ModernCardPanel cardPlayer;
        private StatusDot playerStatusDot;
        private Label lblCharName;
        private Label lblMapInfo;
        private Label lblSimpleStatus;
        private Button btnOpenConfig;
        private Panel pnlPlayerVerticalDivider;
        private Label lblZenyCaption;
        private Button btnRefreshNow;
        private Label lblLiveZeny;
        private Label lblSessionDelta;

        // History Panel
        private Label lblHistorySummary;
        private Button btnExportCsv;
        private Button btnDeleteSession;
        private Button btnClearHistory;
        private DataGridView dgvHistory;

        // Optional live OCR preview thumbnail shown inside the Advanced Settings dialog
        private PictureBox modalPreviewBox;

        private FarmMiniHudForm miniHud;
        private System.Windows.Forms.Timer uiTickTimer;
        private System.Windows.Forms.Timer captureTimer;

        private string activeSubTab = "monitor"; // "monitor" | "history"
        private string activeSourceMode = "memory"; // "memory" | "ocr"
        private string liveMapCode = string.Empty;
        private string liveCharacterName = string.Empty;
        private bool liveInTown;
        private long passiveLiveZeny;
        private bool hasPassiveLiveZeny;
        private string customStatusNotice = string.Empty;
        private bool customStatusNoticeIsWarning;
        private int passivePollTickCounter;
        private int isOcrBusy;
        private bool isPopulatingUi;

        public string ActiveSubTab { get { return this.activeSubTab; } }
        public string ActiveSourceMode { get { return this.activeSourceMode; } }
        public FarmSessionTracker Tracker { get { return this.tracker; } }
        public FarmCaptureConfig CaptureConfig { get { return this.captureConfig; } }

        public AureumFarmForm(FarmCaptureConfig sharedConfig = null)
        {
            
            
            this.tracker = new FarmSessionTracker();
            this.captureConfig = sharedConfig ?? FarmStore.LoadConfig();
            this.savedSessions = FarmStore.LoadSessions();

            this.FormBorderStyle = FormBorderStyle.None;
            this.ClientSize = new Size(708, 329);
            this.DoubleBuffered = true;

            this.regularFont = FontManager.Get(9F, FontStyle.Regular);
            this.boldFont = FontManager.Get(9F, FontStyle.Bold);
            this.smallFont = FontManager.Get(8.5F, FontStyle.Regular);
            this.smallBoldFont = FontManager.Get(8.5F, FontStyle.Bold);
            this.heroRateFont = FontManager.Get(16F, FontStyle.Bold);
            this.timerFont = FontManager.Get(15F, FontStyle.Bold);
            this.charNameFont = FontManager.Get(13F, FontStyle.Bold);
            this.zenyHeroFont = FontManager.Get(20F, FontStyle.Bold);

            this.farmToolTip = new ToolTip { AutoPopDelay = 7000, InitialDelay = 300, ReshowDelay = 150, ShowAlways = true };

            BuildUi();
            LoadConfigToControls();

            this.uiTickTimer = new System.Windows.Forms.Timer { Interval = 500 };
            this.uiTickTimer.Tick += OnUiTick;
            this.uiTickTimer.Start();

            this.captureTimer = new System.Windows.Forms.Timer
            {
                Interval = Math.Max(1, this.captureConfig.PollIntervalSeconds) * 1000
            };
            this.captureTimer.Tick += delegate
            {
                if (this.tracker.IsRunning && !this.tracker.IsEffectivelyPaused)
                {
                    RunSingleReadAsync();
                }
            };
            this.captureTimer.Start();

            if (false)
            {
                
            }

            SetSourceMode(this.captureConfig.SourceMode, false);
            ApplyLocalizedTexts();
            SelectSubTab("monitor");
            RefreshHistoryGrid();
            RefreshPassiveClientState();
            RefreshStatsDisplay();
            ApplyCustomThemeStyling();
        }

        private void OnUiTick(object sender, EventArgs e)
        {
            if (this.IsDisposed) return;
            this.passivePollTickCounter++;
            if (this.passivePollTickCounter >= 4)
            {
                this.passivePollTickCounter = 0;
                if (!this.tracker.IsRunning)
                {
                    RefreshPassiveClientState();
                }
            }
            RefreshStatsDisplay();
        }

        private void BuildUi()
        {
            this.btnSubMonitor = new SegmentedTabButton("Monitor Ao Vivo")
            {
                Location = new Point(6, 4),
                Name = "btnFarmSubMonitor",
                Size = new Size(148, 26),
                IsActive = true
            };
            this.btnSubMonitor.Click += (s, e) => SelectSubTab("monitor");

            this.btnSubHistory = new SegmentedTabButton("HistÃ³rico (0)")
            {
                Location = new Point(160, 4),
                Name = "btnFarmSubHistory",
                Size = new Size(148, 26),
                IsActive = false
            };
            this.btnSubHistory.Click += (s, e) => SelectSubTab("history");

            this.btnToggleHud = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallBoldFont,
                Location = new Point(446, 4),
                Name = "btnFarmToggleHud",
                Size = new Size(92, 26),
                Text = "Mini-HUD",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnToggleHud.Click += (s, e) => ToggleMiniHud();

            this.btnSaveSession = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallBoldFont,
                Location = new Point(544, 4),
                Name = "btnFarmSaveSession",
                Size = new Size(118, 26),
                Text = "Salvar SessÃ£o",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnSaveSession.Click += OnSaveSessionClicked;

            this.btnSettings = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallBoldFont,
                Location = new Point(668, 4),
                Name = "btnFarmSettings",
                Size = new Size(34, 26),
                Text = string.Empty,
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnSettings.Paint += PaintGearButtonGlyph;
            this.btnSettings.Click += (s, e) => OpenAdvancedConfigDialog();

            this.Controls.Add(this.btnSubMonitor);
            this.Controls.Add(this.btnSubHistory);
            this.Controls.Add(this.btnToggleHud);
            this.Controls.Add(this.btnSaveSession);
            this.Controls.Add(this.btnSettings);

            BuildMonitorPanel();
            BuildHistoryPanel();
        }

        private void BuildMonitorPanel()
        {
            this.panelMonitor = new Panel
            {
                Location = new Point(0, 34),
                Name = "panelFarmMonitor",
                Size = new Size(708, 295),
                Visible = true
            };

            // 1. Hero Stats Card (6, 2, 696 x 84)
            this.cardStats = new ModernCardPanel
            {
                Location = new Point(6, 2),
                Name = "cardFarmStats",
                Size = new Size(696, 84),
                CornerRadius = 10
            };

            this.lblZphBig = new Label
            {
                AutoSize = false,
                Font = this.heroRateFont,
                Location = new Point(16, 8),
                Name = "lblFarmZphBig",
                Size = new Size(254, 32),
                Text = "0 z/h",
                TextAlign = ContentAlignment.MiddleLeft,
                Tag = ThemeManager.PRESERVE_COLORS_TAG,
                UseMnemonic = false
            };

            this.lblZphShort = new Label
            {
                AutoSize = false,
                Font = FontManager.Get(10F, FontStyle.Bold),
                Location = new Point(272, 13),
                Name = "lblFarmZphShort",
                Size = new Size(134, 22),
                Text = "(0/h)",
                TextAlign = ContentAlignment.MiddleLeft,
                Tag = ThemeManager.TAG_MUTED_TEXT,
                UseMnemonic = false
            };

            this.lblStateBadge = new Label
            {
                AutoSize = false,
                Font = this.smallBoldFont,
                Location = new Point(414, 13),
                Name = "lblFarmStateBadge",
                Size = new Size(134, 22),
                Text = "PARADO",
                TextAlign = ContentAlignment.MiddleRight,
                Tag = ThemeManager.PRESERVE_COLORS_TAG,
                UseMnemonic = false
            };

            this.lblTimerBig = new Label
            {
                AutoSize = false,
                Font = this.timerFont,
                Location = new Point(552, 9),
                Name = "lblFarmTimerBig",
                Size = new Size(128, 30),
                Text = "00:00:00",
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };

            this.pnlStatsDivider = new Panel
            {
                Location = new Point(16, 48),
                Size = new Size(664, 1),
                Tag = ThemeManager.PRESERVE_COLORS_TAG
            };

            this.lblSubStats = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = this.smallFont,
                Location = new Point(16, 56),
                Name = "lblFarmSubStats",
                Size = new Size(664, 20),
                Text = "",
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            this.cardStats.Controls.Add(this.lblZphBig);
            this.cardStats.Controls.Add(this.lblZphShort);
            this.cardStats.Controls.Add(this.lblStateBadge);
            this.cardStats.Controls.Add(this.lblTimerBig);
            this.cardStats.Controls.Add(this.pnlStatsDivider);
            this.cardStats.Controls.Add(this.lblSubStats);

            // 2. Clean Visual Action Row (y = 94, h = 32)
            this.btnStartStop = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.boldFont,
                Location = new Point(6, 94),
                Name = "btnFarmStartStop",
                Size = new Size(116, 32),
                Text = "Iniciar",
                Tag = ThemeManager.PRESERVE_COLORS_TAG,
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnStartStop.Click += OnStartStopClicked;

            this.btnPauseResume = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallBoldFont,
                Location = new Point(128, 94),
                Name = "btnFarmPauseResume",
                Size = new Size(40, 32),
                Text = string.Empty,
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnPauseResume.Paint += PaintPauseResumeGlyph;
            this.btnPauseResume.Click += OnPauseResumeClicked;

            this.btnResetFarm = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallBoldFont,
                Location = new Point(174, 94),
                Name = "btnFarmReset",
                Size = new Size(40, 32),
                Text = string.Empty,
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnResetFarm.Paint += PaintResetGlyph;
            this.btnResetFarm.Click += OnResetClicked;

            this.btnAddLoot = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallBoldFont,
                Location = new Point(224, 94),
                Name = "btnFarmAddLoot",
                Size = new Size(88, 32),
                Text = "+ Loot",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnAddLoot.Click += OnAddLootClicked;

            this.btnManualZeny = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallBoldFont,
                Location = new Point(318, 94),
                Name = "btnFarmManualZeny",
                Size = new Size(106, 32),
                Text = "Zeny Manual",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnManualZeny.Click += OnManualZenyClicked;

            this.lblInterval = new Label
            {
                AutoSize = false,
                Font = this.smallFont,
                Location = new Point(432, 101),
                Name = "lblFarmInterval",
                Size = new Size(78, 18),
                Text = "Intervalo (s):",
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };

            this.numIntervalSec = new NumericUpDown
            {
                Font = this.smallFont,
                Location = new Point(514, 100),
                Name = "numFarmInterval",
                Minimum = 1,
                Maximum = 60,
                Size = new Size(46, 20)
            };
            this.numIntervalSec.ValueChanged += OnMainOptionChanged;

            this.chkPauseInTown = new CheckBox
            {
                AutoSize = true,
                Cursor = Cursors.Hand,
                Font = this.smallFont,
                Location = new Point(570, 101),
                Name = "chkFarmPauseTown",
                Text = "Pausar na cidade",
                UseMnemonic = false,
                UseVisualStyleBackColor = true
            };
            this.chkPauseInTown.CheckedChanged += OnMainOptionChanged;

            // 3. Clean Player & Zeny Card (6, 134, 696 x 154)
            this.cardPlayer = new ModernCardPanel
            {
                Location = new Point(6, 134),
                Name = "cardFarmPlayer",
                Size = new Size(696, 154),
                CornerRadius = 10
            };

            this.playerStatusDot = new StatusDot
            {
                Location = new Point(18, 26),
                Name = "farmPlayerStatusDot"
            };

            this.lblCharName = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = this.charNameFont,
                Location = new Point(36, 18),
                Name = "lblFarmCharName",
                Size = new Size(306, 28),
                Text = "Aguardando cliente...",
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            this.lblMapInfo = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = FontManager.Get(9.5F, FontStyle.Regular),
                Location = new Point(36, 52),
                Name = "lblFarmMapInfo",
                Size = new Size(306, 22),
                Text = "Mapa: -",
                Tag = ThemeManager.TAG_MUTED_TEXT,
                UseMnemonic = false
            };

            this.lblSimpleStatus = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = this.smallFont,
                Location = new Point(36, 78),
                Name = "lblFarmSimpleStatus",
                Size = new Size(306, 20),
                Text = "Leitura automÃ¡tica ativa",
                Tag = ThemeManager.TAG_MUTED_TEXT,
                UseMnemonic = false
            };

            this.btnOpenConfig = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallFont,
                Location = new Point(36, 108),
                Name = "btnFarmOpenConfig",
                Size = new Size(168, 28),
                Text = "Configurar leitura",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnOpenConfig.Click += (s, e) => OpenAdvancedConfigDialog();

            this.pnlPlayerVerticalDivider = new Panel
            {
                Location = new Point(356, 18),
                Size = new Size(1, 118),
                Tag = ThemeManager.PRESERVE_COLORS_TAG
            };

            this.lblZenyCaption = new Label
            {
                AutoSize = false,
                Font = FontManager.Get(8F, FontStyle.Bold),
                Location = new Point(376, 20),
                Name = "lblFarmZenyCaption",
                Size = new Size(256, 18),
                Text = "ZENY ATUAL",
                Tag = ThemeManager.TAG_MUTED_TEXT,
                UseMnemonic = false
            };

            this.btnRefreshNow = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.boldFont,
                Location = new Point(646, 16),
                Name = "btnFarmRefreshNow",
                Size = new Size(34, 26),
                Text = string.Empty,
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnRefreshNow.Paint += PaintResetGlyph;
            this.btnRefreshNow.Click += (s, e) => RunSingleReadAsync();

            this.lblLiveZeny = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = this.zenyHeroFont,
                Location = new Point(376, 46),
                Name = "lblFarmLiveZeny",
                Size = new Size(304, 42),
                Text = "- z",
                TextAlign = ContentAlignment.MiddleLeft,
                Tag = ThemeManager.PRESERVE_COLORS_TAG,
                UseMnemonic = false
            };

            this.lblSessionDelta = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = this.smallFont,
                Location = new Point(376, 98),
                Name = "lblFarmSessionDelta",
                Size = new Size(304, 22),
                Text = "",
                Tag = ThemeManager.TAG_MUTED_TEXT,
                UseMnemonic = false
            };

            this.cardPlayer.Controls.Add(this.playerStatusDot);
            this.cardPlayer.Controls.Add(this.lblCharName);
            this.cardPlayer.Controls.Add(this.lblMapInfo);
            this.cardPlayer.Controls.Add(this.lblSimpleStatus);
            this.cardPlayer.Controls.Add(this.btnOpenConfig);
            this.cardPlayer.Controls.Add(this.pnlPlayerVerticalDivider);
            this.cardPlayer.Controls.Add(this.lblZenyCaption);
            this.cardPlayer.Controls.Add(this.btnRefreshNow);
            this.cardPlayer.Controls.Add(this.lblLiveZeny);
            this.cardPlayer.Controls.Add(this.lblSessionDelta);

            this.panelMonitor.Controls.Add(this.cardStats);
            this.panelMonitor.Controls.Add(this.btnStartStop);
            this.panelMonitor.Controls.Add(this.btnPauseResume);
            this.panelMonitor.Controls.Add(this.btnResetFarm);
            this.panelMonitor.Controls.Add(this.btnAddLoot);
            this.panelMonitor.Controls.Add(this.btnManualZeny);
            this.panelMonitor.Controls.Add(this.lblInterval);
            this.panelMonitor.Controls.Add(this.numIntervalSec);
            this.panelMonitor.Controls.Add(this.chkPauseInTown);
            this.panelMonitor.Controls.Add(this.cardPlayer);
            this.Controls.Add(this.panelMonitor);
        }

        private void BuildHistoryPanel()
        {
            this.panelHistory = new Panel
            {
                Location = new Point(0, 34),
                Name = "panelFarmHistory",
                Size = new Size(708, 295),
                Visible = false
            };

            this.lblHistorySummary = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = this.smallBoldFont,
                Location = new Point(8, 8),
                Name = "lblFarmHistorySummary",
                Size = new Size(394, 20),
                Text = "SessÃµes salvas: 0",
                UseMnemonic = false
            };

            this.btnExportCsv = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallFont,
                Location = new Point(410, 4),
                Name = "btnFarmExportCsv",
                Size = new Size(98, 26),
                Text = "Exportar CSV",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnExportCsv.Click += OnExportCsvClicked;

            this.btnDeleteSession = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallFont,
                Location = new Point(514, 4),
                Name = "btnFarmDeleteSession",
                Size = new Size(90, 26),
                Text = "Excluir",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnDeleteSession.Click += OnDeleteSessionClicked;

            this.btnClearHistory = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = this.smallFont,
                Location = new Point(610, 4),
                Name = "btnFarmClearHistory",
                Size = new Size(92, 26),
                Text = "Limpar Tudo",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnClearHistory.Click += OnClearHistoryClicked;

            this.dgvHistory = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                ColumnHeadersHeight = 24,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                EnableHeadersVisualStyles = false,
                Location = new Point(6, 36),
                MultiSelect = false,
                Name = "dgvFarmHistory",
                ReadOnly = true,
                RowHeadersVisible = false,
                ScrollBars = ScrollBars.Vertical,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                Size = new Size(696, 250)
            };
            this.dgvHistory.RowTemplate.Height = 22;
            this.dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDate", HeaderText = "Data", FillWeight = 22F });
            this.dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPlace", HeaderText = "Mapa / Char", FillWeight = 24F });
            this.dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDuration", HeaderText = "Tempo", FillWeight = 14F });
            this.dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colProfit", HeaderText = "Lucro Total", FillWeight = 22F });
            this.dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colRate", HeaderText = "Zeny / Hora", FillWeight = 18F });

            this.panelHistory.Controls.Add(this.lblHistorySummary);
            this.panelHistory.Controls.Add(this.btnExportCsv);
            this.panelHistory.Controls.Add(this.btnDeleteSession);
            this.panelHistory.Controls.Add(this.btnClearHistory);
            this.panelHistory.Controls.Add(this.dgvHistory);
            this.Controls.Add(this.panelHistory);
        }

        private void PaintPauseResumeGlyph(object sender, PaintEventArgs e)
        {
            Button btn = sender as Button;
            if (btn == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color glyphColor = btn.Enabled
                ? btn.ForeColor
                : Color.FromArgb(120, btn.ForeColor.R, btn.ForeColor.G, btn.ForeColor.B);

            float cx = btn.Width / 2.0F;
            float cy = btn.Height / 2.0F;

            using (SolidBrush br = new SolidBrush(glyphColor))
            {
                if (this.tracker.IsPaused)
                {
                    PointF[] tri = new PointF[]
                    {
                        new PointF(cx - 4F, cy - 5.5F),
                        new PointF(cx + 5.5F, cy),
                        new PointF(cx - 4F, cy + 5.5F)
                    };
                    g.FillPolygon(br, tri);
                }
                else
                {
                    g.FillRectangle(br, cx - 4.5F, cy - 5F, 3F, 10F);
                    g.FillRectangle(br, cx + 1.5F, cy - 5F, 3F, 10F);
                }
            }
        }

        private void PaintResetGlyph(object sender, PaintEventArgs e)
        {
            Button btn = sender as Button;
            if (btn == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color glyphColor = btn.Enabled
                ? btn.ForeColor
                : Color.FromArgb(120, btn.ForeColor.R, btn.ForeColor.G, btn.ForeColor.B);

            float cx = btn.Width / 2.0F;
            float cy = btn.Height / 2.0F;
            float rad = 5.5F;

            using (Pen pen = new Pen(glyphColor, 1.8F))
            using (SolidBrush br = new SolidBrush(glyphColor))
            {
                g.DrawArc(pen, cx - rad, cy - rad, rad * 2F, rad * 2F, 45F, 285F);
                PointF[] arrow = new PointF[]
                {
                    new PointF(cx + 1.5F, cy - rad - 2.2F),
                    new PointF(cx + 6.5F, cy - rad + 0.8F),
                    new PointF(cx + 2.2F, cy - rad + 3.6F)
                };
                g.FillPolygon(br, arrow);
            }
        }

        private void PaintGearButtonGlyph(object sender, PaintEventArgs e)
        {
            Button btn = sender as Button;
            if (btn == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = btn.Width / 2.0F;
            float cy = btn.Height / 2.0F;

            using (Pen pen = new Pen(btn.ForeColor, 1.6F))
            {
                g.DrawEllipse(pen, cx - 3.2F, cy - 3.2F, 6.4F, 6.4F);
                for (int i = 0; i < 8; i++)
                {
                    double ang = i * Math.PI / 4.0;
                    float x1 = cx + (float)(Math.Cos(ang) * 4.8);
                    float y1 = cy + (float)(Math.Sin(ang) * 4.8);
                    float x2 = cx + (float)(Math.Cos(ang) * 6.8);
                    float y2 = cy + (float)(Math.Sin(ang) * 6.8);
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
            }
        }

        private void LoadConfigToControls()
        {
            this.isPopulatingUi = true;
            try
            {
                bool isOcr = string.Equals(this.captureConfig.SourceMode, "ocr", StringComparison.OrdinalIgnoreCase);
                this.activeSourceMode = isOcr ? "ocr" : "memory";
                SetNudValue(this.numIntervalSec, Math.Max(1, this.captureConfig.PollIntervalSeconds));
                this.chkPauseInTown.Checked = this.captureConfig.PauseInTown;
            }
            finally
            {
                this.isPopulatingUi = false;
            }
        }

        private static void SetNudValue(NumericUpDown nud, int val)
        {
            if (nud == null) return;
            decimal clamped = Math.Max(nud.Minimum, Math.Min(nud.Maximum, val));
            nud.Value = clamped;
        }

        public void SetSourceMode(string mode, bool persist = true)
        {
            bool isOcr = string.Equals(mode, "ocr", StringComparison.OrdinalIgnoreCase);
            this.activeSourceMode = isOcr ? "ocr" : "memory";
            this.captureConfig.SourceMode = this.activeSourceMode;
            this.customStatusNotice = string.Empty;
            this.customStatusNoticeIsWarning = false;

            if (persist)
            {
                FarmStore.SaveConfig(this.captureConfig);
            }

            RefreshPassiveClientState();
            RefreshStatsDisplay();
        }

        private void OnMainOptionChanged(object sender, EventArgs e)
        {
            if (this.isPopulatingUi) return;

            this.captureConfig.PollIntervalSeconds = (int)this.numIntervalSec.Value;
            this.captureConfig.PauseInTown = this.chkPauseInTown.Checked;

            if (this.captureTimer != null)
            {
                this.captureTimer.Interval = Math.Max(1, this.captureConfig.PollIntervalSeconds) * 1000;
            }

            ApplyTownAutoPauseIfNeeded();
            FarmStore.SaveConfig(this.captureConfig);
            RefreshStatsDisplay();
        }

        public void SelectSubTab(string subTab)
        {
            bool isHistory = string.Equals(subTab, "history", StringComparison.OrdinalIgnoreCase);
            this.activeSubTab = isHistory ? "history" : "monitor";
            this.btnSubMonitor.IsActive = !isHistory;
            this.btnSubHistory.IsActive = isHistory;
            this.panelMonitor.Visible = !isHistory;
            this.panelHistory.Visible = isHistory;

            if (isHistory)
            {
                RefreshHistoryGrid();
            }
        }

        public void UpdateLiveContext(string mapCode, string charName, bool inTown)
        {
            this.liveMapCode = mapCode ?? string.Empty;
            this.liveCharacterName = charName ?? string.Empty;
            this.liveInTown = inTown;
            ApplyTownAutoPauseIfNeeded();
            RefreshStatsDisplay();
        }

        private void ApplyTownAutoPauseIfNeeded()
        {
            bool pauseNow = this.captureConfig.PauseInTown && this.liveInTown && this.tracker.IsRunning;
            this.tracker.SetTownAutoPause(pauseNow, DateTime.UtcNow);
        }

        public void SetActiveClient(GameClient client) { this.activeClient = client; this.liveCharacterName = string.Empty; this.liveMapCode = string.Empty; this.liveInTown = false; this.hasPassiveLiveZeny = false; RefreshPassiveClientState(); RefreshStatsDisplay(); } private GameClient GetActiveClient()
        {
            return this.activeClient;
        }

        private IntPtr GetAttachedClientHandle()
        {
            try
            {
                GameClient c = GetActiveClient();
                if (c != null && c.IsProcessAlive())
                {
                    return c.GetMainWindowHandle();
                }
            }
            catch
            {
            }
            return IntPtr.Zero;
        }

        private int ResolveEffectiveZenyAddress(GameClient client)
        {
            int cfgAddr;
            if (FarmCaptureConfig.TryParseHexAddress(this.captureConfig.ZenyAddressHex, out cfgAddr))
            {
                if (client != null && client.CurrentZenyAddress != cfgAddr)
                {
                    client.SetZenyAddress(cfgAddr);
                }
                return cfgAddr;
            }

            if (client != null && client.CurrentZenyAddress != 0)
            {
                return client.CurrentZenyAddress;
            }

            return 0;
        }

        private void RefreshPassiveClientState()
        {
            GameClient client = GetActiveClient();
            bool memConnected = client != null && client.HasMemorySupport && client.IsProcessAlive();
            if (!memConnected)
            {
                this.hasPassiveLiveZeny = false;
                return;
            }

            try
            {
                string detectedChar = client.ReadCharacterName();
                if (!string.IsNullOrWhiteSpace(detectedChar))
                {
                    this.liveCharacterName = detectedChar;
                }

                string detectedMap = GameClient.NormalizeMapName(client.ReadCurrentMap());
                if (!string.IsNullOrWhiteSpace(detectedMap))
                {
                    this.liveMapCode = detectedMap;
                    this.liveInTown = GameClient.IsTownMap(detectedMap);
                }
            }
            catch
            {
            }

            if (string.Equals(this.activeSourceMode, "memory", StringComparison.OrdinalIgnoreCase))
            {
                int effAddr = ResolveEffectiveZenyAddress(client);
                long zeny;
                if (effAddr != 0 && client.TryReadZeny(out zeny))
                {
                    this.passiveLiveZeny = zeny;
                    this.hasPassiveLiveZeny = true;
                }
            }
        }

        private void ResetToDefaultAutoMemoryAddress(GameClient client)
        {
            this.captureConfig.ZenyAddressHex = string.Empty;
            FarmStore.SaveConfig(this.captureConfig);

            if (client != null)
            {
                int hpAddr = client.CurrentHpAddress;
                if (hpAddr > 0)
                {
                    long autoAddr = (long)hpAddr + GameClient.DEFAULT_ZENY_OFFSET;
                    client.SetZenyAddress((autoAddr > 0 && autoAddr <= int.MaxValue) ? (int)autoAddr : 0);
                }
                else
                {
                    client.SetZenyAddress(0);
                }
            }
        }

        private void OpenAdvancedConfigDialog()
        {
            using (Form dlg = new Form())
            {
                dlg.Text = LocalizationManager.T("aureum_farm.adv_title");
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(476, 336);

                bool dark = ThemeManager.IsDarkMode;
                Color bg = dark ? Color.FromArgb(24, 17, 5) : Color.FromArgb(254, 249, 236);
                Color cardBg = dark ? Color.FromArgb(34, 24, 8) : Color.FromArgb(255, 253, 246);
                Color fg = dark ? Color.FromArgb(242, 230, 198) : Color.FromArgb(46, 32, 12);
                Color muted = dark ? Color.FromArgb(168, 152, 118) : Color.FromArgb(116, 98, 68);
                Color btnBg = dark ? Color.FromArgb(48, 35, 12) : Color.FromArgb(244, 232, 200);
                Color border = dark ? Color.FromArgb(98, 72, 24) : Color.FromArgb(196, 174, 132);

                dlg.BackColor = bg;
                dlg.ForeColor = fg;

                bool isOcrInit = string.Equals(this.activeSourceMode, "ocr", StringComparison.OrdinalIgnoreCase);

                RadioButton rbMemory = new RadioButton
                {
                    AutoSize = true,
                    Checked = !isOcrInit,
                    Cursor = Cursors.Hand,
                    Font = this.boldFont,
                    Location = new Point(14, 12),
                    Text = LocalizationManager.T("aureum_farm.mode_memory"),
                    ForeColor = fg
                };

                RadioButton rbOcr = new RadioButton
                {
                    AutoSize = true,
                    Checked = isOcrInit,
                    Cursor = Cursors.Hand,
                    Font = this.boldFont,
                    Location = new Point(14, 36),
                    Text = LocalizationManager.T("aureum_farm.mode_ocr"),
                    ForeColor = fg
                };

                // Memory Configuration Group
                Panel pnlMem = new Panel
                {
                    Location = new Point(14, 66),
                    Size = new Size(448, 222),
                    BackColor = cardBg,
                    BorderStyle = BorderStyle.FixedSingle,
                    Visible = !isOcrInit
                };

                Label lblMemExplain = new Label
                {
                    Location = new Point(12, 12),
                    Size = new Size(422, 36),
                    Font = this.smallFont,
                    ForeColor = muted,
                    Text = LocalizationManager.T("aureum_farm.mem_note"),
                    UseMnemonic = false
                };

                Label lblMemResolved = new Label
                {
                    Location = new Point(12, 54),
                    Size = new Size(422, 20),
                    Font = this.smallBoldFont,
                    ForeColor = fg,
                    UseMnemonic = false
                };

                System.Action refreshMemInfoLabel = delegate
                {
                    GameClient c = GetActiveClient();
                    int resolved = ResolveEffectiveZenyAddress(c);
                    int unusedCfgAddr;
                    bool custom = FarmCaptureConfig.TryParseHexAddress(this.captureConfig.ZenyAddressHex, out unusedCfgAddr);
                    lblMemResolved.Text = resolved != 0
                        ? string.Format(
                            CultureInfo.InvariantCulture,
                            "{0}: 0x{1:X8} ({2})",
                            LocalizationManager.T("aureum_farm.mem_addr_label").TrimEnd(':'),
                            resolved,
                            custom ? LocalizationManager.T("aureum_farm.mem_custom_tag") : LocalizationManager.T("aureum_farm.mem_auto_tag"))
                        : LocalizationManager.T("aureum_farm.mem_no_addr_short");
                };
                refreshMemInfoLabel();

                Label lblHex = new Label
                {
                    AutoSize = true,
                    Location = new Point(12, 86),
                    Font = this.smallFont,
                    ForeColor = fg,
                    Text = LocalizationManager.T("aureum_farm.mem_addr_label"),
                    UseMnemonic = false
                };

                TextBox txtHex = new TextBox
                {
                    Location = new Point(108, 83),
                    Size = new Size(106, 22),
                    Font = new Font("Consolas", 9F, FontStyle.Regular),
                    Text = this.captureConfig.ZenyAddressHex ?? string.Empty
                };

                Button btnApplyHex = CreateDialogButton(LocalizationManager.T("aureum_farm.mem_apply"), new Point(220, 82), new Size(68, 24), btnBg, fg, border);
                Button btnCopyHex = CreateDialogButton(LocalizationManager.T("aureum_farm.mem_copy"), new Point(294, 82), new Size(64, 24), btnBg, fg, border);
                Button btnAutoReset = CreateDialogButton(LocalizationManager.T("aureum_farm.adv_auto_reset"), new Point(364, 82), new Size(72, 24), btnBg, fg, border);

                Button btnDetectDlg = CreateDialogButton(LocalizationManager.T("aureum_farm.detect_memory") + "...", new Point(12, 124), new Size(170, 28), btnBg, fg, border);
                btnDetectDlg.Font = this.smallBoldFont;

                Label lblDetectHint = new Label
                {
                    Location = new Point(12, 160),
                    Size = new Size(422, 46),
                    Font = this.smallFont,
                    ForeColor = muted,
                    Text = LocalizationManager.T("aureum_farm.adv_detect_hint"),
                    UseMnemonic = false
                };

                btnApplyHex.Click += delegate
                {
                    int addr;
                    if (!FarmCaptureConfig.TryParseHexAddress(txtHex.Text, out addr))
                    {
                        MessageBox.Show(dlg, LocalizationManager.T("aureum_farm.invalid_hex"), LocalizationManager.T("title.warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    string hex = "0x" + addr.ToString("X8");
                    txtHex.Text = hex;
                    this.captureConfig.ZenyAddressHex = hex;
                    FarmStore.SaveConfig(this.captureConfig);
                    GameClient c = GetActiveClient();
                    if (c != null) c.SetZenyAddress(addr);
                    refreshMemInfoLabel();
                    RunSingleReadAsync();
                };

                btnCopyHex.Click += delegate
                {
                    GameClient c = GetActiveClient();
                    int addr = ResolveEffectiveZenyAddress(c);
                    string copyTxt = !string.IsNullOrWhiteSpace(txtHex.Text)
                        ? txtHex.Text.Trim()
                        : (addr != 0 ? "0x" + addr.ToString("X8") : string.Empty);
                    if (string.IsNullOrEmpty(copyTxt)) return;
                    try
                    {
                        Clipboard.SetText(copyTxt);
                        lblMemResolved.Text = LocalizationManager.T("aureum_farm.addr_copied", copyTxt);
                    }
                    catch
                    {
                    }
                };

                btnAutoReset.Click += delegate
                {
                    txtHex.Text = string.Empty;
                    ResetToDefaultAutoMemoryAddress(GetActiveClient());
                    refreshMemInfoLabel();
                    RunSingleReadAsync();
                };

                btnDetectDlg.Click += delegate
                {
                    OpenMemoryDetectorDialog(dlg);
                    txtHex.Text = this.captureConfig.ZenyAddressHex ?? string.Empty;
                    refreshMemInfoLabel();
                };

                pnlMem.Controls.Add(lblMemExplain);
                pnlMem.Controls.Add(lblMemResolved);
                pnlMem.Controls.Add(lblHex);
                pnlMem.Controls.Add(txtHex);
                pnlMem.Controls.Add(btnApplyHex);
                pnlMem.Controls.Add(btnCopyHex);
                pnlMem.Controls.Add(btnAutoReset);
                pnlMem.Controls.Add(btnDetectDlg);
                pnlMem.Controls.Add(lblDetectHint);

                // OCR Configuration Group
                Panel pnlOcr = new Panel
                {
                    Location = new Point(14, 66),
                    Size = new Size(448, 222),
                    BackColor = cardBg,
                    BorderStyle = BorderStyle.FixedSingle,
                    Visible = isOcrInit
                };

                Button btnPickRegion = CreateDialogButton(LocalizationManager.T("aureum_farm.select_region"), new Point(12, 12), new Size(134, 26), btnBg, fg, border);
                btnPickRegion.Font = this.smallBoldFont;
                Button btnPreset1080 = CreateDialogButton(LocalizationManager.T("aureum_farm.preset_1080p"), new Point(152, 12), new Size(116, 26), btnBg, fg, border);
                Button btnTestOcr = CreateDialogButton(LocalizationManager.T("aureum_farm.test_capture"), new Point(274, 12), new Size(160, 26), btnBg, fg, border);

                CheckBox chkRelative = new CheckBox
                {
                    AutoSize = true,
                    Checked = this.captureConfig.RelativeToClientWindow,
                    Location = new Point(12, 46),
                    Font = this.smallFont,
                    ForeColor = fg,
                    Text = LocalizationManager.T("aureum_farm.relative_client")
                };

                Label lblCoords = new Label { Location = new Point(12, 74), AutoSize = true, Font = this.smallFont, ForeColor = fg, Text = "X / Y / L / A:" };
                NumericUpDown nudX = new NumericUpDown { Location = new Point(98, 72), Size = new Size(78, 20), Minimum = 0, Maximum = 7680, Value = ClampDecimal(this.captureConfig.CropX, 0, 7680), Font = this.smallFont };
                NumericUpDown nudY = new NumericUpDown { Location = new Point(182, 72), Size = new Size(78, 20), Minimum = 0, Maximum = 4320, Value = ClampDecimal(this.captureConfig.CropY, 0, 4320), Font = this.smallFont };
                NumericUpDown nudW = new NumericUpDown { Location = new Point(266, 72), Size = new Size(78, 20), Minimum = 12, Maximum = 800, Value = ClampDecimal(this.captureConfig.CropW, 12, 800), Font = this.smallFont };
                NumericUpDown nudH = new NumericUpDown { Location = new Point(350, 72), Size = new Size(84, 20), Minimum = 8, Maximum = 200, Value = ClampDecimal(this.captureConfig.CropH, 8, 200), Font = this.smallFont };

                Label lblThresh = new Label { Location = new Point(12, 102), AutoSize = true, Font = this.smallFont, ForeColor = fg, Text = LocalizationManager.T("aureum_farm.threshold") };
                NumericUpDown nudThresh = new NumericUpDown { Location = new Point(98, 100), Size = new Size(64, 20), Minimum = 20, Maximum = 240, Value = ClampDecimal(this.captureConfig.Threshold, 20, 240), Font = this.smallFont };
                CheckBox chkAutoThresh = new CheckBox { AutoSize = true, Checked = this.captureConfig.AutoThreshold, Location = new Point(172, 101), Font = this.smallFont, ForeColor = fg, Text = LocalizationManager.T("aureum_farm.auto_threshold") };
                CheckBox chkInvert = new CheckBox { AutoSize = true, Checked = this.captureConfig.InvertColors, Location = new Point(244, 101), Font = this.smallFont, ForeColor = fg, Text = LocalizationManager.T("aureum_farm.invert_ocr") };

                PictureBox pbOcrPrev = new PictureBox
                {
                    Location = new Point(12, 130),
                    Size = new Size(422, 78),
                    BorderStyle = BorderStyle.FixedSingle,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = dark ? Color.FromArgb(16, 11, 3) : Color.FromArgb(250, 244, 226)
                };
                this.modalPreviewBox = pbOcrPrev;

                bool syncingOcr = false;
                System.Action syncOcrThresholdEnabled = delegate
                {
                    bool manual = !chkAutoThresh.Checked;
                    nudThresh.Enabled = manual;
                    chkInvert.Enabled = manual;
                };
                syncOcrThresholdEnabled();

                EventHandler ocrChanged = delegate
                {
                    if (syncingOcr) return;
                    this.captureConfig.RelativeToClientWindow = chkRelative.Checked;
                    this.captureConfig.CropX = (int)nudX.Value;
                    this.captureConfig.CropY = (int)nudY.Value;
                    this.captureConfig.CropW = (int)nudW.Value;
                    this.captureConfig.CropH = (int)nudH.Value;
                    this.captureConfig.Threshold = (int)nudThresh.Value;
                    this.captureConfig.AutoThreshold = chkAutoThresh.Checked;
                    this.captureConfig.InvertColors = chkInvert.Checked;
                    syncOcrThresholdEnabled();
                    FarmStore.SaveConfig(this.captureConfig);
                };

                chkRelative.CheckedChanged += ocrChanged;
                nudX.ValueChanged += ocrChanged;
                nudY.ValueChanged += ocrChanged;
                nudW.ValueChanged += ocrChanged;
                nudH.ValueChanged += ocrChanged;
                nudThresh.ValueChanged += ocrChanged;
                chkAutoThresh.CheckedChanged += ocrChanged;
                chkInvert.CheckedChanged += ocrChanged;

                btnPickRegion.Click += delegate
                {
                    dlg.Hide();
                    try
                    {
                        OnSelectRegionClicked();
                        syncingOcr = true;
                        chkRelative.Checked = this.captureConfig.RelativeToClientWindow;
                        nudX.Value = ClampDecimal(this.captureConfig.CropX, 0, 7680);
                        nudY.Value = ClampDecimal(this.captureConfig.CropY, 0, 4320);
                        nudW.Value = ClampDecimal(this.captureConfig.CropW, 12, 800);
                        nudH.Value = ClampDecimal(this.captureConfig.CropH, 8, 200);
                        syncingOcr = false;
                    }
                    finally
                    {
                        if (!dlg.IsDisposed) dlg.Show();
                    }
                };

                btnPreset1080.Click += delegate
                {
                    this.captureConfig.Apply1080pPreset();
                    syncingOcr = true;
                    chkRelative.Checked = this.captureConfig.RelativeToClientWindow;
                    nudX.Value = ClampDecimal(this.captureConfig.CropX, 0, 7680);
                    nudY.Value = ClampDecimal(this.captureConfig.CropY, 0, 4320);
                    nudW.Value = ClampDecimal(this.captureConfig.CropW, 12, 800);
                    nudH.Value = ClampDecimal(this.captureConfig.CropH, 8, 200);
                    syncingOcr = false;
                    FarmStore.SaveConfig(this.captureConfig);
                    SetSourceMode("ocr", true);
                    RunSingleReadAsync();
                };

                btnTestOcr.Click += delegate
                {
                    SetSourceMode("ocr", true);
                    RunSingleReadAsync();
                };

                pnlOcr.Controls.Add(btnPickRegion);
                pnlOcr.Controls.Add(btnPreset1080);
                pnlOcr.Controls.Add(btnTestOcr);
                pnlOcr.Controls.Add(chkRelative);
                pnlOcr.Controls.Add(lblCoords);
                pnlOcr.Controls.Add(nudX);
                pnlOcr.Controls.Add(nudY);
                pnlOcr.Controls.Add(nudW);
                pnlOcr.Controls.Add(nudH);
                pnlOcr.Controls.Add(lblThresh);
                pnlOcr.Controls.Add(nudThresh);
                pnlOcr.Controls.Add(chkAutoThresh);
                pnlOcr.Controls.Add(chkInvert);
                pnlOcr.Controls.Add(pbOcrPrev);

                rbMemory.CheckedChanged += delegate
                {
                    if (!rbMemory.Checked) return;
                    pnlMem.Visible = true;
                    pnlOcr.Visible = false;
                    SetSourceMode("memory", true);
                    refreshMemInfoLabel();
                };

                rbOcr.CheckedChanged += delegate
                {
                    if (!rbOcr.Checked) return;
                    pnlMem.Visible = false;
                    pnlOcr.Visible = true;
                    SetSourceMode("ocr", true);
                };

                Button btnCloseDlg = CreateDialogButton(LocalizationManager.T("title.close"), new Point(372, 298), new Size(90, 28), btnBg, fg, border);
                btnCloseDlg.DialogResult = DialogResult.OK;
                btnCloseDlg.Font = this.boldFont;

                dlg.Controls.Add(rbMemory);
                dlg.Controls.Add(rbOcr);
                dlg.Controls.Add(pnlMem);
                dlg.Controls.Add(pnlOcr);
                dlg.Controls.Add(btnCloseDlg);
                dlg.AcceptButton = btnCloseDlg;

                try
                {
                    dlg.ShowDialog(this);
                }
                finally
                {
                    this.modalPreviewBox = null;
                    if (pbOcrPrev.Image != null)
                    {
                        pbOcrPrev.Image.Dispose();
                        pbOcrPrev.Image = null;
                    }
                }
            }
        }

        private static Button CreateDialogButton(string text, Point location, Size size, Color back, Color fore, Color border)
        {
            Button b = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Location = location,
                Size = size,
                Text = text,
                BackColor = back,
                ForeColor = fore,
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = border;
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private static decimal ClampDecimal(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private void OpenMemoryDetectorDialog(IWin32Window owner = null)
        {
            GameClient client = GetActiveClient();
            if (client == null || !client.HasMemorySupport || !client.IsProcessAlive())
            {
                MessageBox.Show(
                    owner ?? this,
                    LocalizationManager.T("aureum_farm.detect_need_client"),
                    LocalizationManager.T("title.warning"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            using (Form dlg = new Form())
            {
                dlg.Text = LocalizationManager.T("aureum_farm.detect_title");
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(416, 304);

                Label lblStep1 = new Label
                {
                    Text = LocalizationManager.T("aureum_farm.detect_step1"),
                    Location = new Point(12, 10),
                    AutoSize = true,
                    Font = this.boldFont,
                    UseMnemonic = false
                };
                TextBox txtVal1 = new TextBox
                {
                    Location = new Point(12, 30),
                    Size = new Size(254, 23),
                    Font = this.regularFont
                };
                Button btnScan1 = new Button
                {
                    Text = LocalizationManager.T("aureum_farm.detect_btn_scan"),
                    Location = new Point(274, 29),
                    Size = new Size(130, 25),
                    Font = this.boldFont
                };

                Label lblStep2 = new Label
                {
                    Text = LocalizationManager.T("aureum_farm.detect_step2"),
                    Location = new Point(12, 62),
                    AutoSize = true,
                    Font = this.smallFont,
                    UseMnemonic = false
                };
                TextBox txtVal2 = new TextBox
                {
                    Location = new Point(12, 80),
                    Size = new Size(254, 23),
                    Font = this.regularFont,
                    Enabled = false
                };
                Button btnScan2 = new Button
                {
                    Text = LocalizationManager.T("aureum_farm.detect_btn_refine"),
                    Location = new Point(274, 79),
                    Size = new Size(130, 25),
                    Font = this.smallBoldFont,
                    Enabled = false
                };

                Label lblStatus = new Label
                {
                    Text = LocalizationManager.T("aureum_farm.detect_hint_initial"),
                    Location = new Point(12, 110),
                    Size = new Size(392, 18),
                    Font = this.smallFont,
                    UseMnemonic = false
                };

                ListBox lstCandidates = new ListBox
                {
                    Location = new Point(12, 132),
                    Size = new Size(392, 124),
                    Font = new Font("Consolas", 8.5F, FontStyle.Regular)
                };

                Button btnRefreshVals = new Button
                {
                    Text = LocalizationManager.T("aureum_farm.detect_refresh"),
                    Location = new Point(12, 266),
                    Size = new Size(124, 26),
                    Font = this.smallFont,
                    Enabled = false
                };
                Button btnUse = new Button
                {
                    Text = LocalizationManager.T("aureum_farm.detect_use"),
                    Location = new Point(204, 266),
                    Size = new Size(116, 26),
                    Font = this.boldFont,
                    Enabled = false
                };
                Button btnCancel = new Button
                {
                    Text = LocalizationManager.T("title.no"),
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(326, 266),
                    Size = new Size(78, 26),
                    Font = this.regularFont
                };

                List<int> currentCandidates = new List<int>();
                int hpAddr = client.CurrentHpAddress;

                System.Action populateCandidates = delegate
                {
                    lstCandidates.Items.Clear();
                    int limit = Math.Min(120, currentCandidates.Count);
                    for (int i = 0; i < limit; i++)
                    {
                        int addr = currentCandidates[i];
                        int liveVal;
                        bool readOk = client.TryReadInt32At(addr, out liveVal);
                        long offset = hpAddr > 0 ? ((long)addr - hpAddr) : 0;
                        string offsetTag = hpAddr > 0
                            ? (offset >= 0 ? ("HP +0x" + offset.ToString("X")) : ("HP -0x" + Math.Abs(offset).ToString("X")))
                            : "-";
                        string valStr = readOk ? FarmSessionTracker.FormatZeny(liveVal) + " z" : "?";
                        lstCandidates.Items.Add(string.Format(CultureInfo.InvariantCulture, "0x{0:X8}  ({1,-11})  =  {2}", addr, offsetTag, valStr));
                    }

                    if (lstCandidates.Items.Count > 0)
                    {
                        lstCandidates.SelectedIndex = 0;
                        btnUse.Enabled = true;
                        btnRefreshVals.Enabled = true;
                    }
                    else
                    {
                        btnUse.Enabled = false;
                        btnRefreshVals.Enabled = false;
                    }
                };

                btnScan1.Click += delegate
                {
                    long parsed;
                    if (!FarmDigitOcr.TryParseZenyText(txtVal1.Text, out parsed) || parsed < 0 || parsed > int.MaxValue)
                    {
                        MessageBox.Show(dlg, LocalizationManager.T("aureum_farm.invalid_zeny"), LocalizationManager.T("title.warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    btnScan1.Enabled = false;
                    dlg.Cursor = Cursors.WaitCursor;
                    try
                    {
                        currentCandidates = client.ScanMemoryForZenyCandidates((int)parsed);
                        populateCandidates();
                        txtVal2.Enabled = currentCandidates.Count > 0;
                        btnScan2.Enabled = currentCandidates.Count > 0;
                        lblStatus.Text = LocalizationManager.T("aureum_farm.detect_found_count", currentCandidates.Count);
                        if (currentCandidates.Count == 1)
                        {
                            lblStatus.Text = LocalizationManager.T("aureum_farm.detect_found_exact");
                        }
                    }
                    finally
                    {
                        dlg.Cursor = Cursors.Default;
                        btnScan1.Enabled = true;
                    }
                };

                btnScan2.Click += delegate
                {
                    long parsed2;
                    if (!FarmDigitOcr.TryParseZenyText(txtVal2.Text, out parsed2) || parsed2 < 0 || parsed2 > int.MaxValue)
                    {
                        MessageBox.Show(dlg, LocalizationManager.T("aureum_farm.invalid_zeny"), LocalizationManager.T("title.warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    currentCandidates = client.FilterZenyCandidates(currentCandidates, (int)parsed2);
                    populateCandidates();
                    lblStatus.Text = currentCandidates.Count == 1
                        ? LocalizationManager.T("aureum_farm.detect_found_exact")
                        : LocalizationManager.T("aureum_farm.detect_found_count", currentCandidates.Count);
                };

                btnRefreshVals.Click += delegate { populateCandidates(); };

                System.Action applyChosen = delegate
                {
                    int idx = lstCandidates.SelectedIndex;
                    if (idx < 0 || idx >= currentCandidates.Count) return;

                    int chosenAddr = currentCandidates[idx];
                    string hex = "0x" + chosenAddr.ToString("X8");
                    client.SetZenyAddress(chosenAddr);
                    this.captureConfig.ZenyAddressHex = hex;
                    SetSourceMode("memory", true);
                    RunSingleReadAsync();

                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };

                btnUse.Click += delegate { applyChosen(); };
                lstCandidates.DoubleClick += delegate { applyChosen(); };

                dlg.Controls.Add(lblStep1);
                dlg.Controls.Add(txtVal1);
                dlg.Controls.Add(btnScan1);
                dlg.Controls.Add(lblStep2);
                dlg.Controls.Add(txtVal2);
                dlg.Controls.Add(btnScan2);
                dlg.Controls.Add(lblStatus);
                dlg.Controls.Add(lstCandidates);
                dlg.Controls.Add(btnRefreshVals);
                dlg.Controls.Add(btnUse);
                dlg.Controls.Add(btnCancel);
                dlg.AcceptButton = btnScan1;
                dlg.CancelButton = btnCancel;

                dlg.ShowDialog(owner ?? this);
            }
        }

        private bool TryResolveCaptureScreenRect(out Rectangle screenRect, out bool attachedToClient)
        {
            attachedToClient = false;
            int w = Math.Max(8, this.captureConfig.CropW);
            int h = Math.Max(6, this.captureConfig.CropH);
            int x = this.captureConfig.CropX;
            int y = this.captureConfig.CropY;

            if (this.captureConfig.RelativeToClientWindow)
            {
                IntPtr hwnd = GetAttachedClientHandle();
                if (hwnd != IntPtr.Zero && !IsIconic(hwnd))
                {
                    POINT pt = new POINT { X = 0, Y = 0 };
                    RECT cr;
                    if (GetClientRect(hwnd, out cr) && ClientToScreen(hwnd, ref pt) && (cr.Right - cr.Left) > 0)
                    {
                        attachedToClient = true;
                        screenRect = new Rectangle(pt.X + x, pt.Y + y, w, h);
                        return true;
                    }
                }
            }

            screenRect = new Rectangle(x, y, w, h);
            return true;
        }

        private void OnSelectRegionClicked()
        {
            Form topHost = this.FindForm();
            try
            {
                using (ScreenRegionSelectorForm selector = new ScreenRegionSelectorForm(LocalizationManager.T("aureum_farm.selector_hint")))
                {
                    if (selector.ShowDialog(topHost) == DialogResult.OK && !selector.SelectedScreenRectangle.IsEmpty)
                    {
                        Rectangle sel = selector.SelectedScreenRectangle;
                        int saveX = sel.X;
                        int saveY = sel.Y;

                        if (this.captureConfig.RelativeToClientWindow)
                        {
                            IntPtr hwnd = GetAttachedClientHandle();
                            POINT pt = new POINT { X = 0, Y = 0 };
                            if (hwnd != IntPtr.Zero && !IsIconic(hwnd) && ClientToScreen(hwnd, ref pt))
                            {
                                saveX = sel.X - pt.X;
                                saveY = sel.Y - pt.Y;
                            }
                            else
                            {
                                this.captureConfig.RelativeToClientWindow = false;
                            }
                        }

                        this.captureConfig.CropX = Math.Max(0, saveX);
                        this.captureConfig.CropY = Math.Max(0, saveY);
                        this.captureConfig.CropW = sel.Width;
                        this.captureConfig.CropH = sel.Height;
                        FarmStore.SaveConfig(this.captureConfig);

                        RunSingleReadAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("AureumFarmForm", "Region selector error", ex);
            }
        }

        private void OnStartStopClicked(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            if (this.tracker.IsRunning)
            {
                this.tracker.Stop(now);
            }
            else
            {
                this.tracker.Start(now);
                ApplyTownAutoPauseIfNeeded();
                RunSingleReadAsync();
            }
            RefreshStatsDisplay();
        }

        private void OnPauseResumeClicked(object sender, EventArgs e)
        {
            this.tracker.TogglePause(DateTime.UtcNow);
            RefreshStatsDisplay();
        }

        private void OnResetClicked(object sender, EventArgs e)
        {
            this.tracker.Reset(DateTime.UtcNow, true);
            this.customStatusNotice = LocalizationManager.T("aureum_farm.status_reset");
            this.customStatusNoticeIsWarning = false;
            RefreshStatsDisplay();
        }

        private void OnAddLootClicked(object sender, EventArgs e)
        {
            string input;
            if (!ShowZenyInputDialog(
                LocalizationManager.T("aureum_farm.add_loot_title"),
                LocalizationManager.T("aureum_farm.add_loot_prompt"),
                "",
                out input))
            {
                return;
            }

            long val;
            if (!FarmDigitOcr.TryParseZenyText(input, out val) || val == 0)
            {
                MessageBox.Show(this, LocalizationManager.T("aureum_farm.invalid_zeny"), LocalizationManager.T("title.warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            this.tracker.AddExtraLoot(val);
            RefreshStatsDisplay();
        }

        private void OnManualZenyClicked(object sender, EventArgs e)
        {
            long seedVal = this.tracker.CurrentZeny > 0 ? this.tracker.CurrentZeny : (this.hasPassiveLiveZeny ? this.passiveLiveZeny : 0);
            string input;
            if (!ShowZenyInputDialog(
                LocalizationManager.T("aureum_farm.manual_zeny_title"),
                LocalizationManager.T("aureum_farm.manual_zeny_prompt"),
                seedVal > 0 ? seedVal.ToString(CultureInfo.InvariantCulture) : "",
                out input))
            {
                return;
            }

            long val;
            if (!FarmDigitOcr.TryParseZenyText(input, out val) || val < 0)
            {
                MessageBox.Show(this, LocalizationManager.T("aureum_farm.invalid_zeny"), LocalizationManager.T("title.warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            this.tracker.SetManualCurrentZeny(val, DateTime.UtcNow);
            this.passiveLiveZeny = val;
            this.hasPassiveLiveZeny = true;
            this.customStatusNotice = LocalizationManager.T("aureum_farm.status_manual", FarmSessionTracker.FormatZeny(val));
            this.customStatusNoticeIsWarning = false;
            RefreshStatsDisplay();
        }

        private void OnSaveSessionClicked(object sender, EventArgs e)
        {
            FarmSessionRecord rec = this.tracker.BuildSessionRecord(this.liveCharacterName, this.liveMapCode, DateTime.UtcNow);
            if (rec.ElapsedSeconds < 1 && rec.ZenyGained == 0 && rec.ExtraLootZeny == 0)
            {
                MessageBox.Show(this, LocalizationManager.T("aureum_farm.nothing_to_save"), LocalizationManager.T("title.warning"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            FarmStore.AddSession(rec);
            this.savedSessions = FarmStore.LoadSessions();
            RefreshHistoryGrid();
            this.btnSubHistory.Text = LocalizationManager.T("aureum_farm.sub_history", this.savedSessions.Count);
            this.customStatusNotice = LocalizationManager.T("aureum_farm.status_saved");
            this.customStatusNoticeIsWarning = false;
            RefreshStatsDisplay();
        }

        private void RunSingleReadAsync()
        {
            if (string.Equals(this.activeSourceMode, "memory", StringComparison.OrdinalIgnoreCase))
            {
                ReadMemoryZenyNow();
            }
            else
            {
                RunSingleOcrCaptureAsync();
            }
        }

        private void ReadMemoryZenyNow()
        {
            RefreshPassiveClientState();
            GameClient client = GetActiveClient();
            if (client == null || !client.HasMemorySupport || !client.IsProcessAlive())
            {
                this.customStatusNotice = string.Empty;
                this.customStatusNoticeIsWarning = false;
                RefreshStatsDisplay();
                return;
            }

            int effAddr = ResolveEffectiveZenyAddress(client);
            if (effAddr == 0)
            {
                this.customStatusNotice = LocalizationManager.T("aureum_farm.mem_need_detect");
                this.customStatusNoticeIsWarning = true;
                RefreshStatsDisplay();
                return;
            }

            long zeny;
            if (client.TryReadZeny(out zeny))
            {
                this.passiveLiveZeny = zeny;
                this.hasPassiveLiveZeny = true;
                this.customStatusNotice = string.Empty;
                this.customStatusNoticeIsWarning = false;

                bool glitch;
                if (this.tracker.IsRunning && !this.tracker.IsEffectivelyPaused)
                {
                    this.tracker.FeedReading(zeny, 1.0, DateTime.UtcNow, out glitch, true);
                }
            }
            else
            {
                this.customStatusNotice = LocalizationManager.T("aureum_farm.mem_read_fail", "0x" + effAddr.ToString("X8"));
                this.customStatusNoticeIsWarning = true;
            }

            RefreshStatsDisplay();
        }

        private void RunSingleOcrCaptureAsync()
        {
            if (Interlocked.CompareExchange(ref this.isOcrBusy, 1, 0) != 0)
            {
                return;
            }

            Rectangle rect;
            bool attached;
            if (!TryResolveCaptureScreenRect(out rect, out attached))
            {
                Interlocked.Exchange(ref this.isOcrBusy, 0);
                return;
            }

            FarmOcrOptions opts = new FarmOcrOptions
            {
                Threshold = this.captureConfig.Threshold,
                AutoThreshold = this.captureConfig.AutoThreshold,
                InvertColors = this.captureConfig.InvertColors,
                ScaleFactor = 3
            };

            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap crop = null;
                FarmOcrResult ocrRes = null;
                string errMsg = null;

                try
                {
                    crop = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(crop))
                    {
                        g.CopyFromScreen(rect.Location, Point.Empty, rect.Size);
                    }
                    ocrRes = FarmDigitOcr.RecognizeZeny(crop, opts);
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                }
                finally
                {
                    if (crop != null) crop.Dispose();
                }

                if (this.IsDisposed || !this.IsHandleCreated)
                {
                    if (ocrRes != null) ocrRes.Dispose();
                    Interlocked.Exchange(ref this.isOcrBusy, 0);
                    return;
                }

                try
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        try
                        {
                            if (!this.IsDisposed)
                            {
                                ApplyOcrResultOnUi(ocrRes, errMsg);
                            }
                            else if (ocrRes != null)
                            {
                                ocrRes.Dispose();
                            }
                        }
                        finally
                        {
                            Interlocked.Exchange(ref this.isOcrBusy, 0);
                        }
                    });
                }
                catch
                {
                    if (ocrRes != null) ocrRes.Dispose();
                    Interlocked.Exchange(ref this.isOcrBusy, 0);
                }
            });
        }

        private void ApplyOcrResultOnUi(FarmOcrResult ocrRes, string errMsg)
        {
            if (ocrRes != null && ocrRes.PreviewBitmap != null && this.modalPreviewBox != null && !this.modalPreviewBox.IsDisposed)
            {
                Image old = this.modalPreviewBox.Image;
                this.modalPreviewBox.Image = ocrRes.PreviewBitmap;
                ocrRes.PreviewBitmap = null;
                if (old != null) old.Dispose();
            }

            if (errMsg != null)
            {
                this.customStatusNotice = LocalizationManager.T("aureum_farm.status_error", errMsg);
                this.customStatusNoticeIsWarning = true;
                if (ocrRes != null) ocrRes.Dispose();
                RefreshStatsDisplay();
                return;
            }

            if (ocrRes != null && ocrRes.Success)
            {
                this.passiveLiveZeny = ocrRes.ParsedZeny;
                this.hasPassiveLiveZeny = true;
                bool glitch = false;
                if (this.tracker.IsRunning && !this.tracker.IsEffectivelyPaused)
                {
                    this.tracker.FeedReading(ocrRes.ParsedZeny, ocrRes.AverageConfidence, DateTime.UtcNow, out glitch, false);
                }

                if (glitch)
                {
                    this.customStatusNotice = LocalizationManager.T("aureum_farm.status_glitch", FarmSessionTracker.FormatZeny(ocrRes.ParsedZeny));
                    this.customStatusNoticeIsWarning = true;
                }
                else
                {
                    this.customStatusNotice = string.Empty;
                    this.customStatusNoticeIsWarning = false;
                }
            }
            else
            {
                this.customStatusNotice = LocalizationManager.T("aureum_farm.status_no_digits");
                this.customStatusNoticeIsWarning = true;
            }

            if (ocrRes != null) ocrRes.Dispose();
            RefreshStatsDisplay();
        }

        private void RefreshStatsDisplay()
        {
            if (this.IsDisposed) return;

            DateTime now = DateTime.UtcNow;
            double totalPerHr = this.tracker.GetTotalProfitPerHour(now);
            long totalProfit = this.tracker.TotalProfit;
            TimeSpan elapsed = this.tracker.GetElapsed(now);

            string rateStr = FarmSessionTracker.FormatZeny((long)Math.Round(totalPerHr)) + " z/h";
            string shortStr = "(" + FarmSessionTracker.FormatShortPerHour(totalPerHr) + ")";
            string timeStr = FarmSessionTracker.FormatDuration(elapsed);

            this.lblZphBig.Text = rateStr;
            this.lblZphShort.Text = shortStr;
            this.lblTimerBig.Text = timeStr;

            string mapStr = string.IsNullOrEmpty(this.liveMapCode) ? "-" : this.liveMapCode;
            this.lblSubStats.Text = LocalizationManager.T(
                "aureum_farm.sub_stats_clean",
                FarmSessionTracker.FormatZeny(this.tracker.ZenyGained),
                FarmSessionTracker.FormatZeny(this.tracker.ExtraLootZeny),
                mapStr);

            bool dark = ThemeManager.IsDarkMode;
            Color green = dark ? Color.FromArgb(88, 224, 134) : Color.FromArgb(22, 138, 66);
            Color amber = dark ? Color.FromArgb(245, 190, 74) : Color.FromArgb(182, 108, 12);
            Color muted = dark ? Color.FromArgb(158, 144, 112) : Color.FromArgb(118, 102, 74);

            if (!this.tracker.IsRunning)
            {
                this.lblStateBadge.Text = LocalizationManager.T("aureum_farm.badge_stopped");
                this.lblStateBadge.ForeColor = muted;
                this.lblZphBig.ForeColor = muted;
            }
            else if (this.tracker.AutoPausedInTown)
            {
                this.lblStateBadge.Text = LocalizationManager.T("aureum_farm.badge_town");
                this.lblStateBadge.ForeColor = amber;
                this.lblZphBig.ForeColor = amber;
            }
            else if (this.tracker.IsPaused)
            {
                this.lblStateBadge.Text = LocalizationManager.T("aureum_farm.badge_paused");
                this.lblStateBadge.ForeColor = amber;
                this.lblZphBig.ForeColor = amber;
            }
            else
            {
                this.lblStateBadge.Text = LocalizationManager.T("aureum_farm.badge_running");
                this.lblStateBadge.ForeColor = green;
                this.lblZphBig.ForeColor = green;
            }

            if (this.tracker.IsRunning)
            {
                this.btnStartStop.Text = "\u25A0  " + LocalizationManager.T("aureum_farm.stop");
                this.btnStartStop.BackColor = dark ? Color.FromArgb(148, 42, 42) : Color.FromArgb(186, 48, 48);
                this.btnStartStop.ForeColor = Color.White;
                this.btnStartStop.FlatAppearance.BorderColor = dark ? Color.FromArgb(212, 84, 84) : Color.FromArgb(142, 32, 32);
            }
            else
            {
                this.btnStartStop.Text = "\u25B6  " + LocalizationManager.T("aureum_farm.start");
                this.btnStartStop.BackColor = dark ? Color.FromArgb(212, 175, 55) : Color.FromArgb(184, 138, 28);
                this.btnStartStop.ForeColor = dark ? Color.FromArgb(18, 12, 3) : Color.White;
                this.btnStartStop.FlatAppearance.BorderColor = dark ? Color.FromArgb(244, 217, 122) : Color.FromArgb(148, 108, 16);
            }

            this.btnPauseResume.Enabled = this.tracker.IsRunning;
            this.btnPauseResume.Invalidate();
            this.farmToolTip.SetToolTip(
                this.btnPauseResume,
                LocalizationManager.T(this.tracker.IsPaused ? "aureum_farm.resume" : "aureum_farm.pause"));

            GameClient client = GetActiveClient();
            bool memConnected = client != null && client.HasMemorySupport && client.IsProcessAlive();
            bool isOcr = string.Equals(this.activeSourceMode, "ocr", StringComparison.OrdinalIgnoreCase);

            if (this.playerStatusDot != null)
            {
                this.playerStatusDot.BackColor = memConnected ? green : amber;
            }

            if (!string.IsNullOrWhiteSpace(this.liveCharacterName))
            {
                this.lblCharName.Text = this.liveCharacterName;
            }
            else if (memConnected && client != null && !string.IsNullOrWhiteSpace(client.ProcessName))
            {
                this.lblCharName.Text = client.ProcessName;
            }
            else
            {
                this.lblCharName.Text = LocalizationManager.T("aureum_farm.waiting_game");
            }

            this.lblMapInfo.Text = LocalizationManager.T("aureum_farm.map_label", mapStr);

            if (!string.IsNullOrEmpty(this.customStatusNotice))
            {
                this.lblSimpleStatus.Text = this.customStatusNotice;
                this.lblSimpleStatus.ForeColor = this.customStatusNoticeIsWarning ? amber : green;
            }
            else if (isOcr)
            {
                this.lblSimpleStatus.Text = LocalizationManager.T("aureum_farm.status_ocr_ready");
                this.lblSimpleStatus.ForeColor = muted;
            }
            else if (memConnected)
            {
                this.lblSimpleStatus.Text = LocalizationManager.T("aureum_farm.status_auto_ready");
                this.lblSimpleStatus.ForeColor = green;
            }
            else
            {
                this.lblSimpleStatus.Text = LocalizationManager.T("aureum_farm.status_auto_waiting");
                this.lblSimpleStatus.ForeColor = muted;
            }

            long displayZeny = this.tracker.CurrentZeny > 0
                ? this.tracker.CurrentZeny
                : (this.hasPassiveLiveZeny ? this.passiveLiveZeny : 0);
            bool hasBalance = this.tracker.StartZeny.HasValue || this.hasPassiveLiveZeny;

            this.lblLiveZeny.Text = hasBalance
                ? (FarmSessionTracker.FormatZeny(displayZeny) + " z")
                : "- z";
            this.lblLiveZeny.ForeColor = hasBalance ? green : muted;

            if (this.tracker.StartZeny.HasValue)
            {
                this.lblSessionDelta.Text = LocalizationManager.T(
                    "aureum_farm.session_delta",
                    FarmSessionTracker.FormatZeny(this.tracker.StartZeny.Value),
                    (this.tracker.ZenyGained >= 0 ? "+" : "") + FarmSessionTracker.FormatZeny(this.tracker.ZenyGained));
            }
            else
            {
                this.lblSessionDelta.Text = LocalizationManager.T("aureum_farm.session_delta_idle");
            }

            if (this.miniHud != null && !this.miniHud.IsDisposed && this.miniHud.Visible)
            {
                string hudDetails = LocalizationManager.T(
                    "aureum_farm.hud_details",
                    FarmSessionTracker.FormatZeny(totalProfit),
                    timeStr);
                this.miniHud.UpdateMetrics(rateStr, shortStr, hudDetails, this.tracker.IsRunning, this.tracker.IsEffectivelyPaused);
            }
        }

        public void ToggleMiniHud()
        {
            if (this.miniHud == null || this.miniHud.IsDisposed)
            {
                this.miniHud = new FarmMiniHudForm();
                this.miniHud.PauseToggleRequested += delegate
                {
                    if (!this.tracker.IsRunning)
                    {
                        this.tracker.Start(DateTime.UtcNow);
                    }
                    else
                    {
                        this.tracker.TogglePause(DateTime.UtcNow);
                    }
                    RefreshStatsDisplay();
                };
                this.miniHud.CloseRequested += delegate { RefreshStatsDisplay(); };
                this.miniHud.PositionChanged += delegate
                {
                    if (this.miniHud != null && !this.miniHud.IsDisposed)
                    {
                        this.captureConfig.HudX = this.miniHud.Location.X;
                        this.captureConfig.HudY = this.miniHud.Location.Y;
                        FarmStore.SaveConfig(this.captureConfig);
                    }
                };

                if (this.captureConfig.HudX >= 0 && this.captureConfig.HudY >= 0)
                {
                    this.miniHud.Location = new Point(this.captureConfig.HudX, this.captureConfig.HudY);
                }
                else
                {
                    Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                    this.miniHud.Location = new Point(wa.Right - this.miniHud.Width - 24, wa.Top + 24);
                }
            }

            if (this.miniHud.Visible)
            {
                this.miniHud.Hide();
            }
            else
            {
                this.miniHud.ApplyTheme(ThemeManager.IsDarkMode);
                this.miniHud.Show();
                RefreshStatsDisplay();
            }
        }

        private void RefreshHistoryGrid()
        {
            this.dgvHistory.Rows.Clear();
            long sumProfit = 0;
            double maxRate = 0;

            for (int i = 0; i < this.savedSessions.Count; i++)
            {
                FarmSessionRecord r = this.savedSessions[i];
                if (r == null) continue;
                long total = r.ZenyGained + r.ExtraLootZeny;
                sumProfit += total;
                if (r.TotalZenyPerHour > maxRate) maxRate = r.TotalZenyPerHour;

                string place = (!string.IsNullOrEmpty(r.MapName) && r.MapName != "-")
                    ? (r.MapName + " (" + r.CharacterName + ")")
                    : r.CharacterName;
                string dur = FarmSessionTracker.FormatDuration(TimeSpan.FromSeconds(Math.Max(0, r.ElapsedSeconds)));
                string profit = FarmSessionTracker.FormatZeny(total) + " z";
                string rate = FarmSessionTracker.FormatZeny((long)Math.Round(r.TotalZenyPerHour)) + " z/h";

                int idx = this.dgvHistory.Rows.Add(r.TimestampIso, place, dur, profit, rate);
                this.dgvHistory.Rows[idx].Tag = r.Id;
            }

            this.btnSubHistory.Text = LocalizationManager.T("aureum_farm.sub_history", this.savedSessions.Count);
            this.lblHistorySummary.Text = LocalizationManager.T(
                "aureum_farm.history_summary",
                this.savedSessions.Count,
                FarmSessionTracker.FormatZeny(sumProfit),
                FarmSessionTracker.FormatShortPerHour(maxRate));

            bool hasRows = this.savedSessions.Count > 0;
            this.btnExportCsv.Enabled = hasRows;
            this.btnDeleteSession.Enabled = hasRows;
            this.btnClearHistory.Enabled = hasRows;
        }

        private void OnExportCsvClicked(object sender, EventArgs e)
        {
            if (this.savedSessions.Count == 0) return;
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV (*.csv)|*.csv";
                sfd.FileName = "AureumFarm_" + DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture) + ".csv";
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    FarmStore.ExportSessionsCsv(sfd.FileName, this.savedSessions);
                    MessageBox.Show(this, LocalizationManager.T("aureum_farm.export_ok", Path.GetFileName(sfd.FileName)), "AureumFarm", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, LocalizationManager.T("title.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnDeleteSessionClicked(object sender, EventArgs e)
        {
            if (this.dgvHistory.SelectedRows.Count == 0) return;
            string id = this.dgvHistory.SelectedRows[0].Tag as string;
            if (string.IsNullOrEmpty(id)) return;

            if (FarmStore.DeleteSession(id))
            {
                this.savedSessions = FarmStore.LoadSessions();
                RefreshHistoryGrid();
            }
        }

        private void OnClearHistoryClicked(object sender, EventArgs e)
        {
            if (this.savedSessions.Count == 0) return;
            if (MessageBox.Show(this, LocalizationManager.T("aureum_farm.confirm_clear"), LocalizationManager.T("title.warning"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }
            FarmStore.ClearSessions();
            this.savedSessions = new List<FarmSessionRecord>();
            RefreshHistoryGrid();
        }

        private bool ShowZenyInputDialog(string title, string prompt, string initialValue, out string resultText)
        {
            resultText = null;
            using (Form dlg = new Form())
            {
                dlg.Text = title;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(310, 122);

                Label lbl = new Label { Text = prompt, Location = new Point(14, 14), AutoSize = true, Font = this.regularFont, UseMnemonic = false };
                TextBox txt = new TextBox { Text = initialValue ?? "", Location = new Point(14, 38), Size = new Size(282, 23), Font = this.regularFont };
                Button btnOk = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(140, 78), Size = new Size(74, 26), Font = this.boldFont };
                Button btnCancel = new Button { Text = LocalizationManager.T("title.no"), DialogResult = DialogResult.Cancel, Location = new Point(222, 78), Size = new Size(74, 26), Font = this.regularFont };

                dlg.Controls.Add(lbl);
                dlg.Controls.Add(txt);
                dlg.Controls.Add(btnOk);
                dlg.Controls.Add(btnCancel);
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;

                if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                resultText = txt.Text != null ? txt.Text.Trim() : "";
                return true;
            }
        }

        public void ApplyLocalizedTexts()
        {
            this.btnSubMonitor.Text = LocalizationManager.T("aureum_farm.sub_monitor");
            this.btnSubHistory.Text = LocalizationManager.T("aureum_farm.sub_history", this.savedSessions.Count);
            this.btnToggleHud.Text = LocalizationManager.T("aureum_farm.mini_hud");
            this.btnSaveSession.Text = LocalizationManager.T("aureum_farm.save_session");

            this.btnAddLoot.Text = LocalizationManager.T("aureum_farm.add_loot");
            this.btnManualZeny.Text = LocalizationManager.T("aureum_farm.manual_zeny");
            this.lblInterval.Text = LocalizationManager.T("aureum_farm.interval_s");
            this.chkPauseInTown.Text = LocalizationManager.T("aureum_farm.pause_in_town");
            this.btnOpenConfig.Text = LocalizationManager.T("aureum_farm.configure_reading");
            this.lblZenyCaption.Text = LocalizationManager.T("aureum_farm.zeny_caption");

            this.btnExportCsv.Text = LocalizationManager.T("aureum_farm.export_csv");
            this.btnDeleteSession.Text = LocalizationManager.T("aureum_farm.delete_session");
            this.btnClearHistory.Text = LocalizationManager.T("aureum_farm.clear_history");

            this.dgvHistory.Columns["colDate"].HeaderText = LocalizationManager.T("aureum_farm.col_date");
            this.dgvHistory.Columns["colPlace"].HeaderText = LocalizationManager.T("aureum_farm.col_place");
            this.dgvHistory.Columns["colDuration"].HeaderText = LocalizationManager.T("aureum_farm.col_duration");
            this.dgvHistory.Columns["colProfit"].HeaderText = LocalizationManager.T("aureum_farm.col_profit");
            this.dgvHistory.Columns["colRate"].HeaderText = LocalizationManager.T("aureum_farm.col_rate");

            this.farmToolTip.SetToolTip(this.btnStartStop, LocalizationManager.T("tooltip.aureum_farm_start"));
            this.farmToolTip.SetToolTip(this.btnResetFarm, LocalizationManager.T("tooltip.aureum_farm_reset"));
            this.farmToolTip.SetToolTip(this.btnAddLoot, LocalizationManager.T("tooltip.aureum_farm_loot"));
            this.farmToolTip.SetToolTip(this.btnManualZeny, LocalizationManager.T("tooltip.aureum_farm_manual"));
            this.farmToolTip.SetToolTip(this.btnToggleHud, LocalizationManager.T("tooltip.aureum_farm_hud"));
            this.farmToolTip.SetToolTip(this.chkPauseInTown, LocalizationManager.T("tooltip.aureum_farm_town"));
            this.farmToolTip.SetToolTip(this.btnSettings, LocalizationManager.T("tooltip.aureum_farm_settings"));
            this.farmToolTip.SetToolTip(this.btnOpenConfig, LocalizationManager.T("tooltip.aureum_farm_settings"));
            this.farmToolTip.SetToolTip(this.btnRefreshNow, LocalizationManager.T("tooltip.aureum_farm_refresh"));

            RefreshStatsDisplay();
            RefreshHistoryGrid();
        }

        public void ApplyCustomThemeStyling()
        {
            bool dark = ThemeManager.IsDarkMode;
            Color cardBg = dark ? Color.FromArgb(30, 21, 7) : Color.FromArgb(255, 252, 243);
            Color border = dark ? Color.FromArgb(89, 66, 20) : Color.FromArgb(212, 192, 152);
            Color dividerColor = dark ? Color.FromArgb(68, 50, 16) : Color.FromArgb(224, 208, 174);
            Color secondaryBtnBg = dark ? Color.FromArgb(44, 31, 10) : Color.FromArgb(245, 234, 204);
            Color secondaryBtnFore = dark ? Color.FromArgb(238, 224, 190) : Color.FromArgb(46, 32, 12);
            Color secondaryBtnBorder = dark ? Color.FromArgb(98, 72, 24) : Color.FromArgb(196, 174, 132);

            ModernCardPanel[] cards = new ModernCardPanel[] { this.cardStats, this.cardPlayer };
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] != null)
                {
                    cards[i].BackColor = cardBg;
                    cards[i].BorderColor = border;
                }
            }

            if (this.pnlStatsDivider != null)
            {
                this.pnlStatsDivider.BackColor = dividerColor;
            }
            if (this.pnlPlayerVerticalDivider != null)
            {
                this.pnlPlayerVerticalDivider.BackColor = dividerColor;
            }

            Button[] secondaryButtons = new Button[]
            {
                this.btnToggleHud,
                this.btnSaveSession,
                this.btnSettings,
                this.btnPauseResume,
                this.btnResetFarm,
                this.btnAddLoot,
                this.btnManualZeny,
                this.btnOpenConfig,
                this.btnRefreshNow,
                this.btnExportCsv,
                this.btnDeleteSession,
                this.btnClearHistory
            };
            for (int i = 0; i < secondaryButtons.Length; i++)
            {
                Button b = secondaryButtons[i];
                if (b == null) continue;
                b.FlatStyle = FlatStyle.Flat;
                b.BackColor = secondaryBtnBg;
                b.ForeColor = secondaryBtnFore;
                b.FlatAppearance.BorderColor = secondaryBtnBorder;
                b.FlatAppearance.BorderSize = 1;
            }

            if (this.dgvHistory != null)
            {
                Color bg = dark ? Color.FromArgb(26, 18, 6) : Color.FromArgb(255, 253, 246);
                Color gridColor = dark ? Color.FromArgb(72, 52, 18) : Color.FromArgb(218, 200, 162);
                Color headerBg = dark ? Color.FromArgb(46, 33, 10) : Color.FromArgb(242, 229, 194);
                Color headerFore = dark ? Color.FromArgb(244, 217, 122) : Color.FromArgb(62, 44, 16);
                Color textFore = dark ? Color.FromArgb(236, 224, 192) : Color.FromArgb(42, 30, 14);
                Color selBg = dark ? Color.FromArgb(74, 54, 16) : Color.FromArgb(236, 216, 162);

                this.dgvHistory.BackgroundColor = bg;
                this.dgvHistory.GridColor = gridColor;
                this.dgvHistory.ColumnHeadersDefaultCellStyle.BackColor = headerBg;
                this.dgvHistory.ColumnHeadersDefaultCellStyle.ForeColor = headerFore;
                this.dgvHistory.ColumnHeadersDefaultCellStyle.SelectionBackColor = headerBg;
                this.dgvHistory.ColumnHeadersDefaultCellStyle.SelectionForeColor = headerFore;
                this.dgvHistory.ColumnHeadersDefaultCellStyle.Font = this.smallBoldFont;
                this.dgvHistory.DefaultCellStyle.BackColor = bg;
                this.dgvHistory.DefaultCellStyle.ForeColor = textFore;
                this.dgvHistory.DefaultCellStyle.Font = this.smallFont;
                this.dgvHistory.DefaultCellStyle.SelectionBackColor = selBg;
                this.dgvHistory.DefaultCellStyle.SelectionForeColor = textFore;
            }

            if (this.miniHud != null && !this.miniHud.IsDisposed)
            {
                this.miniHud.ApplyTheme(dark);
            }

            RefreshStatsDisplay();
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            ApplyCustomThemeStyling();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (this.uiTickTimer != null)
                {
                    this.uiTickTimer.Stop();
                    this.uiTickTimer.Dispose();
                    this.uiTickTimer = null;
                }
                if (this.captureTimer != null)
                {
                    this.captureTimer.Stop();
                    this.captureTimer.Dispose();
                    this.captureTimer = null;
                }
                if (this.miniHud != null && !this.miniHud.IsDisposed)
                {
                    this.miniHud.Dispose();
                    this.miniHud = null;
                }
                if (this.farmToolTip != null)
                {
                    this.farmToolTip.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}

