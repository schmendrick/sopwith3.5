// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using Sopwith.Core;

namespace Sopwith;

/// <summary>Turns pressed and released keys into the keys of a frame, like the original.</summary>
sealed class Keyboard
{
    Keys pressed, next, previous;

    /// <summary>A key that was released again before the frame still counts for this frame.</summary>
    public Keys TakeFrame()
    {
        previous = next;
        next = pressed;
        return previous;
    }

    public void Press(Keys key)
    {
        pressed |= key;
        next |= key;
    }

    public void Release(Keys key)
    {
        pressed &= ~key;
        next &= ~(key & previous);
    }
}
