<#
.SYNOPSIS
  Builds the C++ game and the C# version, runs the unit tests, plays every recorded game with both and compares it with
  its reference.

.DESCRIPTION
  Recordings are played without a window or sound and as fast as possible, all at once, in a temp folder.
  A recording passes only if its state dump is byte-identical to sopwith3/tests/replay/golden/<name>.sidecar.gz.

.PARAMETER SkipBuild
  Use the existing sopwith3.exe, replay-compare.exe and Sopwith.Replay.exe.

.PARAMETER Renew
  Names of recordings whose reference is replaced by the dump of the C++ game. Only for an intended change of the dump.
#>
param([switch]$SkipBuild, [string[]]$Renew = @())

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$Renew = @($Renew -split ",")  # powershell -File passes "a,b" as one string
$timeoutMs = 30000

$game = Join-Path $PSScriptRoot "sopwith3"
. (Join-Path $game "scripts\replay\recordings.ps1")
$recordings = @(Get-Recordings $game | ForEach-Object { @{ Name = $_.Name; Tape = $_.Tape; Options = $_.Options; Network = $_.Network } })
$golden = Join-Path $game "tests\replay\golden"
$exe = Join-Path $game "sopwith3.exe"
$compare = Join-Path $game "replay-compare.exe"
$port = Join-Path $PSScriptRoot "csharp\Sopwith.Replay"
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

# Reports whether a dump equals its reference. A changed rule can also keep a game from ever ending, so this compares even
# what a stopped or failed run left behind.
function Test-Dump([string]$Name, [string]$Actual, [string]$Expected, [string]$Problem) {
  if (-not (Test-Path $Actual) -or -not (Test-Path $Expected)) {
    Write-Host "[FAIL] ${Name}: $Problem no state dump, or no reference"
    $script:failed++
    return
  }
  if (-not $Problem -and (Get-FileHash $Actual).Hash -eq (Get-FileHash $Expected).Hash) {
    Write-Host "[PASS] $Name"
    return
  }
  if (-not $Problem) { $Problem = "differs from its reference" }
  Write-Host "[FAIL] ${Name}: $Problem (left = reference, right = this build)"
  Write-Host ("       " + ((& $compare $Expected $Actual) -join "`n       "))
  $script:failed++
}

$msys = if ($env:MSYS2_ROOT) { $env:MSYS2_ROOT } else { "C:\msys64" }
$saved = @{}
foreach ($name in "PATH", "SDL_VIDEODRIVER", "SDL_AUDIODRIVER", "SOPWITH_FIXED_STEP", "SOPWITH_REMOTE") {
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
    foreach ($project in $port, (Join-Path $PSScriptRoot "csharp\Sopwith")) {
      $messages = & dotnet build $project -c Release -v q --nologo
      if ($LASTEXITCODE -ne 0) { Write-Host "[FAIL] C# build"; Write-Host ($messages -join "`n"); exit 1 }
    }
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
    $env:SOPWITH_REMOTE = $r.Network
    $r.Process = Start-Process -FilePath $exe -ArgumentList (@("-v$($r.Name)") + $r.Options) `
      -WorkingDirectory $r.Dir -WindowStyle Hidden -PassThru
    $null = $r.Process.Handle  # keeps ExitCode readable after the process ends
    $env:SOPWITH_REMOTE = $null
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
    $expected = Join-Path $r.Dir "expected.sidecar"
    if (-not $problem -and $Renew -contains $r.Name) {
      Compress-Gzip $actual $reference
      Copy-Item $actual $expected
      Write-Host "[RENEWED] $($r.Name)"
      continue
    }
    if (Test-Path $reference) { Expand-Gzip $reference $expected }
    Test-Dump $r.Name $actual $expected $problem
  }

  $dumps = Join-Path $work "csharp"
  $messages = & (Join-Path $port "bin\Release\net10.0\Sopwith.Replay.exe") `
    (Join-Path $game "tests\replay\recordings.csv") $dumps
  if ($LASTEXITCODE -ne 0) { Write-Host "[FAIL] C#: $($messages -join "`n       ")"; $failed++ }
  foreach ($r in $recordings) {
    Test-Dump "$($r.Name) (C#)" (Join-Path $dumps "$($r.Name).sidecar") (Join-Path $r.Dir "expected.sidecar")
  }

  # The same games again, over a real connection within this computer.
  $connected = @("multi-2", "multi-targets", "multi-computers")
  $dumps = Join-Path $work "network"
  $messages = & (Join-Path $port "bin\Release\net10.0\Sopwith.Replay.exe") --network `
    (Join-Path $game "tests\replay\recordings.csv") $dumps @connected
  if ($LASTEXITCODE -ne 0) { Write-Host "[FAIL] network: $($messages -join "`n       ")"; $failed++ }
  foreach ($r in $recordings | Where-Object { $connected -contains $_.Name }) {
    Test-Dump "$($r.Name) (network)" (Join-Path $dumps "$($r.Name).sidecar") (Join-Path $r.Dir "expected.sidecar")
  }
}
finally {
  foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name, $saved[$name], "Process") }
  if (Test-Path $work) { Remove-Item -Recurse -Force $work }
}

if ($failed -gt 0) { Write-Host "CHECK FAILED ($failed)"; exit 1 }
Write-Host "CHECK PASSED"
exit 0
