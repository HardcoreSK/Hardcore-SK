namespace HSK.Outfitted;

internal static class Presets
{
    // Values are slider positions. The scoring code cubes them once.
    // Negative weights favor reductions to delays and cooldowns.
    internal static readonly (string Key, (string Stat, float Weight)[] Weights)[] All =
    {
        ("HSKO.RoleMiner", new[]
        {
            ("MiningSpeed", 2.2f),
            ("WorkSpeedGlobal", 1.8f),
            ("MoveSpeed", 0.6f)
        }),
        ("HSKO.RoleBuilder", new[]
        {
            ("ConstructionSpeed", 2.2f),
            ("WorkSpeedGlobal", 1.8f),
            ("SmoothingSpeed", 1.4f),
            ("FixBrokenDownBuildingSuccessChance", 1.2f)
        }),
        ("HSKO.RoleCrafter", new[]
        {
            ("WorkSpeedGlobal", 2f),
            ("GeneralLaborSpeed", 1.8f),
            ("SmithingSpeed", 1.5f),
            ("TailoringSpeed", 1.5f),
            ("ElectronicCraftingSpeed", 1.5f),
            ("StonecuttingSpeed", 1.4f),
            ("SmeltingSpeed", 1.3f)
        }),
        ("HSKO.RoleDoctor", new[]
        {
            ("MedicalTendQuality", 2.1f),
            ("MedicalSurgerySuccessChance", 2f),
            ("MedicalTendSpeed", 1.4f),
            ("MedicalOperationSpeed", 1.4f),
            ("MoveSpeed", 0.8f)
        }),
        ("HSKO.RoleFarmer", new[]
        {
            ("PlantWorkSpeed", 2.2f),
            ("WorkSpeedGlobal", 1.8f),
            ("MoveSpeed", 0.8f)
        }),
        ("HSKO.RoleNegotiator", new[]
        {
            ("SocialImpact", 2f),
            ("NegotiationAbility", 1.8f),
            ("TradePriceImprovement", 1.8f)
        }),
        ("HSKO.RoleHauler", new[]
        {
            ("MoveSpeed", 1.5f),
            ("CarryBulk", 1.2f),
            ("CarryWeight", 1.2f)
        }),
        ("HSKO.RoleShooter", new[]
        {
            ("AimingAccuracy", 1.6f),
            ("ShootingAccuracyPawn", 1.1f),
            ("AimingDelayFactor", -1.2f),
            ("ReloadSpeed", 1.3f),
            ("ArmorRating_Sharp", 1.5f),
            ("ArmorRating_Blunt", 1.1f)
        }),
        ("HSKO.RoleBrawler", new[]
        {
            ("ArmorRating_Sharp", 1.5f),
            ("ArmorRating_Blunt", 1.5f),
            ("MeleeDamageFactor", 1.6f),
            ("MeleeCritChance", 1.5f),
            ("MeleeWeapon_CooldownMultiplier", -1.3f),
            ("MeleeParryChance", 0.9f),
            ("MeleeHitChance", 0.6f)
        })
    };
}
