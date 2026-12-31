// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>The sound of the PC speaker, in blocks as the original calculates them: a tone only changes between blocks.
/// </summary>
public sealed class SquareWave
{
    public const int SampleRate = 22050;
    public const int BlockSize = 1024;

    // What SDL 1.2 makes of the loudest square wave at the volume of the original, in unsigned 8-bit samples.
    const byte Low = 112, Silence = 128, High = 143;

    long time;
    float lastFrequency;

    /// <param name="block">The samples, 8 bits without a sign.</param>
    /// <param name="tone">The clock of the PC speaker divided by the frequency, or 0 for silence.</param>
    public void Fill(Span<byte> block, ushort tone)
    {
        if (tone == 0)
        {
            block.Fill(Silence);
            return;
        }
        // With float like the original, because the division below depends on how it rounds.
        float frequency = Rules.ClockRate / ((float)tone * SampleRate);
        // Meant to let a new tone go on where the last one was, but the original rounds. This is part of its sound.
        time *= (long)(lastFrequency / frequency);
        for (int i = 0; i < block.Length; ++i)
            block[i] = (time + i) * (double)frequency % 1 < 0.5 ? High : Low;
        time += block.Length;
        lastFrequency = frequency;
    }
}
