# Dot-source this. Reads the one list of recordings, tests/replay/recordings.csv, which the C# port reads as well.

function Get-GameOptions($Recording) {
  $modes = @{ single = "-s"; computer = "-c"; novice = "-n"; multiple = "-m" }
  if (-not $modes.ContainsKey($Recording.mode)) { throw "$($Recording.name): unknown mode '$($Recording.mode)'" }
  $options = @($modes[$Recording.mode], "-g$([int]$Recording.level)")
  if ($Recording.mode -eq "multiple") {
    $options = @("-m", "-S", "-g$([int]$Recording.level)")
    if ($Recording.network -match "computers=(\d+)") { $options += "-E$($Matches[1])" }
  }
  switch ($Recording.rules) {
    "standard" { }
    "author" { $options += "-D" }
    default { throw "$($Recording.name): unknown rules '$($Recording.rules)'" }
  }
  return $options + "-i", "-q"
}

# Name, Tape (full path), Options (for the C++ game) and Bot (how it was generated, else empty) of every recording.
function Get-Recordings([string]$GameDir) {
  foreach ($r in Import-Csv (Join-Path $GameDir "tests\replay\recordings.csv")) {
    [pscustomobject]@{
      Name    = $r.name
      Tape    = Join-Path $GameDir $r.tape
      Options = [string[]](Get-GameOptions $r)
      Bot     = $r.bot
      # For several players: the position here and the tapes of the others, with full paths.
      Network = [string]$r.network -replace "=(?=tests)", "=$GameDir\"
    }
  }
}
