<#
.SYNOPSIS
  Changes a real state dump in one place at a time and checks that replay-compare reports exactly that place.

.DESCRIPTION
  The dump is the reference of the `bomb` recording, so the test follows the real dump format.
#>
param([Parameter(Mandatory = $true)][string]$CompareExe)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$work = Join-Path ([IO.Path]::GetTempPath()) ("sopwith-compare-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $work | Out-Null
$original = Join-Path $work "original.sidecar"
$changed = Join-Path $work "changed.sidecar"
$script:failed = 0

function Read-GzipLines([string]$Path) {
  $gz = New-Object IO.Compression.GZipStream([IO.File]::OpenRead($Path), [IO.Compression.CompressionMode]::Decompress)
  $reader = New-Object IO.StreamReader($gz)
  try { return $reader.ReadToEnd().TrimEnd() -split "\r?\n" } finally { $reader.Dispose() }
}

# Compares and checks the exit code and the first line of the answer, word for word.
function Assert-Compare([string]$Case, [string]$Left, [string]$Right, [int]$ExitCode, [string]$Expected) {
  $answer = @(& $CompareExe $Left $Right)
  if ($LASTEXITCODE -ne $ExitCode -or $answer[0] -cne $Expected) {
    Write-Host "[FAIL] replay-compare: $Case (exit code $LASTEXITCODE, expected $ExitCode)"
    Write-Host "       expected: $Expected"
    Write-Host "       got:      $($answer[0])"
    $script:failed++
  }
}

function Assert-Change([string]$Case, [string[]]$NewLines, [string]$Expected) {
  [IO.File]::WriteAllLines($changed, $NewLines)
  Assert-Compare $Case $original $changed 1 "DIFFERENT: first difference: $Expected"
}

function Get-Field([string]$Line, [string]$Name) {
  return [regex]::Match($Line, "\|$Name=([^|]*)").Groups[1].Value
}

try {
  $lines = Read-GzipLines (Join-Path $PSScriptRoot "golden\bomb.sidecar.gz")
  [IO.File]::WriteAllLines($original, $lines)

  # The rows of one frame in the middle of the recording.
  $begins = @(for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i].StartsWith("FRAME_BEGIN|")) { $i } })
  $begin = $begins[[int]($begins.Count / 2)]
  $end = $begin
  while (-not $lines[$end].StartsWith("FRAME_END|")) { $end++ }
  $frame = Get-Field $lines[$begin] "frame_index"
  $rows = $begin..$end
  $ground = @($rows | Where-Object { $lines[$_].StartsWith("GROUND|") })[0]
  $player = @($rows | Where-Object { $lines[$_].StartsWith("PLAYER|") })[0]
  $objects = @($rows | Where-Object { $lines[$_].StartsWith("OBJECT|") })
  $object = $objects[5]
  $next = $objects[6]
  $id = Get-Field $lines[$object] "entity_id"
  $kind = Get-Field $lines[$object] "object_kind"
  $nextId = Get-Field $lines[$next] "entity_id"
  $nextKind = Get-Field $lines[$next] "object_kind"

  Copy-Item $original $changed
  Assert-Compare "the same dump twice" $original $changed 0 "SAME: files are the same"

  $copy = $lines.Clone()
  $x = [int](Get-Field $lines[$object] "x_int")
  $copy[$object] = $copy[$object].Replace("|x_int=$x|", "|x_int=$($x + 1)|")
  Assert-Change "object field" $copy "frame $frame, OBJECT $id ($kind), field x_int: left $x, right $($x + 1)"

  $copy = $lines.Clone()
  $playerId = Get-Field $lines[$player] "entity_id"
  $life = [int](Get-Field $lines[$player] "life")
  $copy[$player] = $copy[$player].Replace("|life=$life|", "|life=$($life - 1)|")
  Assert-Change "player field" $copy "frame $frame, PLAYER $playerId, field life: left $life, right $($life - 1)"

  $copy = $lines.Clone()
  $columns = (Get-Field $lines[$ground] "ground_values").Split(",")
  $height = [int]$columns[1234]
  $columns[1234] = [string]($height - 2)
  $copy[$ground] = $copy[$ground] -replace "ground_values=.*", ("ground_values=" + ($columns -join ","))
  Assert-Change "ground column" $copy "frame $frame, GROUND, field ground[1234]: left $height, right $($height - 2)"

  $without = @($lines[0..($object - 1)]) + @($lines[($object + 1)..($lines.Count - 1)])
  Assert-Change "missing object" $without ("frame $frame, left has OBJECT $id ($kind) where right has " +
    "OBJECT $nextId ($nextKind); OBJECT $id is missing in right")

  $copy = $lines.Clone()
  $copy[$object] = $lines[$next]
  $copy[$next] = $lines[$object]
  Assert-Change "swapped objects" $copy ("frame $frame, left has OBJECT $id ($kind) where right has " +
    "OBJECT $nextId ($nextKind): both have the two, in a different order")

  $lastFrame = Get-Field $lines[-1] "frame_index"
  Assert-Change "last line missing" $lines[0..($lines.Count - 2)] `
    "frame $lastFrame, right file ends here, the other continues with FRAME_END"
  Assert-Compare "last line missing in the first file" $changed $original 1 `
    "DIFFERENT: first difference: frame $lastFrame, left file ends here, the other continues with FRAME_END"

  $missing = Join-Path $work "no-such-file.sidecar"
  Assert-Compare "file does not exist" $original $missing 2 "ERROR: could not open $missing"
}
finally {
  Remove-Item -Recurse -Force $work
}

if ($script:failed -gt 0) { exit 1 }
exit 0
