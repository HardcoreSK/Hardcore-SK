param([Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Tag,[Parameter(Mandatory)][ValidateSet('control','resave','blast','clinic','cliniccheck','reload','menu','quick','quickblast','migrate','verify')][string]$Mode,[ValidatePattern('^[^\\/:*?"<>|]+$')][string]$Name='Bowl',[int]$Timeout=450)
$ErrorActionPreference='Stop'
$r='G:\MyPrograms\HSK-Integration17\Ratkin31'
$game="$r\lab"
$profile="$game\IdeologyData"
$out="$r\$Tag"
if(Test-Path $out){throw 'existing test'}
if ((Get-Process -Name RimWorld* -ErrorAction SilentlyContinue | Where-Object Path -eq "$game\RimWorld.exe")){throw 'Test already running'}
if ((Resolve-Path $game).Path -ne 'G:\MyPrograms\HSK-Integration17\Ratkin31\lab' -or
    !(Test-Path "$game\Mods\HSK_Custom_Compatibility\Assemblies\RatkinProbe.dll") -or
    (Get-Item -LiteralPath $game).LinkType) {throw 'Expected isolated test installation'}
New-Item -ItemType Directory -Path $out|Out-Null
if($Mode -notin 'menu','quick','quickblast' -and !(Test-Path -LiteralPath "$profile\Saves\$Name.rws")){throw "missing $Name"}
if(Test-Path -LiteralPath "$profile\Saves\Check_$Tag.rws"){throw "refuse to overwrite Check_$Tag"}
if((@($profile,"$profile\Config","$profile\Saves","$game\Mods")|Get-Item|Where-Object LinkType)){throw 'refuse linked profile'}
@($Tag,$Mode,$Name)|Set-Content "$profile\RatkinAudit.txt"
$pref="$profile\Config\Prefs.xml"
$xml=[xml](Get-Content $pref -Raw)
foreach($set in @{volumeMaster='0';volumeMusic='0';volumeAmbient='0';volumeGame='0';volumeUI='0';pauseOnError='False';fullscreen='False';runInBackground='True';screenWidth='1600';screenHeight='1000';devMode='True'}.GetEnumerator()){
 $node=$xml.SelectSingleNode("/PrefsData/$($set.Key)"); if($node){$node.InnerText=$set.Value}
}
$xml.Save($pref)
Copy-Item -LiteralPath "$profile\Config\ModsConfig.xml" -Destination $out
$a=@("-savedatafolder=$profile","-logfile=$out\Startup.log",'-NoCrashDialog','-nosound')
if($Mode -in "quick","quickblast"){$a+="-quicktest"}
try {
 $proc=Start-Process -FilePath "$game\RimWorld.exe" -WorkingDirectory $game -WindowStyle Hidden -ArgumentList $a -RedirectStandardOutput "$out\Run.txt" -RedirectStandardError "$out\Err.txt" -PassThru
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
if(Test-Path "$game\Mods\Unified.xml"){Copy-Item -LiteralPath "$game\Mods\Unified.xml" -Destination $out; Get-FileHash "$game\Mods\Unified.xml"|Select-Object -ExpandProperty Hash|Set-Content "$out\Unified.sha256"}
Copy-Item -LiteralPath "$profile\Config\ModsConfig.xml" -Destination "$out\AfterConfig.xml"
if(Test-Path "$out\proof.txt"){Get-Content "$out\proof.txt" |ForEach-Object {$_.Substring(0,[Math]::Min(200,$_.Length))}}
Get-Content "$out\Run.txt" | Select-String -CaseSensitive -Pattern '^\d\d:\d\d:\d\d\s+(ERROR|FATAL|EXCEPTION)\b' | Measure-Object | Select-Object Count
if (!(Test-Path "$out\proof.txt") -or !(Select-String "$out\proof.txt" -Pattern '^DONE' -Quiet) -or (Select-String "$out\proof.txt" -Pattern '^FAIL' -Quiet)){throw "Test failed or timed out. Check $out"}
