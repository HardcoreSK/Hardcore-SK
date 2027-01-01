namespace HSK.CustomCompatibility;

// RimWorld ticks the inner worktable even while a pawn carries its package.
// HSK's smoke simulation reads the map grid, which only exists when installed.
public sealed class CrematoriumSmoke : SK.CompSmokeWorktable
{
    public override void CompTick()
    {
        if (parent.Spawned)
            base.CompTick();
    }
}
