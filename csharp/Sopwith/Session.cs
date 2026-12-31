// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using System.Net;
using System.Net.Sockets;
using SDL3;
using Sopwith.Core;

namespace Sopwith;

/// <summary>From the title picture to the end of the game.</summary>
sealed class Session(Options options, Window window, Speaker speaker)
{
    const int TicksPerFrame = 2;
    const int TicksPerLife = 5;

    readonly Picture picture = new(options.Width, options.GraphicsFolder is { } folder ? new(folder) : null);
    readonly SoundSystem sounds = new(options.Sound, options.Width);
    readonly Clock clock = new();
    Game? game;
    Link? link;
    int ticks;

    public void Run()
    {
        if ((options.Mode ?? AskForMode()) is not GameMode mode)
            return;
        if (mode != GameMode.Multiple)
            Play(mode);
        else if ((options.Host ?? AskForSide()) is bool host)
            using (link = Connect(host))
                if (link != null)
                    Play(mode);
    }

    /// <summary>Null if the player wants to quit.</summary>
    GameMode? AskForMode()
    {
        picture.DrawTitle();
        window.Show(picture);
        sounds.PlayTitle();
        SDL.Keycode key = WaitForKey();
        sounds.Clear();
        speaker.Tone = sounds.Tone;

        picture.DrawMenu();
        window.Show(picture);
        while (true)
        {
            if (window.Closed || key == SDL.Keycode.Escape)
                return null;
            key = WaitForKey();
            if (key == SDL.Keycode.S)
                return GameMode.Single;
            if (key == SDL.Keycode.C)
                return GameMode.Computer;
            if (key == SDL.Keycode.M)
                return GameMode.Multiple;
        }
    }

    /// <summary>True to start a game, false to join one, null to quit.</summary>
    bool? AskForSide()
    {
        picture.DrawMessage("Key: S - Server (start game)", "     C - Client (join game)");
        window.Show(picture);
        while (true)
        {
            SDL.Keycode key = WaitForKey();
            if (window.Closed || key == SDL.Keycode.Escape)
                return null;
            if (key is SDL.Keycode.S or SDL.Keycode.C)
                return key == SDL.Keycode.S;
        }
    }

    /// <summary>Waits for the other players. Null if the player does not want to wait any longer.</summary>
    Link? Connect(bool host)
    {
        if (!host && options.Address == null)
            throw new ArgumentException("To join a game, start with -A and the name or address of the host, such as -C -Amypc.");

        using CancellationTokenSource cancel = new();
        using TcpListener? listener = host ? new(IPAddress.Any, Link.Port) : null;
        listener?.Start();
        Task<Link> connecting = listener != null
            ? Link.HostAsync(listener, options.Others, unchecked((short)DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                options.Level, options.Computers, cancel.Token)
            : Link.JoinAsync(options.Address!, Link.Port, cancel.Token);

        picture.DrawMessage(host ? $"Waiting for players on {Dns.GetHostName()}" : $"Joining {options.Address}",
            "Esc to quit");
        window.Show(picture);
        window.ForgetKeys();
        while (!connecting.IsCompleted)
        {
            WaitForTick();
            if (window.Closed || window.MenuKey == SDL.Keycode.Escape)
            {
                cancel.Cancel();
                return null;
            }
        }
        return connecting.GetAwaiter().GetResult();
    }

    SDL.Keycode WaitForKey()
    {
        window.ForgetKeys();
        while (!window.Closed && window.MenuKey == 0)
            WaitForTick();
        return window.MenuKey;
    }

    void Play(GameMode mode)
    {
        Tape? tape = options.PlayFrom == null ? null : new Tape(File.ReadAllBytes(options.PlayFrom));
        short seed = link?.Seed ?? tape?.Seed ?? unchecked((short)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        using TapeWriter? recorder = options.RecordTo == null ? null : new(File.Create(options.RecordTo), seed);
        game = new Game(mode, link?.Level ?? options.Level, seed, link?.Match);
        window.ForgetKeys();

        ticks = 0;
        while (game.Status != GameStatus.Exiting)
        {
            while (ticks < TicksPerFrame)
            {
                ticks += WaitForTick();
                if (window.Closed)
                    return;
            }
            ticks -= TicksPerFrame;

            if (window.SoundKeyPressed)
                sounds.Toggle();
            window.ForgetKeys();
            Keys keys = window.Keyboard.TakeFrame();
            // Whoever presses a key takes over from the tape.
            if (keys != Keys.None)
                tape = null;
            if (tape != null)
                keys = tape.NextKeys(game.FrameCounter);
            recorder?.Write(game.FrameCounter, keys);
            if (link != null)
            {
                if (ExchangeKeys(keys) is not Keys own)
                    return;
                keys = own;
                // Time spent waiting for the others is not made up.
                ticks = Math.Min(ticks, TicksPerFrame);
            }

            game.Step(keys, Show);
            sounds.Update(game);
            speaker.Tone = sounds.Tone;

            if (game.Status == GameStatus.Restarting)
            {
                game.Restart(CountLife);
                ticks = 0;
            }
        }
    }

    /// <summary>Sends the keys of this player and waits for the others'. Null if the window is closed.</summary>
    Keys? ExchangeKeys(Keys keys)
    {
        Keys[] all = new Keys[link!.Match.Players];
        link.Send(keys);
        while (!link.TryReceive(all))
        {
            ticks += WaitForTick();
            if (window.Closed)
                return null;
        }
        for (int i = 0; i < all.Length; ++i)
            if (i != link.Match.Local)
                game!.SetRemoteKeys(i, all[i]);
        return all[link.Match.Local];
    }

    void Show()
    {
        picture.Draw(game!);
        window.Show(picture);
        sounds.Collect(game!);
    }

    void CountLife()
    {
        Show();
        for (int ticks = 0; ticks < TicksPerLife && !window.Closed;)
            ticks += WaitForTick();
    }

    /// <summary>Sleeps a moment and returns how many ticks have passed, which is mostly none.</summary>
    int WaitForTick()
    {
        window.ReadEvents();
        int ticks = clock.TakeTicks();
        for (int i = 0; i < ticks; ++i)
            sounds.Tick(game);
        speaker.Tone = sounds.Tone;
        if (ticks == 0)
            Thread.Sleep(1);
        return ticks;
    }
}
