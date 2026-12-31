// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

sealed class Playerplane : Plane
{
    /// <summary>The keys this frame acts on. Only the state dump reads it.</summary>
    public Keys Keys;

    public Playerplane(Game game) : base(game, 1270, Rules.Cyan, false)
    {
        InfiniteAmmo = InfiniteBombs = game.Mode == GameMode.Novice;
        Lives = MaxLives = Rules.PlayerLives;
    }

    public override bool Update()
    {
        if (EndStatus != EndStatus.NotFinished && --EndCounter <= 0)
            Game.Status = Game.Quitting ? GameStatus.Exiting : GameStatus.Restarting;
        Keys = Game.Keys;
        ProcessKeys();
        if (State == PlaneState.Crashed && HitCounter <= 0)
        {
            // Goes on below 0 while the end of the game is shown.
            --Lives;
            if (EndStatus != EndStatus.Winner && (Life <= Rules.Quit || Lives <= 0))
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

    void ProcessKeys()
    {
        Flaps = 0;
        Bombing = false;
        Firing = false;
        if (State == PlaneState.Crashed)
            return;
        if (State != PlaneState.Falling)
        {
            if (EndStatus != EndStatus.NotFinished)
            {
                if (EndStatus == EndStatus.Loser)
                    GoHome();
                return;
            }
            if (Keys.HasFlag(Keys.Break))
            {
                Life = Rules.Quit;
                GoingHome = false;
                if (AtHome)
                {
                    State = PlaneState.Crashed;
                    HitCounter = 0;
                }
                Game.Quitting = true;
            }
            if (Keys.HasFlag(Keys.GoHome) && State == PlaneState.Flying)
                GoingHome = true;
        }
        if (Keys.HasFlag(Keys.Climb))
            ++Flaps;
        if (Keys.HasFlag(Keys.Descend))
            --Flaps;
        if (Keys.HasFlag(Keys.Flip))
            Inverted = !Inverted;
        if (Keys.HasFlag(Keys.Brake) && Throttle > 0)
            --Throttle;
        if (Keys.HasFlag(Keys.Accelerate) && Throttle < Rules.MaxThrottle)
            ++Throttle;
        if ((Keys & (Keys.Climb | Keys.Descend | Keys.Flip | Keys.Brake | Keys.Accelerate)) != 0)
            GoingHome = false;
        Firing = Keys.HasFlag(Keys.Fire);
        Bombing = Keys.HasFlag(Keys.Bomb);
        if (GoingHome)
            GoHome();
    }
}
