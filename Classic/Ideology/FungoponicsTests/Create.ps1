$ErrorActionPreference='Stop'
$root='G:\Games\HSK'
$base='G:\MyPrograms\HSK-Integration17\RackLab'
$bed="$base\lab"
if ($bed -ne 'G:\MyPrograms\HSK-Integration17\RackLab\lab'){throw 'Use the private RackLab staging folder'}
if (Test-Path $base){throw 'existing test area'}
$null=New-Item -ItemType Directory -Path "$bed\Mods"
Get-ChildItem -LiteralPath $root -File | Where-Object Extension -in '.dll','.json','.exe','.zip','.txt' | Copy-Item -Destination $bed
Copy-Item -LiteralPath "$root\IdeologyData\Saves\Серая Лига.rws" -Destination "$base\colony.rws"
foreach($d in @('Data','vulkan')){ $null=New-Item -ItemType Junction -Path "$bed\$d" -Target "$root\$d" }
$rack=Get-Content "$PSScriptRoot\Files.txt"
foreach($f in Get-ChildItem "$root\Mods" -Directory){
    if ($f.Name -eq 'HSK_Fungoponics') {
        # A repeatable baseline even if the live copy already contains the rack.
        foreach ($file in Get-ChildItem -LiteralPath $f.FullName -Recurse -File) {
            $rel=$file.FullName.Substring($f.FullName.Length+1)
            if ($rack -contains $rel.Replace('\','/')) {continue}
            $target="$bed\Mods\HSK_Fungoponics\$rel"
            $null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target)
            Copy-Item -LiteralPath $file.FullName -Destination $target
        }
    } elseif ($f.Name -in 'HSK_Logistics','HSK_Custom_Compatibility','HSK_FungalBeds') {
        Copy-Item -LiteralPath $f.FullName -Destination "$bed\Mods" -Recurse
    } else {
        $null=New-Item -ItemType Junction -Path "$bed\Mods\$($f.Name)" -Target $f.FullName
    }
}
$null=New-Item -ItemType Directory -Path "$bed\Mods\ZZ_IntegTest\About"
'<ModMetaData><name>Test Only</name><author>Local</author><packageId>local.check.hski</packageId><supportedVersions><li>1.7</li></supportedVersions></ModMetaData>' | Set-Content "$bed\Mods\ZZ_IntegTest\About\About.xml"

