param([Parameter(Mandatory)][string]$GamePath, [switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content "$root/Version.txt" -First 1) -notmatch '^1\.7\.') { throw 'Expected RimWorld 1.7' }
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Runtime.Extensions', 'System.Linq', 'System.Memory', 'System.ObjectModel',
        'System.Reflection.Primitives', 'System.Reflection.Emit.ILGeneration',
        'System.Private.CoreLib', 'System.Runtime', 'System.Collections', 'Assembly-CSharp',
        'UnityStubs', 'Waylith', 'Waylith.UnityCompat', 'netstandard', 'mscorlib',
        'Mods/Harmony/Assemblies/0Harmony', 'Mods/CombatExtended/Assemblies/CombatExtended') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$root/$name.dll")
    }
)
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Sort-Object Name)) {
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText((Get-Content -Raw -LiteralPath $file.FullName))
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSK.AntyExplosion', $syntax, $refs, $options)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) {
        throw ($result.Diagnostics -join [Environment]::NewLine)
    }
    if ($CheckOnly) {return}
    $output = [IO.Directory]::CreateDirectory("$PSScriptRoot/Assemblies")
    [IO.File]::WriteAllBytes("$($output.FullName)/HSK.AntyExplosion.dll", $buffer.ToArray())
} finally {
    $buffer.Dispose()
}
