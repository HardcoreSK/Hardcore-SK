param(
  [string]$Source="$PSScriptRoot\..\Sources\2923822664",
  [string]$GamePath="$PSScriptRoot\..\lab",
  [string]$Destination="$PSScriptRoot\..\Release\Mods",
  [string]$BridgeSource="$PSScriptRoot\..\..\..\..\HSK_OgreBridge"
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path $Source).Path
$game=(Resolve-Path $GamePath).Path
if((Get-Content "$game\Version.txt" -First 1) -notmatch '^1\.7\.5041'){throw 'Expected RimWorld 1.7.5041'}
$expected=Get-Content "$PSScriptRoot\Workshop.sha256"
if($expected.Count -ne 145 -or (Get-FileHash "$PSScriptRoot\Workshop.sha256").Hash -ne '5b65d8fa6ccb521c39392fcb7b9a010cf67c8a69db65fea7651526bca6987e47'){throw 'Wrong pinned manifest'}
$files=foreach($line in $expected){
  $digest,$path=$line -split '  ',2
  if((Get-FileHash -LiteralPath "$root\$path").Hash -ne $digest){throw "Mismatch $path"}
  $path
}
if(([xml](Get-Content "$root\About\About.xml" -Raw)).ModMetaData.packageId -ne 'zal.simpleogrerace'){throw 'Wrong Workshop mod'}
$dest=[IO.Path]::GetFullPath($Destination)
if($dest.StartsWith($game+'\',[StringComparison]::OrdinalIgnoreCase) -or $dest -eq $game){throw 'Use a separate staging directory'}
foreach($mod in 'Ogre17','HSK_OgreBridge'){if(Test-Path -LiteralPath "$dest\$mod"){throw "Already exists $mod"}}
$dir="$dest\Ogre17"
# Limit this private copy to active Workshop folders. Omit global patches and
# the unneeded pre-baked cache. Preserve original XML, DLL, PNG and names.
foreach($path in $files){
  if($path -notmatch '^(About/|Languages/|Textures/|1\.7/(Assemblies|Defs)/)' -or $path -eq 'About/PublishedFileId.txt'){continue}
  [void][IO.Directory]::CreateDirectory((Split-Path "$dir\$path"))
  Copy-Item -LiteralPath "$root\$path" -Destination "$dir\$path"
}
'<?xml version="1.0" encoding="utf-8"?><loadFolders><v1.7><li>/</li><li>1.7</li></v1.7></loadFolders>'|Set-Content "$dir\LoadFolders.xml" -Encoding utf8NoBOM
$xml=[xml](Get-Content "$dir\About\About.xml" -Raw)
$m=$xml.ModMetaData
$m.supportedVersions.InnerXml='<li>1.7</li>'
$m.loadAfter.InnerXml='<li>erdelf.humanoidalienraces</li><li>skyarkhangel.hsk</li>'
$m.modDependencies.InnerXml+='<li><packageId>erdelf.humanoidalienraces</packageId><displayName>Humanoid Alien Races</displayName><steamWorkshopUrl>https://steamcommunity.com/sharedfiles/filedetails/?id=839005762</steamWorkshopUrl></li>'
$before=$xml.CreateElement('loadBefore')
$before.InnerXml='<li>skyarkhangel.hsk.core</li>'
[void]$m.AppendChild($before)
$xml.Save("$dir\About\About.xml")
$bridge="$dest\HSK_OgreBridge"
[void][IO.Directory]::CreateDirectory($bridge)
foreach($sub in 'About','LoadFolders.xml','Ogre'){
    Copy-Item -LiteralPath "$BridgeSource\$sub" -Destination $bridge -Recurse
}
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($n in 'System.Private.CoreLib','System.Runtime','System.Collections','Assembly-CSharp','UnityStubs','Waylith.UnityCompat','netstandard','mscorlib','Mods/CombatExtended/Assemblies/CombatExtended') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$n.dll")
    }
)
$code=Get-Content -Raw -LiteralPath "$BridgeSource\Source\OgreStone.cs"
$tree=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKOgre',[Microsoft.CodeAnalysis.SyntaxTree[]]@($tree),$refs,$options)
$buffer=[IO.MemoryStream]::new()
try {
    $result=$build.Emit($buffer)
    if(-not $result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
    [void][IO.Directory]::CreateDirectory("$bridge\Ogre\Assemblies")
    [IO.File]::WriteAllBytes("$bridge\Ogre\Assemblies\HSKOgre.dll",$buffer.ToArray())
} finally {$buffer.Dispose()}
$items=Get-ChildItem -LiteralPath $dir,$bridge -Recurse -File | Sort-Object FullName
foreach($item in $items){
  if($item.Extension -eq '.xml'){$null=[xml](Get-Content $item.FullName -Raw)}
  if($item.Name -match 'Probe|\.cs$|\.ps1$|\.py$|\.log$|\.rws$'){throw $item.Name}
}
$items | ForEach-Object { (Get-FileHash $_.FullName).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetRelativePath($dest,$_.FullName).Replace('\','/') } |Set-Content "$dest\..\Ogre.sha256" -Encoding utf8NoBOM
"Verified 145 files, staged $($items.Count) files"
