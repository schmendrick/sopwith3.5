// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

// Wounded planes exist only in Author's Edition, which is not ported.
enum PlaneState { Flying, Crashed, Falling, Stalled }

enum EndStatus { NotFinished, Winner, Loser }

abstract class Plane : GameObject
{
    /// <summary>What the autopilot tries, in this order: straight on, down, up.</summary>
    static readonly int[] AutoFlaps = [0, -1, 1];

    static readonly int[] Gravity = [0, -1, -2, -3, -4, -3, -2, -1, 0, 1, 2, 3, 4, 3, 2, 1];

    public EndStatus EndStatus;
    public PlaneState State;
    public bool Collided;
    public int Lives, MaxLives;
    public short Score;
    public int Ammo = Rules.MaxAmmo;
    public int Bombs = Rules.MaxBombs;
    public bool AtHome;
    public int EndCounter = 1;
    public int CollisionXv, CollisionYv;
    public int Throttle, Flaps;
    public int BombDelay;
    public bool GoingHome;

    protected bool Bombing;
    protected bool InfiniteFuel, InfiniteAmmo, InfiniteBombs;

    protected readonly int RunwayX;
    readonly int runwayY;
    readonly bool runwayLeft;

    protected Plane(Game game, int runwayX, int colour, bool runwayLeft) : base(game)
    {
        RunwayX = runwayX;
        this.runwayLeft = runwayLeft;
        Colour = colour;
        Width = Rules.PlaneWidth;
        Height = Rules.PlaneHeight;
        Life = Rules.MaxFuel;
        PutOnRunway();
        runwayY = Y.Integer;
    }

    public bool Active => State is PlaneState.Flying or PlaneState.Stalled;

    /// <summary>Also gives a crashed plane new fuel, ammunition and bombs.</summary>
    protected void PutOnRunway()
    {
        X = RunwayX;
        Y = Game.Ground.AsSpan(RunwayX, Rules.RunwayLength + 1).ToArray().Max() + 13;
        BombDelay = 0;
        HitCounter = 0;
        Throttle = 0;
        Flaps = 0;
        Speed = 0;
        SetVelocity(0, 0);
        Inverted = runwayLeft;
        Angle = Inverted ? Rules.Angles / 2 : 0;
        Firing = false;
        Bombing = false;
        GoingHome = false;
        AtHome = true;
        if (State == PlaneState.Crashed)
        {
            Ammo = Rules.MaxAmmo;
            Bombs = Rules.MaxBombs;
            Life = Rules.MaxFuel;
        }
        State = PlaneState.Flying;
        Collided = false;
    }

    public override bool Update() => UpdatePlane();

    /// <summary>What the keys of a human player do.</summary>
    protected void ProcessKeys(Keys keys)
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
                SteerAfterTheEnd();
                return;
            }
            if (keys.HasFlag(Keys.Break))
            {
                Life = Rules.Quit;
                GoingHome = false;
                if (AtHome)
                {
                    State = PlaneState.Crashed;
                    HitCounter = 0;
                }
                Quit();
            }
            if (keys.HasFlag(Keys.GoHome) && State == PlaneState.Flying)
                GoingHome = true;
        }
        if (keys.HasFlag(Keys.Climb))
            ++Flaps;
        if (keys.HasFlag(Keys.Descend))
            --Flaps;
        if (keys.HasFlag(Keys.Flip))
            Inverted = !Inverted;
        if (keys.HasFlag(Keys.Brake) && Throttle > 0)
            --Throttle;
        if (keys.HasFlag(Keys.Accelerate) && Throttle < Rules.MaxThrottle)
            ++Throttle;
        if ((keys & (Keys.Climb | Keys.Descend | Keys.Flip | Keys.Brake | Keys.Accelerate)) != 0)
            GoingHome = false;
        Firing = keys.HasFlag(Keys.Fire);
        Bombing = keys.HasFlag(Keys.Bomb);
        if (GoingHome)
            GoHome();
    }

    protected virtual void SteerAfterTheEnd() { }

    protected virtual void Quit() { }

    bool UpdatePlane()
    {
        if (Collided)
        {
            Xv.Integer = CollisionXv;
            Yv.Integer = CollisionYv;
            Collided = false;
        }

        switch (State)
        {
            case PlaneState.Crashed:
                --HitCounter;
                break;
            case PlaneState.Falling:
                FallDown();
                break;
            default:
                // A plane that begins to stall or fall starts its frame again.
                if (!Fly())
                    return UpdatePlane();
                break;
        }

        int inverted = Inverted ? 1 : 0;
        if (EndStatus == EndStatus.Winner)
        {
            // The original can look one picture too far here, see findings.md.
            int picture = Math.Min(EndCounter / Rules.EndTime, Masks.Finale.Length - 1);
            Sprite = Sprites.Finale[Side][picture];
            Mask = Masks.Finale[picture];
        }
        else if (State == PlaneState.Falling && Xv.Integer == 0 && Yv.Integer < 0)
        {
            Sprite = Sprites.Falling[Side][inverted];
            Mask = Masks.Falling[inverted];
        }
        else
        {
            Sprite = Sprites.Plane[Side][inverted][Angle];
            Mask = Masks.Plane[inverted][Angle];
        }
        Move();
        X.Integer = Math.Clamp(X.Integer, 0, Rules.MaxX - Width);
        if (BombDelay != 0)
            --BombDelay;
        if (AtHome && State == PlaneState.Flying)
            Refuel();
        if (State == PlaneState.Falling)
            Game.Add(Children, new Smoke(this));
        return true;
    }

    void FallDown()
    {
        HitCounter -= 2;
        if (Yv.Integer < 0 && Xv.Integer != 0)
            HitCounter += Inverted != (Xv.Integer < 0) ? -Flaps : Flaps;
        if (HitCounter <= 0)
        {
            if (Yv.Integer < 0 && Xv.Integer == 0)
                Inverted = !Inverted;
            Fall(Rules.TerminalVelocity);
            HitCounter = Rules.FallCount;
        }
        Angle = Direction() << 1;
        if (Yv.Integer <= 0)
            StartTone(0x1200, -8);
    }

    /// <summary>One frame of a flying or stalled plane. False if it has just begun to stall or fall.</summary>
    bool Fly()
    {
        bool stalled = false;
        if (State == PlaneState.Stalled)
        {
            stalled = Angle != 3 * Rules.Angles / 4 || Speed < Game.MinSpeed;
            if (!stalled)
                State = PlaneState.Flying;
        }
        else if (Y.Integer >= Rules.MaxY)
        {
            if (Game.Mode == GameMode.Novice)
                Angle = 3 * Rules.Angles / 4;
            else
            {
                Stall();
                stalled = true;
            }
        }
        if (EndStatus == EndStatus.Winner ||
            (Game.Match == null && Game.Player.EndStatus == EndStatus.Winner))
            return true;
        if (Life <= 0 && !AtHome)
        {
            Hit();
            Game.ScoreDestroyed(this, Rules.ScorePlane);
            return false;
        }

        int angle = Angle;
        int speed = Speed;
        bool changed = false;
        if (Flaps != 0)
        {
            angle = (angle + (Inverted ? -Flaps : Flaps)) & (Rules.Angles - 1);
            changed = true;
        }
        if ((Game.FrameCounter & 3) == 0)
        {
            if (!stalled && speed < Game.MinSpeed && Game.Mode != GameMode.Novice)
            {
                --speed;
                changed = true;
            }
            else
            {
                int change = Math.Sign(Game.MinSpeed + Throttle + Gravity[angle] - speed);
                speed += change;
                changed |= change != 0;
            }
        }
        if (changed)
        {
            if (AtHome)
                speed = Throttle != 0 || Flaps != 0 ? Game.MinSpeed : 0;
            else if (speed <= 0 && !stalled)
            {
                if (Game.Mode != GameMode.Novice)
                {
                    Stall();
                    return false;
                }
                speed = 1;
            }
            Speed = speed;
            Angle = angle;
            if (stalled)
            {
                Xv = 0;
                Yv = -speed;
            }
            else
                SetVelocity(speed, angle);
        }
        if (stalled && --HitCounter == 0)
        {
            Inverted = !Inverted;
            Angle = (Rules.Angles / 2 - Angle) & (Rules.Angles - 1);
            HitCounter = Rules.StallCount;
        }
        if (Firing && Ammo > 0)
        {
            int bulletSpeed = Speed + Game.Level + Rules.BulletSpeed;
            Game.Add(Children, new Bullet(this, Fixed.Cos(bulletSpeed, Angle), Fixed.Sin(bulletSpeed, Angle)));
            if (!InfiniteAmmo)
                --Ammo;
        }
        if (Bombing && BombDelay == 0 && Bombs > 0)
        {
            Game.Add(Children, new Bomb(this));
            if (!InfiniteBombs)
                --Bombs;
            BombDelay = Rules.BombDelay;
        }
        if (!InfiniteFuel)
            Life -= Speed;
        if (Speed != 0)
            AtHome = false;
        return true;
    }

    public override void Collide(GameObject? other)
    {
        if (State == PlaneState.Crashed || EndStatus == EndStatus.Winner || other is Smoke || (other is Bird && AtHome))
            return;
        if (other == null)
        {
            bool falling = State == PlaneState.Falling;
            if (falling)
                HasTone = false;
            else
                Game.ScoreDestroyed(this, Rules.ScorePlane);
            Explode(Game.MinSpeed >> 1, 6, State == PlaneState.Flying);
            MakeCrater();
            Crash();
            return;
        }
        if (State == PlaneState.Falling)
            return;
        if (other is not Bullet)
        {
            Explode(Game.MinSpeed >> 1, 6, State == PlaneState.Flying);
            if (other is Plane)
            {
                Game.CollisionAdjustX = -Game.CollisionAdjustX;
                CollisionXv = ((Xv.Integer + other.Xv.Integer) >> 1) + Game.CollisionAdjustX;
                Game.CollisionAdjustY = -Game.CollisionAdjustY;
                CollisionYv = ((Yv.Integer + other.Yv.Integer) >> 1) + Game.CollisionAdjustY;
                Collided = true;
            }
        }
        Hit();
        Game.ScoreDestroyed(this, Rules.ScorePlane);
    }

    void Stall()
    {
        Xv = 0;
        Yv = 0;
        Inverted = false;
        Angle = 7 * Rules.Angles / 8;
        Speed = 0;
        HitCounter = Rules.StallCount;
        State = PlaneState.Stalled;
        AtHome = false;
    }

    void Hit()
    {
        Xv.Frac = 0;
        Yv.Frac = 0;
        HitCounter = Rules.FallCount;
        State = PlaneState.Falling;
        AtHome = false;
    }

    void Crash()
    {
        Angle = (Angle + (Xv.Integer < 0 ? 2 : -2)) & (Rules.Angles - 1);
        State = PlaneState.Crashed;
        AtHome = false;
        Speed = 0;
        Xv = 0;
        Yv = 0;
        HitCounter = Rules.CrashCount;
    }

    void Refuel()
    {
        Life = Math.Min(Life + Rules.MaxFuel / 100, Rules.MaxFuel);
        Ammo = Math.Min(Ammo + Rules.MaxAmmo / 100, Rules.MaxAmmo);
        if (Bombs != Rules.MaxBombs && Game.FrameCounter % 20 == 0)
            ++Bombs;
    }

    protected void GoHome()
    {
        if (AtHome)
            return;
        if (Math.Abs(X.Integer - RunwayX) < Rules.HomeDistance && Math.Abs(Y.Integer - runwayY) < Rules.HomeDistance)
            PutOnRunway();
        else
            Aim(RunwayX, runwayY, null, false);
    }

    /// <summary>The autopilot: sets flaps and throttle to get to this place, and shoots at the target on the way.</summary>
    protected void Aim(int destX, int destY, GameObject? target, bool longWay)
    {
        if (State == PlaneState.Stalled && Angle != 3 * Rules.Angles / 4)
        {
            Flaps = -1;
            return;
        }
        int distX = X.Integer - destX;
        if (Math.Abs(distX) > 200)
        {
            if (Xv.Integer != 0 && distX < 0 == Xv.Integer < 0)
            {
                if (HitCounter == 0)
                    HitCounter = Y.Integer > Rules.CruiseHeight ? 2 : 1;
                Aim(X.Integer, HitCounter == 1 ? Y.Integer + 25 : Y.Integer - 25, null, true);
                return;
            }
            HitCounter = 0;
            Aim((distX < 0 ? 150 : -150) + X.Integer,
                Math.Min(Rules.CruiseHeight - Game.CourseAdjustment, Y.Integer + 100), null, true);
            return;
        }
        if (!longWay)
            HitCounter = 0;
        if (Speed != 0)
        {
            int distY = Y.Integer - destY;
            if (distY != 0 && Math.Abs(distY) < 6)
                Y.Integer -= Math.Sign(distY);
            else if (distX != 0 && Math.Abs(distX) < 6)
                X.Integer -= Math.Sign(distX);
        }

        Span<int> range = stackalloc int[3];
        Span<int> altitude = stackalloc int[3];
        Span<bool> doomed = stackalloc bool[3];
        int newSpeed = Math.Max(Game.MinSpeed, Math.Min(Speed + 1, Game.MaxSpeed));
        for (int i = 0; i < 3; ++i)
        {
            int newAngle = (Angle + (Inverted ? -AutoFlaps[i] : AutoFlaps[i])) & (Rules.Angles - 1);
            int x = (X + Fixed.Cos(newSpeed, newAngle)).Integer;
            int y = (Y + Fixed.Sin(newSpeed, newAngle)).Integer;
            range[i] = Range(x, y, destX, destY);
            altitude[i] = y - OriginalGround.At(x + 8);
            doomed[i] = IsDoomed(x, y, altitude[i]);
        }
        if (target != null && WouldHit(target))
            Firing = true;

        int best = -1;
        for (int i = 0; i < 3; ++i)
            if (range[i] >= 0 && !doomed[i] && (best < 0 || range[i] < range[best]))
                best = i;
        if (best < 0)
            // These are rough distances as negative numbers, so the largest is the closest.
            for (int i = 0; i < 3; ++i)
                if (range[i] < 0 && !doomed[i] && (best < 0 || range[i] > range[best]))
                    best = i;

        if (Speed < Game.MinSpeed)
            Throttle = Rules.MaxThrottle;
        if (best >= 0)
        {
            if (Throttle < Rules.MaxThrottle)
                ++Throttle;
        }
        else
        {
            if (Throttle != 0)
                --Throttle;
            best = 0;
            for (int i = 1; i < 3; ++i)
                if (altitude[i] > altitude[best])
                    best = i;
        }
        Flaps = AutoFlaps[best];
        if (Flaps == 0 && Speed != 0)
            Inverted = Xv.Integer < 0;
    }

    /// <summary>Is this place too close to the ground, or to the first target near it?</summary>
    bool IsDoomed(int x, int y, int altitude)
    {
        if (altitude > 50)
            return false;
        if (altitude < 20)
            return true;
        foreach (Target target in Game.Objects.OfType<Target>())
        {
            int targetX = target.X.Integer;
            if (targetX < x - 32 || targetX >= x + 32 + Game.MaxSpeed)
                continue;
            if (targetX > x + 32)
                return false;
            if (y <= target.Y.Integer + (target.Destroyed ? 8 : 16))
                return true;
        }
        return false;
    }

    /// <summary>Would a bullet fired now hit the target, if it keeps its course?</summary>
    bool WouldHit(GameObject target)
    {
        Fixed targetX = target.X, targetY = target.Y;
        Fixed bulletXv = Fixed.Cos(Speed + Rules.BulletSpeed, Angle);
        Fixed bulletYv = Fixed.Sin(Speed + Rules.BulletSpeed, Angle);
        Fixed bulletX = X + Rules.PlaneWidth / 2;
        Fixed bulletY = Y - Rules.PlaneHeight / 2;
        for (int i = 0; i < Rules.BulletLife; ++i)
        {
            bulletX += bulletXv;
            bulletY += bulletYv;
            targetX += target.Xv;
            targetY += target.Yv;
            int distance = Range(bulletX.Integer, bulletY.Integer, targetX.Integer, targetY.Integer);
            if (distance is < 0 or > 125 * 125)
                return false;
            int dx = bulletX.Integer - targetX.Integer;
            int dy = targetY.Integer - bulletY.Integer;
            if (dx is >= 0 and < Rules.PlaneWidth && dy is >= 0 and < Rules.PlaneHeight)
                return true;
        }
        return false;
    }
}
