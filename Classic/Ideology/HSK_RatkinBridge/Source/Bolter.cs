using CombatExtended;
using RimWorld;
using Verse;

namespace NewRatkin.CombatExtended;

// The Ratkin hand cannon converts a standard HSK pistol cartridge to its
// dedicated projectile. Only this weapon has stun and EMP effects.
public sealed class Verb_BolterShootCE : Verb_ShootCE
{
    public override ThingDef Projectile => verbProps.defaultProjectile;
}

public sealed class ProjectileProperties_BolterCE : ProjectilePropertiesCE
{
    public float stunOnHitChance;
    public float stunDurationSeconds;
    public float extraEmpChance;
    public float extraEmpDamage;
}

public sealed class Bullet_BolterCE : BulletCE
{
    public override void Impact(Thing hitThing)
    {
        var source = launcher;
        var weapon = equipmentDef;
        var settings = def.projectile as ProjectileProperties_BolterCE;
        base.Impact(hitThing);
        if (settings == null || hitThing == null || !hitThing.Spawned || hitThing.Destroyed)
            return;

        var pawn = hitThing as Pawn;
        if (pawn?.Dead == true) return;
        if ((pawn?.RaceProps.IsMechanoid == true || hitThing.TryGetComp<CompProjectileInterceptor>() != null)
            && Rand.Chance(settings.extraEmpChance))
            hitThing.TakeDamage(new DamageInfo(DamageDefOf.EMP, settings.extraEmpDamage,
                instigator: source, weapon: weapon));
        if (pawn != null && pawn.Spawned && !pawn.Dead && Rand.Chance(settings.stunOnHitChance))
            pawn.stances?.stunner?.StunFor(settings.stunDurationSeconds.SecondsToTicks(), source);
    }
}
