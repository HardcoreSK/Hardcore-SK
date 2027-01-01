# Run from the extracted package with PowerShell 7. Default operation is validation.
[CmdletBinding(DefaultParameterSetName='Inspect')]
param(
    [string]$GamePath='G:\Games\HSK',
    [Parameter(ParameterSetName='Install',Mandatory)][switch]$Activate,
    [Parameter(ParameterSetName='Rollback',Mandatory)][string]$Undo,
    [string]$BackupRoot='G:\Games\HSK-Classic-Backups\Updates'
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GamePath).Path.TrimEnd('\')
$folder='HSK_InsectoidSwarm'
$id='hsk.local.insectoidswarm'
$target=Join-Path $root "Mods\$folder"
$configs=@('IdeologyData\Config\ModsConfig.xml','IdeologyDefaults\Config\ModsConfig.xml')
function Assert-SwarmIdle {
    foreach ($process in @(Get-Process -Name RimWorld -ErrorAction SilentlyContinue)) {
        if (!$process.Path -or $process.Path -eq "$root\RimWorld.exe") {throw 'Сначала закройте эту копию RimWorld.'}
    }
}
function Get-SwarmHash([string]$File) { (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash }
function Assert-SwarmFiles([string]$Directory,$Rows) {
    foreach($row in $Rows) {
        $full=[IO.Path]::GetFullPath((Join-Path $Directory $row.Path))
        if(!$full.StartsWith("$Directory\",[StringComparison]::OrdinalIgnoreCase) -or
           (Get-SwarmHash $full) -ne $row.SHA256) {throw "SHA-256 не совпадает. $full"}
    }
}
function Assert-SwarmLocal([string]$Name) {
    if((Get-Item -LiteralPath $Name -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Путь является ссылкой. $Name"
    }
}
function Get-SwarmMods([string]$File) {
    $data=[xml][IO.File]::ReadAllText($File)
    return @($data.ModsConfigData.activeMods.li)
}
function Set-SwarmProfile([string]$Path,[byte[]]$Bytes) {
    $temp="$Path.swarm-$([guid]::NewGuid().ToString('N'))"
    try {
        [IO.File]::WriteAllBytes($temp,$Bytes)
        [IO.File]::Move($temp,$Path,$true)
    } finally { if([IO.File]::Exists($temp)){[IO.File]::Delete($temp)} }
}
foreach($file in @('Start-HSK.cmd','RimWorld.exe','Mods\Core_SK\Assemblies\SkyAiRefined.dll',
        'Mods\Core_SK\Assemblies\Core_SK.dll','Mods\CombatExtended\About\About.xml',
        'Mods\HSK_Custom_Compatibility\Assemblies\HSKLoadOrder.dll')+$configs) {
    if(!(Test-Path -LiteralPath "$root\$file" -PathType Leaf)){throw "Требуется полная сборка ХСК. $file"}
}
if((Get-Content -LiteralPath "$root\Version.txt" -First 1) -notmatch '^1\.7\.5041\b'){throw 'Требуется ХСК 1.7.5041'}
foreach($f in @($root,"$root\Mods","$root\IdeologyData","$root\IdeologyDefaults","$root\IdeologyData\Config","$root\IdeologyDefaults\Config")){Assert-SwarmLocal $f}
foreach($f in $configs){Assert-SwarmLocal "$root\$f"}
if($Undo) {
    Assert-SwarmIdle
    $backup=(Resolve-Path -LiteralPath $Undo).Path
    $plan=Get-Content -LiteralPath "$backup\Restore.json" -Raw | ConvertFrom-Json
    if($plan.Game -ne $root -or $plan.Package -ne $id -or $plan.Profiles.Count -ne 2){throw 'Чужая резервная копия.'}
    Assert-SwarmLocal $target
    Assert-SwarmFiles $target $plan.Files
    if(@(Get-ChildItem -LiteralPath $target -Recurse -File -Force).Count -ne $plan.Files.Count){throw 'В папке мода есть посторонние файлы.'}
    foreach($rel in $configs) {
        $r=@($plan.Profiles|Where-Object Path -eq $rel)
        if($r.Count -ne 1 -or (Get-SwarmHash "$root\$rel") -ne $r[0].After -or
            (Get-SwarmHash "$backup\$rel") -ne $r[0].Before){throw "Профиль изменён после установки. $rel"}
    }
    Assert-SwarmIdle
    foreach($rel in $configs){
        Set-SwarmProfile "$root\$rel" ([IO.File]::ReadAllBytes("$backup\$rel"))
        if((Get-SwarmHash "$root\$rel") -ne (Get-SwarmHash "$backup\$rel")){throw "Не удалось восстановить $rel"}
    }
    if([IO.Path]::GetFullPath($target) -ne "$root\Mods\HSK_InsectoidSwarm"){throw 'Некорректный путь мода.'}
    Move-Item -LiteralPath $target -Destination "$backup\RemovedMod"
    "Восстановлены оба профиля. Снятая версия мода сохранена в $backup\RemovedMod"
    return
}
$files=@(Import-Csv -LiteralPath "$PSScriptRoot\SHA256.csv")
if($files.Count -lt 70){throw 'Неполный комплект файлов.'}
Assert-SwarmFiles $PSScriptRoot $files
if(Test-Path -LiteralPath $target){throw "Каталог уже занят. $target"}
$profiles=@()
$prepared=@{}
foreach($rel in $configs) {
    $path="$root\$rel"
    $before=Get-SwarmHash $path
    $ids=@(Get-SwarmMods $path)
    foreach($need in 'brrainz.harmony','ludeon.rimworld','ludeon.rimworld.ideology','ludeon.rimworld.biotech',
        'skyarkhangel.hsk','ceteam.combatextended','erdelf.humanoidalienraces','hsk.custom.integration17'){
        if($ids -notcontains $need){throw "В $rel нет $need"}
    }
    if($ids -contains $id){throw "Уже включён в $rel"}
    $str=[Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($path))
    $end=[regex]::Matches($str,'(?m)^[ \t]*</activeMods>')
    if($end.Count -ne 1){throw "Неожиданный формат $rel"}
    $nl=if($str.Contains("`r`n")){"`r`n"}else{"`n"}
    $bytes=[Text.Encoding]::UTF8.GetBytes($str.Insert($end[0].Index,"    <li>$id</li>$nl"))
    $after=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    $profiles+=[pscustomobject]@{Path=$rel;Before=$before;After=$after;Ids=$ids}
    $prepared[$rel]=$bytes
    "$rel — $($ids.Count) → $($ids.Count+1)"
}
"SHA-256 проверен для $($files.Count) файлов."
if(!$Activate){'Предварительная проверка завершена. Для установки укажите -Activate.';return}
Assert-SwarmIdle
$backup=Join-Path ([IO.Path]::GetFullPath($BackupRoot)) "$(Get-Date -Format yyyyMMdd-HHmmssfff)-InsectoidSwarm"
if($backup.StartsWith("$root\",[StringComparison]::OrdinalIgnoreCase)){throw 'Выберите каталог копий вне игры.'}
$null=New-Item -ItemType Directory -Path $backup
foreach($r in $profiles){
    $outPath="$backup\$($r.Path)"
    $null=[IO.Directory]::CreateDirectory((Split-Path $outPath))
    Copy-Item -LiteralPath "$root\$($r.Path)" -Destination $outPath
    if((Get-SwarmHash $outPath) -ne $r.Before){throw 'Профиль изменился во время проверки.'}
}
$files|Export-Csv "$backup\NewFiles.csv" -Encoding utf8
@{Game=$root;Package=$id;Profiles=$profiles;Files=$files}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath "$backup\Restore.json" -Encoding utf8
$staging="$backup\Ready"
$copied=$false
try {
    foreach($f in $files){
        $dest=Join-Path $staging $f.Path
        $null=[IO.Directory]::CreateDirectory((Split-Path $dest))
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $f.Path) -Destination $dest
    }
    Assert-SwarmFiles $staging $files
    Assert-SwarmIdle
    if((Test-Path -LiteralPath $target) -or [IO.Path]::GetFullPath($staging) -ne "$backup\Ready"){throw 'Неожиданное изменение каталога.'}
    Move-Item -LiteralPath $staging -Destination $target
    $copied=$true
    Assert-SwarmFiles $target $files
    foreach($r in $profiles){
        Assert-SwarmIdle
        $path="$root\$($r.Path)"
        if((Get-SwarmHash $path) -ne $r.Before){throw "Профиль изменён. $path"}
        Set-SwarmProfile $path $prepared[$r.Path]
        if((Get-SwarmHash $path) -ne $r.After -or
           (@(Get-SwarmMods $path) -join '|') -cne ((@($r.Ids)+$id) -join '|')){throw "Ошибка проверки $path"}
    }
    "Готово. Для отката укажите -Undo '$backup'"
} catch {
    $errorRecord=$_
    foreach($r in $profiles){
        $path="$root\$($r.Path)"
        if((Get-SwarmHash $path) -eq $r.After){Set-SwarmProfile $path ([IO.File]::ReadAllBytes("$backup\$($r.Path)"))}
    }
    if($copied -and [IO.Path]::GetFullPath($target) -eq "$root\Mods\HSK_InsectoidSwarm"){
        Move-Item -LiteralPath $target -Destination "$backup\FailedMod"
    }
    throw $errorRecord
}
