<#
.SYNOPSIS
  Golden tape repeatability: two playback passes per tape, compare raw bytes of successive sidecars.

.DESCRIPTION
  Locates sopwith3.exe, runs playback twice per tape, then binary-compares the two new basename.<n>.sidecar files.

  **Invocation (required)** — pass **-All** or **-Single** <target>:

  - **-All** — runs the four Phase 2B fixtures: `bomb`, `bird`, `computer`, `full`.
    `computer` uses **-c** (vs computer); the others use **-s** (single expert). All use **-i -q** as well.
  - **-Single** <target> — runs one of: `bomb`, `bird`, `computer`, `full` with the same rules as -All.

  Run with **no arguments** to print usage. Optional: **-TapeDirectory** (defaults to current directory),
  **-RepoRoot**, **-ExePath**.

  **Runtime**: full playbacks can take a long time. If the active `.sidecar` file keeps growing, progress is OK.

  See docs/replay-usage.md for -v tokens. For the quick reference check use check.ps1 in the repo root.
#>
param(
  [switch] $All,
  [string] $Single = "",
  [string] $RepoRoot = "",
  [string] $ExePath = "",
  [string] $TapeDirectory = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$GoldenTapes = @("bomb", "bird", "computer", "full")

function Show-GoldenTapeHelp {
  Write-Host @"
Golden tape repeatability (two runs, compare new sidecar pair; computer uses -c, others -s)

  .\run-golden-tapes.ps1 -All [-TapeDirectory <dir>]
      Run bomb, bird, computer, full (missing .tape files are skipped).

  .\run-golden-tapes.ps1 -Single <bomb|bird|computer|full> [-TapeDirectory <dir>]
      Run one fixture. `computer` is played with -c -i -q; others with -s -i -q.

  .\run-golden-tapes.ps1 [-ExePath <path>] [-RepoRoot <path>]
      Optional overrides; -TapeDirectory defaults to the current directory.

Examples:
  cd <folder_with_tape_files>
  .\scripts\replay\run-golden-tapes.ps1 -All
  .\scripts\replay\run-golden-tapes.ps1 -Single computer
"@
}

function Get-ExtraArgsForToken {
  param([string] $Token)
  if ($Token -eq "computer") {
    return @("-c", "-i", "-q")
  }
  return @("-s", "-i", "-q")
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $RepoRoot) {
  $RepoRoot = Split-Path -Parent (Split-Path -Parent $scriptDir)
}

if (-not $All -and [string]::IsNullOrWhiteSpace($Single)) {
  Show-GoldenTapeHelp
  exit 0
}

if ($All -and -not [string]::IsNullOrWhiteSpace($Single)) {
  Write-Error "Use either -All or -Single, not both."
  exit 1
}

[string[]] $TapeTokens = @()
if ($All) {
  $TapeTokens = $GoldenTapes
}
else {
  $t = $Single.Trim().ToLowerInvariant()
  $match = $false
  foreach ($g in $GoldenTapes) {
    if ($g -eq $t) { $match = $true; break }
  }
  if (-not $match) {
    Write-Error "Unknown -Single target '$t'. Use one of: $($GoldenTapes -join ', ')."
    exit 1
  }
  $TapeTokens = @($t)
}

function Resolve-Exe {
  param([string] $Root, [string] $Explicit)
  if ($Explicit -and (Test-Path -LiteralPath $Explicit)) {
    return (Resolve-Path -LiteralPath $Explicit).Path
  }
  $candidates = @(
    (Join-Path $Root "sopwith3\sopwith3.exe"),
    (Join-Path $Root "sopwith3.exe")
  )
  foreach ($c in $candidates) {
    if (Test-Path -LiteralPath $c) {
      return (Resolve-Path -LiteralPath $c).Path
    }
  }
  return $null
}

function Get-MaxSidecarIndex {
  param([string] $Dir, [string] $Stem)
  if (-not (Test-Path -LiteralPath $Dir)) {
    return 0
  }
  $pat = "^" + [regex]::Escape($Stem) + "\.(\d+)\.sidecar$"
  $max = 0
  Get-ChildItem -LiteralPath $Dir -File -ErrorAction SilentlyContinue | ForEach-Object {
    $m = [regex]::Match($_.Name, $pat)
    if ($m.Success) {
      $n = [int]$m.Groups[1].Value
      if ($n -gt $max) { $max = $n }
    }
  }
  return $max
}

$exe = Resolve-Exe -Root $RepoRoot -Explicit $ExePath
if (-not $exe) {
  Write-Host "[SKIP] Golden tape repeatability: sopwith3.exe not found (build with sdlbuild.bat / Makefile.msys2 or set -ExePath)."
  exit 0
}

if (-not $TapeDirectory) {
  $TapeDirectory = (Get-Location).Path
}

if (-not (Test-Path -LiteralPath $TapeDirectory)) {
  Write-Host "[SKIP] Golden tape repeatability: TapeDirectory does not exist: $TapeDirectory"
  exit 0
}

$tapeDirFull = (Resolve-Path -LiteralPath $TapeDirectory).Path
$allPassed = $true

foreach ($token in $TapeTokens) {
  $tapePath = Join-Path $tapeDirFull "$token.tape"
  if (-not (Test-Path -LiteralPath $tapePath)) {
    Write-Host "[SKIP] Tape not found: $tapePath (token '$token')"
    continue
  }

  $extraArgs = Get-ExtraArgsForToken -Token $token
  $before = Get-MaxSidecarIndex -Dir $tapeDirFull -Stem $token
  $argList = @("-v$token") + $extraArgs
  Write-Host "Run 1: $exe $($argList -join ' ')  (cwd=$tapeDirFull)"
  $p1 = Start-Process -FilePath $exe -ArgumentList $argList -WorkingDirectory $tapeDirFull -Wait -PassThru -NoNewWindow
  if ($p1.ExitCode -ne 0) {
    Write-Host "[FAIL] First playback exited with code $($p1.ExitCode) for token $token"
    $allPassed = $false
    continue
  }
  $mid = Get-MaxSidecarIndex -Dir $tapeDirFull -Stem $token
  if ($mid -le $before) {
    Write-Host "[FAIL] Expected new sidecar after run 1 for stem '$token' (max index $mid, before $before)."
    $allPassed = $false
    continue
  }
  $firstFile = Join-Path $tapeDirFull "$token.$mid.sidecar"

  Write-Host "Run 2: $exe $($argList -join ' ')  (cwd=$tapeDirFull)"
  $p2 = Start-Process -FilePath $exe -ArgumentList $argList -WorkingDirectory $tapeDirFull -Wait -PassThru -NoNewWindow
  if ($p2.ExitCode -ne 0) {
    Write-Host "[FAIL] Second playback exited with code $($p2.ExitCode) for token $token"
    $allPassed = $false
    continue
  }
  $after = Get-MaxSidecarIndex -Dir $tapeDirFull -Stem $token
  if ($after -le $mid) {
    Write-Host "[FAIL] Expected second new sidecar after run 2 for stem '$token'."
    $allPassed = $false
    continue
  }
  $secondFile = Join-Path $tapeDirFull "$token.$after.sidecar"

  $h1 = Get-FileHash -LiteralPath $firstFile -Algorithm SHA256
  $h2 = Get-FileHash -LiteralPath $secondFile -Algorithm SHA256
  if ($h1.Hash -eq $h2.Hash) {
    Write-Host "[PASS] $token : byte-identical sidecars"
    Write-Host "       $($firstFile | Split-Path -Leaf) vs $($secondFile | Split-Path -Leaf) SHA256=$($h1.Hash)"
  }
  else {
    Write-Host "[FAIL] $token : sidecars differ"
    Write-Host "       $firstFile"
    Write-Host "       $secondFile"
    $allPassed = $false
  }
}

if (-not $allPassed) {
  exit 1
}
exit 0
