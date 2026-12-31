// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

public enum GameMode { Single, Computer, Novice, Multiple }

/// <summary>A game of several players.</summary>
/// <param name="Players">Humans in the game, 2 to 8. Their positions count from 0, and even ones are cyan.</param>
/// <param name="Local">The position of the player at this computer.</param>
/// <param name="Computers">Planes that the computer flies on top, as far as there are runways.</param>
public sealed record Match(int Players, int Local, int Computers = 0);

public enum GameStatus { Playing, Restarting, Exiting }

[Flags]
public enum Keys
{
    None = 0,
    Accelerate = 1,
    Brake = 2,
    Climb = 4,
    Descend = 8,
    Flip = 0x10,
    Fire = 0x20,
    Bomb = 0x100,
    GoHome = 0x200,
    Break = 0x800,
    /// <summary>Not a key: the other player is gone.</summary>
    Disconnect = 0x8000,
}

/// <summary>The numbers of the original's def.h.</summary>
static class Rules
{
    public const int MaxX = 3000;
    public const int MaxY = 200;
    public const int Angles = 16;
    public const int RunwayLength = 20;
    public const int PlaneWidth = 16;
    public const int PlaneHeight = 16;
    public const int PlayerLives = 5;
    public const int MaxPlanes = 8;
    public const int MaxAmmo = 200;
    public const int MaxBombs = 5;
    public const int MaxFuel = 3 * MaxX;
    public const int MaxThrottle = 4;
    public const int MinSpeed = 4;
    public const int MaxSpeed = 8;
    public const int CruiseHeight = MaxY - 50;
    public const int HomeDistance = 16;
    public const int Close = 32;
    public const int Quit = -5000;
    public const int EndTime = 18;
    public const int FallCount = 10;
    public const int StallCount = 6;
    public const int CrashCount = 10;
    public const int ScorePlane = 50;
    public const int TerminalVelocity = -10;
    public const int BulletSpeed = 10;
    public const int BulletLife = 10;
    public const int BombLife = 5;
    public const int BombDelay = 10;
    public const int SmokeLife = 10;
    public const int FragLife = 3;
    public const int FlockLife = 5;
    public const int BirdLife = 4;
    public const int MinFlockX = 370;
    public const int MaxFlockX = MaxX - MinFlockX;
    public const int TargetHitCount = 10;

    /// <summary>The clock of the PC speaker. A tone is this number divided by the frequency.</summary>
    public const int ClockRate = 1193182;

    // The palette numbers that the original gives its colours. Here they only tell the sides apart.
    public const int Cyan = 31;
    public const int Magenta = 227;
    public const int Tan = 178;
}
