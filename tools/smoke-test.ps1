# Starts the packaged Windows editor (ValheimWorldEditor.exe from the release zip) and checks it really
# works, through its test driver, like tools/smoke-test.sh does on Linux: it starts, loads SPIRV-Cross
# (spirv), takes the game's data from the tests' copies beside the world (no Valheim on CI, without
# which no world opens), opens the test world, opens an area in the 3D editor, and draws frames with no OpenGL error, through Direct3D (ANGLE).
# Given the folder with the packages, the editor then also updates itself with its own package, while it runs.
# Usage: tools/smoke-test.ps1 <program file> <world folder> [folder with the packages]
param([Parameter(Mandatory)][string]$Program, [Parameter(Mandatory)][string]$World, [string]$Packages)
$ErrorActionPreference = 'Stop'
$Program = (Resolve-Path $Program).Path
$World = (Resolve-Path $World).Path
$Data = Split-Path $World

# CI's Windows machines start fresh: no settings, worlds or game look there (plain colours then).
$psi = [Diagnostics.ProcessStartInfo]::new($Program, '--driver')
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$p = [Diagnostics.Process]::Start($psi)
$err = $p.StandardError.ReadToEndAsync()
foreach ($c in @('spirv', "gamedata $Data", "world $World", 'area 0 0 1', 'wait 2000', 'state', 'quit')) { $p.StandardInput.WriteLine($c) }
$p.StandardInput.Close()
$out = $p.StandardOutput.ReadToEndAsync()
if (-not $p.WaitForExit(180000)) { $p.Kill(); throw 'smoke test: the editor did not finish within 3 minutes' }
$lines = @($out.Result -split "`r?`n" | Where-Object { $_.StartsWith('@@ ') })
# What drew the map and the 3D view (their "OpenGL ... : <renderer>" lines).
$renderers = @($out.Result -split "`r?`n" | Where-Object { $_ -match '^(map: )?OpenGL ' })
$renderers | ForEach-Object { Write-Host $_ }
$lines | ForEach-Object { if ($_.Length -gt 200) { $_.Substring(0, 200) } else { $_ } }

if ($lines -notcontains '@@ ready') { Write-Host $err.Result; throw 'smoke test: the editor never got ready' }
$errors = @($lines | Where-Object { $_.StartsWith('@@ error') })
if ($errors.Count) { throw "smoke test: $($errors[0])" }
$oks = @($lines | Where-Object { $_.StartsWith('@@ ok ') })
if (-not $oks.Count) { throw 'smoke test: no answer from the editor' }
$s = $oks[-1].Substring(6) | ConvertFrom-Json
$problems = @()
if ($s.page -ne 'editor') { $problems += "page is '$($s.page)', not the 3D editor" }
if (-not $s.frames) { $problems += 'no frame drawn' }
if ($s.glErrors) { $problems += "$($s.glErrors) OpenGL error(s)" }
if (-not ($renderers | Where-Object { $_ -match '^OpenGL ES .*ANGLE' })) { $problems += 'the 3D view was not drawn through Direct3D (ANGLE)' }
if ($problems.Count) { throw ('smoke test: ' + ($problems -join '; ')) }
if ($Packages) {
    $Packages = (Resolve-Path $Packages).Path
    $folder = Split-Path $Program
    Set-Content (Join-Path $folder 'addons\mine.txt') "the user's"
    $p = [Diagnostics.Process]::Start($psi)
    $err = $p.StandardError.ReadToEndAsync()
    foreach ($c in @("update $Packages", 'quit')) { $p.StandardInput.WriteLine($c) }
    $p.StandardInput.Close()
    $out = $p.StandardOutput.ReadToEndAsync()
    if (-not $p.WaitForExit(180000)) { $p.Kill(); throw 'smoke test: the update did not finish within 3 minutes' }
    if ($out.Result -notmatch '(?m)^@@ ok updated ') { Write-Host $out.Result $err.Result; throw 'smoke test: the editor did not update itself' }
    if (-not (Get-ChildItem $folder -Directory -Filter '.update-*' | Where-Object { Test-Path (Join-Path $_.FullName 'before\ValheimWorldEditor.exe') })) { throw 'smoke test: the update moved no program aside' }
    if (-not (Test-Path (Join-Path $folder 'addons\mine.txt'))) { throw "smoke test: the update removed a file of the user's" }
    # A window program: its output is only there when it is asked for.
    $says = & $Program --version | Out-String
    if ($says.Trim() -notmatch '^[0-9.]+$') { throw "smoke test: the program put in place says '$says' for its version" }
    Write-Host 'smoke test: the editor updated itself'
}
Write-Host "smoke test: ok ($($s.frames) frames, $($s.objects) objects, no OpenGL error, ANGLE)"
