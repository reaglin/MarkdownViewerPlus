<#
.SYNOPSIS
    Takes the Store and website screenshots of MarkdownViewer+ (1600 x 1000), from a folder of made-up documents.
.DESCRIPTION
    Drives the window with UI Automation only and captures it with PrintWindow. -Docs is shown as drive N: while it runs, so
    that no real folder name is in a picture, and MARKDOWNVIEWER_DATA keeps the person's own list out of it.
.EXAMPLE
    ./tools/store-shots.ps1 -Exe manual-test/MarkdownViewerPlus.exe -Docs <folder with GardenPlanner, BirdCounter, TrailMap> -Data <empty folder> -OutDir docs/release/screenshots
#>
param([string]$Exe, [string]$Docs, [string]$Data, [string]$OutDir, [int]$Width = 1600, [int]$Height = 1000)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public static class W{[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr d,uint f);}'
[W]::SetProcessDPIAware() | Out-Null
$A = [Windows.Automation.AutomationElement]
function Cond($p, $v) { New-Object Windows.Automation.PropertyCondition($p, $v) }
if (Test-Path 'N:\') { throw 'Drive N: is in use.' }
New-Item -ItemType Directory -Force $OutDir | Out-Null; $OutDir = (Resolve-Path $OutDir).Path
$env:MARKDOWNVIEWER_DATA = $Data
subst N: (Resolve-Path $Docs).Path

function Start-Viewer($theme, [string[]]$files) {
    '{"Theme":"' + $theme + '","ShowContents":true}' | Set-Content "$Data\settings.json"
    $arguments = $files | ForEach-Object { "`"$_`"" }
    $script:p = if ($arguments) { Start-Process $Exe -ArgumentList $arguments -PassThru } else { Start-Process $Exe -PassThru }
    $n = 0; while ($p.MainWindowHandle -eq 0 -and $n++ -lt 50) { Start-Sleep -Milliseconds 200; $p.Refresh() }
    $script:root = $A::FromHandle($p.MainWindowHandle)
    $root.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize($Width, $Height)
    Start-Sleep 3
}
function Shot($name) {
    Start-Sleep -Milliseconds 700
    $b = New-Object Drawing.Bitmap $Width, $Height; $g = [Drawing.Graphics]::FromImage($b); $h = $g.GetHdc()
    [W]::PrintWindow($p.MainWindowHandle, $h, 2) | Out-Null; $g.ReleaseHdc($h); $b.Save("$OutDir\$name.png"); $g.Dispose(); $b.Dispose()
}
function Find-Id($id) { $root.FindFirst('Descendants', (Cond $A::AutomationIdProperty $id)) }
function Select-Id($id) { (Find-Id $id).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select() }
function Stop-Viewer { $p.CloseMainWindow() | Out-Null; if (-not $p.WaitForExit(5000)) { Stop-Process -Id $p.Id } }

try {
    $plan = 'N:\GardenPlanner\docs\PLAN.md'
    $now = Get-Date; $i = 0
    $list = @($plan) + (Get-ChildItem N:\ -Recurse -Filter *.md | Where-Object FullName -ne $plan | ForEach-Object FullName) |
        ForEach-Object { @{ Path = $_; Opened = $now.AddHours(-7 * $i++).ToString('o') } }
    ConvertTo-Json @($list) | Set-Content "$Data\recent.json"

    Start-Viewer 'Light' @()
    Shot '03-recent-files'
    (Find-Id 'Typed').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('plan')
    Shot '04-find-a-file'
    Stop-Viewer

    Start-Viewer 'Light' @('N:\TrailMap\docs\PLAN.md', 'N:\BirdCounter\README.md', $plan)
    Shot '01-page'
    (Find-Id 'ContentsList').FindAll('Children', (Cond $A::ControlTypeProperty ([Windows.Automation.ControlType]::ListItem))) |
        Where-Object { $_.Current.Name -eq 'How much soil' } | ForEach-Object { $_.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select() }
    Start-Sleep 1; Shot '02-formulas-and-code'
    Select-Id 'SourceButton'; Shot '05-source'
    Stop-Viewer

    Start-Viewer 'Dark' @('N:\BirdCounter\README.md', $plan)
    Shot '06-dark'
    Stop-Viewer
}
finally { if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id }; subst N: /D }
