// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

enum TargetType { Flag, Chimney, Fuel, Tank }

sealed class Target : GameObject
{
    public readonly TargetType Type;
    public bool Destroyed;

    /// <summary>Puts the target on the ground, and flattens the ground below it.</summary>
    public Target(Game game, int x, int colour, TargetType type) : base(game)
    {
        Type = type;
        Colour = colour;
        Width = 16;
        Height = 16;
        Span<int> below = game.Ground.AsSpan(x, 16);
        int lowest = int.MaxValue, highest = 0;
        foreach (int height in below)
        {
            lowest = Math.Min(lowest, height);
            highest = Math.Max(highest, height);
        }
        int level = Math.Min((lowest + highest) >> 1, Rules.MaxY - 17);
        below.Fill(level);
        X = x;
        Y = level + 16;
    }

    public override bool Update()
    {
        Firing = false;
        if (Game.Level != 0 && !Destroyed && (Game.Level > 1 || (Game.FrameCounter & 1) == 1))
            // Alone, only the player is shot at. With several players, every plane of the other side is.
            foreach (GameObject obj in Game.Objects)
            {
                if (obj is not Plane { Active: true } plane || (Game.Match == null && plane is Computerplane) ||
                    Colour == plane.Colour)
                    continue;
                int distance = Range(X.Integer, Y.Integer, plane.X.Integer, plane.Y.Integer);
                if (distance > 0 && distance < Game.TargetRangeSquared)
                {
                    ShootAhead(plane);
                    break;
                }
            }
        HitCounter = Math.Max(HitCounter - 1, 0);
        Sprite = Destroyed ? Sprites.Debris[Side] : Sprites.Target[Side][(int)Type];
        Mask = Destroyed ? Masks.Debris : Masks.Target[(int)Type];
        return true;
    }

    /// <summary>Shoots at the place where the plane will be in four frames.</summary>
    void ShootAhead(Plane plane)
    {
        Firing = true;
        int bulletSpeed = Game.Level + Rules.BulletSpeed;
        int dx = plane.X.Integer + (plane.Xv.Integer << 2) - X.Integer;
        int dy = plane.Y.Integer + (plane.Yv.Integer << 2) - Y.Integer;
        if (Math.Abs(dx) > 100 || Math.Abs(dy) > 100)
            return;
        int distance = RoughDistance(Math.Abs(dx), Math.Abs(dy));
        if (distance >= 1)
            Game.Add(Children, new Bullet(this, dx * bulletSpeed / distance, dy * bulletSpeed / distance));
    }

    public override void Collide(GameObject? other)
    {
        if (Destroyed || other is Bird or Flock or Smoke or Frag)
            return;
        if (other is Bullet)
        {
            HitCounter += Rules.TargetHitCount;
            if (HitCounter < Rules.TargetHitCount * (Game.Level + 1))
                return;
        }
        Destroyed = true;
        if (Type == TargetType.Fuel)
            Explode(Game.MaxSpeed, 1, false);
        else
            Explode(Game.MinSpeed >> 1, 2, false);
        Game.ScoreDestroyed(this, Type == TargetType.Fuel ? 200 : 100);
        if (!Game.Objects.OfType<Target>().Any(t => t.Colour == Colour && !t.Destroyed))
            Game.AllTargetsDestroyed(Colour);
    }
}
