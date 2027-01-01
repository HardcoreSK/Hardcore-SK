# Сборка без NuGet и без изменения каталога игры.
param([Parameter(Mandatory)][string]$GamePath, [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content "$game/Version.txt" -First 1) -notmatch '^1\.7\.') { throw 'Ожидается RimWorld 1.7' }
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Private.CoreLib','System.Runtime','System.Collections','System.Linq',
            'System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','System.Runtime.Extensions',
            'System.Private.Xml','Assembly-CSharp','UnityStubs','Waylith.UnityCompat','Waylith',
            'System.Memory','System.Collections.NonGeneric','System.ObjectModel','netstandard','mscorlib',
            'Mods/Harmony/Assemblies/0Harmony') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
)
$code = Get-Content -LiteralPath "$PSScriptRoot/ResearchAudit.cs" -Raw
$trees = [Microsoft.CodeAnalysis.SyntaxTree[]]@([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code))
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKResearchAudit', $trees, $refs, $options)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    [IO.File]::WriteAllBytes($Output, $buffer.ToArray())
} finally { $buffer.Dispose() }
