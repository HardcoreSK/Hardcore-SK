# Checks a generated set against the installed DLC without unpacking art or sound.
param([Parameter(Mandatory)][string]$BiotechPath,[string]$CsvPath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$mod=(Resolve-Path "$PSScriptRoot\..\..").ProviderPath
$archive=[IO.Compression.ZipFile]::OpenRead((Join-Path $BiotechPath 'Assets.zip'))
try {
    $paths=@($archive.Entries |
        Where-Object { $_.FullName -cmatch '^Textures/UI/(Abilities/|Gizmos/|Designators/Adopt|Icons/(Rituals/|WorkMode/|(?!PawnXenotype)[^/]+\..*$))' } |
        ForEach-Object { $_.FullName -creplace '\.(psd|png)\.dds(\.split)?$','.png' } |
        Sort-Object -CaseSensitive)
} finally { $archive.Dispose() }
# Runtime alias of ReleaseMinimechs in 1.7.5041.
$paths += "Textures/UI/Gizmos/ReleaseWarUrchins.png"
if ($paths.Count -ne 44) { throw "Recheck the installed version, $($paths.Count) textures found." }
$rows=foreach($rel in $paths) {
    $path=Join-Path $mod $rel
    $expected=if ($rel -like '*/Gizmos/ViewGenes*' -or $rel -like '*/Icons/WorkMode/*' -or $rel -like '*/Icons/MechRechargeSettings*'){64} else {128}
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
if(($rows|Group-Object SHA256).Count -ne 44) {throw 'Duplicate icon'}
if($CsvPath){$rows|Export-Csv -Encoding utf8 -LiteralPath $CsvPath}
"Verified $($rows.Count) distinct textures against Biotech, including transparent borders, dimensions and coverage."


