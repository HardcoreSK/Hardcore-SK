using DubsMintMinimap;
using Verse;

namespace HSK.StartupMinimap;

[StaticConstructorOnStartup]
internal static class StartupMinimap
{
    static StartupMinimap()
    {
        // Dubs has loaded the previous session's flag. Its own controls open
        // the window on the first map repaint and handle later user changes.
        DubsMintMinimapMod.Settings.MinimapOpen = true;
    }
}
