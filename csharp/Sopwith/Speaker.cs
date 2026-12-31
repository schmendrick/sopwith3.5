// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using SDL3;
using Sopwith.Core;

namespace Sopwith;

/// <summary>Plays the current tone.</summary>
sealed class Speaker : IDisposable
{
    readonly SquareWave wave = new();
    readonly byte[] block = new byte[SquareWave.BlockSize];

    // SDL calls it from its own thread. The field keeps the garbage collector away from it.
    readonly SDL.AudioStreamCallback callback;
    readonly IntPtr stream;
    volatile ushort tone;

    public Speaker()
    {
        callback = FillStream;
        SDL.AudioSpec spec = new()
        {
            Format = SDL.AudioFormat.AudioU8,
            Channels = 1,
            Freq = SquareWave.SampleRate,
        };
        stream = SDL.OpenAudioDeviceStream(SDL.AudioDeviceDefaultPlayback, in spec, callback, IntPtr.Zero);
        // Without a sound device, the game is played in silence.
        if (stream != IntPtr.Zero)
            SDL.ResumeAudioStreamDevice(stream);
    }

    public ushort Tone
    {
        set => tone = value;
    }

    void FillStream(IntPtr userdata, IntPtr stream, int additionalAmount, int totalAmount)
    {
        for (int missing = additionalAmount; missing > 0; missing -= block.Length)
        {
            wave.Fill(block, tone);
            SDL.PutAudioStreamData(stream, block, block.Length);
        }
    }

    public void Dispose()
    {
        if (stream != IntPtr.Zero)
            SDL.DestroyAudioStream(stream);
    }
}
