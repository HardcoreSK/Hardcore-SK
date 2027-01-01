using RimWorld;
using Verse;

namespace HskClassic;

// HSK biomes can have very small patches of natural rock. Sampling 1,000
// arbitrary cells can miss every suitable site on an otherwise valid map.
public class GenStep_ClassicShrines : GenStep_ScatterShrines
{
    const int MinSize = 15;
    const int MaxSize = 20;
    int width;
    int height;

    protected override CellRect EffectiveRectAt(IntVec3 center)
        => CellRect.CenteredOn(center, width, height);

    protected override bool TryFindScatterCell(Map map, out IntVec3 result)
    {
        width = Rand.RangeInclusive(MinSize, MaxSize);
        height = Rand.RangeInclusive(MinSize, MaxSize);
        if (CellFinderLoose.TryFindRandomNotEdgeCellWith(5, c => CanScatterAt(c, map), map, out result))
            return true;

        if (FindRockSite(map, out result)) return true;
        if (width == MinSize && height == MinSize) return false;
        width = height = MinSize;
        return FindRockSite(map, out result);
    }

    bool FindRockSite(Map map, out IntVec3 result)
    {
        // The original shrine validator requires a natural rock at or next to
        // the center. Start from those rocks, then apply all the usual checks.
        foreach (var rock in map.cellsInRandomOrder.GetAll())
        {
            if (rock.GetEdifice(map)?.def.building?.isNaturalRock != true) continue;
            foreach (var offset in GenAdj.AdjacentCellsAndInside)
            {
                var cell = rock + offset;
                if (!cell.InBounds(map) || cell.CloseToEdge(map, 5) || !CanScatterAt(cell, map))
                    continue;
                result = cell;
                return true;
            }
        }
        result = IntVec3.Invalid;
        return false;
    }
}
