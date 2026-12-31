// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

sealed class Computerplane : Plane
{
    readonly int territoryLeft, territoryRight;
    Plane? enemy;

    public Computerplane(Game game, int runwayX, bool runwayLeft, int territoryLeft, int territoryRight)
        : base(game, runwayX, Rules.Magenta, runwayLeft)
    {
        this.territoryLeft = territoryLeft;
        this.territoryRight = territoryRight;
        InfiniteFuel = InfiniteAmmo = InfiniteBombs = true;
    }

    public override bool Update()
    {
        Playerplane player = Game.Player;
        // Remembers the player's plane until it flies again itself.
        if (player.Active && player.EndStatus == EndStatus.NotFinished &&
            player.X.Integer >= territoryLeft && player.X.Integer <= territoryRight)
            enemy = player;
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

    void Pilot()
    {
        if (enemy != null)
            Attack(enemy);
        else if (!AtHome)
            Cruise();
        enemy = null;
    }

    void Attack(Plane target)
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
