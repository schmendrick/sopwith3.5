// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using System.Net;
using System.Net.Sockets;
using System.Text;
using Sopwith.Core;

// Plays recordings with the C# rules and writes a state dump of each, for comparing with the C++ version.

// No recording is nearly this long. A game that has gone wrong can miss its quit key and would never end.
const int maxFrames = 5000;

// With --network, a recording of several players is played by one game per player, connected like on a real network.
// The dump is the host's, and the games of the others are checked against it.
bool network = args is ["--network", ..];
if (network)
    args = args[1..];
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
        string settings = recording.Length > 6 ? recording[6] : "";
        if (!network)
            Play(recording[0], recording[1], recording[2], int.Parse(recording[3]), recording[4], settings);
        else
            PlayConnected(recording[0], recording[1], int.Parse(recording[3]), settings);
    }
    catch (Exception e)
    {
        Interlocked.Increment(ref failed);
        Console.WriteLine($"{recording[0]}: {e.Message}");
    }
});
return failed == 0 ? 0 : 1;

void Play(string name, string tapeFile, string modeName, int level, string rules, string network)
{
    if (rules != "standard")
        throw new NotSupportedException($"The rules '{rules}' are not ported.");
    GameMode mode = Enum.Parse<GameMode>(modeName, ignoreCase: true);
    Tape tape = new(File.ReadAllBytes(Path.Combine(root, tapeFile)));
    // Such as "local=1;computers=2;0=a.tape": the position here, and the tapes with the keys of the others.
    Dictionary<string, string> settings = network.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(entry => entry.Split('=')).ToDictionary(entry => entry[0], entry => entry[1]);
    Dictionary<int, Tape> others = settings.Where(s => int.TryParse(s.Key, out _)).ToDictionary(s => int.Parse(s.Key),
        s => new Tape(File.ReadAllBytes(Path.Combine(root, s.Value))));
    Match? match = mode != GameMode.Multiple ? null : new(others.Count + 1, int.Parse(settings["local"]),
        int.Parse(settings.GetValueOrDefault("computers", "0")));
    Game game = new(mode, level, tape.Seed, match);
    using StreamWriter output = new(Path.Combine(args[1], name + ".sidecar"), false, new UTF8Encoding(false), 1 << 16);
    StateDump dump = new(output);
    dump.WriteSession(name, mode, tape.Seed);
    for (int frame = 0; game.Status != GameStatus.Exiting; ++frame)
    {
        if (frame == maxFrames)
            throw new InvalidOperationException($"The game did not end within {maxFrames} frames.");
        foreach (var (position, other) in others)
            game.SetRemoteKeys(position, other.NextKeys(game.FrameCounter));
        game.Step(tape.NextKeys(game.FrameCounter));
        dump.WriteFrame(game);
    }
}

void PlayConnected(string name, string tapeFile, int level, string settingsText)
{
    Dictionary<string, string> settings = settingsText.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(entry => entry.Split('=')).ToDictionary(entry => entry[0], entry => entry[1]);
    int local = int.Parse(settings["local"]), computers = int.Parse(settings.GetValueOrDefault("computers", "0"));
    if (local != 0)
        throw new NotSupportedException("Only recordings seen by the host can be played this way.");
    Dictionary<int, string> files = settings.Where(s => int.TryParse(s.Key, out _))
        .ToDictionary(s => int.Parse(s.Key), s => s.Value);
    files[0] = tapeFile;
    Tape[] tapes = [.. Enumerable.Range(0, files.Count).Select(i => new Tape(File.ReadAllBytes(Path.Combine(root, files[i]))))];

    using CancellationTokenSource limit = new(TimeSpan.FromSeconds(20));
    using TcpListener listener = new(IPAddress.Loopback, 0);
    listener.Start();
    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
    Task<Link> hosting = Link.HostAsync(listener, tapes.Length - 1, tapes[0].Seed, level, computers, limit.Token);
    Link[] links = new Link[tapes.Length];
    Task<Link>[] joining = [.. tapes.Skip(1).Select(_ => Link.JoinAsync("127.0.0.1", port, limit.Token))];
    links[0] = hosting.GetAwaiter().GetResult();
    foreach (Task<Link> task in joining)
        links[task.GetAwaiter().GetResult().Match.Local] = task.Result;

    Game[] games = [.. links.Select(l => new Game(GameMode.Multiple, l.Level, l.Seed, l.Match))];
    using StreamWriter output = new(Path.Combine(args[1], name + ".sidecar"), false, new UTF8Encoding(false), 1 << 16);
    StateDump dump = new(output);
    dump.WriteSession(name, GameMode.Multiple, tapes[0].Seed);
    Keys[] all = new Keys[tapes.Length];
    for (int frame = 0; games[0].Status != GameStatus.Exiting; ++frame)
    {
        if (frame == maxFrames)
            throw new InvalidOperationException($"The game did not end within {maxFrames} frames.");
        // A player whose game is over stays connected here, because the recording goes on with their keys.
        for (int i = 0; i < links.Length; ++i)
            links[i].Send(tapes[i].NextKeys(games[i].FrameCounter));
        // The host goes first, because the others wait for what it sends.
        for (int i = 0; i < links.Length; ++i)
        {
            while (!links[i].TryReceive(all))
            {
                limit.Token.ThrowIfCancellationRequested();
                Thread.Yield();
            }
            for (int other = 0; other < all.Length; ++other)
                if (other != i)
                    games[i].SetRemoteKeys(other, all[other]);
            if (games[i].Status != GameStatus.Exiting)
                games[i].Step(all[i]);
        }
        dump.WriteFrame(games[0]);
        // Until a game ends, all computers must agree on everything.
        if (games.All(g => g.Status != GameStatus.Exiting) && games.Skip(1).Any(g => g.Fingerprint() != games[0].Fingerprint()))
            throw new InvalidOperationException($"The games differ after frame {frame + 1}.");
    }
    foreach (Link link in links)
        link.Dispose();
}
