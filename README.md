# Simple File Renamer

Simple File Renamer is an offline desktop app for renaming a batch of files. See the original photos and the proposed names side by side before you rename them.

| Download | How to run |
| --- | --- |
| [Windows x64 · 2.0 Preview 2](https://github.com/MrKarabasik/Simple-File-Renamer/releases/download/v2.0.0-preview.2/Simple-File-Renamer-2.0.0-preview.2.exe) | Download the EXE and double-click it on Windows 10 or 11. |
| [Linux x86_64 · 2.0 Preview 2](https://github.com/MrKarabasik/Simple-File-Renamer/releases/download/v2.0.0-preview.2/Simple-File-Renamer-2.0.0-preview.2-x86_64.AppImage) | In the file properties, allow execution as a program and open the AppImage. |
| [Stable Windows release](https://github.com/MrKarabasik/Simple-File-Renamer/releases/latest) | Download the versioned EXE under **Assets**. |

Both preview builds include the .NET runtime. The Linux build targets a glibc-based x86_64 desktop with X11 or XWayland. You can also launch it from a terminal:

```sh
chmod +x Simple-File-Renamer-2.0.0-preview.2-x86_64.AppImage
./Simple-File-Renamer-2.0.0-preview.2-x86_64.AppImage
```

If your desktop cannot mount AppImages with FUSE, add `--appimage-extract-and-run` to the launch command.

## Rename files

1. **Choose folder** loads the files directly inside the selected folder and replaces the current list. **Add files** and drag-and-drop append files. Subfolders are skipped.
2. Check the files you want to rename. The menu in the **Files** pane offers four tile sizes and a **Table**. Click the checkbox in the table header to select or clear all files. A dash means some files are selected.
3. Enter a pattern in **File name**. Each tile or table row shows its proposed name. Click **Rename** to apply the changes in the original folders.

Drag the divider between **Options** and **Files** to change their widths. Double-click it to restore the default. Choose English or Russian in **Language**, and choose **System**, **Light**, or **Dark** in **Theme**. The app remembers these preferences. **About** shows the version and a quick guide to the tags.

## Patterns and numbering

| File name pattern | Result |
| --- | --- |
| `Archive_$&$&` | `cat.jpg` → `Archive_cat.jpg` |
| `$&$& $&$&` | `cat.jpg` → `cat cat.jpg` |
| `Photo_$NN` | Counts from top to bottom, starting with `Photo_01.jpg`, `Photo_02.jpg` |
| `Photo_$nnn` | Counts from bottom to top, using at least three digits |
| `Photo` | Two selected JPGs in one folder become `Photo (1).jpg` and `Photo (2).jpg` if both names are available |

**Insert current name** adds `$&$&` at the cursor. The tag expands to the original name without its final extension. A pattern containing it takes precedence over **Match**.

**Match** searches for literal, case-sensitive text and replaces every occurrence with the value of **File name**. Leave **File name** empty to remove the matched text. Tags in **Match** are plain text.

Use **Numbering ↑** to count from the bottom or **Numbering ↓** to count from the top. Enter the first number in **Start counting from**. Each `N` or `n` adds a digit of minimum width. For example, `$NN` produces `01` through `99`, then `100`. The counter follows the checked files that match. If a resulting name is already in use in that folder, the app adds a suffix such as ` (1)`, skipping occupied names.

The app preserves the final extension by default. Check **Replace extension** to include it in the rename. With that option enabled, `Archive` produces a file without an extension and `Archive.png` sets the extension to `.png`. Changing an extension preserves the file contents. Both builds check proposed names for compatibility with Windows naming rules.

## Photo previews

Double-click a photo or highlight it and press **Enter** to open a larger preview. Press **Esc** to close it. Previews use Windows Imaging Component on Windows and GdkPixbuf on Linux when available. JPEG and PNG are supported. Other formats, including HEIC and RAW, depend on the installed codecs. Files without a preview display a document icon.

## Build and test

Install the .NET 10 SDK. Run the rename checks on either platform:

```sh
dotnet run --project tests/RenamerChecks.csproj -c Release
```

On Windows, publish and exercise the standalone EXE in PowerShell:

```powershell
dotnet publish src/SimpleFileRenamer.csproj -c Release -r win-x64 -o dist
$version = dotnet msbuild src/SimpleFileRenamer.csproj -getProperty:Version
./tests/CheckWindow.ps1 -Executable "./dist/Simple-File-Renamer-$version.exe"
```

On Linux, install `squashfs-tools` and `curl` to build the AppImage. The UI check also uses Xvfb, xauth, xdotool and ImageMagick.

```sh
dotnet publish src/SimpleFileRenamer.csproj -c Release -r linux-x64 -o publish -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -p:EnableCompressionInSingleFile=false
version=$(dotnet msbuild src/SimpleFileRenamer.csproj -getProperty:Version)
bash packaging/linux/build-appimage.sh publish "$version" dist
xvfb-run -a -s '-screen 0 1366x850x24' bash tests/check-linux.sh dist/*.AppImage
```
