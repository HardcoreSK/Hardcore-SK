param([Parameter(Mandatory)][string]$CoreRussianPath)
$ErrorActionPreference='Stop'
# Apply only to the 1.7 profile that no longer includes the cloak. Preserve other custom strings.
foreach ($rel in 'RecipeDef\Recipes_Apparel_SK.xml','ResearchProjectDef\Research_Apparel.xml','ThingDef\Apparel_SK.xml') {
    $file=Join-Path $CoreRussianPath $rel
    if ((Get-Item -LiteralPath $file).LinkType) {throw "Unexpected link $file"}
    $before=[IO.File]::ReadAllText($file)
    $text=[regex]::Replace($before,'(?m)^[ \t]*<(?:Make_)?Armor_SkynetCloak\.(?:label|description|jobString)>[^\n]*\n?', '')
    $text=$text.Replace('«плащ скайнета», ','')
    [void]([xml]$text)
    if($text -ne $before) {
        $prefix=[IO.File]::ReadAllBytes($file)
        $bom=$prefix[0] -eq 239 -and $prefix[1] -eq 187 -and $prefix[2] -eq 191
        [IO.File]::WriteAllText($file,$text,[Text.UTF8Encoding]::new($bom))
    }
}
