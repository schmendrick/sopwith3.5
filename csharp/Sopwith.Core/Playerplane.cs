// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

sealed class Playerplane : Plane
{
    /// <summary>The keys this frame acts on. Only the state dump reads it.</summary>
    public Keys Keys;

    public Playerplane(Game game, int runwayX, int colour, bool runwayLeft) : base(game, runwayX, colour, runwayLeft)
    {
        InfiniteAmmo = InfiniteBombs = game.Mode == GameMode.Novice;
        Lives = MaxLives = game.Match == null ? Rules.PlayerLives : 1;
    }

    public override bool Update()
    {
        bool alone = Game.Match == null;
        if (EndStatus != EndStatus.NotFinished && --EndCounter <= 0)
            Game.Status = Game.Quitting || !alone ? GameStatus.Exiting : GameStatus.Restarting;
        Keys = Game.Keys;
        ProcessKeys(Keys);
        if (State == PlaneState.Crashed && HitCounter <= 0)
        {
            // Goes on below 0 while the end of the game is shown. With several players, lives are not counted.
            if (alone)
                --Lives;
            if (EndStatus != EndStatus.Winner && (Life <= Rules.Quit || (alone && Lives <= 0)))
            {
                if (EndStatus == EndStatus.NotFinished)
                    Game.Lose(this);
            }
            else
            {
                PutOnRunway();
                if (EndStatus == EndStatus.Winner)
                    Game.Win(this);
            }
        }
        return base.Update();
    }

    protected override void SteerAfterTheEnd()
    {
        if (EndStatus == EndStatus.Loser)
            GoHome();
    }

    protected override void Quit() => Game.Quitting = true;
}
