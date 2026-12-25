using System.Runtime.InteropServices;
using NightBus.Game;

var o = Options.Parse(args);
if (o == null) return 2;
// Unattended runs render on the GPU without opening a window. .NET's own SetEnvironmentVariable is invisible to SDL.
if (o.Unattended && OperatingSystem.IsLinux())
{
    setenv("SDL_VIDEODRIVER", "offscreen", 0);
    setenv("SDL_AUDIODRIVER", "dummy", 0);
}
using var game = new NightBusGame(o);
try
{
    game.Run();
    return game.Failed ? 1 : 0;
}
catch (Exception e) when (e is ArgumentException or NightBus.Core.StoryException)   // a seat, preset or story that does not exist
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

[DllImport("libc")] static extern int setenv(string name, string value, int overwrite);
