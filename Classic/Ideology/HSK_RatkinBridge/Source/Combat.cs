using System;
using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;


namespace NewRatkin.CombatExtended;

public class Verb_BFRShootCE : Verb_ShootCE
{
	public override ThingDef Projectile => (base.EquipmentSource?.GetComp<Comp_BFRAmmoToggle>())?.CurrentProjectile ?? base.Projectile;

	public override bool CanHitTarget(LocalTargetInfo target)
	{
		if (caster != null && target.IsValid && !verbProps.targetParams.canTargetSelf)
		{
			if (target.HasThing && target.Thing == caster)
			{
				return false;
			}
			if (!target.HasThing && target.Cell == caster.Position && (Find.Selector == null || Find.Selector.NumSelected <= 1))
			{
				return false;
			}
		}
		return base.CanHitTarget(target);
	}
}
public class ProjectileProperties_BFRProximityCE : ProjectilePropertiesCE
{
	public float preDetonationDistance;

	public float sectorAngle = 90f;

	public float sectorRadius = 1.7f;
}
public class Projectile_BFRProximityCE : ProjectileCE
{
	private ProjectileProperties_BFRProximityCE BFRProps => def.projectile as ProjectileProperties_BFRProximityCE;

	private float DirectionAngle
	{
		get
		{
			Vector2 val = Destination - origin;
			if (!(val.sqrMagnitude > 0.0001f))
			{
				return 0f;
			}
			return Vector3Utility.AngleFlat(new Vector3(val.x, 0f, val.y));
		}
	}

	public override void Launch(Thing launcher, Vector2 origin, float shotAngle, float shotRotation, float shotHeight = 0f, float shotSpeed = -1f, Thing equipment = null, float distance = -1f)
	{
		float num = BFRProps?.preDetonationDistance ?? 0f;
		if (num > 0f && distance > num + 1f)
		{
			distance -= num;
		}
		base.Launch(launcher, origin, shotAngle, shotRotation, shotHeight, shotSpeed, equipment, distance);
	}

	public override void Impact(Thing hitThing)
	{
		Map map = base.Map;
		ProjectileProperties_BFRProximityCE bFRProps = BFRProps;
		if (map == null || bFRProps == null)
		{
			base.Impact(hitThing);
			return;
		}
		IntVec3 intVec = ExactPosition.ToIntVec3();
		if (!intVec.InBounds(map))
		{
			Destroy();
			return;
		}
		List<IntVec3> sectorCells = GetSectorCells(intVec, map, bFRProps);
		float sectorRadius = bFRProps.sectorRadius;
		DamageDef damageDef = base.DamageDef;
		Thing instigator = launcher;
		int damAmount = Mathf.FloorToInt(DamageAmount);
		float explosionArmorPenetration = bFRProps.GetExplosionArmorPenetration();
		SoundDef soundExplode = bFRProps.soundExplode;
		ThingDef weapon = equipmentDef;
		ThingDef projectile = def;
		Thing thing = intendedTarget.Thing;
		bool explosionDamageFalloff = bFRProps.explosionDamageFalloff;
		float? direction = DirectionAngle;
		List<IntVec3> overrideCells = sectorCells;
		float y = ExactPosition.y;
		GenExplosionCE.DoExplosion(intVec, map, sectorRadius, damageDef, instigator, damAmount, explosionArmorPenetration, soundExplode, weapon, projectile, thing, null, 0f, 1, null, null, 255, applyDamageToExplosionCellsNeighbors: false, null, 0f, 1, 0f, explosionDamageFalloff, direction, null, null, doVisualEffects: true, 1f, 0f, doSoundEffects: true, null, 1f, null, overrideCells, null, null, y);
		Destroy();
	}

	private List<IntVec3> GetSectorCells(IntVec3 center, Map map, ProjectileProperties_BFRProximityCE props)
	{
		List<IntVec3> list = new List<IntVec3>();
		float num = Mathf.Max(0f, props.sectorAngle) * 0.5f;
		float directionAngle = DirectionAngle;
		int num2 = GenRadial.NumCellsInRadius(props.sectorRadius);
		for (int i = 0; i < num2; i++)
		{
			IntVec3 intVec = center + GenRadial.RadialPattern[i];
			if (!intVec.InBounds(map))
			{
				continue;
			}
			if (intVec != center)
			{
				float num3 = (intVec - center).ToVector3().AngleFlat();
				if (Mathf.Abs(Mathf.DeltaAngle(directionAngle, num3)) > num || !GenSight.LineOfSight(center, intVec, map, skipFirstCell: true))
				{
					continue;
				}
			}
			list.Add(intVec);
		}
		return list;
	}
}
public class VerbProperties_ChainSwordCE : VerbPropertiesCE
{
	public DamageDef damageType2;

	public float damageAmount2;

	public float armorPenetration2;
}
public class Verb_ChainSwordCE : Verb_MeleeAttackCE
{
	private VerbProperties_ChainSwordCE ChainSwordProps => verbProps as VerbProperties_ChainSwordCE;

	public override DamageWorker.DamageResult ApplyMeleeDamageToTarget(LocalTargetInfo target)
	{
		DamageWorker.DamageResult damageResult = base.ApplyMeleeDamageToTarget(target);
		VerbProperties_ChainSwordCE chainSwordProps = ChainSwordProps;
		Pawn pawn = target.Thing as Pawn;
		if (damageResult.deflected || damageResult.totalDamageDealt <= 0f || pawn == null || chainSwordProps?.damageType2 == null || chainSwordProps.damageAmount2 <= 0f)
		{
			return damageResult;
		}
		List<BodyPartRecord> list = new List<BodyPartRecord>();
		if (!damageResult.parts.NullOrEmpty())
		{
			list.AddRange(damageResult.parts);
		}
		else if (damageResult.LastHitPart != null)
		{
			list.Add(damageResult.LastHitPart);
		}
		foreach (BodyPartRecord item in list)
		{
			if (item != null)
			{
				DamageWorker.DamageResult addition = ApplySecondDamage(pawn, item, chainSwordProps);
				MergeDamageResult(damageResult, addition);
			}
		}
		return damageResult;
	}

	private DamageWorker.DamageResult ApplySecondDamage(Pawn targetPawn, BodyPartRecord hitPart, VerbProperties_ChainSwordCE props)
	{
		float armorPenetration = ((props.armorPenetration2 > 0f) ? props.armorPenetration2 : ((props.damageType2.armorCategory == DamageArmorCategoryDefOf.Sharp) ? base.ArmorPenetrationSharp : base.ArmorPenetrationBlunt));
		ThingDef weapon = base.EquipmentSource?.def ?? CasterPawn.def;
		Vector3 val = (targetPawn.Position - CasterPawn.Position).ToVector3();
		DamageInfo dinfo = new DamageInfo(props.damageType2, props.damageAmount2, armorPenetration, val.AngleFlat(), caster, hitPart, weapon, DamageInfo.SourceCategory.ThingOrUnknown, targetPawn, !CasterPawn.Drafted);
		dinfo.SetBodyRegion(BodyPartHeight.Undefined, BodyPartDepth.Outside);
		dinfo.SetWeaponBodyPartGroup(verbProps.AdjustedLinkedBodyPartsGroup(tool));
		dinfo.SetAngle(val);
		dinfo.SetTool(tool);
		Verb_MeleeAttackCE.LastAttackVerb = this;
		try
		{
			return targetPawn.TakeDamage(dinfo);
		}
		finally
		{
			Verb_MeleeAttackCE.LastAttackVerb = null;
		}
	}

	private static void MergeDamageResult(DamageWorker.DamageResult result, DamageWorker.DamageResult addition)
	{
		if (addition != null)
		{
			result.totalDamageDealt += addition.totalDamageDealt;
			result.wounded |= addition.wounded;
			result.headshot |= addition.headshot;
			result.deflected |= addition.deflected;
			result.diminished |= addition.diminished;
			result.stunned |= addition.stunned;
			if (!addition.parts.NullOrEmpty())
			{
				result.parts = result.parts ?? new List<BodyPartRecord>();
				result.parts.AddRange(addition.parts);
			}
			if (!addition.hediffs.NullOrEmpty())
			{
				result.hediffs = result.hediffs ?? new List<Hediff>();
				result.hediffs.AddRange(addition.hediffs);
			}
		}
	}
}
public class Verb_PulseRifleShootCE : Verb_ShootCE
{
	private Comp_PulseRifleFireMode FireModeComp => base.EquipmentSource?.GetComp<Comp_PulseRifleFireMode>();

	public override ThingDef Projectile => FireModeComp?.CurrentProjectile ?? base.Projectile;

	public override int ShotsPerBurst
	{
		get
		{
			return FireModeComp?.CurrentBurstShotCount ?? base.ShotsPerBurst;
		}
	}

	public override float WarmupTime
	{
		get
		{
			Comp_PulseRifleFireMode fireModeComp = FireModeComp;
			if (fireModeComp == null)
			{
				return base.WarmupTime;
			}
			ProjectilePropertiesCE obj = Projectile?.projectile as ProjectilePropertiesCE;
			float num = base.EquipmentSource?.GetStatValue(StatDefOf.RangedWeapon_WarmupMultiplier) ?? 1f;
			float num2 = obj?.warmupMultiplier ?? 1f;
			float num3 = obj?.warmupOffset ?? 0f;
			return Mathf.Max(0f, fireModeComp.CurrentWarmupTime * (1f + (num - 1f) + (num2 - 1f)) + num3);
		}
	}

	public override float EffectiveRange
	{
		get
		{
			Comp_PulseRifleFireMode fireModeComp = FireModeComp;
			if (fireModeComp == null)
			{
				return base.EffectiveRange;
			}
			ProjectilePropertiesCE obj = Projectile?.projectile as ProjectilePropertiesCE;
			float num = base.EquipmentSource?.GetStatValue(StatDefOf.RangedWeapon_RangeMultiplier) ?? 1f;
			float num2 = obj?.effectiveRangeMultiplier ?? 1f;
			float num3 = obj?.effectiveRangeOffset ?? 0f;
			return Mathf.Max(0f, fireModeComp.GetAdjustedRange(this, caster) * (1f + (num - 1f) + (num2 - 1f)) + num3);
		}
	}

	internal int? ModeTicks => FireModeComp?.CurrentTicksBetweenBurstShots;
}

// Like the 1.7 Ratkin patch for its non-CE verb, adjust only timing. Let the
// engine and CE own burst scheduling, ammunition, effects and callbacks.
[StaticConstructorOnStartup]
internal static class PulseRifleCEBurstPatch
{
	static PulseRifleCEBurstPatch()
	{
		new Harmony("hsk.ratkin.ce.pulserifle").Patch(
			AccessTools.PropertyGetter(typeof(Verb), nameof(Verb.TicksBetweenBurstShots)),
			postfix: new HarmonyMethod(typeof(PulseRifleCEBurstPatch), nameof(UseModeTiming)));
	}

	private static void UseModeTiming(Verb __instance, ref int __result)
	{
		if (__instance is Verb_PulseRifleShootCE pulse && pulse.ModeTicks is int ticks)
			__result = ticks;
	}
}
public class VerbProperties_RatHolicGunCE : VerbPropertiesCE
{
	public List<HediffDef> hediffDefs;

	public int maxStacks = 5;
}
public class Verb_RatHolicGunCE : Verb_ShootCE
{
	private VerbProperties_RatHolicGunCE RatHolicGunProps => verbProps as VerbProperties_RatHolicGunCE;

	public override bool TryStartCastOn(LocalTargetInfo castTarg, LocalTargetInfo destTarg, bool surpriseAttack = false, bool canHitNonTargetPawns = true, bool preventFriendlyFire = false, bool nonInterruptingSelfCast = false)
	{
		bool flag = base.TryStartCastOn(castTarg, destTarg, surpriseAttack, canHitNonTargetPawns, preventFriendlyFire, nonInterruptingSelfCast);
		if (!flag || !CasterIsPawn || CasterPawn == null || base.WarmupStance == null)
		{
			return flag;
		}
		float statValue = CasterPawn.GetStatValue(StatDefOf.AimingDelayFactor);
		float statValue2 = CasterPawn.GetStatValue(StatDefOf.AimingDelayFactor, applyPostProcess: false);
		if (statValue > 0f && statValue2 < statValue)
		{
			base.WarmupStance.ticksLeft = Math.Max(1, (int)Math.Round((float)base.WarmupStance.ticksLeft * statValue2 / statValue));
		}
		return flag;
	}

	protected override bool OnCastSuccessful()
	{
		if (!base.OnCastSuccessful())
		{
			return false;
		}
		if (CasterIsPawn && CasterPawn != null)
		{
			AddSpoolingHediffs(CasterPawn);
		}
		return true;
	}

	private void AddSpoolingHediffs(Pawn pawn)
	{
		VerbProperties_RatHolicGunCE ratHolicGunProps = RatHolicGunProps;
		if (ratHolicGunProps?.hediffDefs == null || pawn.health == null)
		{
			return;
		}
		int num = Math.Max(1, ratHolicGunProps.maxStacks);
		int num2 = Math.Max(1, ShotsPerBurst);
		foreach (HediffDef hediffDef in ratHolicGunProps.hediffDefs)
		{
			if (hediffDef != null)
			{
				float num3 = hediffDef.maxSeverity / (float)num / (float)num2;
				Hediff firstHediffOfDef = pawn.health.hediffSet.GetFirstHediffOfDef(hediffDef);
				if (firstHediffOfDef == null)
				{
					firstHediffOfDef = HediffMaker.MakeHediff(hediffDef, pawn);
					pawn.health.AddHediff(firstHediffOfDef);
					firstHediffOfDef.Severity = num3;
				}
				else if (firstHediffOfDef.Severity < hediffDef.maxSeverity)
				{
					firstHediffOfDef.Severity = Math.Min(hediffDef.maxSeverity, firstHediffOfDef.Severity + num3);
				}
			}
		}
	}
}
public class Verb_StrawberryBeerMeleeCE : Verb_MeleeAttackCE
{
	private const float AlcoholSeverityPerHit = 0.03f;

	public override DamageWorker.DamageResult ApplyMeleeDamageToTarget(LocalTargetInfo target)
	{
		DamageWorker.DamageResult damageResult = base.ApplyMeleeDamageToTarget(target);
		Pawn pawn = target.Thing as Pawn;
		if (damageResult.deflected || damageResult.totalDamageDealt <= 0f || pawn == null || pawn.Dead || !pawn.RaceProps.Humanlike || pawn.health?.hediffSet == null)
		{
			return damageResult;
		}
		HediffDef alcoholHigh = HediffDefOf.AlcoholHigh;
		Hediff firstHediffOfDef = pawn.health.hediffSet.GetFirstHediffOfDef(alcoholHigh);
		if (firstHediffOfDef != null)
		{
			firstHediffOfDef.Severity = Mathf.Min(firstHediffOfDef.def.maxSeverity, firstHediffOfDef.Severity + 0.03f);
		}
		else
		{
			Hediff hediff = HediffMaker.MakeHediff(alcoholHigh, pawn);
			hediff.Severity = 0.03f;
			pawn.health.AddHediff(hediff);
		}
		return damageResult;
	}
}
public class Verb_HalberdCleaveCE : Verb_MeleeAttackCE
{
	private VerbProperties_HalberdCleave CleaveProps => verbProps as VerbProperties_HalberdCleave;

	public override bool TryCastShot()
	{
		bool num = base.TryCastShot();
		if (num)
		{
			TryPerformCleave();
		}
		return num;
	}

	private void TryPerformCleave()
	{
		VerbProperties_HalberdCleave cleaveProps = CleaveProps;
		Pawn casterPawn = CasterPawn;
		Thing thing = currentTarget.Thing;
		Map map = casterPawn?.Map;
		if (cleaveProps == null || cleaveProps.cleaveChance <= 0f || cleaveProps.maxCleaveTargets <= 0 || !Rand.Chance(cleaveProps.cleaveChance) || casterPawn == null || !casterPawn.Spawned || thing == null || map == null)
		{
			return;
		}
		HashSet<IntVec3> cells = GetCells9(casterPawn.Position);
		cells.IntersectWith(GetCells9(currentTarget.Cell));
		List<Pawn> list = new List<Pawn>();
		foreach (IntVec3 item in cells)
		{
			if (!item.InBounds(map))
			{
				continue;
			}
			foreach (Thing item2 in map.thingGrid.ThingsAt(item))
			{
				if (item2 is Pawn { Dead: false } pawn && pawn != casterPawn && pawn != thing && pawn.HostileTo(casterPawn))
				{
					list.Add(pawn);
				}
			}
		}
		DamageDef damageDef = verbProps.meleeDamageDef ?? DamageDefOf.Cut;
		float num = verbProps.AdjustedMeleeDamageAmount(this, casterPawn) * cleaveProps.cleaveDamageRatio;
		num = Rand.Range(num * 0.8f, num * 1.2f);
		float armorPenetration = ((damageDef.armorCategory == DamageArmorCategoryDefOf.Sharp) ? base.ArmorPenetrationSharp : base.ArmorPenetrationBlunt);
		ThingDef weapon = base.EquipmentSource?.def ?? casterPawn.def;
		BodyPartGroupDef weaponBodyPartGroup = verbProps.AdjustedLinkedBodyPartsGroup(tool);
		QualityCategory qc = QualityCategory.Normal;
		base.EquipmentSource?.TryGetQuality(out qc);
		int count = Mathf.Min(cleaveProps.maxCleaveTargets, list.Distinct().Count());
		foreach (Pawn item3 in list.Distinct().InRandomOrder().Take(count))
		{
			if (!item3.Dead && item3.Spawned)
			{
				DamageInfo dinfo = new DamageInfo(damageDef, num, armorPenetration, -1f, casterPawn, null, weapon, DamageInfo.SourceCategory.ThingOrUnknown, item3, !casterPawn.Drafted, spawnFilth: true, qc);
				dinfo.SetBodyRegion(BodyPartHeight.Undefined, BodyPartDepth.Outside);
				dinfo.SetWeaponBodyPartGroup(weaponBodyPartGroup);
				dinfo.SetAngle((item3.Position - casterPawn.Position).ToVector3());
				dinfo.SetTool(tool);
				dinfo.SetWeaponQuality(qc);
				Verb_MeleeAttackCE.LastAttackVerb = this;
				try
				{
					item3.TakeDamage(dinfo);
				}
				finally
				{
					Verb_MeleeAttackCE.LastAttackVerb = null;
				}
				if (item3.Spawned && !item3.Dead)
				{
					item3.stances.stagger.StaggerFor(95);
				}
			}
		}
	}

	private static HashSet<IntVec3> GetCells9(IntVec3 center)
	{
		HashSet<IntVec3> hashSet = new HashSet<IntVec3>();
		for (int i = 0; i < GenAdj.AdjacentCellsAndInside.Length; i++)
		{
			hashSet.Add(center + GenAdj.AdjacentCellsAndInside[i]);
		}
		return hashSet;
	}
}
public class Verb_GunlanceFiringCE : Verb_MeleeAttackCE
{
	public override bool TryCastShot()
	{
		Pawn casterPawn = CasterPawn;
		Thing thing = currentTarget.Thing;
		VerbProperties_Gunlance verbProperties_Gunlance = verbProps as VerbProperties_Gunlance;
		if (casterPawn == null || !casterPawn.Spawned || casterPawn.stances.FullBodyBusy || thing == null || verbProperties_Gunlance == null)
		{
			return false;
		}
		casterPawn.rotationTracker.Face(thing.DrawPos);
		if (casterPawn.skills != null && (currentTarget.Pawn == null || !currentTarget.Pawn.IsColonyMech))
		{
			casterPawn.skills.Learn(SkillDefOf.Melee, 200f * verbProps.AdjustedFullCycleTime(this, casterPawn));
		}
		List<IntVec3> list = TeleUtils.circularSectorCellsStartedTarget(casterPawn.Position, casterPawn.Map, thing.Position, verbProperties_Gunlance.range, verbProperties_Gunlance.angle, useCenter: true).ToList();
		DamageDef damageDef = verbProperties_Gunlance.damageDef ?? DamageDefOf.Bomb;
		float armorPenetration = ((damageDef.armorCategory == DamageArmorCategoryDefOf.Sharp) ? base.ArmorPenetrationSharp : base.ArmorPenetrationBlunt);
		IntVec3 position = casterPawn.Position;
		Map map = casterPawn.Map;
		float range = verbProperties_Gunlance.range;
		int damAmount = GenMath.RoundRandom(verbProps.AdjustedMeleeDamageAmount(this, casterPawn));
		SoundDef rK_Sound_GunlanceFire = RatkinSoundDefOf.RK_Sound_GunlanceFire;
		ThingDef weapon = base.EquipmentSource?.def;
		List<IntVec3> overrideCells = list;
		GenExplosionCE.DoExplosion(position, map, range, damageDef, casterPawn, damAmount, armorPenetration, rK_Sound_GunlanceFire, weapon, null, thing, null, 0f, 1, null, null, 255, applyDamageToExplosionCellsNeighbors: false, null, 0f, 1, 0f, damageFalloff: false, null, null, null, doVisualEffects: true, 1f, 0f, doSoundEffects: true, null, 1f, null, overrideCells);
		CreateCombatLog((ManeuverDef maneuver) => maneuver.combatLogRulesHit, alwaysShow: true);
		if (casterPawn.Spawned)
		{
			casterPawn.Drawer.Notify_MeleeAttackOn(thing);
			casterPawn.rotationTracker.FaceCell(thing.Position);
		}
		casterPawn.caller?.Notify_DidMeleeAttack();
		return true;
	}
}
public class Verb_MeleeExplosionCE : Verb_MeleeAttackCE
{
	public override DamageWorker.DamageResult ApplyMeleeDamageToTarget(LocalTargetInfo target)
	{
		DamageWorker.DamageResult result = new DamageWorker.DamageResult();
		Pawn casterPawn = CasterPawn;
		Thing thing = target.Thing;
		if (casterPawn?.Map == null || thing == null)
		{
			return result;
		}
		GenExplosionCE.DoExplosion(thing.Position, casterPawn.Map, 2f, RatkinDamageDefOf.DemoBomb, casterPawn, 15, 0.6f, null, base.EquipmentSource?.def, null, thing, null, 0f, 1, null, null, 255, applyDamageToExplosionCellsNeighbors: false, null, 0f, 1, 0f, damageFalloff: true);
		ConsumeMagicWand(casterPawn);
		isCrit = false;
		return result;
	}

	private void ConsumeMagicWand(Pawn attacker)
	{
		ThingDef wandDef = DefDatabase<ThingDef>.GetNamedSilentFail("RK_MagicWand");
		Thing thing = attacker.inventory?.innerContainer.FirstOrDefault((Thing thing2) => thing2?.def == wandDef);
		if (thing != null)
		{
			thing.stackCount--;
			if (thing.stackCount <= 0)
			{
				attacker.inventory.innerContainer.Remove(thing);
				attacker.inventory.Notify_ItemRemoved(thing);
				thing.Destroy();
			}
		}
		else if (base.EquipmentSource != null && !base.EquipmentSource.Destroyed)
		{
			base.EquipmentSource.Destroy();
		}
	}
}


