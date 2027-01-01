# Run in PowerShell 7 with the path to the RimWorld 1.7 installation.
param([Parameter(Mandatory)][string]$GamePath)

$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.') {
    throw 'Expected a RimWorld 1.7 installation'
}

# Use the game runtime references so the assembly does not depend on PowerShell.
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Private.CoreLib', 'System.Runtime', 'System.Collections',
             'System.Linq', 'Assembly-CSharp', 'UnityStubs', 'Waylith.UnityCompat') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
)
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in 'LastStand.cs', 'SeventhBowl.cs') {
        $code = Get-Content -Raw -LiteralPath "$PSScriptRoot/$file"
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
    'HskLastStand', $syntax, $refs, $options
)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) {
        throw ($result.Diagnostics -join [Environment]::NewLine)
    }
    $output = [IO.Directory]::CreateDirectory("$PSScriptRoot/../Assemblies")
    [IO.File]::WriteAllBytes("$($output.FullName)/HskLastStand.dll", $buffer.ToArray())
} finally {
    $buffer.Dispose()
}
