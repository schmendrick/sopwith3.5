// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>
/// The game's fixed-point number (S_fix): a whole part and 1/65536ths. Adding two of them cuts the whole part to 16
/// bits. Adding an int does not, and leaves the fraction alone.
/// </summary>
struct Fixed(int integer, ushort frac = 0)
{
    static readonly int[] Sine =
    [
        0x000, 0x062, 0x0b5, 0x0ed, 0x100, 0x0ed, 0x0b5, 0x062,
        0x000, -0x062, -0x0b5, -0x0ed, -0x100, -0x0ed, -0x0b5, -0x062,
    ];

    public int Integer = integer;
    public ushort Frac = frac;

    public static implicit operator Fixed(int value) => new(value);

    public static Fixed operator +(Fixed a, Fixed b) => FromRaw(unchecked(a.Raw + b.Raw));
    public static Fixed operator -(Fixed a, Fixed b) => FromRaw(unchecked(a.Raw - b.Raw));
    public static Fixed operator +(Fixed a, int b) => new(a.Integer + b, a.Frac);
    public static Fixed operator -(Fixed a, int b) => new(a.Integer - b, a.Frac);

    public static Fixed Cos(int radius, int angle) => Sin(radius, angle + Rules.Angles / 4);

    public static Fixed Sin(int radius, int angle)
    {
        int value = radius * Sine[angle & (Rules.Angles - 1)];
        return new(value >> 8, unchecked((ushort)(value << 8)));
    }

    readonly int Raw => unchecked((Integer << 16) + Frac);

    static Fixed FromRaw(int raw) => new(unchecked((short)(raw >> 16)), unchecked((ushort)raw));
}
