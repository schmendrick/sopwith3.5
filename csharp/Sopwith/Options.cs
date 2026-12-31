// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using Sopwith.Core;

namespace Sopwith;

/// <summary>The options of the command line, with the letters of the original.</summary>
sealed class Options
{
    public const string Help = """
        -s   Single player
        -c   Single player against computer
        -n   Single player (novice)
        -g#  Start on level # (default: 0)
        -q   Begin with the sound off
        -h*  Record the game to the tape *
        -v*  Play back the tape *. Needs the mode and the level it was recorded with
        -H   Show this help

        Keys: X faster, Z slower, "," climb, "/" descend, "." flip, Space fire, B bomb, H fly home, S sound, Esc quit.
        They are named after a US keyboard. On other keyboards, use the keys in the same places.
        """;

    public GameMode? Mode { get; private set; }
    public int Level { get; private set; }
    public bool Sound { get; private set; } = true;
    public string? RecordTo { get; private set; }
    public string? PlayFrom { get; private set; }
    public bool ShowHelp { get; private set; }

    public static Options Parse(string[] args)
    {
        Options options = new();
        foreach (string arg in args)
        {
            string value = arg.Length > 2 ? arg[2..] : "";
            switch (arg.Length >= 2 && arg[0] == '-' ? arg[1] : '\0')
            {
                case 's': options.Mode = GameMode.Single; break;
                case 'c': options.Mode = GameMode.Computer; break;
                case 'n': options.Mode = GameMode.Novice; break;
                case 'q': options.Sound = false; break;
                case 'H': options.ShowHelp = true; break;
                // Keyboard only, and keys that report when they are released. Here it is always like this.
                case 'k' or 'i': break;
                case 'g' when int.TryParse(value, out int level) && level >= 0: options.Level = level; break;
                case 'h' when value != "": options.RecordTo = TapeFile(value); break;
                case 'v' when value != "": options.PlayFrom = TapeFile(value); break;
                default: throw new ArgumentException($"Unknown or incomplete option: {arg}\n\n{Help}");
            }
        }
        return options;
    }

    static string TapeFile(string name) =>
        name.EndsWith(".tape", StringComparison.OrdinalIgnoreCase) ? name : name + ".tape";
}
