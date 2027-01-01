param([Parameter(Mandatory)][string]$Unified,[string]$PatchDir="$PSScriptRoot/../../HSK_ResearchProgression/Patches/Integration")
$ErrorActionPreference='Stop'
# Воспроизведение используемых операций с XPath .NET на слепке определений.
function Invoke-ResearchOperation([xml]$doc,[Xml.XmlElement]$node,[string[]]$disabled) {
    $class=$node.GetAttribute('Class')
    $xpath=[string]$node.xpath
    if($xpath){$targets=@($doc.SelectNodes($xpath))}
    switch($class){
        'PatchOperationSequence' {foreach($item in $node.operations.li){ Invoke-ResearchOperation $doc $item $disabled }}
        'PatchOperationFindMod' {if($node.mods.li -notin $disabled){ Invoke-ResearchOperation $doc $node.match $disabled }}
        'PatchOperationConditional' {
            if($targets.Count){ Invoke-ResearchOperation $doc $node.match $disabled }
            else{ Invoke-ResearchOperation $doc $node.nomatch $disabled }
        }
        'PatchOperationTest' {if(!$targets.Count){throw "Нет ожидаемого определения $xpath"}}
        'PatchOperationReplace' {
            if(!$targets.Count){throw $xpath}
            foreach($item in $targets){$null=$item.ParentNode.ReplaceChild($doc.ImportNode($node.value.FirstChild,$true),$item)}
        }
        'PatchOperationRemove' {
            if(!$targets.Count){throw $xpath}
            foreach($item in $targets){$null=$item.ParentNode.RemoveChild($item)}
        }
        'PatchOperationAdd' {
            if(!$targets.Count){throw $xpath}
            foreach($item in $targets){foreach($child in $node.value.ChildNodes){$null=$item.AppendChild($doc.ImportNode($child,$true))}}
        }
        default{throw $class}
    }
}
$doc=[xml]'<Defs/>'
$inputXml=[xml]::new()
$inputXml.Load((Resolve-Path $Unified).Path)
foreach($def in $inputXml.SelectNodes('/DefXmlStorage/Item/ResearchProjectDef | /Defs/ResearchProjectDef | //ThingDef[defName="SimpleResearchBench" or defName="HiTechResearchBench" or defName="SolarWeb-Stratum-SolarSkylight_Buildable"]')){
    $null=$doc.DocumentElement.AppendChild($doc.ImportNode($def,$true))
}
$files=Get-ChildItem -LiteralPath $PatchDir -File -Filter '*.xml'
function Invoke-ResearchChecks([xml]$defs,[string[]]$disabled){
    foreach($file in $files){
        $patch=[xml](Get-Content $file.FullName -Raw)
        foreach($op in $patch.Patch.Operation){Invoke-ResearchOperation $defs $op $disabled}
    }
}
$copy=$doc.Clone()
$copy.SelectSingleNode('Defs/ResearchProjectDef[defName="Artillery_C2"]/techLevel').InnerText='Ultra'
try{Invoke-ResearchChecks $copy @();throw 'Не обнаружена неизвестная эпоха'}catch{if($_.Exception.Message -notlike 'Нет ожидаемого определения *'){throw}}
$copy=$doc.Clone()
$disabled='Vanilla Vehicles Expanded','HSK Vehicles Bridge','Ancient Urban Ruins (HSK Patched)','More Injuries (Continued) — ХСК','Stratum'
Invoke-ResearchChecks $copy $disabled
foreach($id in 'Neurosurgery','AdvancedThoracicSurgery','AM_RecyclingAssembly','HSKV_Aviation2','VVE_BasicVehicles'){
    $path="Defs/ResearchProjectDef[defName='$id']"
    if($copy.SelectSingleNode($path).OuterXml -ne $doc.SelectSingleNode($path).OuterXml){throw $id}
}
$copy=$doc.Clone()
$anchor=$copy.SelectSingleNode('Defs/ResearchProjectDef[defName="HSKV_Trucks"]')
$extra=$copy.CreateElement('modExtensions')
$extra.InnerXml='<li Class="ThirdParty.ModExtension" />'
$null=$anchor.AppendChild($extra)
Invoke-ResearchChecks $copy @()
if(!$anchor.SelectSingleNode('modExtensions/li[@Class="ThirdParty.ModExtension"]')){throw 'Удалено стороннее расширение'}
$once=$copy.OuterXml
Invoke-ResearchChecks $copy @()
if($once -cne $copy.OuterXml){throw 'Повторное применение меняет результат'}
foreach($id in 'SniperTurret','Heavy_turrets_C2','Artillery_C2','Rockets_C2','Neurosurgery','AdvancedThoracicSurgery'){
    if($copy.SelectSingleNode("Defs/ResearchProjectDef[defName='$id']").techLevel -ne 'Spacer'){throw $id}
}
foreach($id in 'AM_RecyclingAssembly','VVE_BasicVehicles','VVE_ComplexVehicles','VVE_AerialVehicles','VVE_CombatVehicles','HSKV_Ships','HSKV_Trucks','HSKV_VehicleArmor','HSKV_VehicleWeapons','HSKV_ArmoredVehicles2','HSKV_CompositeArmor','HSKV_TankGuns'){
    $def=$copy.SelectSingleNode("Defs/ResearchProjectDef[defName='$id']")
    $alts=$def.SelectNodes('modExtensions/li[@Class="SK.AdvancedResearchExtension"]/requiredResearchBuildings/li')
    if(($alts.InnerText -join ',') -ne 'SimpleResearchBench,HiTechResearchBench' -or $def.requiredResearchBuilding -ne 'SimpleResearchBench'){throw $id}
}
if($copy.SelectSingleNode('Defs/ResearchProjectDef[defName="HSKV_Aviation2"]').requiredResearchBuilding -ne 'HiTechResearchBench'){throw 'Авиация'}
if(!$copy.SelectSingleNode('Defs/ThingDef[defName="SolarWeb-Stratum-SolarSkylight_Buildable"]/researchPrerequisites[li="SolarPanels" and li="Oil_Industry_C6" and not(li="AdvancedFabrication")]')){throw 'Световой люк'}
if($copy.SelectSingleNode('Defs/ResearchProjectDef[defName="IEDs"]/hideWhen/trapsDisabled')){throw 'Фортификация'}
"Совместимость, повтор, неизвестная эпоха, отключение, 6 эпох, 13 столов и фортификация проверены."
