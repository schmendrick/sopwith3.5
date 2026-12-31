// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>
/// The pictures of Sopwith 3 with more colours, which only its Allegro version showed. They are PCX files with one pixel
/// per pixel of the screen, so twice as fine as the original ones. They only change the look: hits are still decided by
/// the original shapes. An object without a file here keeps its original picture.
/// </summary>
public sealed class NewGraphics
{
    internal sealed record Image(int Width, int Height, byte[] Pixels);

    /// <summary>The number that lets the background show.</summary>
    internal const byte Transparent = 0;

    const int Size = 32, Angles = 16;

    /// <summary>The frames of an object, found by the original picture that they replace.</summary>
    readonly Dictionary<byte[], Image[]> replacements = new(ReferenceEqualityComparer.Instance);

    readonly List<uint> colours = [];

    /// <summary>The number in the picture of the first colour in <see cref="Colours"/>.</summary>
    readonly int firstColour = Picture.OriginalPalette.Length;

    /// <summary>The colours of all files, as 0xAARRGGBB.</summary>
    internal IReadOnlyList<uint> Colours => colours;

    public NewGraphics(string folder)
    {
        // The names are those of the original: a kind, then the colour (0 cyan, 1 magenta) and what else tells apart.
        for (int side = 0; side < 2; ++side)
        {
            for (int type = 0; type < Sprites.Target[side].Length; ++type)
                Replace(Sprites.Target[side][type], Load(folder, 4, frame => $"targ{side}{type}{frame}0"));
            for (int inverted = 0; inverted < 2; ++inverted)
                Replace(Sprites.Falling[side][inverted], Load(folder, 1, _ => $"fall{side}{inverted}00"));

            // Only the plane in level flight is drawn, in two frames of the propeller. All other angles are turned.
            Image[]? level = Load(folder, 2, frame => $"plan{side}00{frame}");
            if (level == null)
                continue;
            for (int inverted = 0; inverted < 2; ++inverted)
                for (int angle = 0; angle < Angles; ++angle)
                    Replace(Sprites.Plane[side][inverted][angle],
                        [.. level.Select(image => Turn(image, angle, inverted == 1))]);
        }
        Replace(Sprites.Ox[0], Load(folder, 1, _ => "ox0000"));
        if (replacements.Count == 0)
            throw new FileNotFoundException($"There are no pictures in {folder}.");
    }

    /// <summary>Null if the object has no new picture.</summary>
    internal Image? Find(byte[] original, int frameCounter) =>
        replacements.TryGetValue(original, out Image[]? frames)
            // Targets change every second frame, the propeller every frame.
            ? frames[(frames.Length == 4 ? frameCounter / 2 : frameCounter) % frames.Length]
            : null;

    void Replace(byte[] original, Image[]? frames)
    {
        if (frames != null)
            replacements[original] = frames;
    }

    /// <summary>Null unless all frames are there.</summary>
    Image[]? Load(string folder, int count, Func<int, string> name)
    {
        string[] files = [.. Enumerable.Range(0, count).Select(i => Path.Combine(folder, name(i) + ".pcx"))];
        return files.All(File.Exists) ? [.. files.Select(ReadPcx)] : null;
    }

    /// <summary>Reads a PCX file with 256 colours, whose first colour is transparent.</summary>
    Image ReadPcx(string file)
    {
        byte[] data = File.ReadAllBytes(file);
        const int header = 128, palette = 3 * 256;
        if (data.Length < header + palette + 1 || data[0] != 10 || data[3] != 8 || data[65] != 1 ||
            data[^(palette + 1)] != 12)
            throw new InvalidDataException($"{file} is not a PCX file with 256 colours.");

        int Word(int at) => data[at] | data[at + 1] << 8;
        int width = Word(8) - Word(4) + 1, height = Word(10) - Word(6) + 1, bytesPerRow = Word(66);
        if (width <= 0 || height <= 0 || width > 4 * Size || height > 4 * Size || bytesPerRow < width)
            throw new InvalidDataException($"{file} has a size that does not fit.");

        byte[] rows = new byte[bytesPerRow * height];
        for (int at = header, i = 0; i < rows.Length && at < data.Length - palette - 1;)
        {
            int value = data[at++], count = 1;
            if (value >= 0xc0)
            {
                count = value & 0x3f;
                value = data[at++];
            }
            for (; count > 0 && i < rows.Length; --count)
                rows[i++] = (byte)value;
        }

        byte[] pixels = new byte[width * height];
        for (int y = 0; y < height; ++y)
            for (int x = 0; x < width; ++x)
            {
                int index = rows[y * bytesPerRow + x];
                if (index == 0)
                    continue;
                int entry = data.Length - palette + 3 * index;
                pixels[y * width + x] =
                    NumberOf(0xff000000 | (uint)(data[entry] << 16 | data[entry + 1] << 8 | data[entry + 2]));
            }
        return new(width, height, pixels);
    }

    byte NumberOf(uint colour)
    {
        int i = colours.IndexOf(colour);
        if (i < 0)
        {
            if (firstColour + colours.Count > byte.MaxValue)
                throw new InvalidDataException("The pictures have too many colours together.");
            i = colours.Count;
            colours.Add(colour);
        }
        return (byte)(firstColour + i);
    }

    /// <summary>
    /// Turns a picture of 32x32 by sixteenths of a circle, against the clock. An inverted plane is first turned upside
    /// down.
    /// </summary>
    static Image Turn(Image image, int angle, bool inverted)
    {
        (double sin, double cos) = Math.SinCos(angle * 2 * Math.PI / Angles);
        double centreX = (image.Width - 1) / 2.0, centreY = (image.Height - 1) / 2.0;
        byte[] pixels = new byte[image.Pixels.Length];
        for (int y = 0; y < image.Height; ++y)
            for (int x = 0; x < image.Width; ++x)
            {
                // Looks up where each pixel comes from. Here up is positive.
                double dx = x - centreX, dy = centreY - y;
                double fromX = dx * cos + dy * sin, fromY = dy * cos - dx * sin;
                if (inverted)
                    fromY = -fromY;
                int column = (int)Math.Floor(centreX + fromX + 0.5), row = (int)Math.Floor(centreY - fromY + 0.5);
                if (column >= 0 && row >= 0 && column < image.Width && row < image.Height)
                    pixels[y * image.Width + x] = image.Pixels[row * image.Width + column];
            }
        return new(image.Width, image.Height, pixels);
    }
}
