using System;
using System.Drawing;
using System.Windows.Forms;

namespace AureumFarm.Utils
{
    public static class ThemeManager
    {
        public const string PRESERVE_COLORS_TAG = "preserveColors";
        public const string TAG_CANVAS = "themeCanvas";
        public const string TAG_TOPBAR = "themeTopbar";
        public const string TAG_MUTED_TEXT = "themeMuted";
        public const string TAG_ACCENT_TEXT = "themeAccent";

        // AureumRO Light Mode — Warm Parchment & Antique Gold
        private static readonly Color LightBackground = Color.FromArgb(253, 248, 232);
        private static readonly Color LightCanvas = Color.FromArgb(242, 232, 204);
        private static readonly Color LightSurface = Color.FromArgb(248, 238, 209);
        private static readonly Color LightInputBack = Color.FromArgb(255, 251, 237);
        private static readonly Color LightButtonBack = Color.FromArgb(248, 238, 209);
        private static readonly Color LightButtonHover = Color.FromArgb(239, 224, 180);
        private static readonly Color LightButtonBorder = Color.FromArgb(168, 145, 105);
        private static readonly Color LightCardBorder = Color.FromArgb(212, 192, 152);
        private static readonly Color LightText = Color.FromArgb(42, 30, 14);
        private static readonly Color LightMutedText = Color.FromArgb(113, 90, 59);
        private static readonly Color LightAccent = Color.FromArgb(160, 129, 35);
        private static readonly Color LightDivider = Color.FromArgb(212, 192, 152);

        // AureumRO Dark Mode — Obsidian & Royal Gold
        private static readonly Color DarkBackground = Color.FromArgb(30, 21, 6);
        private static readonly Color DarkCanvas = Color.FromArgb(11, 7, 1);
        private static readonly Color DarkSurface = Color.FromArgb(27, 19, 4);
        private static readonly Color DarkInputBack = Color.FromArgb(42, 29, 8);
        private static readonly Color DarkButtonBack = Color.FromArgb(46, 32, 9);
        private static readonly Color DarkButtonHover = Color.FromArgb(74, 52, 14);
        private static readonly Color DarkButtonBorder = Color.FromArgb(138, 104, 32);
        private static readonly Color DarkCardBorder = Color.FromArgb(89, 66, 20);
        private static readonly Color DarkText = Color.FromArgb(243, 234, 208);
        private static readonly Color DarkMutedText = Color.FromArgb(179, 160, 121);
        private static readonly Color DarkAccent = Color.FromArgb(244, 217, 122);
        private static readonly Color DarkDivider = Color.FromArgb(71, 52, 15);

        public static bool IsDarkMode { get; private set; }

        public static Color GetCanvasColor(bool darkMode)
        {
            return darkMode ? DarkCanvas : LightCanvas;
        }

        public static Color GetCardColor(bool darkMode)
        {
            return darkMode ? DarkBackground : LightBackground;
        }

        public static Color GetDefaultTextColor()
        {
            return IsDarkMode ? DarkText : LightText;
        }

        public static void ApplyTheme(Control root, bool darkMode)
        {
            IsDarkMode = darkMode;
            if (root == null || root.IsDisposed) return;

            root.SuspendLayout();
            try
            {
                FontManager.ApplyFontTree(root);
                ApplyControlTheme(root, darkMode);
            }
            finally
            {
                root.ResumeLayout(true);
            }
        }

        private static void ApplyControlTheme(Control control, bool darkMode)
        {
            if (control == null || control.IsDisposed) return;

            string tag = control.Tag as string;
            bool preserve = string.Equals(tag, PRESERVE_COLORS_TAG, StringComparison.Ordinal);

            if (!preserve)
            {
                if (control is SegmentedTabButton)
                {
                    ((SegmentedTabButton)control).ApplyTheme(darkMode);
                }
                else if (control is ThemeToggleButton)
                {
                    ((ThemeToggleButton)control).ApplyTheme(darkMode);
                }
                else if (control is ModernCardPanel)
                {
                    ModernCardPanel card = (ModernCardPanel)control;
                    card.BackColor = darkMode ? DarkBackground : LightBackground;
                    card.ForeColor = darkMode ? DarkText : LightText;
                    card.BorderColor = darkMode ? DarkCardBorder : LightCardBorder;
                }
                else if (control is Form)
                {
                    control.BackColor = string.Equals(tag, TAG_CANVAS, StringComparison.Ordinal)
                        ? (darkMode ? DarkCanvas : LightCanvas)
                        : (darkMode ? DarkBackground : LightBackground);
                    control.ForeColor = darkMode ? DarkText : LightText;
                }
                else if (control is Panel)
                {
                    if (control.Height <= 2 || control.Width <= 2)
                    {
                        control.BackColor = darkMode ? DarkDivider : LightDivider;
                    }
                    else if (string.Equals(tag, TAG_CANVAS, StringComparison.Ordinal))
                    {
                        control.BackColor = darkMode ? DarkCanvas : LightCanvas;
                        control.ForeColor = darkMode ? DarkText : LightText;
                    }
                    else if (string.Equals(tag, TAG_TOPBAR, StringComparison.Ordinal))
                    {
                        control.BackColor = darkMode ? DarkSurface : LightSurface;
                        control.ForeColor = darkMode ? DarkText : LightText;
                    }
                    else
                    {
                        control.BackColor = darkMode ? DarkBackground : LightBackground;
                        control.ForeColor = darkMode ? DarkText : LightText;
                    }
                }
                else if (control is Button)
                {
                    Button btn = (Button)control;
                    btn.FlatStyle = FlatStyle.Flat;
                    btn.FlatAppearance.BorderSize = 1;
                    if (btn.Image == null && !string.IsNullOrEmpty(btn.Text))
                    {
                        btn.Padding = Padding.Empty;
                        btn.TextAlign = ContentAlignment.MiddleCenter;
                        btn.UseCompatibleTextRendering = false;
                    }
                    if (darkMode)
                    {
                        btn.FlatAppearance.BorderColor = DarkButtonBorder;
                        btn.FlatAppearance.MouseOverBackColor = DarkButtonHover;
                        btn.BackColor = DarkButtonBack;
                        btn.ForeColor = DarkText;
                    }
                    else
                    {
                        btn.FlatAppearance.BorderColor = LightButtonBorder;
                        btn.FlatAppearance.MouseOverBackColor = LightButtonHover;
                        btn.BackColor = LightButtonBack;
                        btn.ForeColor = LightText;
                    }
                }
                else if (control is TextBox || control is NumericUpDown || control is ComboBox || control is ListBox)
                {
                    control.BackColor = darkMode ? DarkInputBack : LightInputBack;
                    control.ForeColor = darkMode ? DarkText : LightText;
                }
                else if (control is DataGridView)
                {
                    DataGridView grid = (DataGridView)control;
                    grid.BackgroundColor = darkMode ? DarkSurface : LightCanvas;
                    grid.GridColor = darkMode ? DarkDivider : LightDivider;
                    grid.DefaultCellStyle.BackColor = darkMode ? DarkInputBack : LightInputBack;
                    grid.DefaultCellStyle.ForeColor = darkMode ? DarkText : LightText;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = darkMode ? DarkSurface : LightSurface;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = darkMode ? DarkAccent : LightText;
                    grid.EnableHeadersVisualStyles = !darkMode;
                }
                else if (control is Label)
                {
                    if (string.Equals(tag, TAG_MUTED_TEXT, StringComparison.Ordinal))
                    {
                        control.ForeColor = darkMode ? DarkMutedText : LightMutedText;
                    }
                    else if (string.Equals(tag, TAG_ACCENT_TEXT, StringComparison.Ordinal))
                    {
                        control.ForeColor = darkMode ? DarkAccent : LightAccent;
                    }
                    else
                    {
                        control.ForeColor = darkMode ? DarkText : LightText;
                    }
                }
                else if (control is CheckBox || control is RadioButton)
                {
                    control.ForeColor = darkMode ? DarkText : LightText;
                }
            }

            foreach (Control child in control.Controls)
            {
                ApplyControlTheme(child, darkMode);
            }
        }
    }
}
