// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using System.Globalization;

namespace Sopwith.Core;

/// <summary>
/// The screen of the original, one colour number per pixel. The world has half the resolution of the screen, and its
/// heights count from the bottom. The map, the score and the gauges use the full resolution.
/// </summary>
public sealed class Picture
{
    /// <summary>The original is 640 wide. A wider screen shows more of the world, up to all of it.</summary>
    public const int OriginalWidth = 640, MaxWidth = Rules.MaxX * Zoom, Height = 400;

    // The first four are the two bits of a pixel in the sprites and the title picture.
    const byte Black = 0, Cyan = 1, Magenta = 2, White = 3, Green = 4, Tan = 5, Brown = 6;

    const int Zoom = 2;
    const int WorldHeight = Height / Zoom;

    const int WindowBorder = 18;
    const int MapScaleY = Rules.MaxY / (WindowBorder - 2) + 1;

    const int GaugeHeight = 10;
    const int CharSize = 8;

    /// <summary>Screen pixels and world pixels of the map for one pixel of the screen.</summary>
    readonly int mapScaleX, mapLeft;

    readonly NewGraphics? graphics;

    public Picture(int width = OriginalWidth, NewGraphics? graphics = null)
    {
        if (width < OriginalWidth || width > MaxWidth || width % Zoom != 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Pixels = new byte[width * Height];
        mapScaleX = Rules.MaxX * 2 / width + 1;
        mapLeft = (width - Rules.PlaneWidth) / 2;
        this.graphics = graphics;
        Palette = [.. OriginalPalette, .. graphics?.Colours ?? []];
    }

    public int Width { get; }

    public byte[] Pixels { get; }

    int WorldWidth => Width / Zoom;

    /// <summary>Centres the title picture and the menu, which have the original's width.</summary>
    int Margin => (Width - OriginalWidth) / 2;

    /// <summary>
    /// The colours of the numbers in <see cref="Pixels"/>, as 0xAARRGGBB. The original asks for 0xc08080 and 0x804000 as
    /// the last two, but its palette of 256 colours only has these.
    /// </summary>
    public uint[] Palette { get; }

    internal static ReadOnlySpan<uint> OriginalPalette =>
        [0xff000000, 0xff00ffff, 0xffff00ff, 0xffffffff, 0xff00ff00, 0xffb692aa, 0xff924900];

    public void DrawTitle()
    {
        Clear();
        byte[] data = TitleScreen.Data;
        int i = 0;
        // As in CGA memory: the even lines first, and the odd lines 0x2000 bytes later.
        for (int field = 0; field <= 0x2000; field += 0x2000)
        {
            int end = field + 8000;
            for (int pos = field; pos < end;)
            {
                int runEnd = pos + (data[i] & 0x7f);
                bool repeated = (data[i++] & 0x80) != 0;
                if (repeated)
                {
                    byte quad = data[i++];
                    for (; pos < runEnd; ++pos)
                        DrawTitleByte(pos, quad);
                }
                else
                {
                    for (; pos < runEnd; ++pos)
                        DrawTitleByte(pos, data[i++]);
                }
            }
        }
    }

    public void DrawMenu()
    {
        Clear();
        const int line = CharSize * Zoom;
        DrawText(Margin + 13 * line, 8 * line, White, "S O P W I T H");
        DrawText(Margin + 12 * line, 11 * line, Cyan, "BMB");
        DrawText(Margin + 16 * line, 11 * line, White, "Compuscience");
        DrawText(Margin, 20 * line, White, "Key: S - single player");
        DrawText(Margin, 21 * line, White, "     C - single player against computer");
        DrawText(Margin, 22 * line, White, "     M - multiple players on network");
    }

    /// <summary>A screen like the menu, with these lines below the name of the game.</summary>
    public void DrawMessage(params ReadOnlySpan<string> lines)
    {
        DrawMenu();
        const int line = CharSize * Zoom;
        Array.Clear(Pixels, 20 * line * Width, Pixels.Length - 20 * line * Width);
        for (int i = 0; i < lines.Length; ++i)
            DrawText(Margin, (20 + i) * line, White, lines[i]);
    }

    public void Draw(Game game)
    {
        Clear();
        DrawMapGround();
        int left = ScreenLeft(game, Width), down = ScreenDown(game);
        foreach (GameObject obj in game.Objects)
        {
            if (IsOnScreen(game, obj, Width))
                DrawObject((obj.X.Integer - left) * Zoom, Height - Zoom - (obj.Y.Integer - down) * Zoom, obj,
                    game.FrameCounter);
            if (obj is Plane or Bomb or Flock or Target { Destroyed: false })
                DrawMapObject(obj);
        }
        DrawGround(game.Ground.AsSpan(left, WorldWidth), down);

        Playerplane player = game.Player;
        byte colour = ColourNumber(player.Colour);
        foreach (Plane scored in game.ScorePlanes)
        {
            byte side = ColourNumber(scored.Colour);
            DrawText(Width / 20 + (side == Cyan ? 0 : 7 * CharSize), Height - CharSize, side,
                scored.Score.ToString(CultureInfo.InvariantCulture).PadRight(6));
        }
        DrawGauge(mapLeft - 25, player.Lives, player.MaxLives, colour);
        DrawGauge(mapLeft - 20, player.Life >> 4, Rules.MaxFuel >> 4, colour);
        DrawGauge(mapLeft - 15, player.Bombs, Rules.MaxBombs, colour == Cyan ? Magenta : Cyan);
        DrawGauge(mapLeft - 10, player.Ammo, Rules.MaxAmmo, White);
        if (player.EndStatus == EndStatus.Loser)
            DrawText(Width / 2 - 28, Height / 2 - 4, Magenta, "THE END", transparent: true);
    }

    internal static bool IsOnScreen(Game game, GameObject obj, int width)
    {
        int x = (obj.X.Integer - ScreenLeft(game, width)) * Zoom;
        int y = (obj.Y.Integer - ScreenDown(game)) * Zoom;
        return x + obj.Width * Zoom > 0 && x < width && y > 0 && y - obj.Height * Zoom < Height - 1 &&
            obj.Sprite != null;
    }

    static int ScreenLeft(Game game, int width) => Math.Max(0,
        Math.Min(game.Player.X.Integer - (width / Zoom - Rules.PlaneWidth) / 2, Rules.MaxX - width / Zoom));

    static int ScreenDown(Game game) =>
        Math.Max(0, game.Player.Y.Integer - (WorldHeight + Rules.PlaneHeight) / 2);

    static byte ColourNumber(int colour) => colour switch
    {
        Rules.Cyan => Cyan,
        Rules.Magenta => Magenta,
        _ => Tan,
    };

    void Clear() => Array.Clear(Pixels);

    /// <summary>Counts from the top left corner, and ignores what is outside the picture.</summary>
    void SetPixel(int x, int y, byte colour)
    {
        if (x >= 0 && y >= 0 && x < Width && y < Height)
            Pixels[y * Width + x] = colour;
    }

    /// <summary>Like <see cref="SetPixel"/>, but counts from the bottom.</summary>
    void Plot(int x, int y, byte colour) => SetPixel(x, Height - 1 - y, colour);

    /// <summary>A pixel of the world, which covers a square of the screen.</summary>
    void SetBlock(int x, int y, byte colour)
    {
        for (int dy = 0; dy < Zoom; ++dy)
            for (int dx = 0; dx < Zoom; ++dx)
                SetPixel(x + dx, y + dy, colour);
    }

    /// <summary>The colour of one of the four pixels in a byte, the leftmost in the highest bits.</summary>
    static byte PixelOfByte(byte quad, int index) => (byte)(quad >> ((3 - index) << 1) & 3);

    void DrawTitleByte(int pos, byte quad)
    {
        int offset = pos % 0x2000;
        int x = (offset << 2) % (OriginalWidth / Zoom);
        int y = ((offset / 80) << 1) + (pos >= 0x2000 ? 1 : 0);
        for (int i = 0; i < 4; ++i)
            SetBlock(Margin + (x + i) * Zoom, y * Zoom, PixelOfByte(quad, i));
    }

    void DrawObject(int left, int top, GameObject obj, int frameCounter)
    {
        if (graphics?.Find(obj.Sprite!, frameCounter) is not { } image)
        {
            DrawSprite(left, top, obj);
            return;
        }
        // A new picture can be taller than the original, such as a factory. It stands on the same ground.
        top += obj.Height * Zoom - image.Height;
        for (int y = 0; y < image.Height; ++y)
            for (int x = 0; x < image.Width; ++x)
                if (image.Pixels[y * image.Width + x] != NewGraphics.Transparent)
                    SetPixel(left + x, top + y, image.Pixels[y * image.Width + x]);
    }

    void DrawSprite(int left, int top, GameObject obj)
    {
        byte[] sprite = obj.Sprite!;
        int bytesPerRow = (obj.Width + 3) >> 2;
        for (int row = 0; row < obj.Height; ++row)
            for (int column = 0; column < obj.Width; ++column)
            {
                byte colour = PixelOfByte(sprite[row * bytesPerRow + (column >> 2)], column & 3);
                if (colour != Black)
                    SetBlock(left + column * Zoom, top + row * Zoom, colour);
            }
    }

    /// <summary>The map shows the ground as it was at the start of the level, without craters.</summary>
    void DrawMapGround()
    {
        int y = 0, columns = 0, highest = 0, mapX = mapLeft;
        for (int x = 0; x < Rules.MaxX; ++x)
        {
            highest = Math.Max(OriginalGround.Heights[x], highest);
            if (++columns != mapScaleX)
                continue;
            highest /= MapScaleY;
            if (highest == y)
                Plot(mapX, highest, Green);
            else if (highest > y)
                for (++y; y <= highest; ++y)
                    Plot(mapX, y, Green);
            else
                for (--y; y >= highest; --y)
                    Plot(mapX, y, Green);
            y = highest;
            Plot(mapX, 0, Brown);
            ++mapX;
            columns = highest = 0;
        }
        for (y = 0; y <= Rules.MaxY / MapScaleY; ++y)
        {
            Plot(mapLeft, y, Brown);
            Plot(mapX, y, Brown);
        }
        for (int x = 0; x < Width; ++x)
            Plot(x, WindowBorder, Green);
    }

    void DrawMapObject(GameObject obj) => Plot(
        mapLeft + (Math.Clamp(obj.X.Integer, 0, Rules.MaxX - 1) + obj.Width / 2) / mapScaleX,
        (Math.Clamp(obj.Y.Integer, 0, Rules.MaxY - 1) - obj.Height / 2) / MapScaleY,
        ColourNumber(obj.Colour));

    /// <summary>Draws the outline of the ground, and the dotted line at the highest a plane can fly.</summary>
    void DrawGround(ReadOnlySpan<int> ground, int down)
    {
        int y = ground[0] - down;
        for (int i = 0; i < ground.Length; ++i)
        {
            int next = ground[i] - down;
            for (int x = i * Zoom; x < (i + 1) * Zoom; ++x)
            {
                if (next == y)
                    SetPixel(x, Height - (1 + y) * Zoom, White);
                else if (next > y)
                    do
                    {
                        for (int row = (1 + y) * Zoom; row < (2 + y) * Zoom; ++row)
                            SetPixel(x, Height - row, White);
                    }
                    while (++y != next);
                else
                    do
                    {
                        for (int row = (1 + y) * Zoom; row > y * Zoom; --row)
                            SetPixel(x, Height - row, White);
                    }
                    while (--y != next);
            }
        }
        for (int x = 0; x < Width; ++x)
            Plot(x, (Rules.MaxY - down) * Zoom, (x & 1) == 1 ? Green : Black);
    }

    void DrawGauge(int x, int value, int max, byte colour)
    {
        int top = Math.Min(value * GaugeHeight / max - 1, GaugeHeight - 1);
        int y;
        for (y = 0; y <= top; ++y)
            Plot(x, y, colour);
        for (; y < GaugeHeight; ++y)
            Plot(x, y, Black);
    }

    void DrawText(int x, int y, byte colour, string text, bool transparent = false)
    {
        foreach (char character in text)
        {
            for (int row = 0; row < CharSize; ++row)
            {
                int bits = Font.Rows[character * CharSize + row];
                for (int column = 0; column < CharSize; ++column)
                {
                    bool set = (bits & (1 << column)) != 0;
                    if (set || !transparent)
                        SetPixel(x + column, y + row, set ? colour : Black);
                }
            }
            x += CharSize;
        }
    }
}
