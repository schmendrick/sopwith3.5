// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

sealed class Computerplane : Plane
{
    readonly int territoryLeft, territoryRight;
    readonly bool everywhere;
    GameObject? enemy;

    public Computerplane(Game game, int runwayX, int colour, bool runwayLeft, int territoryLeft, int territoryRight,
        bool everywhere = false) : base(game, runwayX, colour, runwayLeft)
    {
        this.everywhere = everywhere;
        this.territoryLeft = territoryLeft;
        this.territoryRight = territoryRight;
        InfiniteFuel = InfiniteAmmo = InfiniteBombs = true;
    }

    public override bool Update()
    {
        // Remembers the nearest enemy until it flies again itself. With several players, targets are enemies too.
        foreach (GameObject obj in Game.Objects)
            if (obj is Plane { Active: true, EndStatus: EndStatus.NotFinished } ||
                (Game.Match != null && obj is Target { Destroyed: false }))
                Alert(obj);
        Flaps = 0;
        Bombing = false;
        Firing = false;
        if (Active)
        {
            if (EndStatus != EndStatus.NotFinished)
                GoHome();
            else
                Pilot();
        }
        else if (State == PlaneState.Crashed && HitCounter <= 0 && EndStatus == EndStatus.NotFinished)
            PutOnRunway();
        return base.Update();
    }

    void Alert(GameObject obj)
    {
        if (Colour != obj.Colour &&
            (everywhere || (obj.X.Integer >= territoryLeft && obj.X.Integer <= territoryRight)) &&
            (enemy == null || Math.Abs(obj.X.Integer - X.Integer) < Math.Abs(enemy.X.Integer - X.Integer)))
            enemy = obj;
    }

    void Pilot()
    {
        if (enemy != null)
            Attack(enemy);
        else if (!AtHome)
            Cruise();
        enemy = null;
    }

    void Attack(GameObject target)
    {
        if (target.Speed != 0)
            Aim(target.X.Integer - Fixed.Cos(Rules.Close, target.Angle).Integer,
                target.Y.Integer - Fixed.Sin(Rules.Close, target.Angle).Integer, target, false);
        else
            Aim(target.X.Integer, target.Y.Integer + 4, target, false);
    }

    void Cruise() =>
        Aim(Math.Clamp(RunwayX, Rules.MaxX / 3, 2 * Rules.MaxX / 3) + Game.CourseAdjustment,
            Rules.CruiseHeight - (Game.CourseAdjustment >> 1), null, false);
}
