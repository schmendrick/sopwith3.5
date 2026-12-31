// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>Records a game in the format that <see cref="Tape"/> and the C++ version read.</summary>
public sealed class TapeWriter : IDisposable
{
    readonly BinaryWriter output;
    int lastFrame = -1;
    bool written;
    Keys keys;

    public TapeWriter(Stream stream, short seed)
    {
        output = new BinaryWriter(stream);
        output.Write(seed);
        output.Write((short)-1);
    }

    /// <summary>Call it once per frame, with the frame number before the frame.</summary>
    public void Write(int frameCounter, Keys newKeys)
    {
        bool changed = newKeys != keys;
        if (changed)
        {
            // When a game starts again, two frames have the same number, and each of them takes one entry of the tape.
            // Without this one, the first frame would take the entry of the second.
            if (frameCounter == lastFrame && !written)
                Put(frameCounter, keys);
            Put(frameCounter, newKeys);
        }
        written = changed;
        lastFrame = frameCounter;
        keys = newKeys;
    }

    public void Dispose()
    {
        // At the end of a tape all keys are released. An entry for a frame that never comes keeps them pressed.
        if (keys != Keys.None)
            Put(-1, Keys.None);
        output.Dispose();
    }

    void Put(int frame, Keys value)
    {
        output.Write(unchecked((short)frame));
        output.Write((short)value);
    }
}
