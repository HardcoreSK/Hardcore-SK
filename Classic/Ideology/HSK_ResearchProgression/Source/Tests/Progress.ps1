#Requires -Version 7.0
param([Parameter(Mandatory)][string]$GamePath)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
foreach ($lib in 'Waylith','UnityStubs','Waylith.UnityCompat','Mods/Harmony/Assemblies/0Harmony','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$GamePath/$lib.dll")
}
$dll=[Reflection.Assembly]::LoadFrom("$root/Assemblies/HSKResearchProgression.dll")
$convert=$dll.GetType("HSK.ResearchProgression.Migration").GetMethod('Convert', [Reflection.BindingFlags]'Static,NonPublic')
function Assert-ResearchPoints([float]$points,[float]$old,[float]$new,[bool]$known,[float]$expected){
    $values=[object[]]@($points,$old,$new,[float]0)
    $found=$convert.Invoke($null,$values)
    if($found -ne $known -or $values[3] -ne $expected){throw "Ошибка пересчёта ($points, $old, $new) = $found $($values[3])"}
}
Assert-ResearchPoints 400 400 700 $true 700
Assert-ResearchPoints 450 400 700 $true 700
Assert-ResearchPoints 150 400 700 $true 262.5
Assert-ResearchPoints 150 400 200 $true 75
Assert-ResearchPoints 150 400 400 $true 150
Assert-ResearchPoints 0 400 700 $true 0
Assert-ResearchPoints 150 0 700 $false 150
Assert-ResearchPoints 150 ([float]::NaN) 700 $false 150
Assert-ResearchPoints 150 ([float]::PositiveInfinity) 700 $false 150
Assert-ResearchPoints 150 400 0 $false 150
'OK 10 проверок переноса прогресса'
