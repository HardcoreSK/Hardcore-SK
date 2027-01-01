param([Parameter(Mandatory)][string]$Fixture)
$ErrorActionPreference='Stop'
$root='G:\Games\HSK'
$base='G:\MyPrograms\HSK-Integration17\RenameLab'
$bed="$base\lab"
if ($bed -ne 'G:\MyPrograms\HSK-Integration17\RenameLab\lab'){throw 'Use the private RenameLab staging folder'}
if (Test-Path $base){throw 'existing test area'}
if ((Get-FileHash -LiteralPath $Fixture).Hash -ne '8BF6A367110351C4D711DB29CFED452B6B6084B422553829AEEF5EF35F86904D') {
    throw 'Expected the frozen save with JDS_Wooden_Crate1042160 and StorageGroup_9'
}
$null=New-Item -ItemType Directory -Path "$bed\Mods"
Get-ChildItem -LiteralPath $root -File | Where-Object Extension -in '.dll','.json','.exe','.zip','.txt' | Copy-Item -Destination $bed
Copy-Item -LiteralPath $Fixture -Destination "$base\ammunition.rws"
foreach($d in @('Data','vulkan')){ $null=New-Item -ItemType Junction -Path "$bed\$d" -Target "$root\$d" }
foreach($f in Get-ChildItem "$root\Mods" -Directory){if ($f.Name -in "HSK_Custom_Compatibility","HSK_Logistics","HSK_BillStorage"){Copy-Item -LiteralPath $f.FullName -Destination "$bed\Mods" -Recurse;continue};$null=New-Item -ItemType Junction -Path "$bed\Mods\$($f.Name)" -Target $f.FullName}
$null=New-Item -ItemType Directory -Path "$bed\Mods\ZZ_IntegTest\About"
'<ModMetaData><name>Test Only</name><author>Local</author><packageId>local.check.hski</packageId><supportedVersions><li>1.7</li></supportedVersions></ModMetaData>' | Set-Content "$bed\Mods\ZZ_IntegTest\About\About.xml"

