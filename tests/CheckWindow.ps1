param([Parameter(Mandatory)][string]$Executable)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class DesktopWindows {
    delegate bool Visitor(IntPtr hwnd, IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visitor, IntPtr param);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder title, int size);
    public static Dictionary<string, IntPtr> For(int pid) {
        var result = new Dictionary<string, IntPtr>();
        EnumWindows(delegate(IntPtr hwnd, IntPtr param) {
            int processId;
            GetWindowThreadProcessId(hwnd, out processId);
            if (pid == processId) {
                var name = new StringBuilder(512);
                GetWindowText(hwnd, name, name.Capacity);
                if (name.Length > 0) result[name.ToString()] = hwnd;
            }
            return true;
        }, IntPtr.Zero);
        return result;
    }
}
'@

function Wait-For([string]$description, [scriptblock]$probe) {
    $deadline = [DateTime]::UtcNow.AddSeconds(35)
    do {
        $result = & $probe
        if ($result) { return $result }
        if ($app.HasExited) { throw "Application exited while waiting for $description ($($app.ExitCode))" }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    $titles = [DesktopWindows]::For($app.Id).Keys -join ', '
    throw "Timed out waiting for $description. Application windows: $titles"
}
function Find-Element($parent, $property, $value) {
    $condition = [Windows.Automation.PropertyCondition]::new($property, $value)
    return $parent.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
}
function Control([string]$id) {
    Wait-For $id { Find-Element $window ([Windows.Automation.AutomationElement]::AutomationIdProperty) $id }
}
function Click-Control([string]$id) {
    (Control $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Dialog([string]$title) {
    Wait-For $title {
        $handles = [DesktopWindows]::For($app.Id)
        if ($handles.ContainsKey($title)) { [Windows.Automation.AutomationElement]::FromHandle($handles[$title]) }
    }
}
$work = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
$null = New-Item -ItemType Directory -Path "$work/sub"
$preference = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'SimpleFileRenamer/language.txt'
$hadPreference = [IO.File]::Exists($preference)
if ($hadPreference) { $original = [IO.File]::ReadAllBytes($preference) }
$app = $null
try {
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($preference)) | Out-Null
    [IO.File]::WriteAllText($preference, 'en')
    [IO.File]::WriteAllText("$work/b.txt", 'untouched')
    [IO.File]::WriteAllText("$work/sub/nested.txt", 'nested')
    $bitmap = New-Object Drawing.Bitmap(160,100)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([Drawing.Color]::FromArgb(21,179,73))
        $bitmap.Save("$work/a.png", [Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
    $hash = (Get-FileHash "$work/a.png").Hash
    $exe = (Resolve-Path $Executable).Path
    $icon = [Drawing.Icon]::ExtractAssociatedIcon($exe)
    $frame = $icon.ToBitmap()
    try {
        $sample = $frame.GetPixel([int]($frame.Width / 2), [int]($frame.Height / 5))
        if ($sample.B -lt 150 -or $sample.B -le $sample.R + 80) { throw 'Expected the blue application icon in the EXE' }
    } finally { $frame.Dispose(); $icon.Dispose() }

    $app = Start-Process $exe -ArgumentList ('"{0}"' -f $work) -PassThru
    $window = Wait-For 'main window' {
        $app.Refresh()
        if ($app.MainWindowHandle -ne 0) { [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle) }
    }
    $byName = [Windows.Automation.AutomationElement]::NameProperty
    $null = Wait-For 'both top-level files' { Find-Element $window $byName '2 of 2 selected' }
    Click-Control 'AboutButton'
    $about = Dialog 'About'
    $null = Wait-For 'Version 2.0 in About' { Find-Element $about $byName 'Version 2.0' }
    (Find-Element $about $byName 'Close').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Click-Control 'PreviewButton'
    $preview = Dialog ('Preview ' + [char]0x2014 + ' a.png')
    $null = Wait-For 'decoded photo' { Find-Element $preview $byName 'Preview of a.png' }
    (Find-Element $preview $byName 'Close').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()

    (Control 'PatternBox').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('test-$&$&-$nn')
    Click-Control 'NoneButton'
    $null = Wait-For 'disabled rename with no selection' { -not (Control 'RenameButton').Current.IsEnabled }
    Click-Control 'AllButton'
    $row = Wait-For 'b.txt checkbox' {
        $name = [Windows.Automation.PropertyCondition]::new($byName, 'b.txt')
        $type = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::CheckBox)
        $window.FindFirst([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.AndCondition]::new($name,$type))
    }
    $row.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    $null = Wait-For 'only the photo checked' { Find-Element $window $byName '1 of 2 selected' }
    Click-Control 'RenameButton'
    $null = Wait-For 'renamed photo' { Test-Path "$work/test-a-01.png" }
    if ((Get-FileHash "$work/test-a-01.png").Hash -ne $hash -or (Test-Path "$work/a.png") -or
        [IO.File]::ReadAllText("$work/b.txt") -ne 'untouched' -or
        [IO.File]::ReadAllText("$work/sub/nested.txt") -ne 'nested') { throw 'Unexpected changes to file contents or names' }
    Write-Host 'Published EXE passed icon, version, photo preview, selection, and rename checks.'
}
finally {
    if ($app -and -not $app.HasExited) { $app.Kill(); $app.WaitForExit() }
    Remove-Item $work -Recurse -Force
    if ($hadPreference) { [IO.File]::WriteAllBytes($preference,$original) }
    elseif ([IO.File]::Exists($preference)) { [IO.File]::Delete($preference) }
}
