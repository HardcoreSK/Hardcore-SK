param([Parameter(Mandatory)][string]$Candidate)
$ErrorActionPreference='Stop'
# Берём именно итоговые определения кандидата. Для повторного прохода возвращаем
# топливным зарядам ParentName и эмулируем абстрактного родителя CE.
$files=Get-ChildItem "$PSScriptRoot\..\..\HSK_ResearchProgression\Patches\Combat\*.xml"
$ids=[Collections.Generic.HashSet[string]]::new()
foreach($file in $files){
    foreach($match in [regex]::Matches([IO.File]::ReadAllText($file.FullName),'defName="([^"]+)"')){
        [void]$ids.Add($match.Groups[1].Value)
    }
}
$doc=[xml]'<Defs><RecipeDef Name="ChargeAmmoRecipeBase"><researchPrerequisite>ChargedShot</researchPrerequisite></RecipeDef></Defs>'
$reader=[Xml.XmlReader]::Create("$Candidate\MissileGirl\Cache\Unified.xml")
try{
    while($reader.ReadToFollowing('Item')){
        $part=$reader.ReadSubtree()
        try {
            [xml]$item=New-Object Xml.XmlDocument
            $item.Load($part)
            $node=$item.DocumentElement.FirstChild
            $key=$node.SelectSingleNode('defName')
            if(!$key -or !$ids.Contains($key.InnerText)){continue}
            if($key.InnerText -match '^MakeAmmo_80x256mmFuel_'){
                $base='ChargeAmmoRecipeBase'
                $node.SetAttribute('ParentName',$base)
                $single=$node.SelectSingleNode('researchPrerequisite')
                if($single -and $single.InnerText){throw "Двойное условие $($key.InnerText)"}
                if (!$node.SelectSingleNode('researchPrerequisites[li="ChargedShot" and li="Grenade_C1"]')){
                    throw "Неполное условие $($key.InnerText)"
                }
            }
            [void]$doc.DocumentElement.AppendChild($doc.ImportNode($node,$true))
        }finally{$part.Dispose()}
    }
}finally{$reader.Dispose()}
if(Select-String 'ResearchTreeSK :: Recipe .* has both researchPrerequisite' "$Candidate\stdout.log" -Quiet){
    throw 'Дублирующиеся поля исследования в дереве'
}
$tests=0
foreach($file in $files){
    [xml]$patch=Get-Content $file.FullName -Raw
    foreach($op in $patch.Patch.Operation){
        if($op.Class -ne 'PatchOperationConditional' -or $op.xpath -ne $op.match.xpath){throw "Проверить операцию $($op.OuterXml)"}
        $hit=$doc.SelectNodes($op.xpath)
        if($hit.Count){throw "Повторная правка $($op.xpath)"}
        $tests++
    }
}
foreach($project in 'GunPowderTech','Muskets_B2','Bow_C1','HSKV_TankGuns','HSKV_VehicleWeapons','PrecisionRifling','Grenade_launchers_C1','Heavy_turrets_C3','Rockets_C1'){
    $names=@($doc.SelectNodes("Defs/ResearchProjectDef[defName='$project']/prerequisites/li") | ForEach-Object InnerText)
    if(!$names.Count -or ($names | Group-Object | Where-Object Count -gt 1)){throw "Проверить предшественников $project"}
}
"OK: $tests операций, $($doc.DocumentElement.ChildNodes.Count) определений, повторных совпадений нет."
