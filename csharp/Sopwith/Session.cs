// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using SDL3;
using Sopwith.Core;

namespace Sopwith;

/// <summary>From the title picture to the end of the game.</summary>
sealed class Session(Options options, Window window, Speaker speaker)
{
    const int TicksPerFrame = 2;
    const int TicksPerLife = 5;

    readonly Picture picture = new();
    readonly SoundSystem sounds = new(options.Sound);
    readonly Clock clock = new();
    Game? game;

    public void Run()
    {
        if ((options.Mode ?? AskForMode()) is GameMode mode)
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
        }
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
        short seed = tape?.Seed ?? unchecked((short)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        using TapeWriter? recorder = options.RecordTo == null ? null : new(File.Create(options.RecordTo), seed);
        game = new Game(mode, options.Level, seed);
        window.ForgetKeys();

        int ticks = 0;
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
