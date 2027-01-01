#requires -Version 7.0
param([Parameter(Mandatory)][string]$GamePath,[switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.') {
    throw 'Expected a RimWorld 1.7 installation'
}
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Private.CoreLib','System.Runtime','System.Collections','System.Linq',
        'System.Reflection.Emit.ILGeneration','System.Reflection.Emit.Lightweight','System.Reflection.Primitives',
        'System.Threading','System.Text.RegularExpressions','System.Runtime.Extensions','System.ObjectModel','System.Memory',
        'Waylith','Assembly-CSharp','UnityStubs','Waylith.UnityCompat','netstandard','mscorlib',
        'Mods/Harmony/Assemblies/0Harmony','Mods/CombatExtended/Assemblies/CombatExtended',
        'Mods/SurvivalToolsLite/Assemblies/SurvivalToolsLite') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
)
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name)) {
        $code = Get-Content -Raw -LiteralPath $file.FullName
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code, $null, $file.Name)
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKToolPolicies', $syntax, $refs, $options)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) {
        throw ($result.Diagnostics -join [Environment]::NewLine)
    }
    if ($CheckOnly) { return }
    $output = [IO.Directory]::CreateDirectory("$PSScriptRoot/../../Assemblies")
    [IO.File]::WriteAllBytes("$($output.FullName)/HSKToolPolicies.dll", $buffer.ToArray())
} finally {
    $buffer.Dispose()
}
