// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using System.Text;
using Sopwith.Core;

// Plays recordings with the C# rules and writes a state dump of each, for comparing with the C++ version.

// No recording is nearly this long. A game that has gone wrong can miss its quit key and would never end.
const int maxFrames = 5000;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: Sopwith.Replay <recordings.csv> <output folder> [name...]");
    return 2;
}

string list = Path.GetFullPath(args[0]);
// The tapes in the list are relative to the sopwith3 folder, two levels above the list.
string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(list)!, "..", ".."));
string[] names = args[2..];
string[][] recordings = [.. File.ReadLines(list).Skip(1).Select(line => line.Split(','))
    .Where(r => names.Length == 0 || names.Contains(r[0]))];
if (recordings.Length == 0 || names.Any(name => recordings.All(r => r[0] != name)))
{
    Console.Error.WriteLine("No such recording in the list.");
    return 2;
}
Directory.CreateDirectory(args[1]);

int failed = 0;
Parallel.ForEach(recordings, recording =>
{
    try
    {
        Play(recording[0], recording[1], recording[2], int.Parse(recording[3]), recording[4]);
    }
    catch (Exception e)
    {
        Interlocked.Increment(ref failed);
        Console.WriteLine($"{recording[0]}: {e.Message}");
    }
});
return failed == 0 ? 0 : 1;

void Play(string name, string tapeFile, string modeName, int level, string rules)
{
    if (rules != "standard")
        throw new NotSupportedException($"The rules '{rules}' are not ported.");
    GameMode mode = Enum.Parse<GameMode>(modeName, ignoreCase: true);
    Tape tape = new(File.ReadAllBytes(Path.Combine(root, tapeFile)));
    Game game = new(mode, level, tape.Seed);
    using StreamWriter output = new(Path.Combine(args[1], name + ".sidecar"), false, new UTF8Encoding(false), 1 << 16);
    StateDump dump = new(output);
    dump.WriteSession(name, mode, tape.Seed);
    for (int frame = 0; game.Status != GameStatus.Exiting; ++frame)
    {
        if (frame == maxFrames)
            throw new InvalidOperationException($"The game did not end within {maxFrames} frames.");
        game.Step(tape.NextKeys(game.FrameCounter));
        dump.WriteFrame(game);
    }
}
