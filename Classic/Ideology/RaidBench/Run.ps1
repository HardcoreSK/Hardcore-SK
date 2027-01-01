param(
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Tag,
    [ValidateSet('seed','base','sample','frame','framesample','series','timers','quiet','roundtrip')][string]$Mode='series',
    [int]$Timeout=650
)
$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$live='G:\Games\HSK'
$game="$w\lab"
$check="$w\$tag"
if ((Get-Process -Name RimWorld* -ErrorAction SilentlyContinue | Where-Object Path -eq "$game\RimWorld.exe")){throw 'Test already running'}
if ($game -ne 'G:\MyPrograms\HSK-Integration17\Raid540\lab' -or
    !(Test-Path "$game\Mods\ZZ_IntegTest\Assemblies\LabProbe.dll") -or
    (Get-Item -LiteralPath $game).LinkType) {throw 'Expected isolated test installation'}
if (($mode -eq 'seed') -ne ($tag -eq 'build2')) {throw 'Reserve build2 for seed creation'}
if(Test-Path $check){throw 'existing test'}
$null=New-Item -ItemType Directory -Path "$check\Saves"
Copy-Item -LiteralPath "$live\IdeologyData\Config","$live\IdeologyData\CharacterEditor" -Destination $check -Recurse
if ($tag -ne 'build2' -and (Test-Path "$w\build2\TextureCache") -and (Test-Path "$w\build2\MissileGirl") -and (Test-Path "$w\build2\ShaderCache")){Copy-Item -LiteralPath "$w\build2\TextureCache","$w\build2\MissileGirl","$w\build2\ShaderCache" -Destination $check -Recurse}
if ($mode -in 'seed','quiet'){Copy-Item -LiteralPath "$w\seed\Saves\Benchmark.rws" -Destination "$check\Saves\Benchmark.rws"}
else{Copy-Item -LiteralPath "$w\build2\Saves\Benchmark.rws" -Destination "$check\Saves"}
if($mode -eq 'timers'){Copy-Item -LiteralPath "$w\seed\Saves\Benchmark.rws" -Destination "$check\Saves\Original.rws"}
$mode | Set-Content "$check\probe.txt"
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
if(Test-Path "$check\proof.txt"){Get-Content "$check\proof.txt" | Where-Object {$_ -match '^(OK|FAIL|DONE|BENCH|init|map|lang|jobs|reload|boot|world)'} |ForEach-Object {$_.Substring(0,[Math]::Min(148,$_.Length))}}
Get-Content "$check\Run.txt" | Select-String -CaseSensitive -Pattern '^\d\d:\d\d:\d\d\s+(ERROR|FATAL|EXCEPTION)\b' | Measure-Object | Select-Object Count
