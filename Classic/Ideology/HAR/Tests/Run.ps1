param(
 [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Tag,
 [Parameter(Mandatory)][ValidateSet('control','resave','reload','menu','quick','migrate','verify')][string]$Mode,
 [ValidatePattern('^[^\\/:*?"<>|]+$')][string]$Name='Bowl',
 [ValidateSet('Combined','Template')][string]$Lab='Combined',
 [string]$Roster,
 [int]$Timeout=600)
$ErrorActionPreference='Stop'
$root='G:\MyPrograms\HSK-Integration17\Races31'
$r="$root\$Lab"
$game="$r\lab"
$profile="$game\IdeologyData"
$out="$r\$Tag"
if(Test-Path $out){throw 'existing test'}
if(Get-Process -Name RimWorld* -ErrorAction SilentlyContinue | Where-Object Path -eq "$game\RimWorld.exe"){throw 'Test already running'}
if((Resolve-Path $game).Path -ne $game -or !(Test-Path "$game\Mods\HSK_Custom_Compatibility\Assemblies\RaceFleetProbe.dll")){throw 'Expected isolated test installation'}
if(Test-Path "$game\Mods\HSK_Custom_Compatibility\Assemblies\RatkinProbe.dll"){throw 'Detach RatkinProbe.dll before starting'}
if($Mode -notin 'menu','quick' -and !(Test-Path -LiteralPath "$profile\Saves\$Name.rws")){throw "missing $Name"}
if(Test-Path -LiteralPath "$profile\Saves\Check_$Tag.rws"){throw "refuse to overwrite Check_$Tag"}
if((@($root,$r,$game,$profile,"$profile\Config","$profile\Saves","$game\Mods","$profile\Config\Prefs.xml")|Get-Item|Where-Object LinkType)){throw 'refuse linked profile'}
if((Test-Path "$profile\RaceFleetAudit.txt") -and (Get-Item "$profile\RaceFleetAudit.txt").LinkType){throw 'unexpected link'}
if($Mode -in 'reload','verify'){
 if ($Name -notmatch '^Check_([A-Za-z0-9_-]+)$'){throw 'Use Check_<tag> as -Name for reload or verify'}
 $before="$r\$($Matches[1])"
 if(!(Test-Path -LiteralPath $before)){throw "No baseline in $before"}
 if(!$Roster -and (Test-Path "$before\roster.txt")){$Roster="$before\roster.txt"}
}
if(!$Roster -and $Mode -in 'resave','quick','reload'){throw 'For this mode supply -Roster with one row per race'}
if($Roster -and !(Test-Path -LiteralPath $Roster -PathType Leaf)){throw "missing roster $Roster"}
New-Item -ItemType Directory -Path $out | Out-Null
if($Roster){Copy-Item -LiteralPath $Roster -Destination "$out\roster.txt"}
@($Tag,$Mode,$Name)|Set-Content "$profile\RaceFleetAudit.txt"
$hook="$game\Mods\HSK_FieldKit\HSKVersionDispatch.dll"
if (!(Test-Path -LiteralPath $hook)) {throw 'Expected version dispatcher'}
# Exercise the deployed launcher logic. Replace just the final interactive
# start command in a disposable copy so the game gets an isolated logfile.
$testLauncher="$game\ProbeLauncher_$Tag.cmd"
if (Test-Path -LiteralPath $testLauncher) {throw 'Existing test launcher'}
$launcher=Get-Content -LiteralPath "$game\Start-HSK.cmd" -Raw
$start='start "" "RimWorld.exe" "-savedatafolder=%~dp0IdeologyData"'
if (!$launcher.Contains($start)) {throw 'Unknown game command'}
$launcher.Replace($start,'echo %DOTNET_STARTUP_HOOKS%')|Set-Content -LiteralPath $testLauncher -Encoding ascii
$actual=(& $env:ComSpec /d /c $testLauncher | Select-Object -Last 1)
if ($LASTEXITCODE -or $actual -ne $hook) {throw "Unexpected lab hook: $actual"}
Move-Item -LiteralPath $testLauncher -Destination $out
$pref="$profile\Config\Prefs.xml"
$xml=[xml](Get-Content $pref -Raw)
foreach($set in @{volumeMaster='0';volumeMusic='0';volumeAmbient='0';volumeGame='0';volumeUI='0';pauseOnError='False';fullscreen='False';runInBackground='True';screenWidth='1600';screenHeight='1000';devMode='True'}.GetEnumerator()){
 $node=$xml.SelectSingleNode("/PrefsData/$($set.Key)"); if($node){$node.InnerText=$set.Value}
}
$xml.Save($pref)
Copy-Item -LiteralPath "$profile\Config\ModsConfig.xml" -Destination $out
$a=@("-savedatafolder=$profile","-logfile=$out\Startup.log",'-NoCrashDialog','-nosound')
if($Mode -eq "quick"){$a+="-quicktest"}
try {
 $proc=Start-Process -FilePath "$game\RimWorld.exe" -WorkingDirectory $game -WindowStyle Hidden -Environment @{DOTNET_STARTUP_HOOKS=$actual} -ArgumentList $a -RedirectStandardOutput "$out\Run.txt" -RedirectStandardError "$out\Err.txt" -PassThru
 $proc.PriorityClass='BelowNormal'
 $proc.Id | Set-Content "$out\id.txt"
 $end=(Get-Date).AddSeconds($timeout)
 while (!$proc.HasExited -and (Get-Date) -lt $end){
  if((Test-Path "$out\proof.txt") -and (Select-String -Path "$out\proof.txt" -Pattern '^DONE' -Quiet)){Start-Sleep -Seconds 1; break}
  if(Test-Path "$out\stop"){break}
  Start-Sleep -Milliseconds 700
 }
}finally{
 if($proc -and !$proc.HasExited -and $proc.Path -eq "$game\RimWorld.exe"){
  $null=$proc.CloseMainWindow()
  if(!$proc.WaitForExit(5000)){$proc.Kill();$proc.WaitForExit()}
 }
}
if((Test-Path "$game\Mods\Unified.xml") -and (Get-Item "$game\Mods\Unified.xml").LastWriteTimeUtc -ge (Get-Item "$out\ModsConfig.xml").CreationTimeUtc.AddSeconds(-5)){Copy-Item -LiteralPath "$game\Mods\Unified.xml" -Destination $out; Get-FileHash "$game\Mods\Unified.xml"|Select-Object -ExpandProperty Hash|Set-Content "$out\Unified.sha256"}
Copy-Item -LiteralPath "$profile\Config\ModsConfig.xml" -Destination "$out\AfterConfig.xml"
if(Test-Path "$out\proof.txt"){Get-Content "$out\proof.txt" |ForEach-Object {$_.Substring(0,[Math]::Min(200,$_.Length))}}
Get-Content "$out\Run.txt" | Select-String -CaseSensitive -Pattern '^\d\d:\d\d:\d\d\s+(ERROR|FATAL|EXCEPTION)\b' | Measure-Object | Select-Object Count
if (!(Test-Path "$out\proof.txt") -or !(Select-String "$out\proof.txt" -Pattern '^DONE' -Quiet) -or (Select-String "$out\proof.txt" -Pattern '^FAIL' -Quiet)){throw "Test failed or timed out. Check $out"}
