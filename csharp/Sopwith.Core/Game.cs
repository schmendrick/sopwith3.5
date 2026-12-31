// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>
/// The rules of Sopwith 3 without graphics, sound and input. Everything a game consists of is in this object.
/// Not ported: Author's Edition (-D). Each computer in a game of several players has its own Game, and all stay equal
/// because each is given the keys of all players.
/// </summary>
public sealed class Game
{
    internal readonly int[] Ground = new int[Rules.MaxX];
    internal readonly List<GameObject> Objects = [];
    internal Playerplane Player = null!;

    /// <summary>The planes whose scores count and are shown: the first cyan one, and in a game of several players the
    /// first magenta one.</summary>
    internal Plane[] ScorePlanes = [];

    internal readonly Match? Match;

    /// <summary>The keys of the other players in this frame, by position.</summary>
    internal readonly Keys[] RemoteKeys = new Keys[Rules.MaxPlanes];

    internal readonly GameMode Mode;

    /// <summary>Decides which fragments an explosion makes. It never changes.</summary>
    internal readonly short Seed;

    internal int Level;
    internal Keys Keys;
    internal bool Quitting;
    internal int MinSpeed, MaxSpeed, TargetRangeSquared;
    internal int CollisionAdjustX, CollisionAdjustY;

    /// <summary>The noise of explosions is a tune played very fast. It begins again after a moment without noise.</summary>
    internal readonly Tune ExplosionTune = new();
    internal int NoisyFrags;

    short savedScore;
    int nextObjectId;

    public Game(GameMode mode, int level, short seed, Match? match = null)
    {
        if ((mode == GameMode.Multiple) != (match != null))
            throw new ArgumentException("A game of several players, and only that, needs a match.", nameof(match));
        if (match != null && (match.Players is < 2 or > Rules.MaxPlanes || match.Local < 0 ||
            match.Local >= match.Players || match.Computers < 0))
            throw new ArgumentOutOfRangeException(nameof(match));
        Match = match;
        Mode = mode;
        Level = level;
        Seed = seed;
        StartLevel();
    }

    public GameStatus Status { get; internal set; }

    /// <summary>
    /// Counts the frames, except those in which a game ends and starts again. The next frame has the same number then.
    /// </summary>
    public int FrameCounter { get; private set; }

    /// <summary>The autopilot aims a little beside the destination, on the other side every 16 frames.</summary>
    internal int CourseAdjustment => (FrameCounter & 0x1f) < 16 ? 16 : 0;

    internal int NextObjectId() => nextObjectId++;

    /// <summary>A short summary of where everything is, to compare the games of several computers.</summary>
    public string Fingerprint() => string.Join(';', Objects.Select(o => $"{o.Id}:{o.X.Integer},{o.Y.Integer},{o.Angle}")) +
        "|" + string.Join(',', ScorePlanes.Select(p => p.Score));

    /// <summary>Gives the keys of another player for the next <see cref="Step"/>.</summary>
    public void SetRemoteKeys(int position, Keys keys) => RemoteKeys[position] = keys;

    /// <summary>Plays one frame. After a frame that ended with <see cref="GameStatus.Restarting"/>, the next one belongs
    /// to a new game or level.</summary>
    /// <param name="moved">Called after everything has moved and before the collisions, which is what the original
    /// shows.</param>
    public void Step(Keys keys, Action? moved = null)
    {
        if (Status == GameStatus.Exiting)
            throw new InvalidOperationException("The game is over.");
        if (Status == GameStatus.Restarting)
            Restart();
        Keys = keys;
        UpdateObjects();
        moved?.Invoke();
        CheckCollisions();
    }

    void StartLevel()
    {
        OriginalGround.Heights.CopyTo(Ground, 0);
        Objects.Clear();
        if (Match == null)
            Add(Objects, Player = new Playerplane(this, 1270, Rules.Cyan, false));
        else
            AddPlanesOfAll(Match);
        if (Mode == GameMode.Computer)
        {
            Add(Objects, new Computerplane(this, 1720, Rules.Magenta, true, 1155, 2088));
            Add(Objects, new Computerplane(this, 588, Rules.Magenta, false, 0, 1154));
            Add(Objects, new Computerplane(this, 2456, Rules.Magenta, true, 2089, Rules.MaxX));
        }
        ReadOnlySpan<(int X, int Colour, TargetType Type)> targets =
        [
            (191, Rules.Magenta, TargetType.Chimney),
            (284, Rules.Magenta, TargetType.Tank),
            (409, Rules.Magenta, TargetType.Chimney),
            (539, Rules.Magenta, TargetType.Chimney),
            (685, Rules.Magenta, TargetType.Tank),
            (807, Rules.Magenta, TargetType.Flag),
            (934, Rules.Magenta, TargetType.Chimney),
            (1210, Rules.Cyan, TargetType.Fuel),
            (1240, Rules.Cyan, TargetType.Flag),
            (1440, Rules.Cyan, TargetType.Tank),
            (1550, Rules.Magenta, TargetType.Tank),
            (1750, Rules.Magenta, TargetType.Flag),
            (1780, Rules.Magenta, TargetType.Fuel),
            (2024, Rules.Magenta, TargetType.Chimney),
            (2159, Rules.Magenta, TargetType.Chimney),
            (2279, Rules.Magenta, TargetType.Tank),
            (2390, Rules.Magenta, TargetType.Tank),
            (2549, Rules.Magenta, TargetType.Flag),
            (2678, Rules.Magenta, TargetType.Flag),
            (2763, Rules.Magenta, TargetType.Chimney),
        ];
        Plane[] planes = [.. Objects.OfType<Plane>()];
        ScorePlanes = Match == null
            ? [Player]
            : [planes.First(p => p.Colour == Rules.Cyan), planes.First(p => p.Colour == Rules.Magenta)];
        // In a game of several players, the targets on the left belong to the cyan side.
        for (int i = 0; i < targets.Length; ++i)
        {
            var (x, colour, type) = targets[i];
            Add(Objects, new Target(this, x, Match != null && i < 7 ? Rules.Cyan : colour, type));
        }
        if (savedScore != 0)
            Player.Score = savedScore;
        savedScore = 0;
        if (Mode != GameMode.Novice)
        {
            Add(Objects, new Flock(this, Rules.MinFlockX, Rules.MaxY - 1, 2));
            Add(Objects, new Flock(this, Rules.MinFlockX + 1000, Rules.MaxY - 1, 2));
            Add(Objects, new Flock(this, Rules.MaxFlockX - 1000, Rules.MaxY - 1, -2));
            Add(Objects, new Flock(this, Rules.MaxFlockX, Rules.MaxY - 1, -2));
            Add(Objects, new Ox(this, 1376, 80));
            Add(Objects, new Ox(this, 1608, 91));
        }
        MinSpeed = Rules.MinSpeed + Level;
        MaxSpeed = Rules.MaxSpeed + Level;
        int targetRange = 40 + 10 * Math.Min(Level, 6);
        TargetRangeSquared = targetRange * targetRange;
        Status = GameStatus.Playing;
    }

    void AddPlanesOfAll(Match match)
    {
        ReadOnlySpan<int> runways = [588, 2456, 1270, 1720, 1305, 1685, 1340, 1650];
        for (int i = 0; i < runways.Length && i < match.Players + match.Computers; ++i)
        {
            int colour = i % 2 == 0 ? Rules.Cyan : Rules.Magenta;
            bool runwayLeft = i % 2 != 0;
            Plane plane = i == match.Local ? Player = new Playerplane(this, runways[i], colour, runwayLeft)
                : i < match.Players ? new Remoteplane(this, runways[i], colour, runwayLeft, i)
                : new Computerplane(this, runways[i], colour, runwayLeft, 0, Rules.MaxX, everywhere: true);
            Add(Objects, plane);
        }
    }

    /// <summary>
    /// Begins the next level or a new game. <see cref="Step"/> does it too if nobody has done it before.
    /// </summary>
    /// <param name="lifeCounted">Called for each remaining life that becomes a bonus after a win.</param>
    public void Restart(Action? lifeCounted = null)
    {
        if (Player.EndStatus == EndStatus.Winner)
        {
            int bonus = 0;
            while (Player.Lives-- > 0)
            {
                bonus += 25;
                Player.Score = unchecked((short)(Player.Score + bonus));
                lifeCounted?.Invoke();
            }
            if (Level <= 5)
                ++Level;
            savedScore = Player.Score;
        }
        else
        {
            Level = 0;
            savedScore = 0;
        }
        StartLevel();
    }

    void UpdateObjects()
    {
        // Objects that appear on the way are appended, and still updated in this frame.
        for (int i = 0; i < Objects.Count;)
        {
            GameObject obj = Objects[i];
            bool exists = obj.Update();
            TakeChildren(Objects, obj);
            if (exists)
                ++i;
            else
                Objects.RemoveAt(i);
        }
        if (Status != GameStatus.Restarting)
            ++FrameCounter;
    }

    void CheckCollisions()
    {
        bool odd = (FrameCounter & 1) == 1;
        CollisionAdjustX = odd ? -2 : 2;
        CollisionAdjustY = odd ? -1 : 1;
        // OrderBy keeps the order of equal elements, List.Sort does not.
        GameObject[] sorted = [.. Objects.OrderBy(o => o.X.Integer).ThenBy(o => o is Target ? 0 : 1)];
        List<(GameObject First, GameObject? Second)> collisions = [];
        for (int i = 0; i < sorted.Length; ++i)
        {
            GameObject a = sorted[i];
            int right = a.X.Integer + a.Width - 1;
            for (int j = i + 1; j < sorted.Length && sorted[j].X.Integer <= right; ++j)
            {
                GameObject b = sorted[j];
                if (Touch(a, b))
                    collisions.Add(a.Y.Integer < b.Y.Integer ? (b, a) : (a, b));
            }
            if (a is Plane or Bomb && TouchesGround(a))
                collisions.Add((a, null));
        }
        foreach (var (first, second) in collisions)
        {
            first.Collide(second);
            TakeChildren(Objects, first);
            if (second != null)
            {
                second.Collide(first);
                TakeChildren(Objects, second);
            }
        }
    }

    /// <summary>
    /// Is some pixel set in both masks? The original does this with 100 lines of bit shifting, see findings.md.
    /// </summary>
    static bool Touch(GameObject a, GameObject b)
    {
        int left = Math.Max(a.X.Integer, b.X.Integer);
        int right = Math.Min(a.X.Integer + a.Width, b.X.Integer + b.Width);
        int top = Math.Min(a.Y.Integer, b.Y.Integer);
        int bottom = Math.Max(a.Y.Integer - a.Height, b.Y.Integer - b.Height);
        for (int y = top; y > bottom; --y)
            for (int x = left; x < right; ++x)
                if (HasPixel(a, x - a.X.Integer, a.Y.Integer - y) && HasPixel(b, x - b.X.Integer, b.Y.Integer - y))
                    return true;
        return false;
    }

    bool TouchesGround(GameObject obj)
    {
        // Not just a shortcut: on a steep slope, an object can touch the ground beside a middle that is high enough.
        int highEnough = obj is Plane ? 24 : 12;
        if (obj.Y.Integer >= GroundAt(obj.X.Integer + obj.Width / 2) + highEnough)
            return false;
        for (int column = 0; column < obj.Width; ++column)
        {
            int row = obj.Y.Integer - GroundAt(obj.X.Integer + column);
            if (row < 0 || (row < obj.Height && HasPixel(obj, column, row)))
                return true;
        }
        return false;
    }

    /// <summary>
    /// A bomb can stick out over the right end of the map, where the original reads whatever is there. This uses the
    /// height at the end of the map.
    /// </summary>
    int GroundAt(int x) => Ground[Math.Min(x, Rules.MaxX - 1)];

    static bool HasPixel(GameObject obj, int column, int row) =>
        (obj.Mask![row * ((obj.Width + 7) >> 3) + (column >> 3)] >> (column & 7) & 1) != 0;

    /// <summary>Appends an object, and after it the ones it brought along.</summary>
    internal static void Add(List<GameObject> list, GameObject obj)
    {
        list.Add(obj);
        TakeChildren(list, obj);
    }

    static void TakeChildren(List<GameObject> list, GameObject obj)
    {
        list.AddRange(obj.Children);
        obj.Children.Clear();
    }

    internal void ScoreDestroyed(GameObject destroyed, int score)
    {
        if (Match == null)
            Player.Score = unchecked((short)(Player.Score + (destroyed.Colour == Rules.Cyan ? -score : score)));
        else
        {
            Plane other = ScorePlanes[destroyed.Colour == Rules.Cyan ? 1 : 0];
            other.Score = unchecked((short)(other.Score + score));
        }
    }

    /// <summary>
    /// Points for or against the player if this is a bullet, a bomb, or a plane that flies or has just been hit.
    /// </summary>
    internal bool ScorePenalty(GameObject? obj, int score)
    {
        bool counts = obj is Bullet or Bomb || (obj is Plane { AtHome: false } plane &&
            (plane.State == PlaneState.Flying ||
             (plane.State == PlaneState.Falling && plane.HitCounter == Rules.FallCount)));
        if (counts)
            ScoreDestroyed(obj!, score);
        return counts;
    }

    internal void AllTargetsDestroyed(int colour)
    {
        if (Match == null && colour == Player.Colour)
            return;
        foreach (Plane plane in Objects.OfType<Plane>())
        {
            if (plane.EndStatus != EndStatus.NotFinished)
                continue;
            if (plane.Colour != colour && (plane.Lives > 1 || (plane.Lives > 0 && plane.Active)))
                Win(plane);
            else
                Lose(plane);
        }
    }

    internal static void Lose(Plane plane)
    {
        plane.EndStatus = EndStatus.Loser;
        plane.EndCounter = 20;
    }

    internal void Win(Plane plane)
    {
        plane.EndStatus = EndStatus.Winner;
        plane.EndCounter = 72;
        plane.Xv = 0;
        plane.Yv = 0;
        plane.State = PlaneState.Flying;
        plane.Life = Rules.MaxFuel;
        plane.Speed = Rules.MinSpeed;
    }
}
