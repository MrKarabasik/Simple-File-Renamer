param([Parameter(Mandatory)][string]$Executable)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
public static class PhotoPixels {
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    delegate bool WindowVisitor(IntPtr hwnd, IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor, IntPtr param);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out int pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr handle, StringBuilder text, int length);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wp, IntPtr lp);
    public static Dictionary<string, IntPtr> Windows(int pid) {
        var windows = new Dictionary<string, IntPtr>();
        EnumWindows(delegate(IntPtr h, IntPtr p) {
            int owner;
            GetWindowThreadProcessId(h, out owner);
            if (owner == pid && IsWindowVisible(h)) {
                var title = new StringBuilder(500);
                GetWindowText(h, title, title.Capacity);
                windows[title.ToString()] = h;
            }
            return true;
        }, IntPtr.Zero);
        return windows;
    }
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr LoadImage(IntPtr module, string file, uint type, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    public static void CheckWindowIcon(IntPtr window, string iconPath) {
        var handle = SendMessage(window, 0x7F, (IntPtr)1, IntPtr.Zero); // WM_GETICON, ICON_BIG
        if (handle == IntPtr.Zero) throw new Exception("Window has no application icon");
        using (var actual = Icon.FromHandle(handle)) {
            // Use the Windows ICO loader: Windows PowerShell's .NET Framework cannot decode every PNG-backed ICO.
            var source = LoadImage(IntPtr.Zero, iconPath, 1, actual.Width, actual.Height, 0x10); // IMAGE_ICON, LR_LOADFROMFILE
            if (source == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            try {
                using (var expected = Icon.FromHandle(source))
                using (var frame = actual.ToBitmap())
                using (var reference = expected.ToBitmap()) {
                    if (frame.Size != reference.Size) throw new Exception("Window icon size mismatch");
                    long difference = 0;
                    for (int y = 0; y < frame.Height; y++)
                        for (int x = 0; x < frame.Width; x++) {
                            var a = frame.GetPixel(x, y);
                            var b = reference.GetPixel(x, y);
                            difference += Math.Abs(a.A - b.A);
                            if (a.A > 127 && b.A > 127)
                                difference += Math.Abs(a.R-b.R) + Math.Abs(a.G-b.G) + Math.Abs(a.B-b.B);
                        }
                    if (difference > frame.Width * frame.Height * 12)
                        throw new Exception("Displayed window icon does not match the application artwork");
                }
            } finally { DestroyIcon(source); }
        }
    }
    public static void ClickHeaderCheckbox(IntPtr list, IntPtr checkbox) {
        var header = SendMessage(list, 0x101F, IntPtr.Zero, IntPtr.Zero); // LVM_GETHEADER
        Rect cell, box;
        if (!GetWindowRect(header, out cell) || !GetWindowRect(checkbox, out box) ||
            box.Left < cell.Left || box.Top < cell.Top || box.Bottom > cell.Bottom ||
            box.Right > cell.Left + SendMessage(list, 0x101D, IntPtr.Zero, IntPtr.Zero).ToInt32()) // LVM_GETCOLUMNWIDTH
            throw new Exception("Selection checkbox is outside the first column header");
        var center = (IntPtr)(((box.Bottom - box.Top) / 2 << 16) | ((box.Right - box.Left) / 2));
        SendMessage(checkbox, 0x0201, (IntPtr)1, center); // WM_LBUTTONDOWN
        SendMessage(checkbox, 0x0202, IntPtr.Zero, center); // WM_LBUTTONUP
    }
    public static void DoubleClickPhoto(IntPtr list) {
        Point center;
        if (Measure(list, out center) == 0) throw new Exception("Photo is missing from the list");
        var position = (IntPtr)((center.Y << 16) | center.X);
        SendMessage(list, 0x0201, (IntPtr)1, position); // WM_LBUTTONDOWN
        SendMessage(list, 0x0202, IntPtr.Zero, position);
        SendMessage(list, 0x0203, (IntPtr)1, position); // WM_LBUTTONDBLCLK
        PostMessage(list, 0x0202, IntPtr.Zero, position);
    }
    public static int Count(IntPtr window) {
        Point center;
        return Measure(window, out center);
    }
    static int Measure(IntPtr window, out Point center) {
        center = Point.Empty;
        Rect bounds;
        if (!GetWindowRect(window, out bounds)) return 0;
        using (var bitmap = new Bitmap(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top)) {
            using (var g = Graphics.FromImage(bitmap)) {
                var dc = g.GetHdc();
                try { PrintWindow(window, dc, 2); } finally { g.ReleaseHdc(dc); }
            }
            int area = 0;
            long sumX = 0, sumY = 0;
            for (int y = 1; y < bitmap.Height; y += 3)
                for (int x = 1; x < bitmap.Width; x += 3) {
                    var c = bitmap.GetPixel(x, y);
                    if (Math.Abs(c.R-21) < 6 && Math.Abs(c.G-179) < 6 && Math.Abs(c.B-73) < 6) { area++; sumX += x; sumY += y; }
                }
            if (area != 0) center = new Point((int)(sumX/area), (int)(sumY/area));
            return area * 9;
        }
    }
}
'@
$testFolder = Join-Path ([System.IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
$null = New-Item -ItemType Directory -Path $testFolder
$preference = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'SimpleFileRenamer/language.txt'
$hadPreference = [IO.File]::Exists($preference)
if ($hadPreference) { $originalPreference = [IO.File]::ReadAllBytes($preference) }
$app = $null
function Wait-MainWindow($process) {
    $until = [DateTime]::UtcNow.AddSeconds(60)
    do {
        Start-Sleep -Milliseconds 200
        $process.Refresh()
        if ($process.HasExited) { throw "Application exited on startup: $($process.ExitCode)" }
    } while ($process.MainWindowHandle -eq 0 -and [DateTime]::UtcNow -lt $until)
    if ($process.MainWindowHandle -eq 0) { throw 'Application window did not appear' }
    return [Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
}
try {
    [IO.File]::WriteAllText((Join-Path $testFolder 'a.txt'), 'first')
    [IO.File]::WriteAllText((Join-Path $testFolder 'b.txt'), 'second')
    $photoPath = Join-Path $testFolder 'c.png'
    $bitmap = New-Object Drawing.Bitmap(240,160)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([Drawing.Color]::FromArgb(21,179,73))
        $bitmap.Save($photoPath, [Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
    $photoHash = (Get-FileHash $photoPath).Hash
    $nested = New-Item -ItemType Directory -Path (Join-Path $testFolder 'sub')
    [IO.File]::WriteAllText((Join-Path $nested.FullName 'untouched.txt'), 'nested')
    $app = Start-Process -FilePath (Resolve-Path $Executable).Path -ArgumentList ('"{0}"' -f $testFolder) -PassThru
    $window = Wait-MainWindow $app

    $iconPath = (Resolve-Path (Join-Path $PSScriptRoot "../src/Assets/App.ico")).Path
    [PhotoPixels]::CheckWindowIcon($app.MainWindowHandle, $iconPath)
    function Find-Control([string]$Name, $Type, $Property = [Windows.Automation.AutomationElement]::NameProperty) {
        $byName = New-Object Windows.Automation.PropertyCondition(
            $Property, $Name)
        $condition = $byName
        if ($Type) {
            $byType = New-Object Windows.Automation.PropertyCondition(
                [Windows.Automation.AutomationElement]::ControlTypeProperty, $Type)
            $condition = New-Object Windows.Automation.AndCondition($byName, $byType)
        }
        $deadline = [DateTime]::UtcNow.AddSeconds(10)
        do {
            $element = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
            if ($null -ne $element) { return $element }
            Start-Sleep -Milliseconds 100
        } while ([DateTime]::UtcNow -lt $deadline)
        throw "Control missing: $Name"
    }
    function Set-Text([string]$Name, [string]$Text) {
        $control = Find-Control $Name ([Windows.Automation.ControlType]::Edit)
        $control.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Text)
    }
    function Select-Option($picker, [string]$Name) {
        $menu = $picker.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
        $menu.Expand()
        $option = Find-Control $Name ([Windows.Automation.ControlType]::ListItem)
        $option.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        if ($menu.Current.ExpandCollapseState -eq [Windows.Automation.ExpandCollapseState]::Expanded) {
            $menu.Collapse()
        }
    }
    function Set-View([string]$Name) {
        Select-Option (Find-Control 'Вид' ([Windows.Automation.ControlType]::ComboBox)) $Name
    }
    function Set-Language([string]$Name) {
        $picker = Find-Control 'languagePicker' ([Windows.Automation.ControlType]::ComboBox) ([Windows.Automation.AutomationElement]::AutomationIdProperty)
        Select-Option $picker $Name
    }
    function Check-Header([string]$state) {
        $element = Find-Control 'fileSelectionHeader' ([Windows.Automation.ControlType]::CheckBox) ([Windows.Automation.AutomationElement]::AutomationIdProperty)
        $toggle = $element.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
        if ($toggle.Current.ToggleState.ToString() -ne $state) {
            throw "Expected header checkbox state $state, found $($toggle.Current.ToggleState)"
        }
        return $element
    }
    function Check-Image([IntPtr]$Handle, [int]$MinArea, [int]$MaxArea) {
        $deadline = [DateTime]::UtcNow.AddSeconds(12)
        do {
            $area = [PhotoPixels]::Count($Handle)
            if ($area -ge $MinArea -and $area -le $MaxArea) { Write-Host "Photo visible ($area sampled pixels)"; return }
            Start-Sleep -Milliseconds 180
        } while ([DateTime]::UtcNow -lt $deadline)
        throw "Expected visible photo area between $MinArea and $MaxArea pixels, found $area"
    }
    Check-Image $app.MainWindowHandle 13000 19000
    Set-Language 'Русский'
    Set-View 'Список'
    Check-Image $app.MainWindowHandle 450 1000
    $header = Check-Header 'On'
    $fileList = Find-Control 'Файлы'
    function Click-Header {
        [PhotoPixels]::ClickHeaderCheckbox([IntPtr]$fileList.Current.NativeWindowHandle, [IntPtr]$header.Current.NativeWindowHandle)
    }
    Click-Header
    $null = Find-Control 'Выбрано 0 из 3' ([Windows.Automation.ControlType]::Text)
    $null = Check-Header 'Off'
    Click-Header
    $null = Find-Control 'Выбрано 3 из 3' ([Windows.Automation.ControlType]::Text)
    $null = Check-Header 'On'
    $skip = Find-Control 'b.txt' ([Windows.Automation.ControlType]::ListItem)
    $skip.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    $null = Find-Control 'Выбрано 2 из 3' ([Windows.Automation.ControlType]::Text)
    $null = Check-Header 'Indeterminate'
    Click-Header
    $null = Find-Control 'Выбрано 3 из 3' ([Windows.Automation.ControlType]::Text)
    $skip.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    Set-Text 'Совпадение' 'absent'
    Set-Text 'Имя файла' 'test-$&$&-$nn'
    Set-Language 'English'
    Check-Image $app.MainWindowHandle 450 1000
    $null = Find-Control '2 of 3 selected' ([Windows.Automation.ControlType]::Text)
    $null = Find-Control 'Ready to rename: 2' ([Windows.Automation.ControlType]::Text)
    $header = Check-Header 'Indeterminate'
    if ($header.Current.Name -ne 'Check or uncheck all files') { throw 'Header checkbox did not switch language' }
    $null = Find-Control 'Replace extension' ([Windows.Automation.ControlType]::CheckBox)
    foreach ($field in @(@{Name='Match'; Value='absent'}, @{Name='File name'; Value='test-$&$&-$nn'})) {
        $edit = Find-Control $field.Name ([Windows.Automation.ControlType]::Edit)
        if ($edit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -cne $field.Value) {
            throw "Language switch changed the contents of $($field.Name)"
        }
    }
    Set-Text 'File name' 'bad?$&$&'
    $null = Find-Control 'Names to fix: 2' ([Windows.Automation.ControlType]::Text)
    Set-Language 'Русский'
    $null = Find-Control 'Исправьте имена: 2' ([Windows.Automation.ControlType]::Text)
    Set-Language 'English'
    Set-Text 'File name' ''
    Select-Option (Find-Control 'View' ([Windows.Automation.ControlType]::ComboBox)) 'Medium tiles'
    Check-Image $app.MainWindowHandle 3300 5200
    Set-Language 'Русский'
    $lastSpacing = 0
    foreach ($preset in @(
        @{ Name = 'Мелкая плитка'; Min = 1150; Max = 1950 },
        @{ Name = 'Обычная плитка'; Min = 3300; Max = 5200 },
        @{ Name = 'Крупная плитка'; Min = 6500; Max = 10000 },
        @{ Name = 'Огромная плитка'; Min = 13000; Max = 19000 }
    )) {
        Set-View $preset.Name
        Check-Image $app.MainWindowHandle $preset.Min $preset.Max
        $firstTile = Find-Control 'a.txt' ([Windows.Automation.ControlType]::ListItem)
        $nextTile = Find-Control 'b.txt' ([Windows.Automation.ControlType]::ListItem)
        $spacing = $nextTile.Current.BoundingRectangle.Left - $firstTile.Current.BoundingRectangle.Left
        if ($spacing -le $lastSpacing) { throw "Tile spacing did not increase for $($preset.Name): $spacing" }
        $lastSpacing = $spacing
    }
    $null = Find-Control 'Выбрано 2 из 3' ([Windows.Automation.ControlType]::Text)
    $list = Find-Control 'Файлы' ([Windows.Automation.ControlType]::List)
    [PhotoPixels]::DoubleClickPhoto([IntPtr]$list.Current.NativeWindowHandle)
    function Check-PhotoWindow([string]$Title = 'Просмотр — c.png') {
        $until = [DateTime]::UtcNow.AddSeconds(12)
        do {
            $windows = [PhotoPixels]::Windows($app.Id)
            $dialog = $windows[$Title]
            if ($dialog) { break }
            Start-Sleep -Milliseconds 150
        } while ([DateTime]::UtcNow -lt $until)
        if (!$dialog) { throw "Photo window missing. Open windows: $($windows.Keys -join ', ')" }
        [PhotoPixels]::CheckWindowIcon($dialog, $iconPath)
        Check-Image $dialog 30000 8000000
        $null = [PhotoPixels]::PostMessage($dialog, 0x10, [IntPtr]::Zero, [IntPtr]::Zero)
        $until = [DateTime]::UtcNow.AddSeconds(5)
        while ([PhotoPixels]::Windows($app.Id).ContainsKey($Title) -and [DateTime]::UtcNow -lt $until) {
            Start-Sleep -Milliseconds 100
        }
    }
    Check-PhotoWindow
    Set-Text 'Имя файла' 'test-$&$&-$nn'
    Set-Language 'English'
    $open = Find-Control 'Preview' ([Windows.Automation.ControlType]::Button)
    $open.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Check-PhotoWindow 'Preview — c.png'
    $apply = Find-Control 'Rename' ([Windows.Automation.ControlType]::Button)
    $apply.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $first = Join-Path $testFolder 'test-a-02.txt'
    $second = Join-Path $testFolder 'test-c-01.png'
    $until = [DateTime]::UtcNow.AddSeconds(10)
    while (!(Test-Path $second) -and [DateTime]::UtcNow -lt $until) { Start-Sleep -Milliseconds 100 }
    if ([IO.File]::ReadAllText($first) -ne 'first' -or (Get-FileHash $second).Hash -ne $photoHash -or [IO.File]::ReadAllText((Join-Path $testFolder 'b.txt')) -ne 'second') {
        throw 'Unexpected result from the Rename button'
    }
    if (![IO.File]::Exists((Join-Path $nested.FullName 'untouched.txt'))) { throw 'Nested file changed' }
    $null = Find-Control 'Files renamed: 2' ([Windows.Automation.ControlType]::Text)
    Set-Language 'Русский'
    $null = Find-Control 'Переименовано файлов: 2' ([Windows.Automation.ControlType]::Text)
    $null = $app.CloseMainWindow()
    if (!$app.WaitForExit(5000)) { throw 'Application did not close' }
    $app = Start-Process -FilePath (Resolve-Path $Executable).Path -PassThru
    $window = Wait-MainWindow $app
    $null = Find-Control 'Язык' ([Windows.Automation.ControlType]::ComboBox)
    $null = Find-Control 'Переименовать' ([Windows.Automation.ControlType]::Button)
    Set-View 'Список'
    $header = Check-Header 'Off'
    if ($header.Current.IsEnabled) { throw 'Header checkbox was enabled in an empty list' }
    Write-Output 'Verified the header checkbox position and all, none, mixed and empty states.'
    Write-Output 'Verified live localization, preserved input and checked files, localized preview and results, and language persistence.'
    Write-Output 'Verified real photo pixels in tiles, list and enlarged preview. Selection, image contents and numbering survived the view switches and rename.'
}
finally {
    if ($app -and !$app.HasExited) {
        $null = $app.CloseMainWindow()
        if (!$app.WaitForExit(3000)) { $app.Kill(); $app.WaitForExit() }
    }
    if ($hadPreference) { [IO.File]::WriteAllBytes($preference, $originalPreference) }
    elseif ([IO.File]::Exists($preference)) { [IO.File]::Delete($preference) }
    Remove-Item -LiteralPath $testFolder -Recurse -Force
}
