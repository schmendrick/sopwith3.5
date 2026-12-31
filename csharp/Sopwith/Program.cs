// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using SDL3;
using Sopwith.Core;

namespace Sopwith;

static class Program
{
    static int Main(string[] args)
    {
        try
        {
            Options options = Options.Parse(args);
            if (options.ShowHelp)
            {
                Message(SDL.MessageBoxFlags.Information, Options.Help);
                return 0;
            }
            if (!SDL.Init(SDL.InitFlags.Video | SDL.InitFlags.Audio) && !SDL.Init(SDL.InitFlags.Video))
                throw new InvalidOperationException("SDL: " + SDL.GetError());
            if (options.FullWidth)
                options.Width = Window.WidthOfDisplay();
            using Window window = new(options.Width);
            using Speaker speaker = new();
            new Session(options, window, speaker).Run();
            return 0;
        }
        catch (Exception e)
        {
            Message(SDL.MessageBoxFlags.Error, e.Message);
            return 1;
        }
        finally
        {
            SDL.Quit();
        }
    }

    static void Message(SDL.MessageBoxFlags kind, string text) =>
        SDL.ShowSimpleMessageBox(kind, "Sopwith 3.5", text, IntPtr.Zero);
}
