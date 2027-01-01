using System.Collections;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalLab;

// "newmask" starts a test colony. "mask" loads its pre-patch Benchmark save.
internal static class SkullMaskTests
{
    private static ThingDef Mask => ThingDef.Named("Apparel_WarMask");
    private static ThingDef Hat => ThingDef.Named("Apparel_TribalHeaddress");
    private static Apparel Make(ThingDef def) =>
        (Apparel)ThingMaker.MakeThing(def, ThingDef.Named("Leather_Plain"));

    internal static void Equip(Map map)
    {
        var mask = Make(Mask);
        var pawn = map.mapPawns.FreeColonistsSpawned.First(p => mask.PawnCanWear(p, ignoreGender: true));
        pawn.apparel.Wear(mask, false);
        Test.Check(mask.Wearer == pawn, "equipped skull mask");
    }

    private static Apparel WornMask(Map map) => map.mapPawns.FreeColonistsSpawned
        .SelectMany(p => p.apparel.WornApparel).First(a => a.def == Mask);

    internal static void Run(Map map)
    {
        var mask = WornMask(map);
        var pawn = mask.Wearer;
        // Check the slot RPG Inventory actually selects, including its validation order.
        var slots = AccessTools.TypeByName("Sandy_Detailed_RPG_Inventory.Slots");
        AccessTools.Method(slots, "MakePreps").Invoke(null, new object[] { false, false });
        var dict = (IDictionary)AccessTools.Field(slots, "dict").GetValue(null);
        var assigned = ((IEnumerable)dict[Mask]).Cast<Def>().ToArray();
        Test.Check(assigned.First().defName == "ItemSlotCEStrappedHead" &&
            assigned.All(s => s.defName != "ItemSlotHead"),
            $"{mask.Label} id={mask.thingIDNumber} slots {string.Join(", ", assigned.Select(s => s.label))}");
        Test.Check(ApparelGraphicRecordGetter.TryGetGraphicApparel(mask, pawn.story.bodyType, false, out var rec)
            && rec.graphic != null && rec.graphic.MatSouth.mainTexture != BaseContent.BadTex,
            $"skull graphic {rec.graphic?.path}");
        Test.Check(!ApparelUtility.CanWearTogether(Mask, ThingDef.Named("Hat_GasMask"), pawn.RaceProps.body),
            "skull mask incompatible with gas mask");
        var hat = Make(Hat);
        pawn.apparel.Wear(hat, false);
        Test.Check(mask.Wearer == pawn && hat.Wearer == pawn, $"wore {mask.Label} with {hat.Label}");
    }

    internal static void Reload(Map map)
    {
        var mask = WornMask(map);
        Test.Check(mask.Wearer.apparel.WornApparel.Any(a => a.def == Hat),
            $"reloaded mask id={mask.thingIDNumber} with headdress");
    }
}
