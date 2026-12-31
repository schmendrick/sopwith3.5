// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using System.Runtime.InteropServices;
using SDL3;
using Sopwith.Core;

namespace Sopwith;

/// <summary>The window: shows the picture and collects the keys.</summary>
sealed class Window : IDisposable
{
    readonly IntPtr window, renderer, texture;
    readonly int[] row;

    public Window(int width)
    {
        row = new int[width];
        // The original's height, but as large as Windows shows everything else, as far as it fits on the display.
        (float scale, SDL.Rect usable) = Display();
        if (usable.W > 0)
            scale = Math.Min(scale, (float)usable.W / width);
        Check(SDL.CreateWindowAndRenderer("Sopwith 3.5", (int)(width * scale), (int)(Picture.Height * scale), 0,
            out window, out renderer));
        Check(SDL.SetRenderLogicalPresentation(renderer, width, Picture.Height,
            SDL.RendererLogicalPresentation.Letterbox));
        texture = SDL.CreateTexture(renderer, SDL.PixelFormat.ARGB8888, SDL.TextureAccess.Streaming, width,
            Picture.Height);
        Check(texture != IntPtr.Zero);
        Check(SDL.SetTextureScaleMode(texture, SDL.ScaleMode.PixelArt));
        IntPtr icon = SDL.LoadBMP(Path.Combine(AppContext.BaseDirectory, "icon.bmp"));
        if (icon != IntPtr.Zero)
        {
            SDL.SetSurfaceColorKey(icon, true, SDL.MapSurfaceRGB(icon, 0, 0, 0));
            SDL.SetWindowIcon(window, icon);
            SDL.DestroySurface(icon);
        }
        SDL.HideCursor();
    }

    /// <summary>The width of picture that fills the primary display from left to right.</summary>
    public static int WidthOfDisplay()
    {
        (float scale, SDL.Rect usable) = Display();
        int width = (int)(usable.W / scale) / 2 * 2;
        return Math.Clamp(width, Picture.OriginalWidth, Picture.MaxWidth);
    }

    /// <summary>How large Windows shows things on the primary display, and the space it leaves for windows.</summary>
    static (float Scale, SDL.Rect Usable) Display()
    {
        uint display = SDL.GetPrimaryDisplay();
        float scale = SDL.GetDisplayContentScale(display);
        if (!SDL.GetDisplayUsableBounds(display, out SDL.Rect usable))
            usable = default;
        return (scale > 0 ? scale : 1, usable);
    }

    public Keyboard Keyboard { get; } = new();

    public bool Closed { get; private set; }

    /// <summary>The last letter, digit or Escape that was pressed, for the menus. 0 if none.</summary>
    public SDL.Keycode MenuKey { get; private set; }

    public bool SoundKeyPressed { get; private set; }

    public void ForgetKeys()
    {
        MenuKey = 0;
        SoundKeyPressed = false;
    }

    public void Show(Picture picture)
    {
        Check(SDL.LockTexture(texture, IntPtr.Zero, out IntPtr pixels, out int pitch));
        for (int y = 0; y < Picture.Height; ++y)
        {
            for (int x = 0; x < picture.Width; ++x)
                row[x] = unchecked((int)picture.Palette[picture.Pixels[y * picture.Width + x]]);
            Marshal.Copy(row, 0, pixels + y * pitch, row.Length);
        }
        SDL.UnlockTexture(texture);
        Present();
    }

    void Present()
    {
        SDL.RenderClear(renderer);
        SDL.RenderTexture(renderer, texture, IntPtr.Zero, IntPtr.Zero);
        SDL.RenderPresent(renderer);
    }

    public void ReadEvents()
    {
        while (SDL.PollEvent(out SDL.Event e))
            switch ((SDL.EventType)e.Type)
            {
                case SDL.EventType.Quit:
                    Closed = true;
                    break;
                case SDL.EventType.WindowExposed:
                    Present();
                    break;
                // A key that is held down is reported again and again.
                case SDL.EventType.KeyDown when !e.Key.Repeat:
                    Keyboard.Press(GameKey(e.Key.Scancode));
                    if (e.Key.Scancode == SDL.Scancode.S)
                        SoundKeyPressed = true;
                    if ((uint)e.Key.Key is > 0 and <= 0xff)
                        MenuKey = e.Key.Key;
                    break;
                case SDL.EventType.KeyUp:
                    Keyboard.Release(GameKey(e.Key.Scancode));
                    break;
            }
    }

    /// <summary>A scancode is a place on the keyboard, named after the key that a US keyboard has there.</summary>
    static Keys GameKey(SDL.Scancode place) => place switch
    {
        SDL.Scancode.X => Keys.Accelerate,
        SDL.Scancode.Z => Keys.Brake,
        SDL.Scancode.Comma => Keys.Climb,
        SDL.Scancode.Slash => Keys.Descend,
        SDL.Scancode.Period => Keys.Flip,
        SDL.Scancode.Space => Keys.Fire,
        SDL.Scancode.B => Keys.Bomb,
        SDL.Scancode.H => Keys.GoHome,
        SDL.Scancode.Escape or SDL.Scancode.Scrolllock => Keys.Break,
        _ => Keys.None,
    };

    static void Check(bool success)
    {
        if (!success)
            throw new InvalidOperationException("SDL: " + SDL.GetError());
    }

    public void Dispose()
    {
        SDL.DestroyTexture(texture);
        SDL.DestroyRenderer(renderer);
        SDL.DestroyWindow(window);
    }
}
