// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

sealed class Flock : GameObject
{
    public Flock(Game game, int x, int y, int xv) : base(game)
    {
        X = x;
        Y = y;
        Xv = xv;
        Life = Rules.FlockLife;
        Width = 16;
        Height = 16;
        Colour = Rules.Tan;
        Game.Add(Children, new Bird(this, 1));
    }

    public override bool Update()
    {
        if (Life == -1)
            return false;
        if (--Life == 0)
        {
            Inverted = !Inverted;
            Life = Rules.FlockLife;
        }
        if (X.Integer is < Rules.MinFlockX or > Rules.MaxFlockX)
            Xv = -Xv.Integer;
        Move();
        Sprite = Sprites.Flock[Inverted ? 1 : 0];
        Mask = Masks.Flock[Inverted ? 1 : 0];
        return true;
    }

    public override void Collide(GameObject? other)
    {
        if (other is Bird or Flock or Smoke)
            return;
        for (int i = 0; i < 8; ++i)
            Game.Add(Children, new Bird(this, i));
        Life = -1;
    }
}

sealed class Bird : GameObject
{
    static readonly int[] ScatterX = [8, 3, 0, 6, 7, 14, 10, 12];
    static readonly int[] ScatterY = [16, 1, 8, 3, 12, 10, 7, 14];
    static readonly int[] ScatterXv = [-2, 2, -3, 3, -1, 1, 0, 0];
    static readonly int[] ScatterYv = [-1, -2, -1, -2, -1, -2, -1, -2];

    public Bird(Flock flock, int number) : base(flock.Game)
    {
        X = flock.X + ScatterX[number];
        Y = flock.Y - ScatterY[number];
        Xv = ScatterXv[number];
        Yv = ScatterYv[number];
        Life = Rules.BirdLife;
        Width = 4;
        Height = 2;
        Colour = flock.Colour;
    }

    public override bool Update()
    {
        if (Life == -1)
            return false;
        if (Life == -2)
        {
            Yv = -Yv.Integer;
            Xv = (Game.FrameCounter & 7) - 4;
            Life = Rules.BirdLife;
        }
        else if (--Life == 0)
        {
            Inverted = !Inverted;
            Life = Rules.BirdLife;
        }
        Move();
        Sprite = Sprites.Bird[Inverted ? 1 : 0];
        if (X.Integer is < 0 or >= Rules.MaxX || Y.Integer <= Game.Ground[X.Integer] || Y.Integer >= Rules.MaxY)
        {
            Y -= Yv;
            Life = -2;
            Sprite = null;
        }
        Mask = Masks.Bird[Inverted ? 1 : 0];
        return true;
    }

    public override void Collide(GameObject? other)
    {
        if (other is not (Bird or Flock or Smoke))
            Life = Game.ScorePenalty(other, 25) ? -1 : -2;
    }
}

sealed class Ox : GameObject
{
    public bool Dead;

    public Ox(Game game, int x, int y) : base(game)
    {
        X = x;
        Y = y;
        Width = 16;
        Height = 16;
        Colour = Rules.Cyan;
    }

    public override bool Update()
    {
        Sprite = Sprites.Ox[Dead ? 1 : 0];
        Mask = Masks.Ox[Dead ? 1 : 0];
        return true;
    }

    public override void Collide(GameObject? other)
    {
        if (Dead || other is Bird or Flock or Smoke or Frag)
            return;
        Game.ScorePenalty(other, 200);
        Dead = true;
    }
}
