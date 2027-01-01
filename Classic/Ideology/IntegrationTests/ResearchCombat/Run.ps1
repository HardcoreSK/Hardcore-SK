param(
    [Parameter(Mandatory)][string]$Stand,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Tag,
    [ValidateSet('control','on','off','reload')][string]$Mode='on',
    [string]$Save
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Stand).Path
$game="$root\Game"
$profile="$root\$Tag"
if (!(Test-Path "$root\ROOT.txt") -or (Get-Content "$root\ROOT.txt" -First 1).Replace('/','\') -ne "$root\Repo" -or
    !(Test-Path "$game\RimWorld.exe") -or (Test-Path $profile) -or
    (@($root,$game,"$game\Mods","$root\Config") | Get-Item | Where-Object LinkType)) {throw 'Нужен отдельный стенд и новое имя'}
if (Get-Process RimWorld -ErrorAction SilentlyContinue | Where-Object Path -eq "$game\RimWorld.exe"){throw 'Стенд занят'}
$mod="$game\Mods\CombatCheck"
$progression="$game\Mods\HSK_ResearchProgression"
foreach($p in "$mod\About","$mod\Assemblies","$profile\Saves"){
    [void][IO.Directory]::CreateDirectory($p)
}
function Write-TestMetadata($dir,$id){
    [void][IO.Directory]::CreateDirectory("$dir\About")
    [IO.File]::WriteAllText("$dir\About\About.xml","<ModMetaData><name>$id</name><author>Lab</author><packageId>$id</packageId><supportedVersions><li>1.7</li></supportedVersions><description>Изолированное испытание.</description></ModMetaData>")
}
Write-TestMetadata $mod 'local.lab.combatcheck'
Copy-Item -Recurse -LiteralPath "$root\Config" -Destination "$profile\Config"
$cfg="$profile\Config\ModsConfig.xml"
[xml]$doc=Get-Content $cfg -Raw
$mods=$doc.SelectSingleNode('//activeMods')
function Add-TestMod($id,$before){
    $node=$doc.CreateElement('li')
    $node.InnerText=$id
    [void]$mods.InsertBefore($node,$before)
}
if ($Mode -ne 'control'){
    if (!(Test-Path "$progression\About\About.xml")) {Write-TestMetadata $progression 'hsk.local.researchprogression'}
    [void][IO.Directory]::CreateDirectory("$progression\Patches\Combat")
    Copy-Item "$PSScriptRoot\..\..\HSK_ResearchProgression\Patches\Combat\*.xml" -Destination "$progression\Patches\Combat" -Force
    if (!$mods.SelectSingleNode("li[.='hsk.local.researchprogression']")) {
        Add-TestMod 'hsk.local.researchprogression' $mods.SelectSingleNode("li[.='hsk.logistics']")
    }
}
Add-TestMod 'local.lab.combatcheck' $null
$doc.Save($cfg)
if($Mode -eq 'reload'){Copy-Item -LiteralPath $Save -Destination "$profile\Saves\Combat.rws"}
if($Mode -eq 'off'){
    $ce="$profile\Config\Mod_CombatExtended_Controller.xml"
    [xml]$doc=Get-Content $ce -Raw
    $key='enableAmmoSystem'
    $set=$doc.SelectSingleNode('//ModSettings')
    if(!$set.SelectSingleNode($key)){[void]$set.AppendChild($doc.CreateElement($key))}
    $set.SelectSingleNode($key).InnerText='False'
    $doc.Save($ce)
}
$prefs="$profile\Config\Prefs.xml"
[xml]$doc=Get-Content $prefs -Raw
foreach($item in @{fullscreen='False';screenWidth='1024';screenHeight='768';runInBackground='True';volumeMaster='0';volumeGame='0';volumeMusic='0';volumeAmbient='0';volumeUI='0';pauseOnError='False'}.GetEnumerator()){
    $node=$doc.SelectSingleNode("//$($item.Key)")
    if($node){$node.InnerText=$item.Value}
}
$doc.Save($prefs)
[IO.File]::WriteAllText("$profile\Combat.flag",$Mode)
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($dll in 'System.Private.CoreLib','System.Runtime','System.Linq','System.Collections','System.IO.FileSystem','System.Memory','System.Runtime.Extensions','System.ObjectModel','System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','netstandard','mscorlib','Waylith','Waylith.UnityCompat','Assembly-CSharp','UnityStubs','Mods\CombatExtended\Assemblies\CombatExtended','Mods\Harmony\Assemblies\0Harmony','Mods\Vehicle-Framework\1.7\Assemblies\Vehicles','Mods\Vehicle-Framework\1.7\Assemblies\SmashTools','Mods\Vehicle-Framework\1.7\Assemblies\CoreLib'){
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game\$dll.dll")
    }
)
$code=[Microsoft.CodeAnalysis.SyntaxTree[]]@(foreach($file in Get-ChildItem "$PSScriptRoot\*.cs"){
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName),$null,$file.Name)
})
$opt=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
$lib=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('CombatCheck',$code,$refs,$opt)
$buf=[IO.MemoryStream]::new()
try{
    $result=$lib.Emit($buf)
    if(!$result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
    [IO.File]::WriteAllBytes("$mod\Assemblies\CombatCheck.dll",$buf.ToArray())
}finally{$buf.Dispose()}
$env:DOTNET_STARTUP_HOOKS="$game\Mods\HSK_FieldKit\HSKVersionDispatch.dll"
$env:TEMP=$env:TMP=[IO.Directory]::CreateDirectory("$profile\Temp").FullName
$env:LOCALAPPDATA=[IO.Directory]::CreateDirectory("$profile\LocalAppData").FullName
$env:APPDATA=[IO.Directory]::CreateDirectory("$profile\AppData").FullName
$env:SteamAppId=$env:SteamGameId=$null
$argsList=@("-savedatafolder=$profile","-logfile=$profile\game.log",'-NoCrashDialog','-nosound','-nosteam')
if($Mode -ne 'reload'){$argsList+='-quicktest'}
$lockPath=[IO.Path]::Combine((Split-Path $root -Parent),'Game1.lock')
$lock=$null
while(!$lock){
    try{$lock=[IO.File]::Open($lockPath,'OpenOrCreate','ReadWrite','None')}
    catch [IO.IOException]{Start-Sleep -Seconds 1}
}
try{
    $proc=Start-Process -FilePath "$game\RimWorld.exe" -WorkingDirectory $game -WindowStyle Hidden -ArgumentList $argsList -RedirectStandardOutput "$profile\stdout.log" -RedirectStandardError "$profile\stderr.log" -PassThru
    try{
        $proc.Id | Set-Content "$profile\pid.txt"
        $proc.PriorityClass='BelowNormal'
        $end=(Get-Date).AddSeconds(600)
        while(!$proc.HasExited -and (Get-Date) -lt $end){
            if((Test-Path "$profile\proof.txt") -and (Select-String '^DONE' "$profile\proof.txt" -Quiet)){Start-Sleep -Seconds 2; break}
            Start-Sleep -Seconds 1
        }
    }finally{
        if(!$proc.HasExited -and $proc.Path -eq "$game\RimWorld.exe"){
            [void]$proc.CloseMainWindow()
            if(!$proc.WaitForExit(5000)){$proc.Kill()}
        }
        $proc.WaitForExit()
    }
}finally{$lock.Dispose()}
Get-Content "$profile\proof.txt" -Tail 8
$complete=if($Mode -eq 'on'){'reload'}else{$Mode}
if(!(Select-String "^DONE $complete$" "$profile\proof.txt" -Quiet) -or
   (Select-String '^FAIL' "$profile\proof.txt" -Quiet) -or
   (Select-String '^\d+:\d+:\d+\s+(ERROR|EXCEPTION|FATAL)' "$profile\stdout.log" -Quiet)){
    throw "Проверка не пройдена. $profile"
}
