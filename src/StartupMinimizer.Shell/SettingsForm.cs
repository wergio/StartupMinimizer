using System.Windows.Forms.VisualStyles;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>Where the user chooses which of the programs that start by themselves to minimize.</summary>
internal sealed class SettingsForm : ScaledForm
{
    private const int MaximizeCell = 1;
    private const int NowCell = 4;
    private const int WindowsCell = 5;

    private readonly WindowsEnvironment environment;
    private readonly Func<Settings, IReadOnlyList<StartupEntry>, bool> save;
    private readonly Func<IReadOnlyList<StartupEntry>, IReadOnlyCollection<WindowIdentity>, Settings> remember;

    private readonly TextBox filter = new() { Anchor = AnchorStyles.Left };
    private readonly Button clearFilter = new() { Text = UiText.ClearFilter, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Enabled = false };
    private readonly Label shownCount = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly ToolTip hints = new();

    /// <summary>Keeps what the programs are doing up to date while the window is open.</summary>
    private readonly System.Windows.Forms.Timer refresh = new() { Interval = 1000 };

    private readonly ListView list = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        CheckBoxes = true,
        FullRowSelect = true,
        MultiSelect = false,
        ShowItemToolTips = true,
        HideSelection = false,
        OwnerDraw = true,
    };

    private readonly CheckBox showSecondary = new() { AutoSize = true };
    private readonly CheckBox startsAtLogon = new() { AutoSize = true };
    private readonly NumericUpDown longestWatch = new()
    {
        Minimum = Settings.ShortestSeconds,
        Maximum = Settings.LongestSeconds,
        Increment = 10,
        AutoSize = true,
    };

    private readonly ComboBox languages = new() { DropDownStyle = ComboBoxStyle.DropDownList };

    private readonly Label status = new() { AutoSize = true, Anchor = AnchorStyles.Left };

    /// <summary>There only when it has something to remove, which is seldom.</summary>
    private readonly Button remove = new() { Visible = false };

    private readonly Settings original;

    /// <summary>What puts each text on the screen, to be done again when the language changes.</summary>
    private readonly List<Action> sayings = [];

    /// <summary>Stays on the one of Windows until the user chooses.</summary>
    private Language? language;

    private IReadOnlyList<StartupEntry> entries = [];

    /// <summary>The rows as they are being edited: the list shows some of them.</summary>
    private List<ProgramListRow> rows = [];

    private readonly Dictionary<string, string> names = [];

    private bool isFilling;

    /// <summary>Whether the last thing done to the list was a click on the box for full screen.</summary>
    private bool clickedOnMaximize;

    public SettingsForm(
        Settings settings,
        WindowsEnvironment environment,
        Func<Settings, IReadOnlyList<StartupEntry>, bool> save,
        Func<IReadOnlyList<StartupEntry>, IReadOnlyCollection<WindowIdentity>, Settings> remember)
    {
        original = settings;
        language = settings.Language;
        this.environment = environment;
        this.save = save;
        this.remember = remember;

        Text = UiText.ProductAndVersion;
        Icon = EmbeddedIcon.LoadForWindow();
        ClientSize = Scaled(1190, 670);
        MinimumSize = Scaled(860, 440);
        StartPosition = FormStartPosition.CenterScreen;

        AddColumn(() => UiText.ProgramColumn, 270);
        AddColumn(() => UiText.MaximizeColumn, 150, HorizontalAlignment.Center);
        AddColumn(() => UiText.SourceColumn, 180);
        AddColumn(() => UiText.StateColumn, 230);
        AddColumn(() => UiText.NowColumn, 195);
        AddColumn(() => UiText.WindowsColumn, 110, HorizontalAlignment.Right);
        list.ItemCheck += OnItemCheck;
        list.MouseDown += OnListMouseDown;
        list.KeyDown += (_, _) => clickedOnMaximize = false;
        list.DrawColumnHeader += (_, e) => e.DrawDefault = true;
        list.DrawSubItem += OnDrawSubItem;
        list.SelectedIndexChanged += (_, _) => ShowWhetherItCanBeRemoved();

        startsAtLogon.Checked = settings.StartsAtLogon;
        longestWatch.Value = settings.LongestWatchSeconds;
        showSecondary.CheckedChanged += (_, _) => Fill();
        filter.Width = LogicalToDeviceUnits(260);
        filter.TextChanged += (_, _) =>
        {
            clearFilter.Enabled = filter.TextLength > 0;
            Fill();
        };
        clearFilter.Click += (_, _) => ClearFilter();
        languages.Width = LogicalToDeviceUnits(120);
        languages.Items.AddRange([.. Languages.All.Select(UiText.NameOf)]);
        languages.SelectedIndex = Languages.All.ToList().IndexOf(UiText.Language);
        languages.SelectedIndexChanged += (_, _) => Speak(Languages.All[languages.SelectedIndex]);
        Say(() => hints.SetToolTip(clearFilter, UiText.ClearFilterHint));
        refresh.Tick += (_, _) => ShowWhatIsHappening();
        remove.Click += (_, _) => RemoveSelected();

        BuildLayout();

        Load += (_, _) =>
        {
            ReadEntries();
            refresh.Start();
        };
    }

    private ProgramListRow? Selected => list.SelectedItems is [ListViewItem { Tag: ProgramListRow row }] ? row : null;

    private Settings Edited => original with
    {
        Rules = [.. rows.Select(row => row.Rule).OfType<ProgramRule>()],
        LongestWatchSeconds = (int)longestWatch.Value,
        StartsAtLogon = startsAtLogon.Checked,
        Language = language,
        KnownEntries = [.. entries.Select(entry => entry.Id)],
        AnnouncedEntries = [],
    };

    /// <summary>Says something that needs no answer.</summary>
    public void Notify(string text) => status.Text = text;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.F:
                filter.Focus();
                filter.SelectAll();
                return true;

            // Otherwise it closes the window, which is not what somebody searching expects.
            case Keys.Escape when filter.TextLength > 0:
                ClearFilter();
                return true;

            default:
                return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            refresh.Dispose();
            hints.Dispose();
        }

        base.Dispose(disposing);
    }

    private void BuildLayout()
    {
        var add = NewButton(() => UiText.AddProgram, AddProgram);
        var saveButton = NewButton(() => UiText.Save, SaveAndClose);
        var cancel = NewButton(() => UiText.Cancel, Close);
        AcceptButton = saveButton;
        CancelButton = cancel;

        var closing = AlignedRow(saveButton, cancel);
        closing.Anchor = AnchorStyles.Right;

        Control[] rows =
        [
            AlignedRow(NewLabel(() => UiText.Instructions)),
            AlignedRow(NewLabel(() => UiText.Filter), filter, clearFilter, shownCount, Saying(showSecondary, () => UiText.ShowSecondary)),
            list,
            AlignedRow(NewLabel(() => UiText.ByHand), add, Saying(Fitted(remove), () => UiText.RemoveProgram)),
            AlignedRow(NewButton(() => UiText.TestNow, TestNow), status),
            AlignedRow(Saying(startsAtLogon, () => UiText.StartsAtLogon)),
            AlignedRow(NewLabel(() => UiText.LongestWatch), longestWatch),
            AlignedRow(NewLabel(() => UiText.LanguageChoice), languages),
            closing,
        ];

        list.Margin = ScaledPadding(4, 4, 4, 4);

        // All as high as the one with a button, or the lines of text would not be evenly spaced.
        var height = add.PreferredSize.Height + LogicalToDeviceUnits(6);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = ScaledPadding(10, 6, 10, 6) };

        foreach (var row in rows)
        {
            layout.RowStyles.Add(row == list ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            layout.Controls.Add(row);
        }

        Controls.Add(layout);

        Label NewLabel(Func<string> text) => Saying(new Label { AutoSize = true }, text);

        Button NewButton(Func<string> text, Action click)
        {
            var button = Saying(Fitted(new Button()), text);
            button.Click += (_, _) => click();
            return button;
        }
    }

    /// <summary>Does what puts a text on the screen, now and whenever the language changes.</summary>
    private void Say(Action saying)
    {
        sayings.Add(saying);
        saying();
    }

    private T Saying<T>(T control, Func<string> text)
        where T : Control
    {
        Say(() => control.Text = text());

        return control;
    }

    private void AddColumn(Func<string> text, int width, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        var column = list.Columns.Add(string.Empty, LogicalToDeviceUnits(width), alignment);
        Say(() => column.Text = text());
    }

    /// <summary>Shows everything in another language, which becomes the chosen one if saved.</summary>
    private void Speak(Language chosen)
    {
        language = chosen;
        UiText.Language = chosen;

        SuspendLayout();
        sayings.ForEach(saying => saying());
        status.Text = string.Empty;
        ResumeLayout();

        Fill();
    }

    private void ReadEntries()
    {
        UseWaitCursor = true;

        var reading = StartupInventory.Read();
        entries = reading.Entries;

        var windows = environment.TopLevelWindows().Where(window => window.IsEligible).Select(window => window.Identity).ToHashSet();
        rows = [.. ProgramListRow.Build(entries, original.WithObservationsOf(remember(entries, windows)))];
        status.Text = string.Join(" ", reading.Problems);

        UseWaitCursor = false;
        Fill();
    }

    private void Fill()
    {
        var windows = environment.TopLevelWindows();
        var processes = WindowsEnvironment.RunningProcesses();

        rows = [.. rows.Select(row => row with { Presence = ProgramPresence.Of(row.Identity, windows, processes) })];

        // Searching looks everywhere: a program that is out of sight is the likeliest to be
        // searched for.
        var isSearching = filter.Text.Trim().Length > 0;

        var shown = rows
            .Select(row => (Row: row, Name: row.Entry is { } entry ? NameOf(entry) : row.Rule!.Name))
            .Where(item => isSearching
                ? TextFilter.Matches(filter.Text, item.Name, item.Row.Entry?.Name, item.Row.Entry?.Target.Executable, item.Row.Identity?.Key)
                : showSecondary.Checked || !item.Row.IsSecondary)
            .OrderBy(item => item.Row.IsSecondary)
            .ThenByDescending(item => item.Row.IsNew)
            .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        isFilling = true;
        list.BeginUpdate();
        list.Items.Clear();

        foreach (var (row, name) in shown)
        {
            list.Items.Add(new ListViewItem(
            [
                name,
                MaximizeText(row),
                row.Entry is { } entry ? UiText.SourceName(entry.Source)
                    : row.Rule is { EntryId: not null } ? UiText.EntryIsGone
                    : UiText.AddedByHand,
                UiText.State(row),
                UiText.Now(row.Presence),
                CountOf(row.Presence),
            ])
            {
                Tag = row,
                Checked = row.IsChosen,
                ForeColor = row.IsSecondary ? SystemColors.GrayText : SystemColors.WindowText,
                ToolTipText = row.Entry is { Target: var target }
                    ? $"{target.Executable ?? target.AppUserModelId} {target.Arguments}".Trim()
                    : row.Identity?.Key,
            });
        }

        list.EndUpdate();
        isFilling = false;

        ShowWhetherItCanBeRemoved();
        shownCount.Text = UiText.Shown(shown.Count, rows.Count);
    }

    /// <summary>
    /// Brings up to date what each program is doing, and nothing else: lines that came and went
    /// by themselves would move under the pointer of the user.
    /// </summary>
    private void ShowWhatIsHappening()
    {
        if (WindowState == FormWindowState.Minimized)
        {
            return;
        }

        var windows = environment.TopLevelWindows();
        var processes = WindowsEnvironment.RunningProcesses();

        foreach (ListViewItem item in list.Items)
        {
            var presence = ProgramPresence.Of(((ProgramListRow)item.Tag!).Identity, windows, processes);

            Write(item.SubItems[NowCell], UiText.Now(presence));
            Write(item.SubItems[WindowsCell], CountOf(presence));
        }

        // Written only when different, or the list would flicker once a second.
        static void Write(ListViewItem.ListViewSubItem cell, string text)
        {
            if (cell.Text != text)
            {
                cell.Text = text;
            }
        }
    }

    private void ClearFilter()
    {
        filter.Clear();
        filter.Focus();
    }

    private static string CountOf(ProgramPresence presence) =>
        presence.Windows == 0 ? string.Empty : presence.Windows.ToString();

    /// <summary>Asked of Windows once: the list is filled again at every letter typed.</summary>
    private string NameOf(StartupEntry entry)
    {
        if (!names.TryGetValue(entry.Id, out var name))
        {
            name = ProgramNames.Of(entry);
            names[entry.Id] = name;
        }

        return name;
    }

    private void OnItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (isFilling || list.Items[e.Index] is not { Tag: ProgramListRow row } item)
        {
            return;
        }

        // Two quick clicks on the other box would reach this one too.
        if (clickedOnMaximize)
        {
            e.NewValue = e.CurrentValue;
            return;
        }

        var chosen = e.NewValue == CheckState.Checked;

        if (chosen && !row.CanBeChosen)
        {
            e.NewValue = CheckState.Unchecked;
            return;
        }

        // A program added by hand keeps its rule when it is turned off, being nowhere else.
        var rule = (row.Entry, chosen) switch
        {
            (null, _) => row.Rule! with { IsEnabled = chosen },
            ({ } entry, true) => new ProgramRule(NameOf(entry), entry.Identity!, entry.Id),
            _ => null,
        };

        Replace(row, row with { Rule = rule }, item);
    }

    private void Replace(ProgramListRow row, ProgramListRow edited, ListViewItem item)
    {
        rows[rows.IndexOf(row)] = edited;
        item.Tag = edited;
        item.SubItems[MaximizeCell].Text = MaximizeText(edited);
    }

    /// <summary>What a screen reader says of the box; nothing where there is no box.</summary>
    private static string MaximizeText(ProgramListRow row) =>
        !row.IsChosen ? string.Empty : row.Rule!.OpensMaximized ? UiText.Yes : UiText.No;

    private bool IsOnMaximizeCell(Point point) =>
        list.HitTest(point) is { Item: { } item, SubItem: { } cell } && item.SubItems.IndexOf(cell) == MaximizeCell;

    private void OnListMouseDown(object? sender, MouseEventArgs e)
    {
        clickedOnMaximize = IsOnMaximizeCell(e.Location);

        if (clickedOnMaximize
            && e.Button == MouseButtons.Left
            && list.HitTest(e.Location).Item is { Tag: ProgramListRow { IsChosen: true, Rule: { } rule } row } item)
        {
            Replace(row, row with { Rule = rule with { OpensMaximized = !rule.OpensMaximized } }, item);
        }
    }

    /// <summary>
    /// A list has boxes of its own in the first column only: these are drawn here. The texts are as
    /// well, because a list drawn even in part from outside forgets the color of its lines.
    /// </summary>
    private void OnDrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        if (e.ColumnIndex == 0 || e.Item is not { Tag: ProgramListRow row } item)
        {
            e.DrawDefault = true;
            return;
        }

        var background = !item.Selected ? SystemBrushes.Window : list.Focused ? SystemBrushes.Highlight : SystemBrushes.Control;
        e.Graphics.FillRectangle(background, e.Bounds);

        if (e.ColumnIndex != MaximizeCell)
        {
            var side = LogicalToDeviceUnits(4);
            var alignment = list.Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;

            TextRenderer.DrawText(
                e.Graphics,
                e.SubItem?.Text,
                list.Font,
                Rectangle.Inflate(e.Bounds, -side, 0),
                item.Selected && list.Focused ? SystemColors.HighlightText : item.ForeColor,
                alignment | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
                    | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            return;
        }

        if (row is not { IsChosen: true, Rule: { } rule })
        {
            return;
        }

        var state = rule.OpensMaximized ? CheckBoxState.CheckedNormal : CheckBoxState.UncheckedNormal;
        var size = CheckBoxRenderer.GetGlyphSize(e.Graphics, state);

        CheckBoxRenderer.DrawCheckBox(
            e.Graphics,
            new Point(e.Bounds.Left + ((e.Bounds.Width - size.Width) / 2), e.Bounds.Top + ((e.Bounds.Height - size.Height) / 2)),
            state);
    }

    private void AddProgram()
    {
        using var dialog = new AddProgramForm(environment);

        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Chosen is not { } rule)
        {
            return;
        }

        // Already in the list, whoever put it there: choosing it is what was asked for.
        var index = rows.FindIndex(row => row.CanBeChosen && row.Entry?.IsEnabled != false
            && rule.Identity.Key.Equals(row.Identity?.Key, StringComparison.OrdinalIgnoreCase));

        if (index < 0)
        {
            rows.Add(new ProgramListRow(Entry: null, rule, IsNew: false));
        }
        else
        {
            rows[index] = rows[index] with { Rule = rule with { EntryId = rows[index].Entry?.Id } };
        }

        Fill();
    }

    private void ShowWhetherItCanBeRemoved() => remove.Visible = Selected is { Entry: null };

    private void RemoveSelected()
    {
        if (Selected is { Entry: null } row)
        {
            rows.Remove(row);
            Fill();
        }
    }

    private void TestNow()
    {
        var pass = TestPass.Run(environment, ProgramRule.Resolve(Edited.Rules, entries));

        status.Text = UiText.TestResult(pass);
    }

    private void SaveAndClose()
    {
        if (save(Edited, entries))
        {
            Close();
        }
    }
}
