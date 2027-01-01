using RimWorld;
using Verse;

namespace NewRatkin.CombatExtended;

// Ratkin rolls against a fractional block rating. Compare CE penetration on the
// same scale only inside the shield check, leaving damage to the wearer intact.
// The HSK wood shield corresponds to 2.8 sharp / 4.6 blunt at 35% / 25%.
internal static class ShieldPenetration
{
    internal static DamageInfo ForDeflection(DamageInfo impact)
    {
        var category = impact.Def?.armorCategory;
        float unit;
        if (category == DamageArmorCategoryDefOf.Sharp) unit = 8f;
        else if (category == DamageArmorCategoryDefOf.Blunt) unit = 18.4f;
        else return impact;

        return new DamageInfo(impact.Def, impact.Amount, impact.ArmorPenetrationInt / unit,
            impact.Angle, impact.Instigator, impact.HitPart, impact.Weapon, impact.Category,
            impact.IntendedTarget);
    }
}

public sealed class CompShieldDeflectCE : CompShieldDeflect
{
    public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
    {
        var shieldHit = ShieldPenetration.ForDeflection(dinfo);
        base.PostPreApplyDamage(ref shieldHit, out absorbed);
    }
}

public sealed class CompShieldDeflectEnergyCE : CompShieldDeflectEnergy
{
    public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
    {
        var shieldHit = ShieldPenetration.ForDeflection(dinfo);
        base.PostPreApplyDamage(ref shieldHit, out absorbed);
    }
}
