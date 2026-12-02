using System.Globalization;
using System.Text.RegularExpressions;

namespace SimpleFileRenamer;

internal sealed record InputFile(string Path, bool Selected = true);
internal sealed record RenameOptions(string Match, string Template, bool ReplaceExtension, long Start = 1);
internal enum RowState { Unselected, Waiting, NoMatch, Invalid, Unchanged, Rename }
internal sealed record PreviewRow(string Source, string? Target, RowState State, UiString? Error = null);

internal static class RenamePlan
{
    internal const string NameTag = "$&$&";
    internal static readonly StringComparer FileNames = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly Regex Tokens = new(@"\$&\$&|\$N+|\$n+", RegexOptions.CultureInvariant);
    private static readonly Regex Devices = new(
        @"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[1-9¹²³])$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Treat a single leading dot as part of the name, e.g. ".gitignore".
    private static (string Stem, string Extension) Split(string name)
    {
        int dot = name.LastIndexOf('.');
        return dot > 0 ? (name[..dot], name[dot..]) : (name, "");
    }

    private static UiString? NameError(string name)
    {
        if (name.Length == 0) return UiText.EmptyName;
        if (name.Length > 255 || (OperatingSystem.IsLinux() && System.Text.Encoding.UTF8.GetByteCount(name) > 255)) return UiText.LongName;
        if (name.Any(c => c < 32 || "<>:\"/\\|?*".Contains(c))) return UiText.InvalidCharacter;
        if (name.EndsWith('.') || name.EndsWith(' ')) return UiText.InvalidEnding;
        if (Devices.IsMatch(name.Split('.')[0].TrimEnd(' '))) return UiText.ReservedName;
        return null;
    }

    internal static PreviewRow[] Build(IReadOnlyList<InputFile> files, RenameOptions options)
    {
        var rows = new PreviewRow[files.Count];
        var candidates = new List<(int Index, string Stem, string Extension, string SearchText)>();
        bool useMatch = options.Match.Length != 0 && !options.Template.Contains(NameTag, StringComparison.Ordinal);

        for (int i = 0; i < files.Count; i++)
        {
            var file = files[i];
            string name = Path.GetFileName(file.Path);
            var (stem, extension) = Split(name);
            string searchText = options.ReplaceExtension ? name : stem;
            if (!file.Selected) rows[i] = new(file.Path, null, RowState.Unselected);
            else if (!useMatch && options.Template.Length == 0) rows[i] = new(file.Path, null, RowState.Waiting);
            else if (useMatch && !searchText.Contains(options.Match, StringComparison.Ordinal))
                rows[i] = new(file.Path, null, RowState.NoMatch);
            else candidates.Add((i, stem, extension, searchText));
        }

        var groups = new Dictionary<string, List<int>>(FileNames);
        var released = new HashSet<string>(FileNames);
        for (int pos = 0; pos < candidates.Count; pos++)
        {
            var item = candidates[pos];
            string source = files[item.Index].Path;
            string expanded = Tokens.Replace(options.Template, token =>
            {
                if (token.Value == NameTag) return item.Stem;
                long offset = token.Value[1] == 'N' ? pos : candidates.Count - 1 - pos;
                return (options.Start + offset).ToString(CultureInfo.InvariantCulture).PadLeft(token.Length - 1, '0');
            });
            string newName = useMatch
                ? item.SearchText.Replace(options.Match, expanded, StringComparison.Ordinal)
                : expanded;
            // Do not turn deletion of the entire stem into an extension-only name.
            UiString? error = newName.Length == 0 ? UiText.EmptyName : null;
            if (!options.ReplaceExtension) newName += item.Extension;
            error ??= NameError(newName);
            if (error is not null)
            {
                rows[item.Index] = new(source, null, RowState.Invalid, error);
                continue;
            }

            string target = Path.Combine(Path.GetDirectoryName(source)!, newName);
            rows[item.Index] = new(source, target, RowState.Rename);
            if (!groups.TryGetValue(target, out var group)) groups[target] = group = [];
            group.Add(item.Index);
            released.Add(source);
        }

        var reserved = new HashSet<string>(FileNames);
        bool IsFree(string path) => !reserved.Contains(path) && (released.Contains(path) || !Path.Exists(path));
        var numbered = new List<List<int>>();
        foreach (var (target, group) in groups)
        {
            if (group.Count == 1 && IsFree(target))
            {
                reserved.Add(target);
                var row = rows[group[0]];
                if (row.Source == target) rows[group[0]] = row with { State = RowState.Unchanged };
            }
            else numbered.Add(group);
        }

        // Reserve unique literal names first, including e.g. an explicitly requested "Фото (1).jpg".
        foreach (var group in numbered)
        {
            int number = 0;
            foreach (int i in group)
            {
                var row = rows[i];
                string directory = Path.GetDirectoryName(row.Target!)!;
                var (stem, extension) = Split(Path.GetFileName(row.Target!));
                string target;
                string leaf;
                do
                {
                    leaf = $"{stem} ({++number}){extension}";
                    target = Path.Combine(directory, leaf);
                } while (leaf.Length <= 255 && !IsFree(target));

                if (NameError(leaf) is UiString error)
                {
                    rows[i] = row with { State = RowState.Invalid, Target = null, Error = error };
                    continue;
                }
                reserved.Add(target);
                rows[i] = row with { Target = target, State = target == row.Source ? RowState.Unchanged : RowState.Rename };
            }
        }
        return rows;
    }
}
