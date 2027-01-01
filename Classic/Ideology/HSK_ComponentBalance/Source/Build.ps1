param([Parameter(Mandatory)][string]$GamePath, [switch]$CheckOnly)

$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/../../LocalModules/Build.ps1" -GamePath $GamePath -Module HSKComponentBalance -CheckOnly:$CheckOnly
