#Requires -Version 7.0
param([Parameter(Mandatory)][string]$GamePath, [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Build.ps1" -GamePath $GamePath -CheckOnly
$trees = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($test in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Sort-Object Name)) {
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($test.FullName))
    }
)
$probe = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKResearchTest', $trees, $refs, $options)
$stream = [IO.MemoryStream]::new()
try {
    $result = $probe.Emit($stream)
    if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    [IO.File]::WriteAllBytes([IO.Path]::GetFullPath($Output), $stream.ToArray())
} finally { $stream.Dispose() }
