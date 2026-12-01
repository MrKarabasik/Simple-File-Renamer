using System.Drawing;

namespace SimpleFileRenamer;

internal sealed class MainForm : Form
{
    private readonly TextBox match = new() { Dock = DockStyle.Fill, PlaceholderText = "Необязательно" };
    private readonly TextBox template = new() { Dock = DockStyle.Fill, PlaceholderText = "Новое имя или шаблон" };
    private readonly CheckBox extension = new() { Text = "Замена расширения", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly NumericUpDown start = new() { Minimum = 0, Maximum = int.MaxValue, Value = 1, Width = 108 };
    private readonly PhotoFileList filesView = new();
    private readonly Label summary = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly Label result = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly ToolTip help = new();
    private readonly HashSet<string> loaded = new(RenamePlan.FileNames);
    private PreviewRow[] preview = [];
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
        toolbar.Controls.Add(ButtonFor("Выбрать папку…", ChooseFolder));
        toolbar.Controls.Add(ButtonFor("Добавить файлы…", ChooseFiles));
        toolbar.Controls.Add(Caption("Или перетащите папку и файлы в окно"));
        toolbar.Controls.Add(Caption("Вид"));
        var listMode = new RadioButton { Text = "Список", AutoSize = true, Anchor = AnchorStyles.Left };
        var tileMode = new RadioButton { Text = "Плитка", AutoSize = true, Anchor = AnchorStyles.Left, Checked = true };
        toolbar.Controls.Add(listMode);
        toolbar.Controls.Add(tileMode);
        listMode.CheckedChanged += (_, _) => { if (listMode.Checked) SetView(View.Details); };
        tileMode.CheckedChanged += (_, _) => { if (tileMode.Checked) SetView(View.LargeIcon); };
        layout.Controls.Add(toolbar, 0, 0);

        filesView.Columns.Add("Текущее имя");
        filesView.Columns.Add("Новое имя");
        filesView.Columns.Add("Состояние");
        filesView.SizeChanged += (_, _) => ResizeColumns();
        filesView.ItemChecked += (_, _) => { if (!updating) RefreshPreview(); };
        filesView.PreviewRequested += ShowPhoto;
        layout.Controls.Add(filesView, 0, 1);

        var selection = Flow();
        selection.Controls.Add(ButtonFor("Выбрать все", () => SetChecked(true)));
        selection.Controls.Add(ButtonFor("Снять выбор", () => SetChecked(false)));
        selection.Controls.Add(ButtonFor("Очистить список", ClearFiles));
        var showPhoto = ButtonFor("Просмотр", () => ShowPhoto(null));
        help.SetToolTip(showPhoto, "Открыть выделенный файл. Двойной щелчок или Enter.");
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
        editor.Controls.Add(Caption("Совпадение"), 0, 0);
        editor.Controls.Add(Caption("Имя файла"), 1, 0);
        match.AccessibleName = "Совпадение";
        template.AccessibleName = "Имя файла";
        editor.Controls.Add(match, 0, 1);
        editor.Controls.Add(template, 1, 1);
        editor.Controls.Add(extension, 0, 2);
        var tokenBar = Flow();
        tokenBar.Controls.Add(ButtonFor("Текущее название", () => InsertTag(RenamePlan.NameTag)));
        var down = ButtonFor("↓", () => InsertTag("$NN"));
        var up = ButtonFor("↑", () => InsertTag("$nn"));
        down.AccessibleName = "Нумерация сверху вниз";
        up.AccessibleName = "Нумерация снизу вверх";
        help.SetToolTip(down, "Сверху вниз ($NN). Число букв N задаёт разрядность.");
        help.SetToolTip(up, "Снизу вверх ($nn). Число букв n задаёт разрядность.");
        tokenBar.Controls.Add(down);
        tokenBar.Controls.Add(up);
        tokenBar.Controls.Add(Caption("Начать с"));
        start.AccessibleName = "Начать с";
        tokenBar.Controls.Add(start);
        editor.Controls.Add(tokenBar, 1, 2);
        layout.Controls.Add(editor, 0, 3);

        var hint = Caption("Если в поле «Имя файла» задан тег текущего значения ($&$&), то поле «Совпадение» не учитывается.");
        hint.UseMnemonic = false;
        hint.Dock = DockStyle.Fill;
        hint.Margin = new Padding(3, 5, 3, 9);
        layout.Controls.Add(hint, 0, 4);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        footer.Controls.Add(result, 0, 0);
        var apply = ButtonFor("Переименовать", ApplyChanges);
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

    private static Label Caption(string text) => new()
    {
        Text = text, AutoSize = true, Anchor = AnchorStyles.Left, UseMnemonic = false
    };

    private static FlowLayoutPanel Flow() => new()
    {
        Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Margin = Padding.Empty, Padding = Padding.Empty, WrapContents = true
    };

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
            result.Text = "Выделите файл для просмотра.";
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

    private void SetView(View view)
    {
        if (filesView.View == view) return;
        UpdateList(() =>
        {
            filesView.View = view;
            filesView.ArrangeTiles();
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
        using var picker = new FolderBrowserDialog { Description = "Выберите папку с файлами", UseDescriptionForTitle = true };
        if (picker.ShowDialog(this) == DialogResult.OK) LoadPaths([picker.SelectedPath], replace: true);
    }

    private void ChooseFiles()
    {
        using var picker = new OpenFileDialog { Multiselect = true, Filter = "Все файлы (*.*)|*.*", Title = "Добавить файлы" };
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
            MessageBox.Show(this, string.Join(Environment.NewLine, errors), "Не удалось добавить файлы",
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
                    RowState.Unselected => "Пропуск",
                    RowState.Waiting => "Введите шаблон",
                    RowState.NoMatch => "Нет совпадения",
                    RowState.Invalid => row.Error!,
                    RowState.Unchanged => "Без изменений",
                    _ => "К переименованию"
                };
                string original = Path.GetFileName(row.Source);
                string? detail = row.State switch
                {
                    RowState.Rename => "→ " + Path.GetFileName(row.Target),
                    RowState.Invalid => row.Error,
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
        summary.Text = $"Выбрано {files.Count(f => f.Selected)} из {files.Length}";
        int errors = preview.Count(r => r.State == RowState.Invalid);
        result.Text = errors > 0 ? $"Исправьте имена: {errors}" : $"К переименованию: {preview.Count(r => r.State == RowState.Rename)}";
    }

    private void ApplyChanges()
    {
        if (preview.Any(row => row.State == RowState.Invalid))
        {
            MessageBox.Show(this, "Исправьте ошибки, указанные в столбце «Состояние».", Text);
            return;
        }
        if (!preview.Any(row => row.State == RowState.Rename))
        {
            result.Text = "Нет файлов для переименования.";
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
            if (batch.Error is null) result.Text = $"Переименовано файлов: {batch.Locations.Count}";
            else MessageBox.Show(this, batch.Error, "Не удалось завершить переименование",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { UseWaitCursor = false; }
    }
}
