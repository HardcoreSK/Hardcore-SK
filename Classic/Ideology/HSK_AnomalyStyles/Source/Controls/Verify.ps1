# Windows / PowerShell 7. Optional Textures.txt from the reference profile before HSK_AnomalyStyles.
param([Parameter(Mandatory)][string]$AnomalyPath,[string]$ControlPath,[string]$CsvPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$mod=(Resolve-Path "$PSScriptRoot\..\..").ProviderPath
$archive=[IO.Compression.ZipFile]::OpenRead((Join-Path $AnomalyPath 'Assets.zip'))
try {
    $paths=@($archive.Entries |
        Where-Object { $_.FullName -cmatch '^Textures/UI/(Abilities/(?!RevenantInvisibility)|Commands/|Icons/|PsychicRituals/PsychicRitual_)' } |
        ForEach-Object { $_.FullName -creplace '^Textures/','' -creplace '\.(psd|png)\.dds(\.split)?$','' } |
        Sort-Object -CaseSensitive)
} finally { $archive.Dispose() }
if ($paths.Count -ne 52) {throw "Recheck the installed version, $($paths.Count) textures found."}
if ($ControlPath){
    $live = Import-Csv -LiteralPath $ControlPath -Delimiter ([char]9)
    $keep = $live | Where-Object path -CEQ 'UI/Abilities/RevenantInvisibility'
    if ($keep.winner -ne 'skyarkhangel.hsk.dlc'){throw 'Check the existing invisibility icon provider'}
}
$rows = foreach($rel in $paths) {
    $path=Join-Path "$mod\Textures" ($rel+'.png')
    $expected=if ($rel -in 'UI/Icons/SurgicalInspection','UI/Icons/UndergroundEmergence'){64}else{128}
    if ($ControlPath){
        $matches=@($live|Where-Object path -CEQ $rel)
        if ($matches.Count -ne 1 -or $matches[0].winner -ne 'ludeon.rimworld.anomaly' -or
            $matches[0].finalW -ne $expected -or $matches[0].finalH -ne $expected) {throw "Conflicting size or provider for $rel"}
    }
    $pic=[Drawing.Bitmap]::new($path)
    try {
        if ($pic.Width -ne $expected -or $pic.Height -ne $expected) { throw "Unexpected size $rel" }
        $border=0; $area=0
        for($y=0;$y -lt $expected;$y++){
            for($x=0;$x -lt $expected;$x++){
                if($pic.GetPixel($x,$y).A -gt 3){
                    $area++
                    if($x -eq 0 -or $x -eq $expected-1 -or $y -eq 0 -or $y -eq $expected-1){ $border++ }
                }
            }
        }
        if ($border -gt 0 -or $area -lt $expected*$expected*0.08) {throw "Clipped or empty drawing $rel $border $area"}
        [pscustomobject]@{Path=$rel;Size=$expected;OpaqueOrPartial=$area;SHA256=(Get-FileHash -LiteralPath $path).Hash}
    } finally { $pic.Dispose() }
}
if(($rows|Group-Object SHA256).Count -ne 52) {throw 'Duplicate icon'}
if($CsvPath){$rows|Export-Csv -Encoding utf8 -LiteralPath $CsvPath}
"Verified $($rows.Count) distinct textures against Anomaly, including transparent borders, dimensions and coverage."
