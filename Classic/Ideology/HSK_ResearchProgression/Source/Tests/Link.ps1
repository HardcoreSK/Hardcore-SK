#Requires -Version 7.0
param([Parameter(Mandatory)][string]$GamePath)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
foreach ($lib in 'Waylith','UnityStubs','Waylith.UnityCompat','Mods/Harmony/Assemblies/0Harmony','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$GamePath/$lib.dll")
}
[void][Reflection.Assembly]::LoadFrom("$root/Assemblies/HSKResearchProgression.dll")
$rule = [HSK.ResearchProgression.Link]::new()
$rule.type='ResearchProjectDef'
$rule.package='test.optional'
$rule.reason='Проверка точечной замены'
$rule.target='T'
$rule.field='prerequisites'
$rule.expected='A B'
$rule.remove='B'
$rule.add='C'
$before='<Defs><ResearchProjectDef><defName>T</defName><prerequisites><li>A</li><li>B</li><li IfModActive="other">Extra</li></prerequisites></ResearchProjectDef><ResearchProjectDef><defName>C</defName></ResearchProjectDef></Defs>'
function Assert-LinkState([string]$inputXml, [bool]$active, [bool]$success, [string]$expectedXml) {
    $xml=[xml]$inputXml
    $message=''
    $ok=$rule.ApplyTo($xml, [Func[string,bool]]{param($id) $active -and $id -eq 'test.optional'}, [ref]$message)
    if ($ok -ne $success -or $xml.OuterXml -cne ([xml]$expectedXml).OuterXml -or (!$ok -and !$message)) {
        throw "$ok $message $($xml.OuterXml)"
    }
}
$after=$before.Replace('<li>B</li>','<li>C</li>')
Assert-LinkState $before $true $true $after
Assert-LinkState $after $true $true $after
$conditional=$after.Replace('<li>C</li>','<li IfModActive="another">C</li>')
Assert-LinkState $conditional $true $false $conditional
Assert-LinkState '<Defs />' $false $true '<Defs />'
foreach($bad in $before.Replace('>B<','>Z<'),$before.Replace('>A<','>X<'),$before.Replace('>C<','>Y<'),$before.Replace('<li>B</li>','<li>B</li><li>C</li>')) {
    Assert-LinkState $bad $true $false $bad
}
$rule = [HSK.ResearchProgression.Link]::new()
$rule.type='ResearchProjectDef'
$rule.package='test.optional'
$rule.reason='Проверка добавления'
$rule.target='T'
$rule.field='prerequisites'
$rule.expected='A B'
$rule.add='C'
$after=$before.Replace('</prerequisites>','<li>C</li></prerequisites>')
Assert-LinkState $before $true $true $after
Assert-LinkState $after $true $true $after
'OK 10 проверок адресного правила'
