param([string]$GamePath = 'G:\Games\HSK',[switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'PowerShell 7 required' }
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.') { throw 'Requires RimWorld 1.7' }
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Memory',
        'System.Runtime.Extensions','System.ObjectModel','System.Collections.NonGeneric','System.Threading',
        'System.Reflection.Primitives','System.Reflection.Emit.ILGeneration','Assembly-CSharp','UnityStubs',
        'Waylith','Waylith.UnityCompat','netstandard','mscorlib','Mods/Harmony/Assemblies/0Harmony') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
)
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Sort-Object Name)) {
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(
            [IO.File]::ReadAllText($file.FullName), $null, $file.Name)
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKInsectoidSwarm',$syntax,$refs,$options)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    if (!$CheckOnly) {
        $out = [IO.Directory]::CreateDirectory("$PSScriptRoot/../Assemblies")
        [IO.File]::WriteAllBytes("$($out.FullName)/HSKInsectoidSwarm.dll", $buffer.ToArray())
    }
    "HSKInsectoidSwarm compiled ($($buffer.Length) bytes)"
} finally { $buffer.Dispose() }
