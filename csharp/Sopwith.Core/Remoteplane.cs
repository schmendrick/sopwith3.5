// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>
/// The plane of a player at another computer. It differs a little from <see cref="Playerplane"/>, as in the original:
/// it does not fly home after losing.
/// </summary>
sealed class Remoteplane : Plane
{
    readonly int position;

    public Remoteplane(Game game, int runwayX, int colour, bool runwayLeft, int position)
        : base(game, runwayX, colour, runwayLeft)
    {
        this.position = position;
        Lives = MaxLives = 1;
    }

    public override bool Update()
    {
        Keys keys = Game.RemoteKeys[position];
        if (keys.HasFlag(Keys.Disconnect))
            return false;
        ProcessKeys(keys);
        if (State == PlaneState.Crashed && HitCounter <= 0 && Life > Rules.Quit)
            PutOnRunway();
        return base.Update();
    }
}
