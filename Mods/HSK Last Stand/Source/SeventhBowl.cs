using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace HskLastStand;

public sealed class TrailKit
{
    public ThingDef weaponStuff;
    public ThingDef tool;
    public ThingDef toolStuff;
    public ThingDef tunic;
    public ThingDef fabric;
    public ThingDef ammo;
    public int rounds;

    // Called only for newly generated starters, before the player can edit them.
    public static void PrepareForTravel(Pawn pawn)
    {
        pawn.health.Reset();
        pawn.needs.food.CurLevelPercentage = 1f;
        pawn.needs.rest.CurLevelPercentage = 1f;
    }

    public void Equip(Pawn pawn, ThingDef weapon)
    {
        PrepareForTravel(pawn);
        pawn.apparel.Wear((Apparel)Make(tunic, fabric));
        pawn.equipment.AddEquipment((ThingWithComps)Make(weapon, weaponStuff));
        if (tool != null)
            pawn.inventory.TryAddAndUnforbid(Make(tool, toolStuff));
        if (ammo != null)
        {
            Thing arrows = ThingMaker.MakeThing(ammo);
            arrows.stackCount = rounds;
            pawn.inventory.TryAddAndUnforbid(arrows);
        }
    }

    internal static Thing Make(ThingDef item, ThingDef stuff)
    {
        Thing thing = ThingMaker.MakeThing(item, stuff);
        thing.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal, ArtGenerationContext.Outsider);
        return thing;
    }
}

public sealed class FoundersTools
{
    public ThingDef hammer;
    public ThingDef pickaxe;
    public ThingDef sickle;
    public ThingDef hoe;

    public void EquipMissing(Pawn pawn)
    {
        bool Interested(SkillDef skill) =>
            pawn.skills.GetSkill(skill).passion is Passion.Minor or Passion.Major;

        void Give(ThingDef item)
        {
            if (item == null || pawn.equipment.Primary?.def == item ||
                pawn.inventory.innerContainer.Any(thing => thing.def == item))
                return;
            pawn.inventory.TryAddAndUnforbid(TrailKit.Make(item, null));
        }

        if (Interested(SkillDefOf.Plants))
        {
            Give(sickle);
            Give(hoe);
        }
        if (Interested(SkillDefOf.Construction) || Interested(SkillDefOf.Crafting))
            Give(hammer);
        if (Interested(SkillDefOf.Mining))
            Give(pickaxe);
    }
}

public sealed class CaravanSupplies : DefModExtension
{
    public PawnKindDef camel;
    public List<ThingDefCountClass> supplies;
}

public sealed class ScenPart_FoundersCaravan : ScenPart
{
    private CaravanSupplies Cargo => def.GetModExtension<CaravanSupplies>();

    public override string Summary(Scenario scen) =>
        ScenSummaryList.SummaryWithList(scen, ScenPart_StartingThing_Defined.PlayerStartWithTag,
            ScenPart_StartingThing_Defined.PlayerStartWithIntro);

    public override IEnumerable<string> GetSummaryListEntries(string tag)
    {
        if (tag != ScenPart_StartingThing_Defined.PlayerStartWithTag)
            yield break;
        yield return "HSKLS_CamelPair".Translate();
        foreach (var item in Cargo.supplies)
            yield return item.LabelCap;
    }

    public override IEnumerable<Thing> PlayerStartingThings()
    {
        yield return Camel(Gender.Male, 6, "HSKLS_CamelJack");
        yield return Camel(Gender.Female, 5, "HSKLS_CamelJill");
    }

    private Pawn Camel(Gender gender, int age, string nameKey)
    {
        // Player-faction animals receive Tameness from PawnGenerator.
        var animal = PawnGenerator.GeneratePawn(new PawnGenerationRequest(Cargo.camel, Faction.OfPlayer,
            forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedGender: gender,
            fixedBiologicalAge: age, fixedChronologicalAge: age));
        animal.Name = new NameSingle(nameKey.Translate());
        TrailKit.PrepareForTravel(animal);
        return animal;
    }

    public override void GenerateIntoMap(Map map)
    {
        if (Find.GameInitData == null)
            return;
        // The standard arrival part forbids every dropped stack, even on foot.
        // Unpack our own provisions separately so the group can eat immediately.
        foreach (var item in Cargo.supplies)
        {
            for (int left = item.count; left > 0; left -= item.thingDef.stackLimit)
            {
                Thing stack = ThingMaker.MakeThing(item.thingDef);
                stack.stackCount = Math.Min(left, item.thingDef.stackLimit);
                if (stack.def.IsIngestible && stack.def.ingestible.IsMeal)
                    FoodUtility.GenerateGoodIngredients(stack, Faction.OfPlayer.ideos.PrimaryIdeo);
                if (!GenPlace.TryPlaceThing(stack, MapGenerator.PlayerStartSpot, map, ThingPlaceMode.Near))
                    Log.Error($"Could not place caravan provisions: {stack}");
            }
        }
    }
}
