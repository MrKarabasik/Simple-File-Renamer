param([Parameter(Mandatory)][string]$Executable)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
public static class PhotoPixels {
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    public static int Count(IntPtr window) {
        Rect bounds;
        if (!GetWindowRect(window, out bounds)) return 0;
        using (var bitmap = new Bitmap(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top)) {
            using (var g = Graphics.FromImage(bitmap)) {
                var dc = g.GetHdc();
                try { PrintWindow(window, dc, 2); } finally { g.ReleaseHdc(dc); }
            }
            int area = 0;
            for (int y = 1; y < bitmap.Height; y += 3)
                for (int x = 1; x < bitmap.Width; x += 3) {
                    var c = bitmap.GetPixel(x, y);
                    if (Math.Abs(c.R-21) < 6 && Math.Abs(c.G-179) < 6 && Math.Abs(c.B-73) < 6) area += 9;
                }
            return area;
        }
    }
}
'@
$testFolder = Join-Path ([System.IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
$null = New-Item -ItemType Directory -Path $testFolder
$app = $null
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
    $until = [DateTime]::UtcNow.AddSeconds(60)
    do {
        Start-Sleep -Milliseconds 200
        $app.Refresh()
        if ($app.HasExited) { throw "Application exited on startup: $($app.ExitCode)" }
    } while ($app.MainWindowHandle -eq 0 -and [DateTime]::UtcNow -lt $until)
    if ($app.MainWindowHandle -eq 0) { throw 'Application window did not appear' }

    $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
    function Find-Control([string]$Name, $Type) {
        $byName = New-Object Windows.Automation.PropertyCondition(
            [Windows.Automation.AutomationElement]::NameProperty, $Name)
        $byType = New-Object Windows.Automation.PropertyCondition(
            [Windows.Automation.AutomationElement]::ControlTypeProperty, $Type)
        $condition = New-Object Windows.Automation.AndCondition($byName, $byType)
        $deadline = [DateTime]::UtcNow.AddSeconds(10)
        do {
            $element = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
            if ($null -eq $element -and $Type -eq [Windows.Automation.ControlType]::Window) {
                $element = [Windows.Automation.AutomationElement]::RootElement.FindFirst(
                    [Windows.Automation.TreeScope]::Children, $condition)
            }
            if ($null -ne $element) { return $element }
            Start-Sleep -Milliseconds 100
        } while ([DateTime]::UtcNow -lt $deadline)
        throw "Control missing: $Name"
    }
    function Set-Text([string]$Name, [string]$Text) {
        $control = Find-Control $Name ([Windows.Automation.ControlType]::Edit)
        $control.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Text)
    }
    function Set-View([string]$Name) {
        $control = Find-Control $Name ([Windows.Automation.ControlType]::RadioButton)
        $control.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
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
    Check-Image $app.MainWindowHandle 3200 160000
    Set-View 'Список'
    Check-Image $app.MainWindowHandle 320 3000
    $skip = Find-Control 'b.txt' ([Windows.Automation.ControlType]::ListItem)
    $skip.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    $null = Find-Control 'Выбрано 2 из 3' ([Windows.Automation.ControlType]::Text)
    Set-View 'Плитка'
    Check-Image $app.MainWindowHandle 3200 160000
    $null = Find-Control 'Выбрано 2 из 3' ([Windows.Automation.ControlType]::Text)
    $photo = Find-Control 'c.png' ([Windows.Automation.ControlType]::ListItem)
    $photo.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $open = Find-Control 'Просмотр' ([Windows.Automation.ControlType]::Button)
    $open.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $dialog = Find-Control 'Просмотр — c.png' ([Windows.Automation.ControlType]::Window)
    Check-Image ([IntPtr]$dialog.Current.NativeWindowHandle) 30000 8000000
    $dialog.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close()
    Set-Text 'Совпадение' 'absent'
    Set-Text 'Имя файла' 'test-$&$&-$nn'
    $apply = Find-Control 'Переименовать' ([Windows.Automation.ControlType]::Button)
    $apply.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $first = Join-Path $testFolder 'test-a-02.txt'
    $second = Join-Path $testFolder 'test-c-01.png'
    $until = [DateTime]::UtcNow.AddSeconds(10)
    while (!(Test-Path $second) -and [DateTime]::UtcNow -lt $until) { Start-Sleep -Milliseconds 100 }
    if ([IO.File]::ReadAllText($first) -ne 'first' -or (Get-FileHash $second).Hash -ne $photoHash -or [IO.File]::ReadAllText((Join-Path $testFolder 'b.txt')) -ne 'second') {
        throw 'Unexpected result from the Rename button'
    }
    if (![IO.File]::Exists((Join-Path $nested.FullName 'untouched.txt'))) { throw 'Nested file changed' }
    Write-Output 'Verified real photo pixels in tiles, list and enlarged preview. Selection, image contents and numbering survived the view switches and rename.'
}
finally {
    if ($app -and !$app.HasExited) {
        $null = $app.CloseMainWindow()
        if (!$app.WaitForExit(3000)) { $app.Kill(); $app.WaitForExit() }
    }
    Remove-Item -LiteralPath $testFolder -Recurse -Force
}
