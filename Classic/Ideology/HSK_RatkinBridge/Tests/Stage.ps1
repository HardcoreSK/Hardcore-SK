# Run only against the named disposable copies of the game.
param(
    [Parameter(Mandatory)][string]$Package,
    [ValidateSet('Original','Today','Action','Player','Default')][string]$Lab = 'Today',
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Tag
)
$ErrorActionPreference = 'Stop'
$root = 'G:\MyPrograms\HSK-Integration17\Ratkin31'
$test = if ($Lab -eq 'Original') { $root } else { "$root\$Lab" }
if ($Lab -in 'Player','Default') {
    if ((Get-Item "$root\Activation").LinkType) { throw 'Unexpected link' }
    $test = "$root\Activation\$Lab"
}
$game = "$test\lab"
$mods = "$game\Mods"
$config = "$game\IdeologyData\Config\ModsConfig.xml"
$path = (Resolve-Path -LiteralPath $Package).Path
if (Get-Process RimWorld* -ErrorAction SilentlyContinue | Where-Object Path -eq "$game\RimWorld.exe") {
    throw 'Test instance in use'
}
foreach ($d in @($root,$test,$game,$mods,"$game\IdeologyData","$game\IdeologyData\Config",$config)) {
    if ((Get-Item -LiteralPath $d).LinkType -or (Resolve-Path -LiteralPath $d).Path -ne $d) {
        throw "Expected an isolated directory or file at $d"
    }
}
foreach ($line in Get-Content -LiteralPath "$path\SHA256SUMS") {
    $sha,$rel = $line -split '  ',2
    if ((Get-FileHash -LiteralPath "$path\$rel").Hash -ne $sha) { throw "Invalid package file $rel" }
}
$wanted = ([xml](Get-Content -LiteralPath "$path\ModsConfig.lab.xml" -Raw)).ModsConfigData.activeMods.li
$active = ([xml](Get-Content -LiteralPath $config -Raw)).ModsConfigData.activeMods.li
function Get-BaseProfile([string[]]$Ids) {
    return ($Ids | Where-Object { $_ -notin 'solaris.ratkinracemod','hsk.local.ratkinbridge' }) -join '|'
}
if ((Get-BaseProfile $wanted) -ne (Get-BaseProfile $active)) { throw 'Profile mismatch' }
$backup = "$test\previous_$Tag"
if ((Test-Path -LiteralPath $backup) -or (Test-Path -LiteralPath "$test\$Tag")) { throw 'Test tag already used' }
New-Item -ItemType Directory -Path $backup | Out-Null
Copy-Item -LiteralPath $config -Destination $backup
foreach ($mod in 'Ratkin17','HSK_RatkinBridge') {
    $dest = "$mods\$mod"
    if (Test-Path -LiteralPath $dest) {
        if ((Resolve-Path -LiteralPath $dest).Path -ne $dest -or (Get-Item -LiteralPath $dest).LinkType) {
            throw "Unexpected directory at $dest"
        }
        Move-Item -LiteralPath $dest -Destination "$backup\$mod"
    }
    Copy-Item -LiteralPath "$path\$mod" -Destination $dest -Recurse
}
Copy-Item -LiteralPath "$path\ModsConfig.lab.xml" -Destination $config -Force
foreach ($line in Get-Content -LiteralPath "$path\SHA256SUMS") {
    $sha,$rel = $line -split '  ',2
    $file = if ($rel -eq 'ModsConfig.lab.xml') { $config } else { "$mods\$rel" }
    if ((Get-FileHash -LiteralPath $file).Hash -ne $sha) { throw "Copy failed at $file" }
}
Get-FileHash "$path\SHA256SUMS" | Select-Object -ExpandProperty Hash | Set-Content "$backup\installed.sha256"
