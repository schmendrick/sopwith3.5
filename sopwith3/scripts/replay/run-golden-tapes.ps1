<#
.SYNOPSIS
  Golden tape repeatability helper: two playback passes per tape, compare raw bytes of successive sidecars.

.DESCRIPTION
  Locates sopwith3.exe, runs playback twice per configured tape token from -TapeDirectory, then binary-compares
  the two newly emitted basename.<n>.sidecar files. Default tape set is bomb only (quick smoke).

  SKIPs with a clear message when the executable or required .tape files are missing (no CI failure for absent fixtures).

  **Runtime**: each full tape playback runs the game to completion; a pass can take a long wall-clock time even when
  things are working—this is not necessarily a hang.

  **Still unsure?** Watch the active sidecar (`basename.<n>.sidecar` path printed in replay logs or beside the `.tape`).
  If that file's size keeps increasing over time, the simulation is advancing and writing frames—you are **not** hung.

  See docs/replay-usage.md for -v token normalization (e.g. -vbomb opens bomb.tape).

  Token / step matrix for harness-style work: `specs/003-phase2b-determinism-prereqs/quickstart.md` and `tools/README.md`.

.PARAMETER RepoRoot
  Repository root (folder containing sopwith3\sopwith3.exe after build). Defaults to two levels above this script.

.PARAMETER ExePath
  Override path to sopwith3.exe.

.PARAMETER TapeDirectory
  Directory containing *.tape files (working directory for both runs).

.PARAMETER TapeTokens
  Basenames without extension, e.g. bomb, bird. Default: bomb.

.PARAMETER ExtraArgs
  Additional arguments after the replay token (default: single-player expert + IBM keyboard + quiet sound per project docs).

.EXAMPLE
  .\run-golden-tapes.ps1 -TapeDirectory D:\fixtures\sopwith-tapes
#>
param(
  [string] $RepoRoot = "",
  [string] $ExePath = "",
  [string] $TapeDirectory = "",
  [string[]] $TapeTokens = @("bomb"),
  [string[]] $ExtraArgs = @("-s", "-i", "-q")
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $RepoRoot) {
  $RepoRoot = Split-Path -Parent (Split-Path -Parent $scriptDir)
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
  Write-Host "[SKIP] Golden tape repeatability: -TapeDirectory not set (no directory containing .tape files)."
  exit 0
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

  $before = Get-MaxSidecarIndex -Dir $tapeDirFull -Stem $token
  $argList = @("-v$token") + $ExtraArgs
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
