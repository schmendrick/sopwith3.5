// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

sealed class Bullet : GameObject
{
    public Bullet(GameObject shooter, Fixed xv, Fixed yv) : base(shooter.Game)
    {
        Xv = xv;
        Yv = yv;
        X = shooter.X + Rules.PlaneWidth / 2;
        Y = shooter.Y - Rules.PlaneHeight / 2;
        Life = Rules.BulletLife;
        Colour = shooter.Colour;
        Width = 1;
        Height = 1;
    }

    public override bool Update()
    {
        if (--Life == 0)
            return false;
        Move();
        if (X.Integer is < 0 or >= Rules.MaxX || Y.Integer <= Game.Ground[X.Integer])
            return false;
        Sprite = Sprites.Pixel[0];
        Mask = Masks.Pixel;
        return true;
    }

    public override void Collide(GameObject? other)
    {
        if (other is not (Bird or Flock or Smoke))
            Life = 1;
    }
}

sealed class Bomb : GameObject
{
    public Bomb(Plane plane) : base(plane.Game)
    {
        Xv = plane.Xv.Integer;
        Yv = plane.Yv.Integer;
        const int quarter = Rules.Angles / 4;
        Angle = (plane.Angle + (plane.Inverted ? quarter : -quarter)) & (Rules.Angles - 1);
        X = plane.X.Integer + Fixed.Cos(10, Angle).Integer + 4;
        Y = plane.Y.Integer + Fixed.Sin(10, Angle).Integer - 4;
        Life = Rules.BombLife;
        Colour = plane.Colour;
        Width = 8;
        Height = 8;
    }

    public override bool Update()
    {
        if (Life < 0)
            return false;
        if (--Life == 0)
        {
            Fall(Rules.TerminalVelocity);
            Life = Rules.BombLife;
        }
        if (Yv.Integer <= 0)
            StartTone(0x300, 8);
        Move();
        if (X.Integer is < 0 or >= Rules.MaxX || Y.Integer < 0)
        {
            HasTone = false;
            return false;
        }
        Angle = Direction();
        Sprite = Sprites.Bomb[Side][Angle];
        Mask = Masks.Bomb[Angle];
        return true;
    }

    public override void Collide(GameObject? other)
    {
        if (other is Bird or Flock or Smoke)
            return;
        Explode(Game.MinSpeed >> 1, 2, false);
        Life = -1;
        HasTone = false;
        if (other == null)
            MakeCrater();
    }
}

sealed class Frag : GameObject
{
    public const int Person = 0;
    public const int Dust = 7;

    public readonly int Type;

    public Frag(Game game, Fixed x, Fixed y, Fixed xv, Fixed yv, int type, int colour) : base(game)
    {
        X = x;
        Y = y;
        Xv = xv;
        Yv = yv;
        Type = type;
        Colour = colour;
        Life = Rules.FragLife;
        Width = 8;
        Height = 8;
        if (Noisy)
        {
            HasTone = true;
            if (++Game.NoisyFrags == 1)
                Game.ExplosionTune.Restart();
        }
    }

    /// <summary>The pilot falls silently.</summary>
    public bool Noisy => Type != Person;

    void StopNoise()
    {
        if (HasTone)
            --Game.NoisyFrags;
        HasTone = false;
    }

    public override bool Update()
    {
        if (--Life == 0)
        {
            Fall(Type == Person ? -Game.MinSpeed : Rules.TerminalVelocity);
            Life = Rules.FragLife;
        }
        Move();
        // The original looks at the ground first, even outside the map. The fragment is gone either way.
        if (X.Integer is < 0 or >= Rules.MaxX || Y.Integer <= Game.Ground[X.Integer])
        {
            StopNoise();
            return false;
        }
        ++HitCounter;
        Sprite = Sprites.Frag[Side + 1][Type];
        Mask = Masks.Frag[Colour == Rules.Cyan ? 1 : 2][Type];
        return true;
    }

    public override void Collide(GameObject? other)
    {
        if (other is not (Bird or Flock or Frag or Smoke) && (Type != Person || Game.ScorePenalty(other, 200)))
        {
            Life = 1;
            StopNoise();
        }
    }
}

sealed class Smoke : GameObject
{
    readonly Plane owner;

    public Smoke(Plane plane) : base(plane.Game)
    {
        owner = plane;
        X = plane.X.Integer + 8;
        Y = plane.Y.Integer - 8;
        Xv = plane.Xv.Integer;
        Yv = plane.Yv.Integer;
        Life = Rules.SmokeLife;
        Width = 1;
        Height = 1;
        Colour = plane.Colour;
    }

    public override bool Update()
    {
        if (--Life == 0 || owner.State is not (PlaneState.Falling or PlaneState.Crashed))
            return false;
        Sprite = Sprites.Pixel[Side + 1];
        Mask = Masks.Pixel;
        return true;
    }
}
