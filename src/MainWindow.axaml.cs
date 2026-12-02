using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace SimpleFileRenamer;

public partial class MainWindow : Window
{
    private static readonly (UiString Title, string Icon, int Width, int Height)[] Views =
    [
        (UiText.ExtraLargeTiles, "huge", 225, 148), (UiText.LargeTiles, "large", 168, 104),
        (UiText.MediumTiles, "medium", 125, 76), (UiText.SmallTiles, "small", 83, 47),
        (UiText.List, "list", 0, 0)
    ];
    private readonly List<FileEntry> files = [];
    private readonly HashSet<string> loaded = new(RenamePlan.FileNames);
    private PreviewRow[] plan = [];
    private FileEntry? highlighted;
    private int viewIndex;
    private bool updating;
    private string theme = AppLanguage.Read("theme") ?? "system";
    private UiString? notification;
    private int renamedCount;
    private double? preferredRatio;

    public MainWindow() : this([]) { }
    internal MainWindow(string[] initialPaths)
    {
        InitializeComponent();
        if (double.TryParse(AppLanguage.Read("split"), CultureInfo.InvariantCulture, out double ratio) && ratio is > 0 and < 1)
            preferredRatio = ratio;
        Workbench.ColumnDefinitions[2].MinWidth = 349;
        Workbench.SizeChanged += (_, _) => ResizePanes();
        CurrentButton.SizeChanged += (_, _) => ResizePanes();
        NumberButtons.SizeChanged += (_, _) => ResizePanes();
        Divider.DragCompleted += (_, _) => SaveWidth();
        Divider.KeyUp += (_, _) => SaveWidth();
        Divider.DoubleTapped += (_, _) => { preferredRatio = null; AppLanguage.Save("split", ""); ResizePanes(); };

        FolderButton.Click += async (_, _) =>
        {
            var result = await StorageProvider.OpenFolderPickerAsync(new() { Title = UiText.PickFolderTitle.Value });
            if (result.FirstOrDefault()?.TryGetLocalPath() is { } path) LoadPaths([path], true);
        };
        AddButton.Click += async (_, _) =>
        {
            var result = await StorageProvider.OpenFilePickerAsync(new() { Title = UiText.PickFilesTitle.Value, AllowMultiple = true });
            LoadPaths(result.Select(f => f.TryGetLocalPath()).OfType<string>(), false);
        };
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.Formats.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            var paths = e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>();
            if (paths != null) LoadPaths(paths, false);
            e.Handled = true;
        });
        AllButton.Click += (_, _) => SetChecked(true);
        NoneButton.Click += (_, _) => SetChecked(false);
        AllHeader.Click += (_, _) => SetChecked(!files.All(f => f.Checked));
        ClearButton.Click += (_, _) => LoadPaths([], true);
        PreviewButton.Click += async (_, _) => await PreviewPhoto();
        AboutButton.Click += async (_, _) => await Dialogs.About(this);
        RenameButton.Click += (_, _) => ApplyChanges();
        CurrentButton.Click += (_, _) => Insert(RenamePlan.NameTag);
        DownButton.Click += (_, _) => Insert("$NN");
        UpButton.Click += (_, _) => Insert("$nn");
        MatchBox.TextChanged += (_, _) => RefreshPlan();
        PatternBox.TextChanged += (_, _) => RefreshPlan();
        StartBox.ValueChanged += (_, _) => RefreshPlan();
        ExtensionBox.IsCheckedChanged += (_, _) => RefreshPlan();
        SetView(0);
        Opened += (_, _) => { ResizePanes(); LoadPaths(initialPaths, false); };
    }

    private void ResizePanes()
    {
        var left = Workbench.ColumnDefinitions[0];
        double available = Workbench.Bounds.Width - 14;
        if (available < 400 || CurrentButton.Bounds.Width <= 0) return;
        double numberingWidth = UpButton.DesiredSize.Width + NumberButtons.Spacing + DownButton.DesiredSize.Width;
        left.MinWidth = Math.Ceiling(Math.Max(CurrentButton.Bounds.Width, numberingWidth)) + 36 + 12;
        double max = Math.Max(left.MinWidth, available - Workbench.ColumnDefinitions[2].MinWidth);
        left.Width = new GridLength(Math.Clamp(preferredRatio * available ?? Math.Clamp(available * .24, 235, 324), left.MinWidth, max));
    }

    private void SaveWidth()
    {
        double available = Workbench.Bounds.Width - 14;
        if (available <= 0) return;
        preferredRatio = Workbench.ColumnDefinitions[0].ActualWidth / available;
        AppLanguage.Save("split", preferredRatio.Value.ToString(CultureInfo.InvariantCulture));
    }

    private void Insert(string token)
    {
        string text = PatternBox.Text ?? "";
        int start = Math.Min(PatternBox.SelectionStart, PatternBox.SelectionEnd);
        int end = Math.Max(PatternBox.SelectionStart, PatternBox.SelectionEnd);
        PatternBox.Text = text[..start] + token + text[end..];
        PatternBox.Focus();
        PatternBox.CaretIndex = start + token.Length;
    }

    private void LoadPaths(IEnumerable<string> paths, bool replace)
    {
        List<string> errors = [];
        var collected = FileBatch.Collect(paths, errors);
        if (replace && (collected.Count > 0 || errors.Count == 0))
        {
            foreach (var f in files) f.CheckedChanged -= SelectionChanged;
            files.Clear();
            loaded.Clear();
            Highlight(null);
        }
        foreach (var path in collected)
        {
            if (!loaded.Add(path)) continue;
            var file = new FileEntry(path);
            file.CheckedChanged += SelectionChanged;
            files.Add(file);
        }
        FileItems.ItemsSource = files.ToArray();
        RefreshPlan();
        if (errors.Count != 0) _ = Dialogs.Message(this, UiText.ImportFailed.Value, string.Join(Environment.NewLine, errors));
    }

    private void SelectionChanged() { if (!updating) RefreshPlan(); }

    private void SetChecked(bool value)
    {
        updating = true;
        try { foreach (var file in files) file.Checked = value; }
        finally { updating = false; }
        RefreshPlan();
    }

    private void RefreshPlan()
    {
        notification = null;
        plan = RenamePlan.Build(files.Select(f => new InputFile(f.Path, f.Checked)).ToArray(),
            new(MatchBox.Text ?? "", PatternBox.Text ?? "", ExtensionBox.IsChecked == true, (long)(StartBox.Value ?? 1)));
        UpdateLabels();
    }

    private void UpdateLabels()
    {
        for (int i = 0; i < plan.Length; i++) files[i].Show(plan[i]);
        int selected = files.Count(f => f.Checked);
        int errors = plan.Count(r => r.State == RowState.Invalid);
        AllHeader.IsChecked = selected == 0 ? false : selected == files.Count ? true : null;
        AllHeader.IsEnabled = files.Count != 0;
        CountLabel.Text = UiText.SelectedCount.Format(selected, files.Count);
        ResultLabel.Text = notification?.Format(renamedCount) ?? (errors == 0 ? "" : UiText.InvalidCount.Format(errors));
        EmptyState.IsVisible = files.Count == 0;
        FileScroll.IsVisible = files.Count != 0;
        AllButton.IsEnabled = selected < files.Count;
        NoneButton.IsEnabled = selected > 0;
        ClearButton.IsEnabled = PreviewButton.IsEnabled = files.Count > 0;
        RenameButton.IsEnabled = errors == 0 && plan.Any(r => r.State == RowState.Rename);
    }

    private void ApplyChanges()
    {
        if (!RenameButton.IsEnabled) return;
        var batch = FileBatch.Apply(plan);
        updating = true;
        try
        {
            loaded.Clear();
            foreach (var f in files)
            {
                if (batch.Locations.TryGetValue(f.Path, out var current))
                {
                    f.UpdatePath(current);
                    if (batch.Error == null) f.Checked = false;
                }
                loaded.Add(f.Path);
            }
        }
        finally { updating = false; }
        RefreshPlan();
        if (batch.Error != null) _ = Dialogs.Message(this, UiText.RenameFailed.Value, batch.Error);
        else { notification = UiText.RenameCount; renamedCount = batch.Locations.Count; UpdateLabels(); }
    }

    private void SetView(int index)
    {
        viewIndex = index;
        var view = Views[index];
        bool table = view.Width == 0;
        TableHeader.IsVisible = table;
        Resources["ThumbHeight"] = (double)view.Height;
        FileItems.ItemTemplate = (IDataTemplate)Resources[table ? "TableRow" : "Tile"]!;
        FileItems.Layout = table ? new StackLayout() : new UniformGridLayout
        {
            MinItemWidth = view.Width, MinItemHeight = view.Height + 53, MinRowSpacing = 8, MinColumnSpacing = 8,
            ItemsStretch = UniformGridLayoutItemsStretch.Fill
        };
        FileItems.Margin = new Thickness(table ? 0 : 9);
        BuildMenus();
        UpdateLabels();
    }

    private LineIcon Glyph(string key)
    {
        var data = (Geometry)Application.Current!.Resources["Icon" + key]!;
        return new LineIcon { Data = data };
    }

    private void SetMenu(Button button, IEnumerable<(string Label, string? Icon, bool Active, Action Choose)> choices)
    {
        var menu = new MenuFlyout();
        foreach (var choice in choices)
        {
            var item = new MenuItem { Header = choice.Label, ToggleType = MenuItemToggleType.Radio, IsChecked = choice.Active };
            if (choice.Icon != null) item.Icon = Glyph(choice.Icon);
            item.Click += (_, _) => choice.Choose();
            menu.Items.Add(item);
        }
        button.Flyout = menu;
    }

    private void BuildMenus()
    {
        var view = Views[viewIndex];
        ViewButton.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children = { Glyph(view.Icon), new TextBlock { Text = view.Title.Value }, Glyph("chev") }
        };
        AutomationProperties.SetName(ViewButton, UiText.View.Value);
        SetMenu(ViewButton, Views.Select((v,i) => (v.Title.Value, (string?)v.Icon, i == viewIndex, (Action)(() => SetView(i)))));
        SetMenu(LanguageButton, new[] { ("ru","Русский"), ("en","English") }.Select(l =>
            (l.Item2, (string?)null, UiString.Culture.TwoLetterISOLanguageName == l.Item1, (Action)(() =>
            {
                AppLanguage.Select(l.Item1);
                ((App)Application.Current!).ApplyLanguage();
                BuildMenus();
                UpdateLabels();
                Avalonia.Threading.Dispatcher.UIThread.Post(ResizePanes);
            }))));
        SetMenu(ThemeButton, new[] { ("system",UiText.SystemTheme,"system"), ("light",UiText.LightTheme,"sun"), ("dark",UiText.DarkTheme,"moon") }
            .Select(t => (t.Item2.Value, (string?)t.Item3, theme == t.Item1, (Action)(() =>
            {
                theme = t.Item1;
                ((App)Application.Current!).SetTheme(theme);
                AppLanguage.Save("theme", theme);
                BuildMenus();
            }))));
    }

    private void Highlight(FileEntry? item)
    {
        if (highlighted != null) highlighted.Highlighted = false;
        highlighted = item;
        if (item != null) item.Highlighted = true;
    }

    private static bool OnCheck(object? source) =>
        source is Visual v && (v is CheckBox || v.FindAncestorOfType<CheckBox>() != null);

    private void RowPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Border { DataContext: FileEntry file } row && !OnCheck(e.Source))
        { Highlight(file); row.Focus(); }
    }
    private async void RowOpened(object? sender, TappedEventArgs e)
    {
        if (sender is Border { DataContext: FileEntry file } && !OnCheck(e.Source))
        { e.Handled = true; Highlight(file); await PreviewPhoto(); }
    }
    private async void RowKey(object? sender, KeyEventArgs e)
    {
        if (sender is not Border { DataContext: FileEntry file } || OnCheck(e.Source)) return;
        if (e.Key == Key.Space) { e.Handled = true; file.Checked = !file.Checked; }
        if (e.Key == Key.Enter) { e.Handled = true; Highlight(file); await PreviewPhoto(); }
    }
    private Task PreviewPhoto()
    {
        var file = highlighted ?? files.FirstOrDefault(f => f.Checked) ?? files.FirstOrDefault();
        return file == null ? Task.CompletedTask : Dialogs.Photo(this, file.Path);
    }
}
