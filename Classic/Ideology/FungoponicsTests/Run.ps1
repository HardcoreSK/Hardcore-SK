param(
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Tag,
    [int]$Timeout=600)
$ErrorActionPreference='Stop'
$w='G:\MyPrograms\HSK-Integration17\RackLab'
$live='G:\Games\HSK'
$game="$w\lab"
$check="$w\$tag"
if(Test-Path $check){throw 'existing test'}
if ($Tag -like 'Base*' -and ($Tag -ne 'Base4' -or
    (Test-Path "$game\Mods\HSK_Fungoponics\Defs\HSK_Fungoponics.xml"))) {throw 'Use Base4 on a fresh isolated copy'}
if ((Get-Process -Name RimWorld* -ErrorAction SilentlyContinue | Where-Object Path -eq "$game\RimWorld.exe")){throw 'Test already running'}
if ($game -ne 'G:\MyPrograms\HSK-Integration17\RackLab\lab' -or
    !(Test-Path "$game\Mods\ZZ_IntegTest\About\About.xml") -or
    (Get-Item -LiteralPath $game).LinkType) {throw 'Expected isolated test installation'}
$dest="$game\Mods\HSK_Fungoponics"
if ((Get-Item "$game\Mods").LinkType -or (Get-Item $dest).LinkType -or
    (Get-ChildItem -LiteralPath $dest -Recurse -Attributes ReparsePoint)) {throw 'Expected isolated mod copy'}
if ($Tag -notlike 'Base*') {
    foreach ($rel in Get-Content "$PSScriptRoot\Files.txt") {
        if ($rel -notmatch '^[a-zA-Z0-9_/]+\.(cs|dll|xml|png|ps1)$') {throw 'Bad relative path'}
        $null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent "$dest\$rel")
        Copy-Item -LiteralPath "$PSScriptRoot\..\HSK_Fungoponics\$rel" -Destination "$dest\$rel" -Force
    }
}
& "$PSScriptRoot\Build.ps1" -GamePath $game
$null=New-Item -ItemType Directory -Path "$check\Saves"
Copy-Item -LiteralPath "$live\IdeologyData\Config","$live\IdeologyData\CharacterEditor" -Destination $check -Recurse
if ((Test-Path "G:\MyPrograms\HSK-Integration17\Raid540\build2\TextureCache") -and (Test-Path "G:\MyPrograms\HSK-Integration17\Raid540\build2\MissileGirl") -and (Test-Path "G:\MyPrograms\HSK-Integration17\Raid540\build2\ShaderCache")){Copy-Item -LiteralPath "G:\MyPrograms\HSK-Integration17\Raid540\build2\TextureCache","G:\MyPrograms\HSK-Integration17\Raid540\build2\MissileGirl","G:\MyPrograms\HSK-Integration17\Raid540\build2\ShaderCache" -Destination $check -Recurse}
$save=if($Tag -like "Base*"){"$w\colony.rws"}else{"$w\Base4\Saves\After.rws"}
Copy-Item -LiteralPath $save -Destination "$check\Saves\Benchmark.rws"
$Tag | Set-Content "$check\probe.txt"
$pref="$check\Config\Prefs.xml"
$xml=[xml](Get-Content $pref -Raw)
foreach($set in @{volumeMaster='0';pauseOnError='False';fullscreen='False';runInBackground='True';screenWidth='1024';screenHeight='768';devMode='True'}.GetEnumerator()){
 $node=$xml.SelectSingleNode("/PrefsData/$($set.Key)"); if($node){$node.InnerText=$set.Value}
}
$xml.Save($pref)
$p="$check\Config\ModsConfig.xml"
[IO.File]::WriteAllText($p,(Get-Content $p -Raw).Replace('</activeMods>','<li>local.check.hski</li></activeMods>'))
$a=@("-savedatafolder=$check","-logfile=$check\Startup.log",'-NoCrashDialog')

try {
 $proc=Start-Process -FilePath "$game\RimWorld.exe" -WorkingDirectory $game -WindowStyle Hidden -ArgumentList $a -RedirectStandardOutput "$check\Run.txt" -RedirectStandardError "$check\Err.txt" -PassThru
 $proc.PriorityClass='BelowNormal'
 $proc.Id | Set-Content "$check\id.txt"
 $end=(Get-Date).AddSeconds($timeout)
 while (!$proc.HasExited -and (Get-Date) -lt $end){
  if((Test-Path "$check\proof.txt") -and (Select-String -Path "$check\proof.txt" -Pattern '^DONE' -Quiet)){Start-Sleep -Seconds 2; break}
  if(Test-Path "$check\stop"){break}
  Start-Sleep -Seconds 2
 }
}finally{
 if($proc -and !$proc.HasExited -and $proc.Path -eq "$game\RimWorld.exe"){
  $null=$proc.CloseMainWindow()
  if(!$proc.WaitForExit(5000)){$proc.Kill();$proc.WaitForExit()}
 }
}
if (!(Test-Path "$check\proof.txt") -or !(Select-String "$check\proof.txt" -Pattern '^DONE' -Quiet) -or (Select-String "$check\proof.txt" -Pattern '^FAIL' -Quiet)){throw "Test failed or timed out. Check $check"}
if(Test-Path "$check\proof.txt"){Get-Content "$check\proof.txt" | Where-Object {$_ -match '^(OK|FAIL|DONE|boot|SERIES|LOG)'} |ForEach-Object {$_.Substring(0,[Math]::Min(148,$_.Length))}}
Get-Content "$check\Run.txt" | Select-String -CaseSensitive -Pattern '^\d\d:\d\d:\d\d\s+(ERROR|FATAL|EXCEPTION)\b' | Measure-Object | Select-Object Count

