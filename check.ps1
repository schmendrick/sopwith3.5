<#
.SYNOPSIS
  Builds the game, runs the unit tests, replays every recorded game and compares it with its reference.

.DESCRIPTION
  Recordings are played without a window or sound and as fast as possible, all at once, in a temp folder.
  A recording passes only if its state dump is byte-identical to sopwith3/tests/replay/golden/<name>.sidecar.gz.

.PARAMETER SkipBuild
  Use the existing sopwith3.exe and replay-compare.exe.
#>
param([switch]$SkipBuild)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$recordings = @(
  @{ Name = "bomb";     Mode = "-s" },
  @{ Name = "bird";     Mode = "-s" },
  @{ Name = "computer"; Mode = "-c" },
  @{ Name = "full";     Mode = "-s" }
)
$timeoutMs = 60000

$game = Join-Path $PSScriptRoot "sopwith3"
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
    Copy-Item (Join-Path $game "$($r.Name).tape") $r.Dir
    $r.Process = Start-Process -FilePath $exe -ArgumentList "-v$($r.Name)", $r.Mode, "-i", "-q" `
      -WorkingDirectory $r.Dir -WindowStyle Hidden -PassThru
    $null = $r.Process.Handle  # keeps ExitCode readable after the process ends
  }

  foreach ($r in $recordings) {
    if (-not $r.Process.WaitForExit($timeoutMs)) {
      $r.Process.Kill()
      Write-Host "[FAIL] $($r.Name): did not finish within $($timeoutMs / 1000) seconds"
      $failed++
      continue
    }
    $actual = Join-Path $r.Dir "$($r.Name).1.sidecar"
    if ($r.Process.ExitCode -ne 0 -or -not (Test-Path $actual)) {
      Write-Host "[FAIL] $($r.Name): exit code $($r.Process.ExitCode), or no state dump written"
      $failed++
      continue
    }
    $expected = Join-Path $r.Dir "expected.sidecar"
    Expand-Gzip (Join-Path $golden "$($r.Name).sidecar.gz") $expected
    if ((Get-FileHash $actual).Hash -eq (Get-FileHash $expected).Hash) {
      Write-Host "[PASS] $($r.Name)"
    }
    else {
      Write-Host "[FAIL] $($r.Name): differs from its reference (lhs = reference, rhs = this build)"
      $detail = (& $compare $expected $actual) -join " "
      Write-Host ("       " + $detail.Substring(0, [Math]::Min(600, $detail.Length)))
      $failed++
    }
  }
}
finally {
  foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name, $saved[$name], "Process") }
  if (Test-Path $work) { Remove-Item -Recurse -Force $work }
}

if ($failed -gt 0) { Write-Host "CHECK FAILED ($failed)"; exit 1 }
Write-Host "CHECK PASSED"
exit 0
