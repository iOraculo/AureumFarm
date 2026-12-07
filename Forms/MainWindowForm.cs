using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using AureumFarm.Model;
using AureumFarm.Utils;

namespace AureumFarm.Forms
{
    public sealed class MainWindowForm : Form
    {
        private readonly FarmCaptureConfig config;
        private readonly List<ServerProfile> supportedServers;
        private readonly ToolTip topToolTip;

        private Panel panelTopBar;
        private Panel pnlTopDivider;
        private Label lblBrand;
        private Label lblProcess;
        private ComboBox cmbProcess;
        private Button btnRefreshProc;
        private Button btnLangToggle;
        private ThemeToggleButton btnThemeToggle;
        private Panel panelContentHost;

        private AureumFarmForm farmForm;
        private GameClient activeClient;
        private bool isPopulatingProcesses;

        public MainWindowForm()
        {
            this.config = FarmStore.LoadConfig();
            this.supportedServers = GameClient.LoadSupportedServers();
            LocalizationManager.SetLanguage(this.config.Language);

            this.Text = LocalizationManager.T("app.title");
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(724, 386);
            this.DoubleBuffered = true;
            this.Tag = ThemeManager.TAG_CANVAS;

            TryLoadWindowIcon();

            this.topToolTip = new ToolTip
            {
                AutoPopDelay = 6000,
                InitialDelay = 300,
                ReshowDelay = 150,
                ShowAlways = true
            };

            BuildUi();
            ApplyTheme(this.config.DarkMode, false);
            ApplyLocalizedTexts();
            RefreshProcessList(true);
        }

        private void TryLoadWindowIcon()
        {
            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "aureumfarm.ico");
                if (File.Exists(icoPath))
                {
                    this.Icon = new Icon(icoPath);
                }
            }
            catch
            {
            }
        }

        private void BuildUi()
        {
            this.panelTopBar = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(724, 44),
                Tag = ThemeManager.TAG_TOPBAR
            };

            this.lblBrand = new Label
            {
                AutoSize = false,
                Font = FontManager.Get(11.5F, FontStyle.Bold),
                Location = new Point(12, 8),
                Size = new Size(146, 28),
                Text = "$  AureumFarm",
                TextAlign = ContentAlignment.MiddleLeft,
                Tag = ThemeManager.TAG_ACCENT_TEXT,
                UseMnemonic = false
            };

            this.lblProcess = new Label
            {
                AutoSize = false,
                Font = FontManager.Get(8.5F, FontStyle.Bold),
                Location = new Point(168, 12),
                Size = new Size(74, 20),
                Text = "Cliente RO:",
                TextAlign = ContentAlignment.MiddleRight,
                Tag = ThemeManager.TAG_MUTED_TEXT,
                UseMnemonic = false
            };

            this.cmbProcess = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = FontManager.Get(8.5F, FontStyle.Regular),
                Location = new Point(248, 10),
                Size = new Size(320, 24)
            };
            this.cmbProcess.SelectedIndexChanged += OnProcessSelected;

            this.btnRefreshProc = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = FontManager.Get(9.5F, FontStyle.Bold),
                Location = new Point(574, 9),
                Size = new Size(32, 26),
                Text = string.Empty,
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnRefreshProc.Paint += PaintRefreshGlyph;
            this.btnRefreshProc.Click += (s, e) => RefreshProcessList(false);

            this.btnLangToggle = new Button
            {
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = FontManager.Get(8.5F, FontStyle.Bold),
                Location = new Point(628, 9),
                Size = new Size(42, 26),
                Text = "PT",
                UseMnemonic = false,
                UseVisualStyleBackColor = false
            };
            this.btnLangToggle.Click += OnLanguageToggled;

            this.btnThemeToggle = new ThemeToggleButton
            {
                Location = new Point(676, 9),
                Size = new Size(36, 26)
            };
            this.btnThemeToggle.Click += (s, e) => ApplyTheme(!ThemeManager.IsDarkMode, true);

            this.pnlTopDivider = new Panel
            {
                Location = new Point(0, 44),
                Size = new Size(724, 1)
            };

            this.panelTopBar.Controls.Add(this.lblBrand);
            this.panelTopBar.Controls.Add(this.lblProcess);
            this.panelTopBar.Controls.Add(this.cmbProcess);
            this.panelTopBar.Controls.Add(this.btnRefreshProc);
            this.panelTopBar.Controls.Add(this.btnLangToggle);
            this.panelTopBar.Controls.Add(this.btnThemeToggle);

            this.panelContentHost = new Panel
            {
                Location = new Point(8, 51),
                Size = new Size(708, 329),
                Tag = ThemeManager.TAG_CANVAS
            };

            this.farmForm = new AureumFarmForm(this.config);
            this.farmForm.TopLevel = false;
            this.farmForm.FormBorderStyle = FormBorderStyle.None;
            this.farmForm.Dock = DockStyle.Fill;
            this.panelContentHost.Controls.Add(this.farmForm);
            this.farmForm.Show();

            this.Controls.Add(this.panelTopBar);
            this.Controls.Add(this.pnlTopDivider);
            this.Controls.Add(this.panelContentHost);
        }

        private void PaintRefreshGlyph(object sender, PaintEventArgs e)
        {
            Button btn = sender as Button;
            if (btn == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = btn.Width / 2.0F;
            float cy = btn.Height / 2.0F;
            float rad = 5.5F;

            using (Pen pen = new Pen(btn.ForeColor, 1.8F))
            using (SolidBrush br = new SolidBrush(btn.ForeColor))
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

        private void RefreshProcessList(bool autoAttachKnown)
        {
            int previousPid = this.activeClient != null ? this.activeClient.ProcessId : -1;
            List<ProcessEntry> entries = GameClient.EnumerateCandidateProcesses(this.supportedServers);

            this.isPopulatingProcesses = true;
            try
            {
                this.cmbProcess.Items.Clear();
                if (entries.Count == 0)
                {
                    this.cmbProcess.Items.Add(LocalizationManager.T("app.no_process"));
                    this.cmbProcess.SelectedIndex = 0;
                    DetachClient();
                    return;
                }

                int selectIndex = -1;
                for (int i = 0; i < entries.Count; i++)
                {
                    this.cmbProcess.Items.Add(entries[i]);
                    if (previousPid > 0 && entries[i].ProcessId == previousPid)
                    {
                        selectIndex = i;
                    }
                    else if (selectIndex < 0 && autoAttachKnown && entries[i].IsKnownServer)
                    {
                        selectIndex = i;
                    }
                }

                if (selectIndex >= 0)
                {
                    this.cmbProcess.SelectedIndex = selectIndex;
                }
                else
                {
                    this.cmbProcess.SelectedIndex = -1;
                }
            }
            finally
            {
                this.isPopulatingProcesses = false;
            }

            if (this.cmbProcess.SelectedItem is ProcessEntry)
            {
                AttachToEntry((ProcessEntry)this.cmbProcess.SelectedItem);
            }
        }

        private void OnProcessSelected(object sender, EventArgs e)
        {
            if (this.isPopulatingProcesses) return;
            ProcessEntry entry = this.cmbProcess.SelectedItem as ProcessEntry;
            if (entry != null)
            {
                AttachToEntry(entry);
            }
        }

        private void AttachToEntry(ProcessEntry entry)
        {
            if (this.activeClient != null && this.activeClient.ProcessId == entry.ProcessId && this.activeClient.IsProcessAlive())
            {
                return;
            }

            DetachClient();
            GameClient client = GameClient.Attach(entry.ProcessId, this.supportedServers);
            this.activeClient = client;
            if (this.farmForm != null && !this.farmForm.IsDisposed)
            {
                this.farmForm.SetActiveClient(client);
            }
        }

        private void DetachClient()
        {
            if (this.farmForm != null && !this.farmForm.IsDisposed)
            {
                this.farmForm.SetActiveClient(null);
            }
            if (this.activeClient != null)
            {
                this.activeClient.Dispose();
                this.activeClient = null;
            }
        }

        private void OnLanguageToggled(object sender, EventArgs e)
        {
            string nextLang = LocalizationManager.IsPortuguese
                ? LocalizationManager.LANG_EN_US
                : LocalizationManager.LANG_PT_BR;
            LocalizationManager.SetLanguage(nextLang);
            this.config.Language = nextLang;
            FarmStore.SaveConfig(this.config);
            ApplyLocalizedTexts();
        }

        private void ApplyTheme(bool darkMode, bool persist)
        {
            ThemeManager.ApplyTheme(this, darkMode);
            if (this.farmForm != null && !this.farmForm.IsDisposed)
            {
                this.farmForm.ApplyCustomThemeStyling();
            }

            if (persist)
            {
                this.config.DarkMode = darkMode;
                FarmStore.SaveConfig(this.config);
            }
        }

        private void ApplyLocalizedTexts()
        {
            this.Text = LocalizationManager.T("app.title");
            this.lblProcess.Text = LocalizationManager.T("app.process_label");
            this.btnLangToggle.Text = LocalizationManager.IsPortuguese ? "PT" : "EN";
            this.topToolTip.SetToolTip(this.btnRefreshProc, LocalizationManager.T("app.refresh_processes"));
            this.topToolTip.SetToolTip(this.btnThemeToggle, LocalizationManager.T("app.toggle_theme"));
            this.topToolTip.SetToolTip(this.btnLangToggle, LocalizationManager.T("app.toggle_lang"));

            if (this.farmForm != null && !this.farmForm.IsDisposed)
            {
                this.farmForm.ApplyLocalizedTexts();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            DetachClient();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DetachClient();
                if (this.topToolTip != null)
                {
                    this.topToolTip.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
