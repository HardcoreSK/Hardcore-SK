param(
    [Parameter(Mandatory)][string]$GamePath,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.') {
    throw 'Expected a RimWorld 1.7 installation'
}
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Private.CoreLib', 'System.Runtime', 'System.Collections', 'netstandard',
            'mscorlib', 'Assembly-CSharp', 'UnityStubs', 'Waylith', 'Waylith.UnityCompat') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/Mods/Harmony/Assemblies/0Harmony.dll")
    # Both original mods point their 1.7 LoadFolders.xml at the 1.6 assemblies.
    foreach ($name in 'HSKFoodTracker', 'HSKWealthDelta') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/Mods/$name/1.6/Assemblies/$name.dll")
    }
)
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name)) {
        $code = Get-Content -Raw -LiteralPath $file.FullName
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKColonyStats', $syntax, $refs, $options)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    if ($CheckOnly) { return }
    $output = [IO.Directory]::CreateDirectory("$PSScriptRoot/../Assemblies")
    [IO.File]::WriteAllBytes("$($output.FullName)/HSKColonyStats.dll", $buffer.ToArray())
} finally {
    $buffer.Dispose()
}
