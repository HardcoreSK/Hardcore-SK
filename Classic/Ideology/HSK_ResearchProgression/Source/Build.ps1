#Requires -Version 7.0
param([Parameter(Mandatory)][string]$GamePath, [switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.') { throw 'Требуется RimWorld 1.7' }
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($lib in 'System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Xml.ReaderWriter',
        'System.Private.Xml','System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','System.Memory',
        'System.IO.FileSystem','Waylith','Assembly-CSharp','UnityStubs','Waylith.UnityCompat','netstandard','mscorlib',
        'Mods/Harmony/Assemblies/0Harmony') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$lib.dll")
    }
)
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name)) {
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName))
    }
    # Подключаем только код выпуска. Source/Tests содержит отдельный игровой зонд.
    $clinical = Join-Path $PSScriptRoot 'Biotech/ClinicalAndMechEffects.cs'
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($clinical))
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKResearchProgression', $syntax, $refs, $options)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    if (!$CheckOnly) {
        $folder = [IO.Directory]::CreateDirectory("$(Split-Path $PSScriptRoot -Parent)/Assemblies")
        [IO.File]::WriteAllBytes("$($folder.FullName)/HSKResearchProgression.dll", $buffer.ToArray())
    }
} finally { $buffer.Dispose() }
