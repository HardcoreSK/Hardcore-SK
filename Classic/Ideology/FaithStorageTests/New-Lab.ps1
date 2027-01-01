$ErrorActionPreference='Stop'
$root='G:\Games\HSK'
$bed="$PSScriptRoot\lab"
if ($bed -ne 'G:\MyPrograms\HSK-Integration17\FaithStorage\lab'){throw 'Use the private FaithStorage staging folder'}
if (Test-Path $bed){throw 'existing test area'}
$null=New-Item -ItemType Directory -Path "$bed\Mods"
foreach($file in Get-ChildItem $root -File){if($file.Extension -in '.dll','.json','.exe','.zip'){ $null=New-Item -ItemType HardLink -Path "$bed\$($file.Name)" -Target $file.FullName }else{ Copy-Item -LiteralPath $file.FullName -Destination "$bed" }}
foreach($d in @('Data','vulkan')){ $null=New-Item -ItemType Junction -Path "$bed\$d" -Target "$root\$d" }
foreach($f in Get-ChildItem "$root\Mods" -Directory){if ($f.Name -in "HSK_Custom_Compatibility","HSK_BillStorage","HSK_FaithBalance"){Copy-Item -LiteralPath $f.FullName -Destination "$bed\Mods" -Recurse;continue};$null=New-Item -ItemType Junction -Path "$bed\Mods\$($f.Name)" -Target $f.FullName}
$null=New-Item -ItemType Directory -Path "$bed\Mods\ZZ_IntegTest\About"
'<ModMetaData><name>Test Only</name><author>Local</author><packageId>local.check.hski</packageId><supportedVersions><li>1.7</li></supportedVersions></ModMetaData>' | Set-Content "$bed\Mods\ZZ_IntegTest\About\About.xml"

