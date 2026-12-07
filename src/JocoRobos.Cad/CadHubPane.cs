using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace JocoRobos.Cad
{
    /// <summary>
    /// The CAD Hub panel: an update line when a newer CAD Hub is out, a short confirmation after an insert or a tool, the FRCDesignLib
    /// parts browser filling the rest, and a small footer (Diagnostics, the version).
    /// </summary>
    internal sealed class CadHubPane : UserControl
    {
        private readonly ToolTip tips = new ToolTip { AutoPopDelay = 20000 };
        private readonly Label update = Caption(9f, FontStyle.Bold, Color.RoyalBlue);
        private readonly Button install = new Button { Text = "Install update", Height = 30, AutoSize = true, Margin = new Padding(0, 2, 0, 4), FlatStyle = FlatStyle.System };
        private readonly Label flash = Caption(9f, FontStyle.Bold, Color.ForestGreen);
        private readonly FlowLayoutPanel top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10, 6, 10, 0), Margin = new Padding(0) };
        private readonly FrcLibraryPanel library;

        internal CadHubPane(Action<FrcItem, Dictionary<string, string>, int> insert, Action installUpdate, Action diagnostics)
        {
            BackColor = SystemColors.Window;
            install.Click += (s, e) => installUpdate();
            top.Controls.Add(update);
            top.Controls.Add(install);
            top.Controls.Add(flash);
            library = new FrcLibraryPanel(insert, LocalFrc.Shared) { Dock = DockStyle.Fill };

            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Padding = new Padding(10, 4, 10, 5), Margin = new Padding(0) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var report = new LinkLabel { Text = "Diagnostics", AutoSize = true, LinkBehavior = LinkBehavior.HoverUnderline,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.25f) };
            report.LinkClicked += (s, e) => diagnostics();
            tips.SetToolTip(report, "Something wrong? Copies a report (no keys or passwords) to send to whoever helps you");
            footer.Controls.Add(report, 0, 0);
            var version = new Label { AutoSize = true, Anchor = AnchorStyles.Right, ForeColor = SystemColors.GrayText,
                Text = Updater.Current + (Updater.IsDevelopmentBuild ? " (dev)" : ""), Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8f) };
            tips.SetToolTip(version, "CAD Hub " + Updater.Current);
            footer.Controls.Add(version, 1, 0);

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = SystemColors.Window };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(top, 0, 0);
            grid.Controls.Add(library, 0, 1);
            grid.Controls.Add(new Panel { Dock = DockStyle.Fill, Height = 1, Margin = new Padding(0), BackColor = Color.FromArgb(226, 229, 233) }, 0, 2);
            grid.Controls.Add(footer, 0, 3);
            Controls.Add(grid);
            grid.Resize += (s, e) =>
            {
                int width = Math.Max(150, grid.ClientSize.Width - top.Padding.Horizontal);
                update.MaximumSize = flash.MaximumSize = new Size(width, 0);
            };
            Show(null, null);
        }

        /// <summary>updateText: "CAD Hub 2.1.0 is available." or null; flashText: a confirmation or null.</summary>
        internal void Show(string updateText, string flashText)
        {
            top.SuspendLayout();
            update.Text = updateText ?? "";
            update.Visible = install.Visible = updateText != null;
            flash.Text = flashText ?? "";
            flash.Visible = !String.IsNullOrEmpty(flashText);
            top.Visible = update.Visible || flash.Visible;
            top.ResumeLayout();
        }

        internal void FocusSearch() { library.FocusSearch(); }

        private static Label Caption(float size, FontStyle style, Color color)
        {
            return new Label { AutoSize = true, MaximumSize = new Size(230, 0), Margin = new Padding(0, 2, 0, 2),
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, size, style), ForeColor = color };
        }
    }
}
