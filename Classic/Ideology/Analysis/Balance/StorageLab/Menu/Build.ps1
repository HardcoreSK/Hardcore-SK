param([Parameter(Mandatory)][string]$GamePath)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game\Version.txt" -First 1) -notmatch '^1\.7\.') {throw 'Expected RimWorld 1.7'}
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($file in 'System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Reflection.Emit.ILGeneration','System.Reflection.Emit','System.Reflection.Primitives','System.Runtime.Extensions','Waylith','Assembly-CSharp','UnityStubs','Waylith.UnityCompat','mscorlib','netstandard') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game\$file.dll")
    }
    foreach ($file in 'Harmony\Assemblies\0Harmony.dll','Core_SK\Assemblies\ArchitectSense.dll') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game\Mods\$file")
    }
)
$code = Get-Content -LiteralPath "$PSScriptRoot\StorageMenu.cs" -Raw
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code))
$opts = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKStorageMenuLab', $syntax, $refs, $opts)
$ms = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($ms)
    if (!$result.Success) {throw ($result.Diagnostics -join [Environment]::NewLine)}
    $out = [IO.Directory]::CreateDirectory("$PSScriptRoot\HSKStorageMenuLab\Assemblies")
    [IO.File]::WriteAllBytes("$($out.FullName)\HSKStorageMenuLab.dll", $ms.ToArray())
} finally {
    $ms.Dispose()
}
