# Dot-source this. Reads the one list of recordings, tests/replay/recordings.csv, which the C# port reads as well.

function Get-GameOptions($Recording) {
  $modes = @{ single = "-s"; computer = "-c"; novice = "-n" }
  if (-not $modes.ContainsKey($Recording.mode)) { throw "$($Recording.name): unknown mode '$($Recording.mode)'" }
  $options = @($modes[$Recording.mode], "-g$([int]$Recording.level)")
  switch ($Recording.rules) {
    "standard" { }
    "author" { $options += "-D" }
    default { throw "$($Recording.name): unknown rules '$($Recording.rules)'" }
  }
  return $options + "-i", "-q"
}

# Name, Tape (full path) and Options (for the C++ game) of every recording.
function Get-Recordings([string]$GameDir) {
  foreach ($r in Import-Csv (Join-Path $GameDir "tests\replay\recordings.csv")) {
    [pscustomobject]@{
      Name    = $r.name
      Tape    = Join-Path $GameDir $r.tape
      Options = [string[]](Get-GameOptions $r)
    }
  }
}
