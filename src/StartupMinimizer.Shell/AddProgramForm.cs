using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>
/// Adds a program Windows does not start by itself: one that another program opens. The user
/// points at a window of it, or at its file.
/// </summary>
internal sealed class AddProgramForm : ScaledForm
{
    private readonly ListView list = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
    };

    public AddProgramForm(WindowsEnvironment environment)
    {
        Text = UiText.AddTitle;
        ClientSize = Scaled(640, 380);
        MinimumSize = Scaled(480, 300);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;

        list.Columns.Add(UiText.ProgramColumn, LogicalToDeviceUnits(220));
        list.Columns.Add(UiText.TitleColumn, LogicalToDeviceUnits(380));

        foreach (var window in environment.TopLevelWindows().Where(window => window.IsEligible))
        {
            var title = WindowsEnvironment.TitleOf(window.Handle);

            if (title.Length > 0
                && !string.Equals(window.Identity.ProgramPath, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)
                && ProgramIdentity.OfWindow(window.Identity) is { } identity)
            {
                var name = ProgramNames.Of(identity, window.Identity.ProgramPath, title);
                list.Items.Add(new ListViewItem([name, title]) { Tag = new ProgramRule(name, identity, EntryId: null) });
            }
        }

        var add = Fitted(new Button { Text = UiText.Add, Enabled = false });
        var browse = Fitted(new Button { Text = UiText.Browse });
        var cancel = Fitted(new Button { Text = UiText.Cancel, DialogResult = DialogResult.Cancel });

        list.SelectedIndexChanged += (_, _) => add.Enabled = list.SelectedItems.Count > 0;
        list.DoubleClick += (_, _) => ChooseSelected();
        add.Click += (_, _) => ChooseSelected();
        browse.Click += (_, _) => ChooseFile();
        AcceptButton = add;
        CancelButton = cancel;

        var buttons = AlignedRow(browse, add, cancel);
        buttons.Anchor = AnchorStyles.Right;
        list.Margin = ScaledPadding(4, 4, 4, 4);

        var height = add.PreferredSize.Height + LogicalToDeviceUnits(6);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = ScaledPadding(10, 6, 10, 6) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        layout.Controls.Add(AlignedRow(new Label { Text = UiText.AddInstructions, AutoSize = true }));
        layout.Controls.Add(list);
        layout.Controls.Add(buttons);
        Controls.Add(layout);
    }

    public ProgramRule? Chosen { get; private set; }

    private void ChooseSelected()
    {
        if (list.SelectedItems is [ListViewItem { Tag: ProgramRule rule }])
        {
            Choose(rule);
        }
    }

    private void ChooseFile()
    {
        // The shortcut itself is what is wanted: it can say more than the file it points at.
        using var dialog = new OpenFileDialog { Filter = UiText.BrowseFilter, DereferenceLinks = false };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var target = Path.GetExtension(dialog.FileName).Equals(".lnk", StringComparison.OrdinalIgnoreCase)
            ? Shortcut.TargetOf(dialog.FileName)
            : new LaunchTarget(dialog.FileName);

        if (StartupInventory.IdentityOf(target) is { } identity)
        {
            Choose(new ProgramRule(Path.GetFileNameWithoutExtension(dialog.FileName), identity, EntryId: null));
            return;
        }

        MessageBox.Show(this, UiText.CannotBeRecognized, UiText.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void Choose(ProgramRule rule)
    {
        Chosen = rule;
        DialogResult = DialogResult.OK;
    }
}
