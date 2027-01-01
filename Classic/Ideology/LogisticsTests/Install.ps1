# Local 1.7 profile installer. Does not launch the game, change saves or replace a mod list.
$ErrorActionPreference='Stop'
$root='G:\Games\HSK'
$package='hsk.logistics'
$src=(Resolve-Path "$PSScriptRoot\..\HSK_Logistics").Path
$dest="$root\Mods\HSK_Logistics"
if((Get-Content "$root\Version.txt" -First 1) -notmatch '^1\.7\.'){ throw 'Wrong game version' }
$backup='G:\Games\HSK-Classic-Backups\Updates\'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-Logistics'
if(Test-Path $backup){throw 'Backup already exists'}
if((Get-Item "$root\Mods").LinkType -or (Get-Item $src).LinkType -or
   (Get-ChildItem $src -Recurse -Attributes ReparsePoint)){throw 'Unexpected link'}
$about=([xml](Get-Content "$src\About\About.xml" -Raw)).ModMetaData
if($about.packageId -ne $package -or !(Test-Path "$src\Assemblies\HSKLogistics.dll")){throw 'Wrong source'}
foreach($folder in Get-ChildItem "$root\Mods" -Directory){
    $path=Join-Path $folder.FullName 'About\About.xml'
    if($folder.FullName -ne $dest -and (Test-Path -LiteralPath $path) -and
       (Select-String -LiteralPath $path -Pattern '<packageId>\s*hsk\.logistics\s*</packageId>' -Quiet)){
        throw "Duplicate package in $path"
    }
}
$profiles='IdeologyData','IdeologyDefaults'
$files=@{}
foreach($dir in $profiles){
    $file="$root\$dir\Config\ModsConfig.xml"
    $body=[IO.File]::ReadAllText($file)
    $ids=@(([xml]$body).ModsConfigData.activeMods.li)
    foreach($d in $about.modDependencies.li.packageId){
        if($ids -notcontains $d){throw "Missing dependency $d in $dir"}
    }
    if ($ids -contains $package){
        if ($ids[-1] -ne $package -or @($ids|Where-Object {$_ -eq $package}).Count -ne 1){throw "Review current order in $dir"}
    }else{
        $anchor='<li>hsk.custom.integration17</li>'
        if (!$body.Contains($anchor) -or $ids[-1] -ne 'hsk.custom.integration17'){throw "Unexpected load order in $dir"}
        $nl=if($body.Contains("`r`n")){"`r`n"}else{"`n"}
        $body=$body.Replace($anchor,$anchor+$nl+"    <li>$package</li>")
        if (([xml]$body).ModsConfigData.activeMods.li.Count -ne $ids.Count + 1){throw 'Unexpected order change'}
    }
    $files[$dir]=$body
}
if(Test-Path $dest){
    if((Get-Item $dest).LinkType -or (Get-ChildItem $dest -Recurse -Attributes ReparsePoint) -or
        ([xml](Get-Content "$dest\About\About.xml" -Raw)).ModMetaData.packageId -ne $package){throw 'Unexpected target'}
    foreach($f in Get-ChildItem $dest -File -Recurse) {
        if(!(Test-Path -LiteralPath ($src+$f.FullName.Substring($dest.Length)))){throw "Review additional file $f"}
    }
}
$null=New-Item -ItemType Directory -Path $backup
foreach($dir in $profiles){Copy-Item -LiteralPath "$root\$dir\Config\ModsConfig.xml" -Destination "$backup\$dir.xml"}
if(Test-Path $dest){Copy-Item -LiteralPath $dest -Destination $backup -Recurse}
Write-Output "Backup $backup"
Get-Process RimWorld* -ErrorAction SilentlyContinue | Select-Object Id,Path
$null=New-Item -ItemType Directory -Force -Path $dest
Get-ChildItem -LiteralPath $src |Copy-Item -Recurse -Destination $dest -Force
foreach($f in Get-ChildItem -LiteralPath $src -Recurse -File){
    $file=$dest+$f.FullName.Substring($src.Length)
    if((Get-FileHash -LiteralPath $f.FullName).Hash -ne (Get-FileHash -LiteralPath $file).Hash){throw "Failed verification $file"}
}
foreach($dir in $profiles){
    $path="$root\$dir\Config\ModsConfig.xml"
    if((Get-FileHash $path).Hash -ne (Get-FileHash "$backup\$dir.xml").Hash){throw "Profile changed during installation $dir"}
}
try{
    foreach($dir in $profiles){
        $path="$root\$dir\Config\ModsConfig.xml"
        if([IO.File]::ReadAllText($path) -cne $files[$dir]){
            [IO.File]::WriteAllText($path,$files[$dir],[Text.UTF8Encoding]::new($false))
        }
        if([IO.File]::ReadAllText($path) -cne $files[$dir]){throw 'Failed profile verification'}
        $order=([xml](Get-Content $path -Raw)).ModsConfigData.activeMods.li
        Write-Output "$dir $($order.Count) final=$($order[-1])"
    }
}catch{
    foreach($dir in $profiles){Copy-Item "$backup\$dir.xml" "$root\$dir\Config\ModsConfig.xml" -Force}
    throw
}
Get-FileHash "$dest\Assemblies\HSKLogistics.dll"
