# Checks a generated set against the installed DLC without unpacking art or sound.
param([Parameter(Mandatory)][string]$RoyaltyPath,[string]$CsvPath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$mod=(Resolve-Path "$PSScriptRoot\..\..").ProviderPath
$archive=[IO.Compression.ZipFile]::OpenRead((Join-Path $RoyaltyPath 'Assets.zip'))
try {
    $paths=@($archive.Entries |
        Where-Object { $_.FullName -cmatch '^Textures/(UI/|Things/Mote/SpeechSymbols/)' } |
        ForEach-Object { $_.FullName -creplace '\.(psd|png)\.dds(\.split)?$','.png' } |
        Sort-Object -CaseSensitive)
} finally { $archive.Dispose() }
if ($paths.Count -ne 40) { throw "Recheck the installed version, $($paths.Count) textures found." }
$rows=foreach($rel in $paths) {
    $path=Join-Path $mod $rel
    $expected=if ($rel -like '*/SpeechSymbols/*'){64} elseif ($rel -like '*/EntropyLimit/*'){32} else {128}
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
if(($rows|Group-Object SHA256).Count -ne 40) {throw 'Duplicate icon'}
if($CsvPath){$rows|Export-Csv -Encoding utf8 -LiteralPath $CsvPath}
"Verified $($rows.Count) distinct textures against Royalty, including transparent borders, dimensions and coverage."
