param(
    [Parameter(Mandatory)][string]$GamePath,
    [string]$Module,
    [switch]$CheckOnly,
    [switch]$PartyHuntOnly,
    [switch]$ResearchOnly,
    [switch]$HearthOnly,
    [switch]$CrematoriumOnly,
    [switch]$RefineryOnly,
    [switch]$GarageOnly,
    [switch]$CityQuestsOnly,
    [switch]$LoadOrderOnly,
    [switch]$BowyerOnly,
    [switch]$PerformanceOnly,
    [switch]$FaithStorageOnly,
    [switch]$BillStorageOnly,
    [switch]$CompactStorageOnly,
    [switch]$ColonyUIOnly,
    [switch]$FungalBedsOnly,
    [switch]$ReserveOnly,
    [switch]$BackupOnly,
    [switch]$UrbanOnly,
    [switch]$StratumOnly,
    [switch]$RussianNamesOnly,
    [switch]$LegendsOnly,
    [switch]$OgreOnly
)

$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.') {
    throw 'Expected a RimWorld 1.7 installation'
}
$mods = (Resolve-Path -LiteralPath "$game/Mods").Path
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Text.RegularExpressions','System.Runtime.Extensions','System.Diagnostics.Process','System.Threading','System.Collections.Concurrent','System.Memory','System.Runtime.InteropServices','System.ObjectModel','System.Diagnostics.TraceSource', 'System.IO.FileSystem', 'System.Collections.NonGeneric', 'Waylith', 'System.Private.CoreLib', 'System.Runtime', 'System.Collections',
             'System.Linq', 'System.Reflection.Emit.ILGeneration', 'System.Reflection.Primitives',
             'System.Private.Xml', 'System.Private.Xml.Linq', 'System.Xml.XDocument', 'System.Xml.ReaderWriter',
             'Assembly-CSharp', 'UnityStubs', 'Waylith.UnityCompat', 'netstandard', 'mscorlib') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Harmony/Assemblies/0Harmony.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Core_SK/Assemblies/Core_SK.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/VanillaExpandedFramework/1.7/Assemblies/Outposts.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/CombatExtended/Assemblies/CombatExtended.dll")
    foreach($part in "Vehicles","CoreLib","SmashTools"){[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Vehicle-Framework/1.7/Assemblies/$part.dll")}
)
$base = Split-Path -Parent $PSScriptRoot
$roots = [ordered]@{}
foreach ($package in (Get-Content -LiteralPath "$PSScriptRoot/modules.json" -Raw | ConvertFrom-Json)) {
    foreach ($assembly in $package.assemblies) {
        if ($roots.Contains($assembly)) { throw "Duplicate assembly $assembly" }
        $roots[$assembly] = $package.folder
    }
}

# Preserve the old switches for the existing verification and packaging scripts.
$selectors = @{
    OgreOnly = @("HSKOgre")
    LegendsOnly = @("HSKLegends")
    PartyHuntOnly = @("HSKPartyHunt")
    ResearchOnly = @("HSKResearchUI","HSKResearchTree")
    RussianNamesOnly = @("HSKRussianNames")
    StratumOnly = @("HSKStratumSolar")
    BackupOnly = @("HSKBackupStatus")
    UrbanOnly = @("HSKUrban")
    GarageOnly = @("HSKGarage")
    RefineryOnly = @("HSKRefinery")
    CrematoriumOnly = @("HSKCrematorium")
    HearthOnly = @("HSKHearth")
    CityQuestsOnly = @("HSKCityQuests")
    LoadOrderOnly = @("HSKLoadOrder")
    BowyerOnly = @("HSKBowyer")
    PerformanceOnly = @("HSKRaidPerformance","HSKTacticalPerformance")
    BillStorageOnly = @("HSKBillStorage")
    FaithStorageOnly = @("HSKFaithBalance","HSKBillStorage")
    CompactStorageOnly = @("HSKCompactStorage")
    ColonyUIOnly = @("HSKColonyUI")
    FungalBedsOnly = @("HSKFungalBeds")
    ReserveOnly = @("HSKIngredientReserve")
}
$chosen = @($selectors.Keys | Where-Object { $PSBoundParameters[$_] })
if ($chosen.Count -gt 1 -or ($chosen.Count -and $Module)) {
    throw 'Select exactly one module or one legacy switch'
}
$targets = if ($Module) { $Module } elseif ($chosen.Count) { $selectors[$chosen[0]] } else { $roots.Keys }
$special = @{
    HSKResearchProgression='Build.ps1'
    HSKRussianResearch='Build.ps1'
    HSKBiotechStyles='Build.ps1'
    HSKAnomalyStyles='Build.ps1'
    HSKOutfitted='Build.ps1'
    HSKRoyaltyStyles='Build.ps1'
    HSKColonyStats='Build.ps1'
    HSKOreFaces='OreFaces/Build.ps1'
    HSKToolPolicies='ToolPolicies/Build.ps1'
    HSKFungoponics='Fungoponics/Build.ps1'
    HSKScenarioWrecks='BuildScenarioWrecks.ps1'
    HSKSealedWreck='BuildSealedWreck.ps1'
}
$subfolders = @{
    HSKStratumSolar = 'Stratum'
    HSKBackupStatus = 'Power'
    HSKUrban = 'City'
    HSKCityQuests = 'City'
    HSKRemote = 'Outposts'
    HSKFaithBalance = 'Faith'
    HSKCompactStorage = 'Storage'
    HSKTacticalPerformance = 'Tactical'
    HSKOgre = 'Ogre'
    HSKPartyHunt = 'Hunt'
}

foreach ($set in $targets) {
    if (!$roots.Contains($set)) { throw "Unknown assembly $set" }
    $moduleRoot = Join-Path $base $roots[$set]
    $sourceRoot = Join-Path $moduleRoot 'Source'
    if ($set -in 'HSKResearchUI', 'HSKResearchTree') {
        & (Join-Path $sourceRoot 'Build.ps1') -GamePath $game -CheckOnly:$CheckOnly -Target $set
        continue
    }
    if ($special.ContainsKey($set)) {
        & (Join-Path $sourceRoot $special[$set]) -GamePath $game -CheckOnly:$CheckOnly
        continue
    }
    $moduleRefs = $refs
    if ($set -eq 'HSKRefinery') {
        $moduleRefs = [Microsoft.CodeAnalysis.MetadataReference[]]($refs + [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Core_SK/Assemblies/UniversalFermenter_SK.dll"))
    }
    if ($set -eq 'HSKPartyHunt') {
        $moduleRefs = [Microsoft.CodeAnalysis.MetadataReference[]]($refs + [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Allow Tools/v1.6/Assemblies/AllowTool.dll"))
    }
    if ($set -eq 'HSKBackupStatus') {
        $moduleRefs = [Microsoft.CodeAnalysis.MetadataReference[]]($refs + [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/BackUpPower/1.6/Assemblies/BackupPower.dll"))
    }
    if ($set -eq 'HSKFaithBalance') {
        $moduleRefs = [Microsoft.CodeAnalysis.MetadataReference[]]($refs + [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/HSKFaith/1.6/Assemblies/HSKFaithTracker.dll"))
    }
    if ($set -eq 'HSKStartupMinimap') {
        $moduleRefs = [Microsoft.CodeAnalysis.MetadataReference[]]($refs + [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Dubs Mint Minimap/1.6/Assemblies/DubsMintMinimap.dll"))
    }
    if ($set -eq 'HSKCompactStorage') {
        $asf = "$mods/Adaptive Storage Framework/1.6/Assemblies"
        # This ASF release references the pre-1.7 Unity assembly name. Mirror Waylith's
        # type forwarding for Roslyn in memory. No extra Unity assembly is installed.
        $forwarders = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(@'
    [assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(UnityEngine.Vector2))]
    [assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(UnityEngine.Vector3))]
'@)
        $options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
            [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
        $bridge = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
            'UnityEngine.CoreModule', [Microsoft.CodeAnalysis.SyntaxTree[]]@($forwarders), $refs, $options)
        $moduleRefs = [Microsoft.CodeAnalysis.MetadataReference[]]($refs + $bridge.ToMetadataReference() +
            [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$asf/AdaptiveStorageFramework.dll") +
            [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$asf/1ITransformable.dll"))
    }
    $fileMask = switch ($set) {
        'HSKOgre' { 'OgreStone.cs' }
        'HSKLegends' { 'Legends*.cs' }
        'HSKPartyHunt' { 'PartyHuntSafety.cs' }
        'HSKRussianNames' { 'RussianName*.cs' }
        'HSKStratumSolar' { 'StratumSolar.cs','StratumLanguage.cs' }
        'HSKBackupStatus' { 'BackupStatus.cs' }
        'HSKUrban' { 'Urban*.cs' }
        'HSKRemote' { 'Outpost*.cs' }
        'HSKLoadOrder' { 'LoadOrder.cs','HaulGuard.cs','RetiredFaction.cs','Biotech.cs','Dlc*.cs' }
        'HSKHearth' { 'Hearth.cs' }
        'HSKCrematorium' { 'MovableCrematorium.cs' }
        'HSKRefinery' { 'MovableRefinery.cs' }
        'HSKGarage' { 'GarageOrders.cs' }
        'HSKCityQuests' { 'CityQuests.cs' }
        'HSKBowyer' { 'Bowyer.cs' }
        'HSKFungalBeds' { 'FungalBeds.cs' }
        'HSKIngredientReserve' { 'Reserve*.cs' }
        'HSKRaidPerformance' { 'RaidPerformance.cs' }
        'HSKTacticalPerformance' { 'TacticalPerformance.cs' }
        'HSKFaithBalance' { 'FaithBalance.cs' }
        'HSKBillStorage' { 'BillStorage.cs' }
        'HSKStartupMinimap' { 'StartupMinimap.cs' }
        'HSKCompactStorage' { 'CompactStorage.cs' }
        'HSKColonyUI' { 'FloorSchedule.cs','BillLayout.cs','HayOrders.cs','PreciseRanges.cs','WandererDecision.cs' }
        'HSKEvents' { '*.cs' }
        'HSKAdditionalStorage' { '*.cs' }
        'HSKComponentBalance' { '*.cs' }
        'HSKApparelDecay' { '*.cs' }
        'HSKWallIntegrity' { '*.cs' }
    }
    $dest = if ($subfolders.ContainsKey($set)) { "$($subfolders[$set])/Assemblies" } else { "Assemblies" }
    $syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
        foreach ($file in (Get-ChildItem -Path "$sourceRoot\*" -File -Include $fileMask | Sort-Object Name)) {
            $code = Get-Content -Raw -LiteralPath $file.FullName
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
        }
    )
    if (!$syntax.Count) { throw "No sources in $sourceRoot for $set" }
    $options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
        [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
    ).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
    $build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
        $set, $syntax, $moduleRefs, $options
    )
    $buffer = [IO.MemoryStream]::new()
    try {
        $result = $build.Emit($buffer)
        if (-not $result.Success) {
            throw ($result.Diagnostics -join [Environment]::NewLine)
        }
        if ($CheckOnly) { continue }
        $output = [IO.Directory]::CreateDirectory("$moduleRoot/$dest")
        [IO.File]::WriteAllBytes("$($output.FullName)/$set.dll", $buffer.ToArray())
    } finally {
        $buffer.Dispose()
    }
}
