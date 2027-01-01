using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RaceFleetProbe;

// Call at the end of Tests.Run(). Only new-world tests with an armed Rabbie
// and reloads of those tests run the two additional shots.
internal static class RabbieBlastTest
{
    private const string FileKey = "rabbie-blasts";
    private static ThingDef Def(string name) => DefDatabase<ThingDef>.GetNamed(name);
    private static void Check(bool value, string msg) => Probe.S((value ? "OK " : "FAIL ") + msg);
    private static ExplosionCE[] Active() => Find.CurrentMap.listerThings
        .ThingsOfDef(CE_ThingDefOf.ExplosionCE).OfType<ExplosionCE>()
        .Where(e => e.Spawned && !e.Destroyed).ToArray();
    private static string Row(ExplosionCE e) =>
        string.Join("\t", e.ThingID, e.weapon?.defName, e.projectile?.defName);

    internal static void Run()
    {
        if (Probe.Mode == "reload")
        {
            Verify();
            return;
        }
        if (Probe.Mode != "quick")
            return;

        var map = Find.CurrentMap;
        var shooter = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p =>
            p.def.defName == "Rabbie" && p.DevelopmentalStage.Adult() && p.equipment?.Primary != null &&
            !p.Dead && !p.Downed && !p.WorkTagIsDisabled(WorkTags.Violent));
        if (shooter == null)
        {
            Probe.S("SKIP no armed adult Rabbie for explosion test");
            return;
        }
        var original = shooter.equipment.Primary;
        var origin = shooter.Position;
        var site = map.AllCells.Where(c => c.x > 8 && c.z > 8 && c.x < map.Size.x - 20 && c.z < map.Size.z - 10)
            .OrderBy(c => c.DistanceToSquared(new IntVec3(map.Size.x - 29, 0, map.Size.z / 2)))
            .First(c => Enumerable.Range(0, 13).Select(dx => c + new IntVec3(dx, 0, 0)).All(p =>
                p.Standable(map) && !p.Fogged(map) && !p.Roofed(map) &&
                !p.GetThingList(map).Any(t => t is Building || t is Pawn || t is Plant plant && plant.def.plant.IsTree)) &&
                !map.mapPawns.AllPawnsSpawned.Any(p => p.Position.DistanceToSquared(c + new IntVec3(12, 0, 0)) < 100));
        var target = site + new IntVec3(12, 0, 0);
        Rand.PushState(78335);
        try
        {
            shooter.Position = site;
            shooter.equipment.Remove(original);
            var first = Shoot(shooter, target, "RB_F_AT", "Ammo_RPG7Grenade_HEAT", "Bullet_RPG7Grenade_HEAT", false);
            var second = Shoot(shooter, target, "RB_F_AREC", "Ammo_40x46mmGrenade_HE", "Bullet_40x46mmGrenade_HE", true);
            var rows = new[] { Row(first), Row(second) };
            foreach (var row in rows) Probe.S("ACTIVE " + row);
            Probe.Lines(FileKey, rows);
        }
        finally
        {
            shooter.Position = origin;
            if (shooter.equipment.Primary != original)
            {
                shooter.equipment.DestroyAllEquipment();
                shooter.equipment.AddEquipment(original);
            }
            shooter.TryGetComp<CompInventory>()?.UpdateInventory();
            Rand.PopState();
        }
    }

    private static ExplosionCE Shoot(Pawn shooter, IntVec3 target, string name, string cartridge, string expected, bool secondary)
    {
        var map = Find.CurrentMap;
        var gun = (ThingWithComps)ThingMaker.MakeThing(Def(name));
        shooter.equipment.DestroyAllEquipment();
        shooter.equipment.AddEquipment(gun);
        var ammo = gun.TryGetComp<CompAmmoUser>();
        var shot = (Verb_LaunchProjectileCE)gun.TryGetComp<CompEquippable>().PrimaryVerb;
        if (secondary) AccessTools.Method(typeof(CompUnderBarrel), "SwitchToUB")
            .Invoke(gun.TryGetComp<CompUnderBarrel>(), null);
        var link = ammo.CurAmmoSet.ammoTypes.Single(l => l.ammo.defName == cartridge);
        ammo.ResetAmmoCount(link.ammo);
        shooter.TryGetComp<CompInventory>()?.UpdateInventory();
        var wall = ThingMaker.MakeThing(ThingDefOf.Wall, Def("Steel"));
        GenSpawn.Spawn(wall, target, map);
        try
        {
            var prior = Active();
            int before = ammo.CurMagCount;
            bool can = shot.CanHitTarget(wall, out string why);
            AccessTools.Field(typeof(Verb), "currentTarget").SetValue(shot, new LocalTargetInfo(wall));
            bool fired = shot.TryCastShot();
            var shell = map.listerThings.AllThings.OfType<ProjectileCE>().Single(s =>
                s.launcher == shooter && s.def.defName == expected);
            int ticks = 0;
            while (shell.Spawned && !shell.Destroyed && ticks < 600) { shell.Tick(); ticks++; }
            Check(can && fired && before == ammo.CurMagCount + 1 && shell.Destroyed && shell.equipmentDef == gun.def,
                "Rabbie shot " + name + " ammo=" + cartridge + " rounds=" + before + " -> " + ammo.CurMagCount +
                " can=" + can + " reason=" + why + " fired=" + fired + " gun=" + shell.equipmentDef?.defName +
                " launched=" + shell.def.defName + " flight=" + ticks);
            var explosion = Active().Except(prior).Single(e => e.projectile == shell.def);
            Check(explosion.weapon == gun.def, "Rabbie blast " + explosion.ThingID + " source=" + explosion.weapon?.defName +
                " projectile=" + explosion.projectile?.defName);
            return explosion;
        }
        finally { if (!wall.Destroyed) wall.Destroy(); }
    }

    private static void Verify()
    {
        string name = Probe.Names[0];
        if (!name.StartsWith("Check_") || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("Use Check_<tag> for reload");
        string baseline = Path.Combine(Probe.Output, "..", name.Substring(6), FileKey + ".txt");
        if (!File.Exists(baseline)) return;
        var rows = File.ReadAllLines(baseline);
        var saved = XDocument.Load(Path.Combine(Probe.Root, "Saves", name + ".rws"));
        var blasts = saved.Descendants("thing").Where(x => (string)x.Attribute("Class") == "CombatExtended.ExplosionCE").ToArray();
        Check(rows.Length == 2, "Rabbie explosion baseline rows=" + rows.Length);
        foreach (var row in rows)
        {
            var data = row.Split('\t');
            var found = blasts.Single(e => (string)e.Element("id") == data[0]);
            var fields = new[] { "startTick", "cellsToAffect", "damagedThings", "addedCellsAffectedOnlyByDamage" };
            Check((string)found.Element("weapon") == data[1] && (string)found.Element("projectile") == data[2] &&
                  fields.All(k => found.Elements(k).Count() == 1),
                "Rabbie saved once " + row + " fields=" + string.Join(",", fields.Select(k => k + "=" + found.Elements(k).Count())));
        }
        var live = Active().Where(e => rows.Any(r => r.StartsWith(e.ThingID + "\t"))).ToArray();
        Check(live.All(e => rows.Contains(Row(e))), "Rabbie loaded active=" + live.Length + " of " + rows.Length);
        int start = Find.TickManager.TicksGame;
        for (int i = 0; i < 120 && live.Any(e => e.Spawned && !e.Destroyed); i++) Find.TickManager.DoSingleTick();
        Find.TickManager.Pause();
        Check(live.All(e => !e.Spawned || e.Destroyed), "Rabbie explosions completed after reload elapsed=" +
            (Find.TickManager.TicksGame - start));
    }
}
