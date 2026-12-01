param([Parameter(Mandatory)][string]$Executable)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$testFolder = Join-Path ([System.IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
$null = New-Item -ItemType Directory -Path $testFolder
$app = $null
try {
    [IO.File]::WriteAllText((Join-Path $testFolder 'a.txt'), 'first')
    [IO.File]::WriteAllText((Join-Path $testFolder 'b.txt'), 'second')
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
            if ($null -ne $element) { return $element }
            Start-Sleep -Milliseconds 100
        } while ([DateTime]::UtcNow -lt $deadline)
        throw "Control missing: $Name"
    }
    function Set-Text([string]$Name, [string]$Text) {
        $control = Find-Control $Name ([Windows.Automation.ControlType]::Edit)
        $control.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Text)
    }
    Set-Text 'Совпадение' 'absent'
    Set-Text 'Имя файла' 'test-$&$&-$nn'
    $apply = Find-Control 'Переименовать' ([Windows.Automation.ControlType]::Button)
    $apply.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $first = Join-Path $testFolder 'test-a-02.txt'
    $second = Join-Path $testFolder 'test-b-01.txt'
    $until = [DateTime]::UtcNow.AddSeconds(10)
    while (!(Test-Path $second) -and [DateTime]::UtcNow -lt $until) { Start-Sleep -Milliseconds 100 }
    if ([IO.File]::ReadAllText($first) -ne 'first' -or [IO.File]::ReadAllText($second) -ne 'second') {
        throw 'Unexpected result from the Rename button'
    }
    if (![IO.File]::Exists((Join-Path $nested.FullName 'untouched.txt'))) { throw 'Nested file changed' }
    Write-Output 'Published GUI opened, accepted a template and renamed both files correctly.'
}
finally {
    if ($app -and !$app.HasExited) {
        $null = $app.CloseMainWindow()
        if (!$app.WaitForExit(3000)) { $app.Kill(); $app.WaitForExit() }
    }
    Remove-Item -LiteralPath $testFolder -Recurse -Force
}
