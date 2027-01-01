using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace HskLastStand;

// Keep the roster on the part definition. Saves contain ordinary pawns, not a second
// copy of their profiles. Edits made on the preparation screen persist after landing.
public sealed class Crew : DefModExtension
{
    public PawnKindDef kind;
    public FoundersTools toolsByPassion;
    public List<Survivor> members;
}

public sealed class Survivor
{
    public string nameKey;
    public int age;
    public Gender gender;
    public BodyTypeDef body;
    public HairDef hair;
    public BackstoryDef childhood;
    public BackstoryDef adulthood;
    public List<TraitRequirement> traits;
    public List<SkillGain> levels;
    public List<SkillDef> major;
    public List<SkillDef> minor;
    public ThingDef gear;
    public int count = 1;
    public TrailKit kit;

    public void Apply(Pawn pawn)
    {
        pawn.Name = new NameTriple((nameKey + "_First").Translate(),
            (nameKey + "_Call").Translate(), (nameKey + "_Last").Translate());
        pawn.story.Childhood = childhood;
        pawn.story.Adulthood = adulthood;
        pawn.story.title = null;
        pawn.story.hairDef = hair;

        var set = pawn.story.traits;
        foreach (var old in set.allTraits.ToArray())
            set.RemoveTrait(old);
        foreach (var trait in traits)
            set.GainTrait(new Trait(trait.def, trait.degree ?? 0));
        pawn.Notify_DisabledWorkTypesChanged();
        pawn.skills.Notify_SkillDisablesChanged();

        foreach (var skill in pawn.skills.skills)
        {
            skill.Level = levels.FirstOrDefault(entry => entry.skill == skill.def)?.amount ?? 2;
            skill.xpSinceLastLevel = 0;
            skill.passion = major.Contains(skill.def) ? Passion.Major
                : minor.Contains(skill.def) ? Passion.Minor : Passion.None;
        }
        if (kit != null)
        {
            // Possessions are dropped on the ground. The founders carry their own gear.
            Find.GameInitData.startingPossessions[pawn].Clear();
            kit.Equip(pawn, gear);
            return;
        }
        Find.GameInitData.startingPossessions[pawn] = new List<ThingDefCount>
        {
            new ThingDefCount(gear, count)
        };
    }
}

public sealed class ScenPart_LastStand : ScenPart_ConfigPage_ConfigureStartingPawns
{
    // Transient references only. Rerolled replacements and loaded colonies
    // must not receive the original founders' tools.
    private HashSet<Pawn> founders;

    protected override void GenerateStartingPawns()
    {
        var crew = def.GetModExtension<Crew>();
        founders = crew.toolsByPassion == null ? null : new HashSet<Pawn>();
        StartingPawnUtility.ClearAllStartingPawns();
        for (int i = 0; i < crew.members.Count; i++)
        {
            var survivor = crew.members[i];
            var original = StartingPawnUtility.GetGenerationRequest(i);
            var request = original;
            request.KindDef = crew.kind ?? PawnKindDefOf.Colonist;
            if (survivor.kit != null)
            {
                request.ForceNoGear = true;
                // Biotech excludes an age range for random starters. The six
                // founders have fixed ages and cannot use both settings.
                request.ExcludeBiologicalAgeRange = null;
            }
            request.ForceGenerateNewPawn = true;
            request.CanGeneratePawnRelations = false;
            request.AllowAddictions = false;
            request.AllowPregnant = false;
            request.FixedGender = survivor.gender;
            request.FixedBiologicalAge = request.FixedChronologicalAge = survivor.age;
            request.ForceBodyType = survivor.body;
            request.DontGiveWeapon = true;
            StartingPawnUtility.SetGenerationRequest(i, request);
            try
            {
                StartingPawnUtility.AddNewPawn(i);
                var pawn = Find.GameInitData.startingAndOptionalPawns[i];
                survivor.Apply(pawn);
                founders?.Add(pawn);
            }
            finally
            {
                // Rerolling a slot manually should use the regular colonist generator.
                StartingPawnUtility.SetGenerationRequest(i, original);
            }
        }
    }

    public override void PreMapGenerate()
    {
        base.PreMapGenerate();
        var data = Find.GameInitData;
        if (founders == null || data == null)
            return;

        // Use the final passions after the preparation screen. Leave the
        // player's inventory edits, hand weapon, clothing and arrows alone.
        var tools = def.GetModExtension<Crew>().toolsByPassion;
        foreach (var pawn in data.startingAndOptionalPawns.Take(data.startingPawnCount))
            if (founders.Contains(pawn))
                tools.EquipMissing(pawn);
        founders = null;
    }
}
