using GHelper.UI;

namespace GHelper.Battery;

internal sealed class HomeWifiDialog : RForm
{
    public string[] Profiles { get; private set; } = [];
    public bool Automatic { get; private set; }

    public HomeWifiDialog(string[] profiles, bool enabled)
    {
        SuspendLayout();
        Text = "Home Wi-Fi";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = ShowIcon = MaximizeBox = MinimizeBox = false;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(420, 304);

        var automatic = new CheckBox
        {
            Text = "&Automatic charge limit", AccessibleName = "Automatic charge limit",
            Checked = enabled, AutoSize = true, Margin = Padding.Empty
        };
        var description = new FluentCaption
        {
            Text = "Charge to 80% on these networks and 100% elsewhere.",
            AutoSize = true, Margin = new Padding(0, 4, 0, 18)
        };
        var label = new Label
        {
            Text = "&Home Wi-Fi names", AutoSize = true, Margin = new Padding(0, 0, 0, 6)
        };
        var names = new RTextBox
        {
            AccessibleName = "Home Wi-Fi names", AccessibleDescription = "Enter one network name per line.",
            Multiline = true, AcceptsReturn = true, WordWrap = false, ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill, Margin = Padding.Empty, Lines = profiles
        };
        var hint = new FluentCaption { AutoSize = true, Margin = new Padding(0, 6, 0, 18) };
        var save = new RButton { Text = "&Save", AccessibleName = "Save", Size = new Size(92, 32), Margin = Padding.Empty };
        var cancel = new RButton
        {
            Text = "&Cancel", AccessibleName = "Cancel", DialogResult = DialogResult.Cancel,
            Size = save.Size, Margin = new Padding(8, 0, 0, 0), Secondary = true
        };
        var buttons = new FlowLayoutPanel
        {
            Anchor = AnchorStyles.Right, AutoSize = true, WrapContents = false, Margin = Padding.Empty
        };
        buttons.Controls.AddRange([save, cancel]);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 6
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int row = 0; row < layout.RowCount; row++)
            layout.RowStyles.Add(row == 3 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        layout.Controls.AddRange([automatic, description, label, names, hint, buttons]);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;

        void ValidateNames()
        {
            save.Enabled = !automatic.Checked || !string.IsNullOrWhiteSpace(names.Text);
            hint.Text = save.Enabled ? "Enter one name per line. Capitalization is ignored."
                : "Enter at least one network name to use automatic limits.";
        }

        names.TextChanged += (_, _) => ValidateNames();
        automatic.CheckedChanged += (_, _) => ValidateNames();
        save.Click += (_, _) =>
        {
            Profiles = names.Lines.Select(line => line.Trim()).Where(line => line.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            Automatic = automatic.Checked;
            DialogResult = DialogResult.OK;
        };
        ValidateNames();
        ResumeLayout(true);
        InitTheme();
    }
}
