<#
.SYNOPSIS
  Builds the game, runs the unit tests, replays every recorded game and compares it with its reference.

.DESCRIPTION
  Recordings are played without a window or sound and as fast as possible, all at once, in a temp folder.
  A recording passes only if its state dump is byte-identical to sopwith3/tests/replay/golden/<name>.sidecar.gz.

.PARAMETER SkipBuild
  Use the existing sopwith3.exe and replay-compare.exe.

.PARAMETER Renew
  Names of recordings whose reference is replaced by this build's dump. Only for an intended change of the dump.
#>
param([switch]$SkipBuild, [string[]]$Renew = @())

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$Renew = @($Renew -split ",")  # powershell -File passes "a,b" as one string
$timeoutMs = 30000

$game = Join-Path $PSScriptRoot "sopwith3"
. (Join-Path $game "scripts\replay\recordings.ps1")
$recordings = @(Get-Recordings $game | ForEach-Object { @{ Name = $_.Name; Tape = $_.Tape; Options = $_.Options } })
$golden = Join-Path $game "tests\replay\golden"
$exe = Join-Path $game "sopwith3.exe"
$compare = Join-Path $game "replay-compare.exe"
$failed = 0

function Expand-Gzip([string]$Source, [string]$Target) {
  $in = [IO.File]::OpenRead($Source)
  $out = [IO.File]::Create($Target)
  $gz = New-Object IO.Compression.GZipStream($in, [IO.Compression.CompressionMode]::Decompress)
  try { $gz.CopyTo($out) } finally { $gz.Dispose(); $out.Dispose(); $in.Dispose() }
}

function Compress-Gzip([string]$Source, [string]$Target) {
  $in = [IO.File]::OpenRead($Source)
  $out = [IO.File]::Create($Target)
  $gz = New-Object IO.Compression.GZipStream($out, [IO.Compression.CompressionLevel]::Optimal)
  try { $in.CopyTo($gz) } finally { $gz.Dispose(); $out.Dispose(); $in.Dispose() }
}

$msys = if ($env:MSYS2_ROOT) { $env:MSYS2_ROOT } else { "C:\msys64" }
$saved = @{}
foreach ($name in "PATH", "SDL_VIDEODRIVER", "SDL_AUDIODRIVER", "SOPWITH_FIXED_STEP") {
  $saved[$name] = [Environment]::GetEnvironmentVariable($name, "Process")
}
$work = Join-Path ([IO.Path]::GetTempPath()) ("sopwith-check-" + [Guid]::NewGuid().ToString("N"))

try {
  $env:PATH = "$msys\mingw64\bin;$env:PATH"

  if (-not $SkipBuild) {
    Push-Location (Join-Path $game "src")
    # -B rebuilds everything: the Makefile does not track headers, so a normal build can test old code.
    try { & mingw32-make -B -j6 -s -f Makefile.msys2 all replay-compare } finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { Write-Host "[FAIL] build"; exit 1 }
    Write-Host "[PASS] build"
  }

  & (Join-Path $game "scripts\replay\run-tests.ps1")
  if ($LASTEXITCODE -ne 0) { $failed++ }

  $env:SDL_VIDEODRIVER = "dummy"
  $env:SDL_AUDIODRIVER = "dummy"
  $env:SOPWITH_FIXED_STEP = "1"

  foreach ($r in $recordings) {
    $r.Dir = Join-Path $work $r.Name
    New-Item -ItemType Directory -Force -Path $r.Dir | Out-Null
    Copy-Item $r.Tape (Join-Path $r.Dir "$($r.Name).tape")
    $r.Process = Start-Process -FilePath $exe -ArgumentList (@("-v$($r.Name)") + $r.Options) `
      -WorkingDirectory $r.Dir -WindowStyle Hidden -PassThru
    $null = $r.Process.Handle  # keeps ExitCode readable after the process ends
  }

  foreach ($r in $recordings) {
    $problem = ""
    if (-not $r.Process.WaitForExit($timeoutMs)) {
      $r.Process.Kill()
      $r.Process.WaitForExit()
      $problem = "did not finish within $($timeoutMs / 1000) seconds"
    }
    elseif ($r.Process.ExitCode -ne 0) {
      $problem = "exit code $($r.Process.ExitCode)"
    }
    $actual = Join-Path $r.Dir "$($r.Name).1.sidecar"
    $reference = Join-Path $golden "$($r.Name).sidecar.gz"
    if (-not $problem -and $Renew -contains $r.Name) {
      Compress-Gzip $actual $reference
      Write-Host "[RENEWED] $($r.Name)"
      continue
    }
    if (-not (Test-Path $actual) -or -not (Test-Path $reference)) {
      Write-Host "[FAIL] $($r.Name): $problem no state dump, or no reference"
      $failed++
      continue
    }
    $expected = Join-Path $r.Dir "expected.sidecar"
    Expand-Gzip $reference $expected
    if (-not $problem -and (Get-FileHash $actual).Hash -eq (Get-FileHash $expected).Hash) {
      Write-Host "[PASS] $($r.Name)"
      continue
    }
    # A changed rule can also keep the game from ever ending, so compare even what a stopped or failed run left behind.
    if (-not $problem) { $problem = "differs from its reference" }
    Write-Host "[FAIL] $($r.Name): $problem (left = reference, right = this build)"
    Write-Host ("       " + ((& $compare $expected $actual) -join "`n       "))
    $failed++
  }
}
finally {
  foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name, $saved[$name], "Process") }
  if (Test-Path $work) { Remove-Item -Recurse -Force $work }
}

if ($failed -gt 0) { Write-Host "CHECK FAILED ($failed)"; exit 1 }
Write-Host "CHECK PASSED"
exit 0
