param(
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Tag,
    [ValidateSet('natural','controlled','menu','seedroute','roundtrip','logistics','daily')][string]$Mode='natural',
    [int]$Timeout=650,
    [switch]$Latest,
    [switch]$Installed,
    [switch]$WithDays,
    [switch]$CheckPrevious
)
$ErrorActionPreference='Stop'
$w='G:\MyPrograms\HSK-Integration17\LogisticsLab'
$live='G:\Games\HSK'
$game="$w\lab"
$check="$w\$tag"
if ((Get-Process -Name RimWorld* -ErrorAction SilentlyContinue | Where-Object Path -eq "$game\RimWorld.exe")){throw 'Test already running'}
if ($game -ne 'G:\MyPrograms\HSK-Integration17\LogisticsLab\lab' -or
    !(Test-Path "$game\Mods\ZZ_IntegTest\About\About.xml") -or
    (Get-Item -LiteralPath $game).LinkType) {throw 'Expected isolated test installation'}
$prototypes=$true
if($prototypes){
 foreach($source in 'HSK_Logistics'){
  $dir=Split-Path $source -Leaf
  $target="$game\Mods\$dir"
  if((Get-Item "$game\Mods").LinkType -or ((Test-Path $target) -and (Get-Item $target).LinkType)){throw 'Invalid target'}
  $null=New-Item -ItemType Directory -Force -Path $target
  if(Get-ChildItem -LiteralPath $target -Recurse -Attributes ReparsePoint){throw 'Unexpected link in test mod'}
  $inputMod=if ($Installed){"$live\Mods\$source"}else{"$PSScriptRoot\..\$source"}
  Get-ChildItem -LiteralPath $inputMod|Copy-Item -Recurse -Destination $target -Force
 }
}
& "$PSScriptRoot\Build.ps1" -GamePath $game -WithMenu:$prototypes
if(Test-Path $check){throw 'existing test'}
$null=New-Item -ItemType Directory -Path "$check\Saves"
Copy-Item -LiteralPath "$live\IdeologyData\Config","$live\IdeologyData\CharacterEditor" -Destination $check -Recurse
if ((Test-Path "G:\MyPrograms\HSK-Integration17\Raid540\build2\TextureCache") -and (Test-Path "G:\MyPrograms\HSK-Integration17\Raid540\build2\MissileGirl") -and (Test-Path "G:\MyPrograms\HSK-Integration17\Raid540\build2\ShaderCache")){Copy-Item -LiteralPath "G:\MyPrograms\HSK-Integration17\Raid540\build2\TextureCache","G:\MyPrograms\HSK-Integration17\Raid540\build2\MissileGirl","G:\MyPrograms\HSK-Integration17\Raid540\build2\ShaderCache" -Destination $check -Recurse}
$snapshot=if($Latest){"$live\IdeologyData\Saves\Серая Лига.rws"}else{"$w\snapshot.rws"}
Copy-Item -LiteralPath $snapshot -Destination "$check\Saves\Benchmark.rws"
if ((Get-FileHash $snapshot).Hash -ne (Get-FileHash "$check\Saves\Benchmark.rws").Hash){throw 'Source changed during copy'}
$mode | Set-Content "$check\probe.txt"
if($WithDays){'Reload pristine test snapshot after UI checks'|Set-Content "$check\days.txt"}
if($CheckPrevious){
    Copy-Item -LiteralPath "$w\Final\Saves\After.rws" -Destination "$check\Saves\Replay.rws"
    (Get-Content "$w\Final\proof.txt"|Where-Object { $_ -match '^CARGO ' } |Select-Object -First 1).Substring(6)|Set-Content "$check\replay.txt"
}
$pref="$check\Config\Prefs.xml"
$xml=[xml](Get-Content $pref -Raw)
foreach($set in @{volumeMaster='0';pauseOnError='False';fullscreen='False';runInBackground='True';screenWidth='1024';screenHeight='768';devMode='True'}.GetEnumerator()){
 $node=$xml.SelectSingleNode("/PrefsData/$($set.Key)"); if($node){$node.InnerText=$set.Value}
}
$xml.Save($pref)
$p="$check\Config\ModsConfig.xml"
if($Installed -and @(([xml](Get-Content $p -Raw)).ModsConfigData.activeMods.li | Where-Object {$_ -eq 'hsk.logistics'}).Count -ne 1){throw 'Expected one active installation'}
$extra=if(!((Get-Content $p -Raw).Contains("<li>hsk.logistics</li>"))){'<li>hsk.logistics</li>'}else{''}
[IO.File]::WriteAllText($p,(Get-Content $p -Raw).Replace('</activeMods>',$extra+'<li>local.check.hski</li></activeMods>'))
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
