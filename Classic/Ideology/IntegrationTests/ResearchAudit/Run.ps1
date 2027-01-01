# Одноразовый запуск только в физической тестовой копии рядом с профилем.
param(
    [Parameter(Mandatory)][string]$Lab,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Tag,
    [Parameter(Mandatory)][string]$Slot,
    [ValidateSet('Bowl','Ordinary')][string]$Mode = 'Bowl',
    [int]$Timeout = 650
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Lab).Path
$game = "$root\Game"
$out = "$root\$Tag"
$target = "$game\Mods\HSK_Custom_Compatibility\Assemblies\HSKResearchAudit.dll"
$exe = "$game\RimWorld.exe"
$hook = "$game\Mods\HSK_FieldKit\HSKVersionDispatch.dll"
if ((Test-Path $out) -or (Test-Path $target) -or !(Test-Path $hook) -or !(Test-Path $exe) -or
    (Test-Path "$game\IdeologyData") -or !(Test-Path "$game\steam_appid.txt") -or (Get-Process steam -ErrorAction SilentlyContinue)) {
    throw 'Требуется полная тестовая копия при выключенном Steam, без профиля игрока и без прежней пробы'
}
foreach ($dir in $root,$game,"$root\Profile","$root\Profile\Config","$game\Mods",(Split-Path $target)) {
    if ((Get-Item -LiteralPath $dir).LinkType) { throw "Ссылка $dir" }
}
if (Get-Process RimWorld -ErrorAction SilentlyContinue | Where-Object Path -eq $exe) { throw 'Копия уже запущена' }
[void][IO.Directory]::CreateDirectory($out)
Copy-Item -LiteralPath "$root\Profile\Config" -Destination "$out\Config" -Recurse
Copy-Item -LiteralPath "$out\Config\ModsConfig.xml" -Destination "$out\Before.xml"
$pref = "$out\Config\Prefs.xml"
$xml = [xml](Get-Content $pref -Raw)
foreach ($p in @{volumeMaster='0';volumeGame='0';volumeMusic='0';volumeAmbient='0';volumeUI='0';
    pauseOnError='False';fullscreen='False';runInBackground='True';screenWidth='1024';screenHeight='768'}.GetEnumerator()) {
    $node = $xml.SelectSingleNode("/PrefsData/$($p.Key)")
    if ($node) { $node.InnerText = $p.Value }
}
$xml.Save($pref)
$Mode | Set-Content -LiteralPath "$out\audit.request"
& "$PSScriptRoot\Build.ps1" -GamePath $game -Output "$out\HSKResearchAudit.dll"
# Исключаем старую сводку из повторного анализа.
if (Test-Path "$game\Mods\Unified.xml") {
    Move-Item -LiteralPath "$game\Mods\Unified.xml" -Destination "$out\Previous.xml"
}
$tmp = [IO.Directory]::CreateDirectory("$out\Temp").FullName
$envs = @{DOTNET_STARTUP_HOOKS=$hook; HSK_RESEARCH_AUDIT=$Mode; TEMP=$tmp; TMP=$tmp;
    USERPROFILE=$tmp; XDG_CACHE_HOME=$tmp; LOCALAPPDATA=$tmp; APPDATA=$tmp; DOTNET_CLI_HOME=$tmp; __GL_SHADER_DISK_CACHE='0'}
$options = @("""-savedatafolder=$out""","""-logfile=$out\startup.log""",'-quicktest','-NoFileLog','-nosteam','-nosound','-NoCrashDialog')
$stream = $null
while (!$stream) {
    try { $stream = [IO.File]::Open($Slot,'OpenOrCreate','ReadWrite','None') }
    catch [IO.IOException] {
        if (($_.Exception.HResult -band 65535) -notin 32,33) { throw }
        Start-Sleep -Seconds 3
    }
}
$proc = $null
try {
    [IO.File]::Copy("$out\HSKResearchAudit.dll",$target)
    $proc = Start-Process -FilePath $exe -WorkingDirectory $game -ArgumentList $options -WindowStyle Hidden -PassThru `
        -Environment $envs -RedirectStandardOutput "$out\stdout.log" -RedirectStandardError "$out\stderr.log"
    $proc.Id | Set-Content "$out\pid.txt"
    $proc.PriorityClass = 'BelowNormal'
    $deadline = (Get-Date).AddSeconds($Timeout)
    while (!$proc.HasExited -and (Get-Date) -lt $deadline) {
        if ((Test-Path "$out\result.txt") -or (Test-Path "$out\stop")) { Start-Sleep -Seconds 2; break }
        Start-Sleep -Seconds 1
    }
} finally {
    try {
        if ($proc -and !$proc.HasExited) {
            if ($proc.Path -ne $exe) { throw 'Чужой процесс' }
            $null = $proc.CloseMainWindow()
            if (!$proc.WaitForExit(8000)) { $proc.Kill() }
        }
        if ($proc) { $proc.WaitForExit() }
    } finally { $stream.Dispose() }
    if ((Test-Path $target) -and (Get-FileHash $target).Hash -eq (Get-FileHash "$out\HSKResearchAudit.dll").Hash) {
        Move-Item -LiteralPath $target -Destination "$out\Executed.dll"
    }
}
if (!(Test-Path "$out\result.txt") -or (Get-Content "$out\result.txt" -Raw) -ne 'DONE') {
    throw "Сбой запуска или выгрузки. См. $out"
}
if (!(Test-Path "$out\MissileGirl\Cache\Unified.xml")) {
    Copy-Item -LiteralPath "$game\Mods\Unified.xml" -Destination "$out\Unified.xml"
}
Get-Content "$out\run.tsv"
