using SimpleFileRenamer;

string root = Directory.CreateTempSubdirectory("sfr-checks-").FullName;
int passed = 0;
try
{
    Run("Literal replacement, case and empty replacement", dir =>
    {
        var files = Make(dir, "лето.лето.txt", "Лето-2.txt", "x$NN.txt");
        Names(RenamePlan.Build(files, new("лето", "осень", false)), "осень.осень.txt", null, null);
        Names(RenamePlan.Build(files, new("лето.", "", false)), "лето.txt", null, null);
        Names(RenamePlan.Build(files, new("$NN", "Z", false)), null, null, "xZ.txt");
        Check(RenamePlan.Build(files, new("", "", false)).All(r => r.State == RowState.Waiting));
    });
    Run("Name tag outranks match, repeated tags expand once", dir =>
    {
        var files = Make(dir, "кот.jpg", "пёс.jpg", "$NN.txt");
        var rows = RenamePlan.Build(files, new("кот", "$&$& $&$&-$N", false));
        Names(rows, "кот кот-1.jpg", "пёс пёс-2.jpg", "$NN $NN-3.txt");
    });
    Run("Numbering follows selected matching rows in both directions", dir =>
    {
        var files = Make(dir, "b.txt", "x.txt", "q.txt", "bb.txt", "bbb.txt");
        files[3] = files[3] with { Selected = false };
        Names(RenamePlan.Build(files, new("b", "$NN-$n", false, 9)), "09-10.txt", null, null, null, "10-910-910-9.txt");
        Names(RenamePlan.Build(files, new("", "$n-$NNN", false, 0)), "3-000.txt", "2-001.txt", "1-002.txt", null, "0-003.txt");
    });
    Run("Extensions, complete removal, dotfiles and multiple dots", dir =>
    {
        var files = Make(dir, "архив.tar.gz", ".env");
        Names(RenamePlan.Build(files, new("", "new", false)), "new.gz", "new");
        Names(RenamePlan.Build(files, new("", "$&$&", true)), "архив.tar", ".env");
        Names(RenamePlan.Build(files, new(".gz", ".zip", true)), "архив.tar.zip", null);
        Names(RenamePlan.Build(files, new(".gz", ".zip", false)), null, null);
        Names(RenamePlan.Build(files[..1], new("", "Архив", true)), "Архив");
        Names(RenamePlan.Build(files[..1], new("", "Архив.png", true)), "Архив.png");
    });
    Run("Collision suffix skips files, directories and unchecked inputs", dir =>
    {
        var files = Make(dir, "a.jpg", "b.jpg", "c.png", "Фото (2).jpg");
        files[3] = files[3] with { Selected = false };
        Directory.CreateDirectory(Path.Combine(dir, "Фото (1).jpg"));
        var rows = RenamePlan.Build(files, new("", "Фото", false));
        Names(rows, "Фото (3).jpg", "Фото (4).jpg", "Фото.png", null);
        Check(FileBatch.Apply(rows).Error is null);
        Check(File.ReadAllText(Path.Combine(dir, "Фото (3).jpg")) == "a.jpg");
        Check(File.ReadAllText(Path.Combine(dir, "Фото (2).jpg")) == "Фото (2).jpg");
    });
    Run("Occupied target outside selection and per-folder scope", dir =>
    {
        var files = Make(dir, "a.txt", "Фото.txt");
        var other = Make(Directory.CreateDirectory(Path.Combine(dir, "other")).FullName, "a.txt");
        Names(RenamePlan.Build([files[0], other[0]], new("", "Фото", false)), "Фото (1).txt", "Фото.txt");
        if (OperatingSystem.IsWindows())
            Names(RenamePlan.Build(files[..1], new("", "фото", false)), "фото (1).txt");
    });
    Run("Explicit unique names take priority over generated suffixes", dir =>
    {
        var files = Make(dir, "xx.txt", "yy.txt", "Фото (1).txt");
        var rows = RenamePlan.Build(files, new("", "Фото", false));
        Names(rows, "Фото (1).txt", "Фото (2).txt", "Фото (3).txt");
        Check(FileBatch.Apply(rows).Error is null);
        Check(File.ReadAllText(Path.Combine(dir, "Фото (3).txt")) == "Фото (1).txt");
        string second = Directory.CreateDirectory(Path.Combine(dir, "explicit")).FullName;
        var conflict = Make(second, "xФото.txt", "Фотоx.txt", "Фото (1)x.txt");
        Names(RenamePlan.Build(conflict, new("x", "", false)), "Фото (2).txt", "Фото (3).txt", "Фото (1).txt");
    });
    Run("Empty, illegal, reserved and overlong names stop the batch", dir =>
    {
        var files = Make(dir, "keep.txt");
        foreach (string invalid in new[] { "../bad", "one/two", "CON.txt", "LPT¹.jpg", "a?", "X ", "a.", new string('x', 256) })
        {
            var rows = RenamePlan.Build(files, new("", invalid, true));
            Check(rows[0].State == RowState.Invalid && FileBatch.Apply(rows).Error != null, invalid);
            Check(File.Exists(files[0].Path));
        }
        Check(RenamePlan.Build(files, new("keep", "", false))[0].State == RowState.Invalid);
    });
    Run("Shallow folder import, natural order, de-duplication, direct nested file", dir =>
    {
        var files = Make(dir, "a10.txt", "a2.txt");
        var nested = Make(Directory.CreateDirectory(Path.Combine(dir, "sub")).FullName, "inner.txt");
        List<string> errors = [];
        var shallow = FileBatch.Collect([dir, files[0].Path], errors);
        Check(shallow.Select(Path.GetFileName).SequenceEqual(["a2.txt", "a10.txt"]));
        Check(FileBatch.Collect([dir, nested[0].Path], errors).Count == 3 && errors.Count == 0);
    });
    if (OperatingSystem.IsLinux())
    {
        Run("Distinct Linux names and UTF-8 length", dir =>
        {
            var files = Make(dir, "a.txt", "A.txt");
            List<string> errors = [];
            Check(FileBatch.Collect([dir], errors).Count == 2 && errors.Count == 0);
            Check(RenamePlan.Build(files, new("", new string('я', 128), true)).All(r => r.State == RowState.Invalid));
            var rows = RenamePlan.Build(files, new("", "new-$&$&", false));
            Check(FileBatch.Apply(rows).Error is null);
            Check(File.ReadAllText(Path.Combine(dir, "new-a.txt")) == "a.txt");
            Check(File.ReadAllText(Path.Combine(dir, "new-A.txt")) == "A.txt");
        });
    }
    Run("Swap, case-only rename and contents", dir =>
    {
        var files = Make(dir, "1.txt", "2.txt");
        var rows = RenamePlan.Build(files, new("", "$n", false));
        Names(rows, "2.txt", "1.txt");
        Check(FileBatch.Apply(rows).Error is null);
        Check(File.ReadAllText(files[0].Path) == "2.txt" && File.ReadAllText(files[1].Path) == "1.txt");
        var changeCase = RenamePlan.Build(files[..1], new("", "1.TXT", true));
        Check(FileBatch.Apply(changeCase).Error is null);
        Check(Directory.EnumerateFiles(dir).Select(Path.GetFileName).Contains("1.TXT"));
    });
    Run("A new destination after preview rolls back finalized files", dir =>
    {
        var files = Make(dir, "a.txt", "b.txt");
        var rows = RenamePlan.Build(files, new("", "out-$N", false));
        File.WriteAllText(rows[1].Target!, "external");
        var result = FileBatch.Apply(rows);
        Check(result.Error is not null && result.Locations.All(pair => pair.Key == pair.Value));
        Check(files.All(f => File.ReadAllText(f.Path) == Path.GetFileName(f.Path)));
        Check(File.ReadAllText(rows[1].Target!) == "external" && !File.Exists(rows[0].Target));
        Check(!Directory.EnumerateFiles(dir, ".sfr-*").Any());
    });
    Run("A missing source after preview restores already staged files", dir =>
    {
        var files = Make(dir, "a.txt", "b.txt");
        var rows = RenamePlan.Build(files, new("", "out-$N", false));
        File.Delete(files[1].Path);
        Check(FileBatch.Apply(rows).Error is not null);
        Check(File.ReadAllText(files[0].Path) == "a.txt" && Directory.GetFiles(dir).Length == 1);
    });
    Console.WriteLine($"{passed} checks passed.");
}
finally { Directory.Delete(root, true); }

void Run(string name, Action<string> test)
{
    test(Directory.CreateDirectory(Path.Combine(root, passed.ToString())).FullName);
    Console.WriteLine($"PASS  {name}");
    passed++;
}

static InputFile[] Make(string dir, params string[] names) => names.Select(name =>
{
    string path = Path.Combine(dir, name);
    File.WriteAllText(path, name);
    return new InputFile(path);
}).ToArray();

static void Names(PreviewRow[] rows, params string?[] expected)
{
    var actual = rows.Select(r => Path.GetFileName(r.Target)).ToArray();
    Check(actual.SequenceEqual(expected), $"Got [{string.Join(", ", actual)}], expected [{string.Join(", ", expected)}]");
}

static void Check(bool success, string message = "Check failed")
{
    if (!success) throw new Exception(message);
}
