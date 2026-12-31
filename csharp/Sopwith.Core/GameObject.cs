// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

abstract class GameObject
{
    public readonly Game Game;

    /// <summary>The order in which the objects were created. A copy keeps the number.</summary>
    public readonly int Id;

    public readonly List<GameObject> Children = [];

    // Fields, not properties: X.Integer has to be settable.
    public Fixed X, Y, Xv, Yv;
    public int Angle;
    public bool Inverted;
    public int Speed;
    public bool Firing;
    public int HitCounter;
    public int Life;
    public int Width, Height;
    public int Colour;
    public byte[]? Mask;

    /// <summary>The picture to draw. Null if the object is hidden, or has just appeared and not moved yet.</summary>
    public byte[]? Sprite;

    /// <summary>A tone that slides while it lasts. The numbers divide the clock of the PC speaker.</summary>
    public bool HasTone;
    public ushort Tone;
    public int ToneChange;

    /// <summary>0 for the player's side and 1 for the other, in the lists of sprites.</summary>
    protected int Side => Colour == Rules.Cyan ? 0 : 1;

    protected GameObject(Game game)
    {
        Game = game;
        Id = game.NextObjectId();
    }

    /// <summary>Moves the object on by one frame. False if it no longer exists.</summary>
    public abstract bool Update();

    /// <summary>The object touches another one, or the ground if <paramref name="other"/> is null.</summary>
    public virtual void Collide(GameObject? other) { }

    protected void SetVelocity(int speed, int angle)
    {
        Xv = Fixed.Cos(speed, angle);
        Yv = Fixed.Sin(speed, angle);
    }

    protected void Move()
    {
        X += Xv;
        Y += Yv;
    }

    protected void StartTone(ushort tone, int change)
    {
        if (HasTone)
            return;
        HasTone = true;
        Tone = tone;
        ToneChange = change;
    }

    protected int Direction() => (Math.Sign(Xv.Integer), Math.Sign(Yv.Integer)) switch
    {
        (1, 0) => 0,
        (1, 1) => 1,
        (0, 1) => 2,
        (-1, 1) => 3,
        (-1, 0) => 4,
        (-1, -1) => 5,
        (0, _) => 6,
        _ => 7,
    };

    /// <summary>Slows down sideways while falling, and falls faster.</summary>
    protected void Fall(int terminalVelocity)
    {
        if (Yv.Integer < 0)
            Xv.Integer -= Math.Sign(Xv.Integer);
        if (Yv.Integer > terminalVelocity)
            --Yv.Integer;
    }

    protected void Explode(int speed, int step, bool withPilot)
    {
        for (int i = 1; i <= 15; i += step)
        {
            Fixed xv = Fixed.Cos(speed, i) + Xv.Integer;
            Fixed yv = Fixed.Sin(speed, i) + Yv.Integer;
            int x = xv.Integer + X.Integer + (Width >> 1);
            int y = yv.Integer + Y.Integer + (Height >> 1);
            int random = unchecked(y * x * Game.Seed * 7491);
            int type = unchecked((ushort)(random * i)) * 8 >> 16;
            if (withPilot && type is Frag.Person or Frag.Dust)
            {
                withPilot = false;
                type = Frag.Person;
                xv.Integer = Xv.Integer;
                yv.Integer = -Game.MinSpeed;
            }
            Game.Add(Children, new Frag(Game, x, y, xv, yv, type, Colour));
        }
    }

    protected void MakeCrater()
    {
        ReadOnlySpan<int> depth = [1, 2, 2, 3, 3, 2, 2, 1];
        int left = X.Integer + (Width - 8) / 2;
        for (int i = 0; i < depth.Length; ++i)
        {
            int x = left + i;
            // The original also writes past the ends of the map, into whatever is there.
            if (x is >= 0 and < Rules.MaxX)
                Game.Ground[x] = Math.Max(Game.Ground[x] - depth[i], Math.Max(OriginalGround.Heights[x] - 20, 20));
        }
    }

    /// <summary>
    /// The square of the distance if both sides are below 125, otherwise a rough distance as a negative number.
    /// </summary>
    protected static int Range(int x0, int y0, int x1, int y1)
    {
        int x = Math.Abs(x0 - x1), y = Math.Abs(y0 - y1);
        return x < 125 && y < 125 ? x * x + y * y : -RoughDistance(x, y);
    }

    protected static int RoughDistance(int x, int y) => (Math.Max(x, y) * 7 + (Math.Min(x, y) << 2)) >> 3;
}
