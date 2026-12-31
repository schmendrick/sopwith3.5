<#
.SYNOPSIS
  Records the generated tapes: every recording in tests/replay/recordings.csv that has an entry in its `bot` column.

.DESCRIPTION
  A bot plays the real game in place of the keyboard (tools/tape_bot.cpp) and the game itself records the tape.
  The same bot settings always give the same tape. Every tape is then played by the normal game, which must reach
  the same state in every frame as while recording.

  Bot settings are <scenario>:<seeds>:<frames>. Scenarios:
    win      destroys all enemy targets and goes on to the next level
    targets  stays close to enemy targets, so that they shoot (they do from level 1)
    brake    uses the brake in level flight, in a climb until the plane stalls, and on the runway
    crash    crashes until the last life is lost and the game starts again
    novice   flies against the ceiling and slower than possible, with endless bombs and bullets
    random   random keys in between random destinations
  Every tape ends with the quit key.

  After adding or changing a tape, write its reference: check.ps1 -Renew <name>

.PARAMETER Name
  Record only these recordings.
#>
param([string[]]$Name = @())

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

. (Join-Path $PSScriptRoot "recordings.ps1")
$game = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Name = @($Name -split ",")
$recordings = @(Get-Recordings $game | Where-Object { $_.Bot -and ($Name.Count -eq 0 -or $Name -contains $_.Name) })
if ($recordings.Count -eq 0) { throw "no generated recording with that name in recordings.csv" }

$msys = if ($env:MSYS2_ROOT) { $env:MSYS2_ROOT } else { "C:\msys64" }
$saved = @{}
foreach ($variable in "PATH", "SDL_VIDEODRIVER", "SDL_AUDIODRIVER", "SOPWITH_FIXED_STEP", "SOPWITH_BOT") {
  $saved[$variable] = [Environment]::GetEnvironmentVariable($variable, "Process")
}
$work = Join-Path ([IO.Path]::GetTempPath()) ("sopwith-tapes-" + [Guid]::NewGuid().ToString("N"))
$failed = 0

# Runs one game per recording at the same time. The options in $Switch are -h (record) or -v (play).
function Invoke-Games([string]$Exe, [string]$Switch) {
  $running = foreach ($r in $recordings) {
    $env:SOPWITH_BOT = $r.Bot
    $process = Start-Process -FilePath (Join-Path $game $Exe) -ArgumentList (@("$Switch$($r.Name)") + $r.Options) `
      -WorkingDirectory (Join-Path $work $r.Name) -WindowStyle Hidden -PassThru
    $null = $process.Handle
    $process
  }
  foreach ($process in $running) {
    if (-not $process.WaitForExit(60000)) { $process.Kill(); throw "$Exe did not finish within 60 seconds" }
    if ($process.ExitCode -ne 0) { throw "$Exe failed with exit code $($process.ExitCode)" }
  }
}

try {
  $env:PATH = "$msys\mingw64\bin;$env:PATH"
  Push-Location (Join-Path $game "src")
  try { & mingw32-make -B -j6 -s -f Makefile.msys2 all tape-bot } finally { Pop-Location }
  if ($LASTEXITCODE -ne 0) { throw "build failed" }

  $env:SDL_VIDEODRIVER = "dummy"
  $env:SDL_AUDIODRIVER = "dummy"
  $env:SOPWITH_FIXED_STEP = "1"
  foreach ($r in $recordings) { New-Item -ItemType Directory -Force -Path (Join-Path $work $r.Name) | Out-Null }

  Invoke-Games "tape-bot.exe" "-h"
  Invoke-Games "sopwith3.exe" "-v"

  foreach ($r in $recordings) {
    $dir = Join-Path $work $r.Name
    $recorded = Join-Path $dir "$($r.Name).1.sidecar"
    $played = Join-Path $dir "$($r.Name).2.sidecar"
    if ((Get-FileHash $recorded).Hash -ne (Get-FileHash $played).Hash) {
      Write-Host "[FAIL] $($r.Name): playing the tape gives another game than recording it"
      $failed++
      continue
    }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $r.Tape) | Out-Null
    Copy-Item (Join-Path $dir "$($r.Name).tape") $r.Tape
    Write-Host "[RECORDED] $($r.Name)"
  }
}
finally {
  foreach ($variable in $saved.Keys) { [Environment]::SetEnvironmentVariable($variable, $saved[$variable], "Process") }
  if (Test-Path $work) { Remove-Item -Recurse -Force $work }
}

if ($failed -gt 0) { exit 1 }
exit 0
