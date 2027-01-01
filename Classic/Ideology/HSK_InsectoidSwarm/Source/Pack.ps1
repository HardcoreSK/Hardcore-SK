param(
    [Parameter(Mandatory)][string]$Destination,
    [string]$GamePath='G:\Games\HSK'
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$dir=[IO.Path]::GetFullPath($Destination).TrimEnd('\')
if($dir -eq $root -or $dir.StartsWith("$root\",[StringComparison]::OrdinalIgnoreCase)){
    throw 'Распаковывать и собирать архив нужно за пределами каталога исходников.'
}
$stage="$dir\HSK_InsectoidSwarm"
$zip="$dir\HSK_InsectoidSwarm-1.0.0-RW1.7.5041.zip"
if((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath $zip)){throw 'Выберите свободный каталог для сборки.'}
& "$PSScriptRoot\Build.ps1" -GamePath $GamePath
$null=[IO.Directory]::CreateDirectory($stage)
foreach($item in 'About','Assemblies','Defs','Languages','Patches','Source','Sounds','Textures','Install.ps1','README.md'){
    Copy-Item -LiteralPath "$root\$item" -Destination $stage -Recurse
}
$files=@(Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName)
foreach($xml in @($files | Where-Object Extension -eq '.xml')){
    [void]([xml][IO.File]::ReadAllText($xml.FullName))
}
if(@($files|Where-Object Extension -eq '.dll').Count -ne 1 -or
   @($files|Where-Object Extension -eq '.wav').Count -ne 27 -or
   @($files|Where-Object Extension -eq '.png').Count -ne 31){throw 'Неверный комплект ресурсов.'}
$files|ForEach-Object{
    [pscustomobject]@{Path=$_.FullName.Substring($stage.Length+1);SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash}
}|Export-Csv "$stage\SHA256.csv" -Encoding utf8
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
$hash=(Get-FileHash -LiteralPath $zip).Hash
"$hash  $([IO.Path]::GetFileName($zip))"|Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
"$($files.Count) files | $zip | $hash"
