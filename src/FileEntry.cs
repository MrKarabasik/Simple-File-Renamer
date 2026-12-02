using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SimpleFileRenamer;

public sealed class FileEntry : INotifyPropertyChanged
{
    private string path;
    private bool isChecked = true, highlighted;
    private string newName = "—", status = "", tileDetail = "";
    private RowState state;

    internal FileEntry(string path) => this.path = path;
    public string Path => path;
    public string Name => System.IO.Path.GetFileName(path);
    public bool Checked
    {
        get => isChecked;
        set { if (Set(ref isChecked, value)) CheckedChanged?.Invoke(); }
    }
    public bool Highlighted { get => highlighted; internal set => Set(ref highlighted, value); }
    public string NewName => newName;
    public string Status => status;
    public string StatusKind => state.ToString();
    public string TileDetail => tileDetail;
    internal event Action? CheckedChanged;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void UpdatePath(string value)
    {
        if (Set(ref path, value, nameof(Path))) Changed(nameof(Name));
    }

    internal void Show(PreviewRow row)
    {
        Set(ref state, row.State, nameof(StatusKind));
        Set(ref newName, row.Target == null ? "—" : System.IO.Path.GetFileName(row.Target), nameof(NewName));
        var message = row.State switch
        {
            RowState.Unselected => UiText.Skipped, RowState.Waiting => UiText.Waiting,
            RowState.NoMatch => UiText.NoMatch, RowState.Invalid => row.Error!,
            RowState.Unchanged => UiText.Unchanged, _ => UiText.Ready
        };
        Set(ref status, message.Value, nameof(Status));
        Set(ref tileDetail, row.State switch { RowState.Invalid => status, RowState.Rename => "→ " + newName, _ => "" }, nameof(TileDetail));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Changed(property);
        return true;
    }
    private void Changed(string property) => PropertyChanged?.Invoke(this, new(property));
}
