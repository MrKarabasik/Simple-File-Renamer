using System.Globalization;

namespace SimpleFileRenamer;

internal static class FileBatch
{
    internal static List<string> Collect(IEnumerable<string> entries, List<string> errors)
    {
        var paths = new HashSet<string>(RenamePlan.FileNames);
        foreach (string entry in entries)
        {
            try
            {
                string path = Path.GetFullPath(entry);
                if (File.GetAttributes(path).HasFlag(FileAttributes.Directory))
                {
                    foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly))
                        paths.Add(file);
                }
                else paths.Add(path);
            }
            catch (Exception ex) when (IsFileError(ex)) { errors.Add($"{entry} — {ex.Message}"); }
        }

        var order = Comparer<string?>.Create((a, b) => CultureInfo.CurrentCulture.CompareInfo.Compare(
            a, b, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering));
        return paths.OrderBy(Path.GetDirectoryName, order).ThenBy(Path.GetFileName, order)
            .ThenBy(path => path, StringComparer.Ordinal).ToList();
    }

    internal static bool IsFileError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private sealed class Move(string source, string target)
    {
        public string Source { get; } = source;
        public string Target { get; } = target;
        public string Temporary { get; } = Path.Combine(Path.GetDirectoryName(source)!, $".sfr-{Guid.NewGuid():N}.tmp");
        public string Current { get; set; } = source;
        public bool Finalized { get; set; }
        public void MoveTo(string destination)
        {
            File.Move(Current, destination, overwrite: false);
            Current = destination;
        }
    }

    internal sealed record BatchResult(IReadOnlyDictionary<string, string> Locations, string? Error);

    internal static BatchResult Apply(IReadOnlyList<PreviewRow> preview)
    {
        if (preview.Any(row => row.State == RowState.Invalid))
            return new(new Dictionary<string, string>(), "Исправьте имена, отмеченные в списке.");

        var moves = preview.Where(row => row.State == RowState.Rename)
            .Select(row => new Move(row.Source, row.Target!)).ToList();
        string? error = null;
        try
        {
            // Moving aside first supports swaps, longer cycles and case-only changes.
            foreach (var move in moves) move.MoveTo(move.Temporary);
            foreach (var move in moves)
            {
                move.MoveTo(move.Target);
                move.Finalized = true;
            }
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            var problems = new List<string> { ex.Message };
            void Restore(Move move, string to)
            {
                try { move.MoveTo(to); }
                catch (Exception rollback) when (IsFileError(rollback))
                { problems.Add($"{move.Current} → {to}: {rollback.Message}"); }
            }

            foreach (var move in moves.AsEnumerable().Reverse().Where(m => m.Finalized))
                Restore(move, move.Temporary);
            foreach (var move in moves.AsEnumerable().Reverse().Where(m => m.Current == m.Temporary))
                Restore(move, move.Source);
            error = string.Join(Environment.NewLine, problems);
        }
        return new(moves.ToDictionary(m => m.Source, m => m.Current, RenamePlan.FileNames), error);
    }
}
