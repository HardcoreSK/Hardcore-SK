param([ValidateSet('Original','Today','Action','Player','Default')][string]$Lab='Today')
$ErrorActionPreference='Stop'
$root='G:\MyPrograms\HSK-Integration17\Ratkin31'
$test=if ($Lab -eq 'Original') { $root } else { "$root\$Lab" }
if ($Lab -in 'Player','Default') {
    if ((Get-Item "$root\Activation").LinkType) { throw 'Unexpected link' }
    $test = "$root\Activation\$Lab"
}
if(Get-Process RimWorld* -ErrorAction SilentlyContinue | Where-Object Path -eq "$test\lab\RimWorld.exe"){
    throw 'Test instance in use'
}
foreach ($d in @($root,$test,"$test\lab")) {
    if ((Get-Item -LiteralPath $d).LinkType -or (Resolve-Path -LiteralPath $d).Path -ne $d) {
        throw 'Expected an independent installation'
    }
}
New-Item -ItemType Directory -Force "$test\Harness" | Out-Null
if ((Get-Item "$test\Harness").LinkType) { throw 'Unexpected link' }
# Keep a literal absolute path check in each compiled test DLL and launcher.
foreach($file in 'Build.ps1','Run.ps1','Probe.cs','Tests.cs'){
    $dest="$test\Harness\$file"
    if ((Test-Path -LiteralPath $dest) -and (Get-Item -LiteralPath $dest).LinkType) { throw 'Unexpected link' }
    (Get-Content "$PSScriptRoot\$file" -Raw).Replace($root,$test).TrimEnd() | Set-Content -LiteralPath $dest
}
& "$test\Harness\Build.ps1" -GamePath "$test\lab"
