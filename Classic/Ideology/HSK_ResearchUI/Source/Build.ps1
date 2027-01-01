param(
    [Parameter(Mandatory)][string]$GamePath,
    [switch]$CheckOnly,
    [ValidateSet('All','HSKResearchUI','HSKResearchTree')][string]$Target='All'
)
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.'){throw 'Требуется RimWorld 1.7'}
$root=Split-Path $PSScriptRoot
$refs=@(
    foreach ($name in 'System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Memory',
        'System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','System.Text.RegularExpressions',
        'Assembly-CSharp','UnityStubs','Waylith.UnityCompat','Waylith','netstandard','mscorlib','Mods/Harmony/Assemblies/0Harmony') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
)
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
foreach ($name in 'HSKResearchUI','HSKResearchTree') {
    $base=$name -eq 'HSKResearchUI'
    if ($base) {
        $files=Get-Item -LiteralPath "$PSScriptRoot/BowlResearch.cs"
        $dest="$root/Assemblies"
    } else {
        $refs+=$build.ToMetadataReference()
        foreach ($lib in 'Core_SK/Assemblies/Core_SK','ResearchTree_SK/Assemblies/ResearchTreeSK') {
            $refs+=[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/Mods/$lib.dll")
        }
        $files=Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -Exclude BowlResearch.cs | Sort-Object Name
        $dest="$root/Tree/Assemblies"
    }
    $syntax=[Microsoft.CodeAnalysis.SyntaxTree[]]@(foreach($file in $files){
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName))
    })
    $build=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($name,$syntax,[Microsoft.CodeAnalysis.MetadataReference[]]$refs,$options)
    $buffer=[IO.MemoryStream]::new()
    try {
        $result=$build.Emit($buffer)
        if(!$result.Success){throw "$name $($result.Diagnostics -join [Environment]::NewLine)"}
        if(!$CheckOnly -and $Target -in 'All',$name){
            [void][IO.Directory]::CreateDirectory($dest)
            [IO.File]::WriteAllBytes("$dest/$name.dll",$buffer.ToArray())
        }
    } finally { $buffer.Dispose() }
    if ($Target -eq 'HSKResearchUI'){break}
}
