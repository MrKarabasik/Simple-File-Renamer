# Simple File Renamer

A portable batch file renamer for Windows 10 and 11 (x64). Preview the new names and photo thumbnails before applying a change.

[Download the latest Windows release](https://github.com/MrKarabasik/Simple-File-Renamer/releases/latest)

Under **Assets**, download the `.exe` with the version number in its name and run it. The application works offline and includes the .NET runtime.

## Rename files

1. Click **Choose folder…** to load the files directly inside a folder. This replaces the current list and skips subfolders. To append files, click **Add files…** or drag files or a folder from File Explorer into the window.
2. Check the files you want to rename. In **List** view, click the checkbox next to **Current name** to check or uncheck all files at once. A dash means some files are checked. Enter a name or pattern in **File name**. Use **Match** if you want to replace part of the name.
3. Review the proposed names on the tiles or in the **New name** column in **List** view. Click **Rename** to apply the changes. Each file stays in its original folder.

Use the **Language** menu to switch between English and Russian at any time. The app remembers your choice. On first launch it uses Russian on a Russian-language Windows installation and English otherwise.

## Patterns and numbering

| File name pattern | Result |
| --- | --- |
| `Archive_$&$&` | `cat.jpg` → `Archive_cat.jpg` |
| `$&$& $&$&` | `cat.jpg` → `cat cat.jpg` |
| `Photo_$NN` | Counts from top to bottom, starting with `Photo_01.jpg`, `Photo_02.jpg` |
| `Photo_$nnn` | Counts from bottom to top, using at least three digits |
| `Photo` | Two JPGs in one folder become `Photo (1).jpg` and `Photo (2).jpg` |

**Insert current name** adds `$&$&` at the cursor. It expands to the original name without the extension. A pattern containing this tag takes precedence over **Match**.

**Match** searches for literal, case-sensitive text and replaces every occurrence with the value of **File name**. Leave **File name** empty to remove the matched text. Tags in **Match** are treated as ordinary text.

Use the arrow buttons to insert a counter and **Start at** to set its first value. Each `N` or `n` adds a digit of minimum width. For example, `$NN` produces `01` through `99`, then `100`. The counter follows the checked files that match. If a resulting name is already in use in that folder, the app adds a suffix such as ` (1)`, skipping occupied names.

The app preserves the final extension by default. Check **Replace extension** to include the extension in the rename. With that option enabled, `Archive` produces a file without an extension and `Archive.png` sets the extension to `.png`. Changing an extension preserves the file contents.

## Photo previews

The **View** menu offers **Extra large tiles** (the default), **Large tiles**, **Medium tiles**, **Small tiles**, and **List**. The list shows compact thumbnails alongside the current name, new name, and status. Switching views preserves the checked files and numbering order.

Double-click a photo or highlight it and press **Enter** to open a larger preview. Press **Esc** to close it. The app uses Windows codecs for JPEG, PNG, GIF, BMP, and TIFF. HEIC, WebP, and RAW previews depend on the codecs installed on your PC. Files without a preview display a document icon.

## Build and test

Install the .NET 10 SDK and run:

```sh
dotnet run --project tests/RenamerChecks.csproj -c Release
dotnet publish src/SimpleFileRenamer.csproj -c Release -o dist
```

To test the published interface on Windows, run the following in PowerShell:

```powershell
$version = dotnet msbuild src/SimpleFileRenamer.csproj -getProperty:Version
./tests/CheckWindow.ps1 -Executable "./dist/Simple-File-Renamer-$version.exe"
```
