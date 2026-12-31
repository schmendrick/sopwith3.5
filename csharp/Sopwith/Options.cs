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
        -m   Several players on a network
        -S   Start a game for several players (the host)
        -C   Join a game, with -A*
        -A*  Name or address of the host
        -R#  The host waits for # other players (default: 1, at most 7)
        -E#  The host adds # planes flown by the computer (default: 0)
        -G   New graphics. -G* takes them from the folder *
        -W#  Width of the screen, 640 to 6000 (default: 640). A wider screen shows more of the world
        -Wfull  As wide as the display
        -q   Begin with the sound off
        -h*  Record the game to the tape *
        -v*  Play back the tape *. Needs the mode and the level it was recorded with
        -H   Show this help

        Keys: X faster, Z slower, "," climb, "/" descend, "." flip, Space fire, B bomb, H fly home, S sound, Esc quit.
        They are named after a US keyboard. On other keyboards, use the keys in the same places.
        """;

    public GameMode? Mode { get; private set; }
    public int Level { get; private set; }
    public int Width { get; set; } = Picture.OriginalWidth;
    public bool FullWidth { get; private set; }
    /// <summary>Where the new graphics are, or null for the original ones.</summary>
    public string? GraphicsFolder { get; private set; }
    public bool Sound { get; private set; } = true;
    public string? RecordTo { get; private set; }
    public string? PlayFrom { get; private set; }
    public bool ShowHelp { get; private set; }

    /// <summary>For several players: true to start the game, false to join, null to ask.</summary>
    public bool? Host { get; private set; }
    public string? Address { get; private set; }
    public int Others { get; private set; } = 1;
    public int Computers { get; private set; }

    public static Options Parse(string[] args)
    {
        Options options = new();
        for (int i = 0; i < args.Length; ++i)
        {
            string arg = args[i];
            // Like the C++ version on the extensions branch, -W also takes the number as the next argument.
            if (arg == "-W" && i + 1 < args.Length)
                arg += args[++i];
            string value = arg.Length > 2 ? arg[2..] : "";
            switch (arg.Length >= 2 && arg[0] == '-' ? arg[1] : '\0')
            {
                case 's': options.Mode = GameMode.Single; break;
                case 'c': options.Mode = GameMode.Computer; break;
                case 'n': options.Mode = GameMode.Novice; break;
                case 'm': options.Mode = GameMode.Multiple; break;
                case 'S' or 'C':
                    options.Mode = GameMode.Multiple;
                    options.Host = arg[1] == 'S';
                    break;
                case 'A' when value != "": options.Address = value; break;
                case 'R' when int.TryParse(value, out int others) && others is >= 1 and <= 7:
                    options.Others = others;
                    break;
                case 'E' when int.TryParse(value, out int computers) && computers is >= 0 and <= 6:
                    options.Computers = computers;
                    break;
                case 'q': options.Sound = false; break;
                case 'H': options.ShowHelp = true; break;
                // Keyboard only, and keys that report when they are released. Here it is always like this.
                case 'k' or 'i': break;
                case 'G':
                    options.GraphicsFolder = value != "" ? value : Path.Combine(AppContext.BaseDirectory, "graphics");
                    break;
                case 'g' when int.TryParse(value, out int level) && level >= 0: options.Level = level; break;
                case 'W' when value == "full": options.FullWidth = true; break;
                case 'W' when int.TryParse(value, out int width) && width >= Picture.OriginalWidth
                    && width <= Picture.MaxWidth && width % 2 == 0:
                    options.Width = width;
                    break;
                case 'h' when value != "": options.RecordTo = TapeFile(value); break;
                case 'v' when value != "": options.PlayFrom = TapeFile(value); break;
                default: throw new ArgumentException($"Unknown or incomplete option: {arg}\n\n{Help}");
            }
        }
        if (options.Mode == GameMode.Multiple && (options.RecordTo != null || options.PlayFrom != null))
            throw new ArgumentException("Tapes are for one player only.");
        return options;
    }

    static string TapeFile(string name) =>
        name.EndsWith(".tape", StringComparison.OrdinalIgnoreCase) ? name : name + ".tape";
}
