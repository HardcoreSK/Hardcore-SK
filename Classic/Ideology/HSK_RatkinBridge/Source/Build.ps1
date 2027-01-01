param([Parameter(Mandatory)][string]$GamePath,
      [Parameter(Mandatory)][string]$RatkinPath,
      [switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content "$root/Version.txt" -First 1) -notmatch '^1\.7\.') { throw 'Expected RimWorld 1.7' }
$ratkin=(Resolve-Path -LiteralPath "$RatkinPath/1.7/Assemblies/NewRatkin.dll").Path
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Runtime.Extensions', 'System.Linq', 'System.Memory', 'System.ObjectModel',
        'System.Private.CoreLib', 'System.Runtime', 'System.Collections', 'Assembly-CSharp',
        'System.Reflection.Primitives', 'System.Reflection.Emit.ILGeneration',
        'UnityStubs', 'Waylith', 'Waylith.UnityCompat', 'netstandard', 'mscorlib',
        'Mods/Harmony/Assemblies/0Harmony', 'Mods/CombatExtended/Assemblies/CombatExtended') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$root/$name.dll")
    }
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($ratkin)
)
# CE references pre-1.7 Unity vectors. Mirror Waylith type forwarding at compile time only.
$forwarders = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(@'
[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(UnityEngine.Vector2))]
[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(UnityEngine.Vector3))]
'@)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$bridge = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
    'UnityEngine.CoreModule', [Microsoft.CodeAnalysis.SyntaxTree[]]@($forwarders), $refs, $options)
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]($refs + $bridge.ToMetadataReference())
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Sort-Object Name)) {
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText((Get-Content -Raw -LiteralPath $file.FullName))
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('NewRatkin.CombatExtended', $syntax, $refs, $options)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) {
        throw ($result.Diagnostics -join [Environment]::NewLine)
    }
    if ($CheckOnly) {return}
    $output = [IO.Directory]::CreateDirectory("$PSScriptRoot/../Assemblies")
    [IO.File]::WriteAllBytes("$($output.FullName)/NewRatkin.CombatExtended.dll", $buffer.ToArray())
} finally {
    $buffer.Dispose()
}

