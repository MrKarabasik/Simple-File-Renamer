using System.Drawing;
using System.Globalization;

namespace SimpleFileRenamer;

internal sealed class MainForm : Form
{
    private readonly TextBox match = new() { Dock = DockStyle.Fill };
    private readonly TextBox template = new() { Dock = DockStyle.Fill };
    private readonly CheckBox extension = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly NumericUpDown start = new() { Minimum = 0, Maximum = int.MaxValue, Value = 1, Width = 108 };
    private readonly PhotoFileList filesView = new();
    private readonly FileSelectionHeader selectionHeader;
    private readonly Label summary = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly Label result = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly ToolTip help = new();
    private readonly HashSet<string> loaded = new(RenamePlan.FileNames);
    private PreviewRow[] preview = [];
    private readonly List<Action> translations = [];
    private UiString resultMessage = UiText.ReadyCount;
    private int resultNumber;
    private bool updating;

    internal MainForm(string[] initialPaths)
    {
        Text = "Simple File Renamer";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(960, 615);
        MinimumSize = new Size(760, 550);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SystemColors.Window;
        AllowDrop = true;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 6
        };
        layout.ColumnStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        for (int i = 2; i < 6; i++) layout.RowStyles.Add(new(SizeType.AutoSize));
        Controls.Add(layout);

        var toolbar = Flow();
        toolbar.Controls.Add(ButtonFor(UiText.ChooseFolder, ChooseFolder));
        toolbar.Controls.Add(ButtonFor(UiText.AddFiles, ChooseFiles));
        toolbar.Controls.Add(Caption(UiText.DropHint));
        toolbar.Controls.Add(Caption(UiText.View));
        var viewPicker = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left, Width = 152
        };
        void OnViewChanged(object? sender, EventArgs e)
        {
            if (viewPicker.SelectedIndex >= 0) SetView(filesView.Modes[viewPicker.SelectedIndex]);
        }
        translations.Add(() =>
        {
            viewPicker.AccessibleName = UiText.View.Value;
            int index = Math.Max(0, viewPicker.SelectedIndex);
            viewPicker.SelectedIndexChanged -= OnViewChanged;
            viewPicker.BeginUpdate();
            viewPicker.Items.Clear();
            foreach (var mode in filesView.Modes) viewPicker.Items.Add(mode.Name.Value);
            viewPicker.SelectedIndex = index;
            viewPicker.EndUpdate();
            viewPicker.SelectedIndexChanged += OnViewChanged;
        });
        toolbar.Controls.Add(viewPicker);
        toolbar.Controls.Add(Caption(UiText.Language));
        var languagePicker = new ComboBox
        {
            Name = "languagePicker", DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left, Width = 100
        };
        languagePicker.Items.AddRange(["Русский", "English"]);
        languagePicker.SelectedIndex = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? 0 : 1;
        languagePicker.SelectedIndexChanged += (_, _) =>
        {
            AppLanguage.Select(languagePicker.SelectedIndex == 0 ? "ru" : "en");
            ApplyLanguage();
        };
        translations.Add(() => languagePicker.AccessibleName = UiText.Language.Value);
        toolbar.Controls.Add(languagePicker);
        layout.Controls.Add(toolbar, 0, 0);

        selectionHeader = new FileSelectionHeader(filesView);
        selectionHeader.Click += (_, _) => SetChecked(selectionHeader.CheckState != CheckState.Checked);
        var fileArea = new Panel { Dock = DockStyle.Fill, Margin = filesView.Margin };
        fileArea.Controls.Add(filesView);
        fileArea.Controls.Add(selectionHeader);
        selectionHeader.BringToFront();

        var currentColumn = filesView.Columns.Add("");
        var targetColumn = filesView.Columns.Add("");
        var statusColumn = filesView.Columns.Add("");
        translations.Add(() =>
        {
            filesView.AccessibleName = UiText.Files.Value;
            selectionHeader.AccessibleName = UiText.ToggleAllFiles.Value;
            help.SetToolTip(selectionHeader, UiText.ToggleAllFiles.Value);
            currentColumn.Text = UiText.CurrentName.Value;
            targetColumn.Text = UiText.NewName.Value;
            statusColumn.Text = UiText.Status.Value;
        });
        filesView.SizeChanged += (_, _) => ResizeColumns();
        filesView.ItemChecked += (_, _) => { if (!updating) RefreshPreview(); };
        filesView.PreviewRequested += ShowPhoto;
        layout.Controls.Add(fileArea, 0, 1);

        var selection = Flow();
        selection.Controls.Add(ButtonFor(UiText.SelectAll, () => SetChecked(true)));
        selection.Controls.Add(ButtonFor(UiText.ClearSelection, () => SetChecked(false)));
        selection.Controls.Add(ButtonFor(UiText.ClearList, ClearFiles));
        var showPhoto = ButtonFor(UiText.Preview, () => ShowPhoto(null));
        translations.Add(() => help.SetToolTip(showPhoto, UiText.PreviewHint.Value));
        selection.Controls.Add(showPhoto);
        selection.Controls.Add(summary);
        layout.Controls.Add(selection, 0, 2);

        var editor = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 3,
            Margin = new Padding(0, 10, 0, 0)
        };
        editor.ColumnStyles.Add(new(SizeType.Percent, 32));
        editor.ColumnStyles.Add(new(SizeType.Percent, 68));
        editor.Controls.Add(Caption(UiText.Match), 0, 0);
        editor.Controls.Add(Caption(UiText.FileName), 1, 0);
        translations.Add(() =>
        {
            match.AccessibleName = UiText.Match.Value;
            match.PlaceholderText = UiText.MatchPlaceholder.Value;
            template.AccessibleName = UiText.FileName.Value;
            template.PlaceholderText = UiText.NamePlaceholder.Value;
            extension.Text = UiText.ReplaceExtension.Value;
            start.AccessibleName = UiText.StartAt.Value;
        });
        editor.Controls.Add(match, 0, 1);
        editor.Controls.Add(template, 1, 1);
        editor.Controls.Add(extension, 0, 2);
        var tokenBar = Flow();
        tokenBar.Controls.Add(ButtonFor(UiText.InsertCurrentName, () => InsertTag(RenamePlan.NameTag)));
        var down = ButtonFor("↓", () => InsertTag("$NN"));
        var up = ButtonFor("↑", () => InsertTag("$nn"));
        translations.Add(() =>
        {
            down.AccessibleName = UiText.NumberDown.Value;
            up.AccessibleName = UiText.NumberUp.Value;
            help.SetToolTip(down, UiText.NumberDownHint.Value);
            help.SetToolTip(up, UiText.NumberUpHint.Value);
        });
        tokenBar.Controls.Add(down);
        tokenBar.Controls.Add(up);
        tokenBar.Controls.Add(Caption(UiText.StartAt));
        tokenBar.Controls.Add(start);
        editor.Controls.Add(tokenBar, 1, 2);
        layout.Controls.Add(editor, 0, 3);

        var hint = Caption(UiText.NameTagHint);
        hint.UseMnemonic = false;
        hint.Dock = DockStyle.Fill;
        hint.Margin = new Padding(3, 5, 3, 9);
        layout.Controls.Add(hint, 0, 4);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        footer.Controls.Add(result, 0, 0);
        var apply = ButtonFor(UiText.Rename, ApplyChanges);
        apply.Padding = new Padding(12, 4, 12, 4);
        footer.Controls.Add(apply, 1, 0);
        layout.Controls.Add(footer, 0, 5);

        match.TextChanged += (_, _) => RefreshPreview();
        template.TextChanged += (_, _) => RefreshPreview();
        extension.CheckedChanged += (_, _) => RefreshPreview();
        start.ValueChanged += (_, _) => RefreshPreview();
        DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true
            ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths) LoadPaths(paths, replace: false);
        };
        ApplyLanguage();
        Shown += (_, _) =>
        {
            filesView.ArrangeTiles();
            ResizeColumns();
            if (initialPaths.Length != 0) LoadPaths(initialPaths, replace: false);
            else RefreshPreview();
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) help.Dispose();
        base.Dispose(disposing);
    }

    private void ApplyLanguage()
    {
        SuspendLayout();
        try
        {
            foreach (var translate in translations) translate();
            RenderPreview();
            result.Text = resultMessage.Format(resultNumber);
        }
        finally { ResumeLayout(true); }
    }

    private Label Caption(UiString text)
    {
        var label = new Label { AutoSize = true, Anchor = AnchorStyles.Left, UseMnemonic = false };
        translations.Add(() => label.Text = text.Value);
        return label;
    }

    private static FlowLayoutPanel Flow() => new()
    {
        Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Margin = Padding.Empty, Padding = Padding.Empty, WrapContents = true
    };

    private Button ButtonFor(UiString text, Action action)
    {
        var button = ButtonFor(text.Value, action);
        translations.Add(() => button.Text = text.Value);
        return button;
    }

    private static Button ButtonFor(string text, Action action)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            UseVisualStyleBackColor = true, Padding = new Padding(5, 2, 5, 2)
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void ShowPhoto(ListViewItem? item)
    {
        if (item is null && filesView.FocusedItem is { Selected: true } focused) item = focused;
        item ??= filesView.SelectedItems.Cast<ListViewItem>().FirstOrDefault() ?? filesView.FocusedItem;
        if (item is null)
        {
            SetResult(UiText.SelectForPreview);
            return;
        }
        string path = (string)item.Tag!;
        // Let accessibility clients finish invoking the button before entering the modal loop.
        BeginInvoke(() =>
        {
            using var window = new PhotoWindow(path) { Icon = this.Icon };
            window.ShowDialog(this);
        });
    }

    private void SetView(PhotoFileList.DisplayMode mode)
    {
        UpdateList(() =>
        {
            filesView.SetDisplayMode(mode);
            selectionHeader.UpdatePosition();
            ResizeColumns();
            filesView.FocusedItem?.EnsureVisible();
        });
    }

    private void ResizeColumns()
    {
        if (filesView.View != View.Details || filesView.Columns.Count != 3) return;
        int available = Math.Max(300, filesView.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
        filesView.Columns[0].Width = available * 37 / 100;
        filesView.Columns[1].Width = available * 37 / 100;
        filesView.Columns[2].Width = available - filesView.Columns[0].Width - filesView.Columns[1].Width;
    }

    private void ChooseFolder()
    {
        using var picker = new FolderBrowserDialog { Description = UiText.PickFolderTitle.Value, UseDescriptionForTitle = true };
        if (picker.ShowDialog(this) == DialogResult.OK) LoadPaths([picker.SelectedPath], replace: true);
    }

    private void ChooseFiles()
    {
        using var picker = new OpenFileDialog { Multiselect = true, Filter = UiText.AllFiles.Value + "|*.*", Title = UiText.PickFilesTitle.Value };
        if (picker.ShowDialog(this) == DialogResult.OK) LoadPaths(picker.FileNames, replace: false);
    }

    private void LoadPaths(IEnumerable<string> paths, bool replace)
    {
        List<string> errors = [];
        var files = FileBatch.Collect(paths, errors);
        UpdateList(() =>
        {
            if (replace && (files.Count > 0 || errors.Count == 0))
            {
                filesView.ClearFiles();
                loaded.Clear();
            }
            foreach (string path in files)
            {
                if (!loaded.Add(path)) continue;
                filesView.Items.Add(new ListViewItem([Path.GetFileName(path), "", ""])
                    { Tag = path, Checked = true, ToolTipText = path, ImageIndex = 0 });
            }
        });
        if (errors.Count != 0)
            MessageBox.Show(this, string.Join(Environment.NewLine, errors), UiText.ImportFailed.Value,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void ClearFiles() => UpdateList(() => { filesView.ClearFiles(); loaded.Clear(); });

    private void SetChecked(bool value) => UpdateList(() =>
    {
        foreach (ListViewItem item in filesView.Items) item.Checked = value;
    });

    private void UpdateList(Action edit)
    {
        updating = true;
        filesView.BeginUpdate();
        try { edit(); }
        finally { filesView.EndUpdate(); updating = false; }
        RefreshPreview();
    }

    private void InsertTag(string tag)
    {
        int position = template.SelectionStart;
        template.SelectedText = tag;
        template.Focus();
        template.Select(position + tag.Length, 0);
    }

    private void RefreshPreview()
    {
        var files = filesView.Items.Cast<ListViewItem>()
            .Select(item => new InputFile((string)item.Tag!, item.Checked)).ToArray();
        preview = RenamePlan.Build(files, new(match.Text, template.Text, extension.Checked, (long)start.Value));
        RenderPreview();
        int errors = preview.Count(r => r.State == RowState.Invalid);
        if (errors > 0) SetResult(UiText.InvalidCount, errors);
        else SetResult(UiText.ReadyCount, preview.Count(r => r.State == RowState.Rename));
    }

    private void RenderPreview()
    {
        filesView.BeginUpdate();
        try
        {
            for (int i = 0; i < preview.Length; i++)
            {
                var row = preview[i];
                var item = filesView.Items[i];
                item.SubItems[1].Text = row.Target is null ? "—" : Path.GetFileName(row.Target);
                item.SubItems[2].Text = row.State switch
                {
                    RowState.Unselected => UiText.Skipped.Value,
                    RowState.Waiting => UiText.Waiting.Value,
                    RowState.NoMatch => UiText.NoMatch.Value,
                    RowState.Invalid => row.Error!.Value,
                    RowState.Unchanged => UiText.Unchanged.Value,
                    _ => UiText.Ready.Value
                };
                string original = Path.GetFileName(row.Source);
                string? detail = row.State switch
                {
                    RowState.Rename => "→ " + Path.GetFileName(row.Target),
                    RowState.Invalid => row.Error?.Value,
                    _ => null
                };
                string caption = filesView.View == View.LargeIcon && detail != null
                    ? original + Environment.NewLine + detail : original;
                if (item.Text != caption) item.Text = caption;
                item.ToolTipText = detail is null ? row.Source : row.Source + Environment.NewLine + detail;
                item.ForeColor = row.State == RowState.Invalid ? Color.Firebrick : SystemColors.WindowText;
            }
        }
        finally { filesView.EndUpdate(); }
        int selected = preview.Count(row => row.State != RowState.Unselected);
        selectionHeader.Enabled = preview.Length != 0;
        selectionHeader.CheckState = selected == 0 ? CheckState.Unchecked
            : selected == preview.Length ? CheckState.Checked : CheckState.Indeterminate;
        summary.Text = UiText.SelectedCount.Format(selected, preview.Length);
    }

    private void SetResult(UiString message, int number = 0)
    {
        resultMessage = message;
        resultNumber = number;
        result.Text = message.Format(number);
    }

    private void ApplyChanges()
    {
        if (preview.Any(row => row.State == RowState.Invalid))
        {
            MessageBox.Show(this, UiText.FixStatus.Value, Text);
            return;
        }
        if (!preview.Any(row => row.State == RowState.Rename))
        {
            SetResult(UiText.NothingToRename);
            return;
        }

        UseWaitCursor = true;
        try
        {
            var batch = FileBatch.Apply(preview);
            UpdateList(() =>
            {
                loaded.Clear();
                foreach (ListViewItem item in filesView.Items)
                {
                    string path = (string)item.Tag!;
                    if (batch.Locations.TryGetValue(path, out string? current))
                    {
                        path = current;
                        item.Text = Path.GetFileName(path);
                        item.ToolTipText = path;
                        item.Tag = path;
                        if (batch.Error is null) item.Checked = false;
                    }
                    loaded.Add(path);
                }
            });
            if (batch.Error is null) SetResult(UiText.RenameCount, batch.Locations.Count);
            else MessageBox.Show(this, batch.Error, UiText.RenameFailed.Value,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { UseWaitCursor = false; }
    }
}
