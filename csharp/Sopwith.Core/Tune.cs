// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>
/// The title tune. Each note ends with "/": octave change (&lt; or &gt;), letter (R is a rest), sharp or flat, length,
/// and a dot for one and a half times the length.
/// </summary>
sealed class Tune
{
    const string Notes =
        "b4/d8/d2/r16/c8/b8/a8/b4./c4./c+4./d4./" +
        "e4/g8/g2/r16/>a8/<g8/e8/d2./" +
        "b4/d8/d2/r16/c8/b8/a8/b4./c4./c+4./d4./" +
        "e4/>a8/a2/r16/<g8/f+8/e8/d2./" +
        "d8/g2/r16/g8/g+2/r16/g+8/>a2/r16/a8/c2/r16/" +
        "b8/a8/<g8/>b4/<g8/>b4/<g8/>a4./<g1/";

    const int Tempo = 1440;
    const int RestFrequency = 32000;

    static readonly int[] MajorScale = [0, 2, 3, 5, 7, 8, 10];
    static readonly int[] Frequencies = [440, 466, 494, 523, 554, 587, 622, 659, 698, 740, 784, 831];

    int position;
    int octave;
    int ticksLeft;

    public ushort Tone { get; private set; }

    public void Restart()
    {
        position = 0;
        NextNote();
    }

    /// <summary>One tick of the clock. True if a new note began.</summary>
    public bool Tick()
    {
        if (--ticksLeft >= 0)
            return false;
        NextNote();
        return true;
    }

    void NextNote()
    {
        if (position == 0)
            octave = 0x100;
        int end = Notes.IndexOf('/', position);
        char letter = 'R';
        int semitone = 0, length = 0, dotted = 2;
        foreach (char c in Notes.AsSpan(position, end - position))
            switch (c)
            {
                case '>': octave <<= 1; break;
                case '<': octave >>= 1; break;
                case '+': ++semitone; break;
                case '.': dotted = 3; break;
                case >= '0' and <= '9': length = length * 10 + c - '0'; break;
                default: letter = char.ToUpperInvariant(c); break;
            }
        position = (end + 1) % Notes.Length;

        int frequency = RestFrequency;
        if (letter != 'R')
        {
            semitone += MajorScale[letter - 'A'];
            frequency = Frequencies[semitone] * octave >> 8;
        }
        Tone = (ushort)(Rules.ClockRate / frequency);
        ticksLeft += dotted * Tempo / (length * 60) >> 1;
    }
}
