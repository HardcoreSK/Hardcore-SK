$ErrorActionPreference='Stop'
$root='G:\Games\HSK'
$base='G:\MyPrograms\HSK-Integration17\LogisticsLab'
$bed="$base\lab"
if ($bed -ne 'G:\MyPrograms\HSK-Integration17\LogisticsLab\lab'){throw 'Use the private LogisticsLab staging folder'}
if (Test-Path $base){throw 'existing test area'}
$null=New-Item -ItemType Directory -Path "$bed\Mods"
Get-ChildItem -LiteralPath $root -File | Where-Object Extension -in '.dll','.json','.exe','.zip','.txt' | Copy-Item -Destination $bed
Copy-Item -LiteralPath "$root\IdeologyData\Saves\Серая Лига.rws" -Destination "$base\snapshot.rws"
foreach($d in @('Data','vulkan')){ $null=New-Item -ItemType Junction -Path "$bed\$d" -Target "$root\$d" }
foreach($f in Get-ChildItem "$root\Mods" -Directory){if($f.Name -eq "HSK_Logistics"){continue};if ($f.Name -in "HSK_Custom_Compatibility","HSK_IngredientReserve","HSK_BillStorage"){Copy-Item -LiteralPath $f.FullName -Destination "$bed\Mods" -Recurse;continue};$null=New-Item -ItemType Junction -Path "$bed\Mods\$($f.Name)" -Target $f.FullName}
$null=New-Item -ItemType Directory -Path "$bed\Mods\ZZ_IntegTest\About"
'<ModMetaData><name>Test Only</name><author>Local</author><packageId>local.check.hski</packageId><supportedVersions><li>1.7</li></supportedVersions></ModMetaData>' | Set-Content "$bed\Mods\ZZ_IntegTest\About\About.xml"
