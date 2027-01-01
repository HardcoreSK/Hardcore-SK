param([Parameter(Mandatory)][string]$GamePath)

$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.') {
    throw 'Expected a RimWorld 1.7 installation'
}
$mods = (Resolve-Path -LiteralPath "$game/Mods").Path
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Runtime.Extensions','System.Diagnostics.Process','System.Threading','System.Collections.Concurrent','System.Memory','System.Runtime.InteropServices','System.ObjectModel','System.Diagnostics.TraceSource', 'System.IO.FileSystem', 'System.Collections.NonGeneric', 'Waylith', 'System.Private.CoreLib', 'System.Runtime', 'System.Collections',
             'System.Linq', 'System.Reflection.Emit.ILGeneration', 'System.Reflection.Primitives',
             'System.Private.Xml', 'System.Private.Xml.Linq', 'System.Xml.XDocument',
             'Assembly-CSharp', 'UnityStubs', 'Waylith.UnityCompat', 'netstandard', 'mscorlib') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Harmony/Assemblies/0Harmony.dll")
    foreach($part in "Vehicles","CoreLib","SmashTools"){[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Vehicle-Framework/1.7/Assemblies/$part.dll")}
)
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-Item "$PSScriptRoot\*.cs" -Exclude OutpostRules.cs,LoadOrder.cs | Sort-Object Name)) {
        $code = Get-Content -Raw -LiteralPath $file.FullName
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
    'LabProbe', $syntax, $refs, $options
)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) {
        throw ($result.Diagnostics -join [Environment]::NewLine)
    }
    $output = [IO.Directory]::CreateDirectory("$PSScriptRoot/lab/Mods/ZZ_IntegTest/Assemblies")
    [IO.File]::WriteAllBytes("$($output.FullName)/LabProbe.dll", $buffer.ToArray())
} finally {
    $buffer.Dispose()
}
