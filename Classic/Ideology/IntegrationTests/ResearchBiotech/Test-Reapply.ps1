param([Parameter(Mandatory)][string]$Snapshot)
$ErrorActionPreference = 'Stop'
# В кэше после XML-патчей ещё видны условия до разрешения наследования.
$merged = [System.Xml.XmlDocument]::new()
$merged.XmlResolver = $null
$merged.Load((Resolve-Path -LiteralPath "$Snapshot\MissileGirl\Cache\Unified_Original.xml").Path)
if (!$merged.SelectSingleNode('Defs/ResearchProjectDef[defName="Prosthesis_making_E5"]/prerequisites/li[.="Prosthesis_making_E1"]')) {
    throw 'Нет изменений Biotech в переданном снимке.'
}
$folder = "$PSScriptRoot\..\..\HSK_ResearchProgression\Patches\Biotech"
$files = @(Get-ChildItem -LiteralPath $folder -Filter '*.xml' -File)
if ($files.Count -ne 4) { throw 'Проверить перечень файлов Biotech.' }
$count = 0
foreach ($file in $files) {
    $patch = [xml][IO.File]::ReadAllText($file.FullName)
    foreach ($op in $patch.SelectNodes('/Patch/Operation')) {
        if ($op.Class -ne 'PatchOperationConditional' -or $op.nomatch -or !$op.match -or !$op.xpath) {
            throw "Новый тип операции в $($file.Name)"
        }
        if ($merged.SelectSingleNode($op.xpath)) {
            throw "При повторном применении сработает $($file.Name) $($op.xpath)"
        }
        $count++
    }
}
if ($count -eq 0) { throw 'Пустой набор условий.' }
Write-Output "Проверено условий $count, при повторном применении нет совпадений."
