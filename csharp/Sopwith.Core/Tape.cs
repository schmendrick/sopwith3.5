// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>
/// A recorded game: a seed, an unused number, and then the frame number and the new keys whenever the keys changed.
/// All of them are 16-bit numbers, lowest byte first.
/// </summary>
public sealed class Tape
{
    readonly short[] entries;
    int position;
    Keys keys;

    public Tape(byte[] data)
    {
        if (data.Length < 4)
            throw new InvalidDataException("The tape has no header.");
        short[] numbers = new short[data.Length / 2];
        for (int i = 0; i < numbers.Length; ++i)
            numbers[i] = unchecked((short)(data[2 * i] | data[2 * i + 1] << 8));
        Seed = numbers[0];
        entries = numbers[2..];
    }

    public short Seed { get; }

    /// <summary>
    /// The keys for the next frame. Call it exactly once per frame: when a game starts again, two frames have the same
    /// number, and each of them takes one entry.
    /// </summary>
    public Keys NextKeys(int frameCounter)
    {
        if (position + 1 >= entries.Length)
            keys = Keys.None;
        else if (entries[position] == frameCounter)
        {
            keys = (Keys)entries[position + 1];
            position += 2;
        }
        return keys;
    }
}
