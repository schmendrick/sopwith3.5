// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using System.Diagnostics;

namespace Sopwith;

/// <summary>The clock of the PC: 18.2 ticks per second.</summary>
sealed class Clock
{
    const double TicksPerSecond = 1193182.0 / 0x10000;

    /// <summary>After an interruption longer than this, the game goes on without catching up.</summary>
    const int MostTicksBehind = 5;

    readonly long start = Stopwatch.GetTimestamp();
    long last;

    /// <summary>The number of ticks since the last call.</summary>
    public int TakeTicks()
    {
        long now = (long)(Stopwatch.GetElapsedTime(start).TotalSeconds * TicksPerSecond);
        long passed = now - last;
        last = now;
        return passed > MostTicksBehind ? 1 : (int)passed;
    }
}
