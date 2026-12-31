// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>
/// Decides what the PC speaker plays. Objects ask for a sound in every frame in which they are visible, and the most
/// important request gets the only voice.
/// </summary>
public sealed class SoundSystem
{
    // The lower the number, the more important.
    const int Theme = 5, Explosion = 10, BombFalling = 20, Firing = 30, PlaneFalling = 40, PlaneTroubled = 50,
        PlaneOk = 60;

    /// <summary>This divider switches the speaker off and gives up the voice.</summary>
    const ushort Silence = 37;

    const ushort FiringTone = 0x1000, FiringPauseTone = 0xf000, StationaryPlaneTone = 0xf000;

    /// <summary>A slide follows its object between the frames. A shot alternates between two tones.</summary>
    enum Kind { Steady, Slide, Shot }

    /// <summary>A sound that lasts as long as it is requested. It may be without the voice.</summary>
    sealed class Sound(Kind kind, GameObject? source, (int, int, int) priority)
    {
        public readonly Kind Kind = kind;
        public readonly GameObject? Source = source;
        public (int Level, int Sub, int Rank) Priority = priority;
        public ushort LastTone;
        public bool HasVoice;
    }

    /// <summary>One per source. All fragments of explosions together have the source null.</summary>
    readonly List<(GameObject? Source, (int Level, int Sub, int Rank) Priority)> requests = [];

    // When an explosion tune pauses, two sounds can both believe they have the voice, and the later one is heard. The
    // original orders them by memory address. The order in which the objects were created comes closest to that.
    readonly List<Sound> sounds = [];

    readonly Tune title = new();
    bool playingTitle;
    bool voiceTaken;
    int ticks;

    /// <summary>The tone a shot returns to. All shots share it.</summary>
    ushort shotTone;

    /// <summary>Only what is on the screen is heard, so a wider screen hears more.</summary>
    readonly int screenWidth;

    public SoundSystem(bool enabled, int screenWidth = Picture.OriginalWidth)
    {
        Enabled = enabled;
        this.screenWidth = screenWidth;
    }

    public bool Enabled { get; private set; }

    /// <summary>What the PC speaker plays now as a clock divider, 0 for silence.</summary>
    public ushort Tone { get; private set; }

    public void PlayTitle()
    {
        Request(null, Theme, 0);
        Update(null, []);
    }

    public void Clear()
    {
        requests.Clear();
        playingTitle = false;
        StopAll();
    }

    public void Toggle()
    {
        if (Enabled)
            Clear();
        Enabled = !Enabled;
    }

    public void Collect(Game game)
    {
        foreach (GameObject obj in game.Objects)
        {
            if (!Picture.IsOnScreen(game, obj, screenWidth))
                continue;
            switch (obj)
            {
                case Plane { Firing: true }:
                    Request(obj, Firing, 0);
                    break;
                case Plane { State: PlaneState.Falling } when obj.Yv.Integer < 0:
                    Request(obj, PlaneFalling, obj.Y.Integer);
                    break;
                case Plane { State: PlaneState.Falling or PlaneState.Stalled }:
                    Request(obj, PlaneTroubled, 0);
                    break;
                case Plane { State: PlaneState.Flying }:
                    Request(obj, PlaneOk, -obj.Speed);
                    break;
                case Bomb when obj.Yv.Integer <= 0:
                    Request(obj, BombFalling, -obj.Y.Integer);
                    break;
                case Target { Firing: true }:
                    Request(obj, Firing, 0);
                    break;
                case Frag { Noisy: true }:
                    Request(null, Explosion, obj.HitCounter);
                    break;
            }
        }
    }

    public void Update(Game game) => Update(game, game.Objects);

    public void Tick(Game? game)
    {
        ++ticks;
        foreach (Sound sound in sounds)
            if (sound.LastTone != 0)
                Adjust(sound);
        if (game != null && game.NoisyFrags != 0)
            game.ExplosionTune.Tick();
        if (playingTitle && title.Tick())
            PlayTitleNote();
    }

    /// <summary>The first request of a source counts.</summary>
    void Request(GameObject? source, int level, int sub)
    {
        if (!requests.Exists(r => r.Source == source))
            requests.Add((source, (level, sub, requests.Count)));
    }

    void Update(Game? game, List<GameObject> objects)
    {
        foreach (GameObject obj in objects)
            if (obj.HasTone)
                obj.Tone = unchecked((ushort)(obj.Tone + obj.ToneChange * ticks));
        ticks = 0;
        playingTitle = false;

        for (int i = sounds.Count - 1; i >= 0; --i)
        {
            Sound sound = sounds[i];
            int request = requests.FindIndex(r => r.Source == sound.Source);
            if (request < 0)
                Remove(sound);
            else
                sound.Priority = requests[request].Priority;
        }

        foreach (var (source, priority) in requests.OrderBy(r => r.Priority))
        {
            bool room = true;
            switch (priority.Level)
            {
                case PlaneOk:
                    ushort engine = priority.Sub == 0
                        ? StationaryPlaneTone
                        : unchecked((ushort)(0xd000 + priority.Sub * 0x1000));
                    room = Play(Kind.Steady, engine, source, priority);
                    break;
                case BombFalling or PlaneFalling:
                    room = Play(Kind.Slide, source!.Tone, source, priority);
                    break;
                case PlaneTroubled:
                    ushort trouble = (game!.Seed & 1) != 0 ? (ushort)0x9000 : (ushort)0xf000;
                    room = Play(Kind.Steady, trouble, source, priority);
                    break;
                case Explosion:
                    room = Play(Kind.Steady, game!.ExplosionTune.Tone, source, priority);
                    break;
                case Firing:
                    room = Play(Kind.Shot, FiringTone, source, priority);
                    break;
                case Theme:
                    title.Restart();
                    PlayTitleNote();
                    playingTitle = true;
                    break;
            }
            if (!room)
                break;
        }

        if (!voiceTaken)
            SoundOff();
        requests.Clear();
    }

    void PlayTitleNote()
    {
        StopAll();
        Play(Kind.Steady, title.Tone, null, (Theme, 0, 0));
    }

    /// <summary>
    /// Starts or continues the sound of this source. Less important sounds are removed until it gets the voice. False if
    /// it does not get it.
    /// </summary>
    bool Play(Kind kind, ushort tone, GameObject? source, (int, int, int) priority)
    {
        Sound? sound = sounds.Find(s => s.Source == source);
        if (sound != null && sound.Kind != kind)
        {
            Remove(sound);
            sound = null;
        }
        bool isNew = sound == null;
        sound ??= new Sound(kind, source, priority);
        while (!Start(sound, tone))
            if (!RemoveLeastImportant(priority))
            {
                Remove(sound);
                return false;
            }
        if (isNew)
        {
            int position = sounds.FindIndex(s => (s.Source?.Id ?? -1) > (source?.Id ?? -1));
            sounds.Insert(position < 0 ? sounds.Count : position, sound);
        }
        return true;
    }

    bool Start(Sound sound, ushort tone)
    {
        sound.LastTone = tone;
        // A slide that has the voice is only changed by the clock ticks.
        return Enabled && ((sound.Kind == Kind.Slide && sound.HasVoice) || Output(sound, tone));
    }

    /// <summary>What a sound does on each tick of the clock.</summary>
    void Adjust(Sound sound)
    {
        if (sound.Kind == Kind.Slide)
        {
            if (sound.Source is { } source && Enabled)
                Output(sound, unchecked((ushort)(source.Tone + source.ToneChange * ticks)));
        }
        else if (sound.Kind == Kind.Shot)
        {
            ushort next = shotTone;
            if (sound.LastTone != FiringPauseTone)
            {
                shotTone = sound.LastTone;
                next = FiringPauseTone;
            }
            if (Enabled)
                Output(sound, next);
            sound.LastTone = next;
        }
    }

    /// <summary>Plays the tone, if the voice is free or already belongs to this sound.</summary>
    bool Output(Sound sound, ushort tone)
    {
        if (tone == Silence)
        {
            sound.HasVoice = false;
            SoundOff();
            return true;
        }
        if (!sound.HasVoice && voiceTaken)
            return false;
        Tone = tone;
        voiceTaken = true;
        sound.HasVoice = true;
        return true;
    }

    /// <summary>The voice stays taken if the speaker is silent already.</summary>
    void SoundOff()
    {
        if (Tone == 0)
            return;
        Tone = 0;
        voiceTaken = false;
    }

    /// <summary>Removes a sound, which may not be in the list yet. The speaker goes on until something changes it.</summary>
    void Remove(Sound sound)
    {
        if (sound.HasVoice)
            voiceTaken = false;
        sounds.Remove(sound);
    }

    bool RemoveLeastImportant((int, int, int) priority)
    {
        Sound? least = sounds.MaxBy(s => s.Priority);
        if (least == null || priority.CompareTo(least.Priority) >= 0)
            return false;
        Remove(least);
        return true;
    }

    void StopAll()
    {
        while (sounds.Count > 0)
            Remove(sounds[^1]);
        SoundOff();
    }
}
