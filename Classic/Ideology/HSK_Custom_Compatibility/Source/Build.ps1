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

# Existing -...Only switches remain valid in the source tree.
& "$PSScriptRoot/../../LocalModules/Build.ps1" @PSBoundParameters
