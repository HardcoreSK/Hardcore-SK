param([Parameter(Mandatory)][string]$ControlXml)
$ErrorActionPreference = 'Stop'
$folder = [IO.Path]::GetFullPath("$PSScriptRoot\..\..\HSK_ResearchProgression\Patches\Industry")
$ops = foreach ($file in Get-ChildItem -LiteralPath $folder -Filter '*.xml' | Sort-Object Name) {
    ([xml][IO.File]::ReadAllText($file.FullName)).Patch.Operation
}

# Этот тест проверяет XPath и повторяемость на маленькой выборке из контрольного кэша.
# Загрузку модов и наследование проверяет отдельный игровой тест.
$names = [Collections.Generic.HashSet[string]]::new()
foreach ($op in $ops) {
    foreach ($match in [regex]::Matches($op.OuterXml, 'defName="([^"]+)"')) { $null=$names.Add($match.Groups[1].Value) }
}
[xml]$doc = '<Defs/>'
$reader = [Xml.XmlReader]::Create($ControlXml)
try {
    while ($reader.ReadToFollowing('Item')) {
        $item = $reader.ReadSubtree()
        try {
            if (!$item.Read() -or !$item.Read()) { continue }
            $null = $item.MoveToContent()
            if ($item.Name -notin 'RecipeDef','ResearchProjectDef','ThingDef') { continue }
            $def = $doc.ReadNode($item)
            if ($names.Contains([string]$def.defName)) { $null = $doc.DocumentElement.AppendChild($def) }
        } finally { $item.Dispose() }
    }
} finally { $reader.Dispose() }
$process = $doc.CreateElement('RecipeDef')
$process.SetAttribute('Name','HSK_MycProcess')
$process.InnerXml='<researchPrerequisite>Fungiponics_B1</researchPrerequisite>'
$null=$doc.DocumentElement.AppendChild($process)
$prepare = $doc.CreateElement('RecipeDef')
$prepare.SetAttribute('Name','HSK_MycPrepare')
$prepare.SetAttribute('ParentName','HSK_MycProcess')
$prepare.InnerXml='<recipeUsers><li>CompostBarrel</li></recipeUsers>'
$null=$doc.DocumentElement.AppendChild($prepare)

function Invoke-IndustryOperation([Xml.XmlElement]$Operation) {
    if (!$Operation) { return }
    switch ($Operation.Class) {
        'PatchOperationFindMod' { Invoke-IndustryOperation $Operation.match }
        'PatchOperationSequence' { foreach ($child in $Operation.operations.li) { Invoke-IndustryOperation $child } }
        'PatchOperationConditional' {
            if ($doc.SelectSingleNode($Operation.xpath)) { Invoke-IndustryOperation $Operation.match }
            else { Invoke-IndustryOperation $Operation.nomatch }
        }
        { $_ -in 'PatchOperationAdd','PatchOperationReplace' } {
            $nodes = @($doc.SelectNodes($Operation.xpath))
            if (!$nodes.Count) { throw $Operation.xpath }
            foreach ($target in $nodes) {
                $part = $doc.ImportNode($Operation.value.FirstChild,$true)
                if ($Operation.Class -eq 'PatchOperationAdd') { $null = $target.AppendChild($part) }
                else { $null = $target.ParentNode.ReplaceChild($part,$target) }
            }
        }
        default { throw $Operation.Class }
    }
}

$foreign = $doc.CreateElement('li')
$foreign.InnerText='OtherProject'
$null=$doc.SelectSingleNode('Defs/ThingDef[defName="ElectricSmithy"]/researchPrerequisites').AppendChild($foreign)
$earmuff = $doc.SelectSingleNode('Defs/ThingDef[defName="Apparel_Earmuff"]/recipeMaker')
$earmuff.InnerXml = $earmuff.InnerXml.Replace('<researchPrerequisite>Apparel_B1</researchPrerequisite>',
    '<researchPrerequisites><li>Apparel_B1</li><li>OtherProject</li></researchPrerequisites>')
foreach ($op in $ops) { Invoke-IndustryOperation $op }
$after = $doc.OuterXml
foreach ($op in $ops) { Invoke-IndustryOperation $op }
if ($doc.OuterXml -cne $after) { throw 'Повторное применение изменяет XML' }
foreach ($condition in @(
    'Defs/ThingDef[defName="ElectricSmithy"]/researchPrerequisites[li="OtherProject" and li="Metals_C1" and li="MicroelectronicsBasics"]',
    'Defs/ThingDef[defName="Apparel_Earmuff"]/recipeMaker/researchPrerequisites[li="OtherProject" and li="Fabrication"]',
    'Defs/RecipeDef[@Name="HSK_MycProcess"]/researchPrerequisites[li="Fungiponics_B1" and not(li="SewageSludgeComposting")]'
    'Defs/RecipeDef[@Name="HSK_MycPrepare"]/researchPrerequisites[li="SewageSludgeComposting"]'
    'Defs/ThingDef[defName="CE_Apparel_ExoFrame"]/recipeMaker[not(researchPrerequisite)]/researchPrerequisites[li="MicroelectronicsBasics" and li="Apparel_D1"]'
    'Defs/RecipeDef[defName="MakeCheeseGrilledBulk" and not(researchPrerequisite)]/researchPrerequisites[li="PackagedSurvivalMeal" and li="Bakery_B1"]',
    'Defs/ResearchProjectDef[defName="Electricity"]/prerequisites[li="SteamEngineTech"]'
)) {
    if (!$doc.SelectSingleNode($condition)) { throw $condition }
}
"OK $($ops.Count) операций, два прохода, сохранены сторонние условия"
