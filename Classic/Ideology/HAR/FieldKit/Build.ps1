#requires -Version 7
param([Parameter(Mandatory)][string]$GamePath,[Parameter(Mandatory)][string]$OutputPath,[switch]$VerifyLab)
$ErrorActionPreference='Stop'
$folder=[IO.Path]::GetFullPath($OutputPath)
if(Test-Path -LiteralPath $folder){throw 'Use a fresh build directory'}
if($folder.StartsWith(([IO.Path]::TrimEndingDirectorySeparator((Resolve-Path $GamePath).Path)+'\'),[StringComparison]::OrdinalIgnoreCase)){throw 'Build outside the game directory'}
$game=(Resolve-Path -LiteralPath $GamePath).Path
if((Get-Content "$game/Version.txt" -First 1) -ne '1.7.5041 rev1065'){throw 'This build is pinned to RimWorld 1.7.5041 rev1065'}
$dest="$folder\Mods\HSK_FieldKit"
foreach($dir in $folder,"$folder\Mods",$dest,"$dest\Assemblies"){[void][IO.Directory]::CreateDirectory($dir)}
foreach($item in Get-ChildItem "$PSScriptRoot\Static" -File -Recurse){
    $rel=[IO.Path]::GetRelativePath("$PSScriptRoot\Static",$item.FullName)
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$dest\$rel"))
    Copy-Item -LiteralPath $item.FullName -Destination "$dest\$rel"
}
Copy-Item -LiteralPath "$PSScriptRoot\Start-HSK.cmd" -Destination $folder
$mods = (Resolve-Path -LiteralPath "$game/Mods").Path
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Runtime.Extensions','System.Console','System.Xml.ReaderWriter','System.Xml.XmlDocument','System.Diagnostics.Process','System.Threading','System.Collections.Concurrent','System.Memory','System.Runtime.InteropServices','System.ObjectModel','System.Diagnostics.TraceSource', 'System.IO.FileSystem', 'System.Collections.NonGeneric', 'Waylith', 'System.Private.CoreLib', 'System.Runtime', 'System.Collections',
             'System.Linq', 'System.Reflection.Emit.ILGeneration', 'System.Reflection.Primitives',
             'System.Private.Xml', 'System.Private.Xml.Linq', 'System.Xml.XDocument',
             'Assembly-CSharp', 'UnityStubs', 'Waylith.UnityCompat', 'netstandard', 'mscorlib') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Harmony/Assemblies/0Harmony.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/CombatExtended/Assemblies/CombatExtended.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/SurvivalToolsLite/Assemblies/SurvivalToolsLite.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Core_SK/Assemblies/Core_SK.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Core_SK/Assemblies/UniversalFermenter_SK.dll")
)
[void][IO.Directory]::CreateDirectory("$folder\Profile\Config")
Copy-Item -LiteralPath "$PSScriptRoot\Profile\Config\Mod_KiiroRace_Mod_KiiroRace.xml" -Destination "$folder\Profile\Config"
foreach ($Router in $true,$false){
$files=if($Router){@("$PSScriptRoot\Dispatch.cs")}else{Get-ChildItem "$PSScriptRoot\Kit\*.cs"}
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-Item -Path $files | Sort-Object Name)) {
        $code = Get-Content -Raw -LiteralPath $file.FullName
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
    $(if($Router){"HSKVersionDispatch"}else{"HSKFieldKit"}), $syntax, $refs, $options
)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) {
        throw ($result.Diagnostics -join [Environment]::NewLine)
    }
    $target=if($Router){"$dest\HSKVersionDispatch.dll"}else{"$dest\Assemblies\HSKFieldKit.dll"}
    [IO.File]::WriteAllBytes($target, $buffer.ToArray())
} finally {
    $buffer.Dispose()
}
}
$files=Get-ChildItem -LiteralPath $dest -Recurse -File
if($files.Count -ne 9){throw 'Unexpected files in build folder'}
if($VerifyLab){
    foreach($f in $files){
        $test="$game\Mods\HSK_FieldKit\"+[IO.Path]::GetRelativePath($dest,$f.FullName)
        if((Get-FileHash $test).Hash -ne (Get-FileHash $f.FullName).Hash){throw "Differs from lab $test"}
    }
}
foreach($f in $files|Where-Object Extension -eq .xml){$null=[xml](Get-Content -LiteralPath $f.FullName -Raw)}
$inventory=Get-ChildItem $folder -File -Recurse|Where-Object Name -ne 'SHA256SUMS'|Sort-Object FullName
if($inventory.Count -ne 11){throw 'Unexpected candidate inventory'}
$inventory|ForEach-Object { (Get-FileHash $_.FullName).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetRelativePath($folder,$_.FullName).Replace('\','/') }|Set-Content "$folder\SHA256SUMS" -Encoding utf8NoBOM
Get-Content "$folder\SHA256SUMS"
