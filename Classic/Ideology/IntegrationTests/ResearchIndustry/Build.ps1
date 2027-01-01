param(
    [Parameter(Mandatory)][string]$Game,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference='Stop'
if (!(Test-Path -LiteralPath "$Game\IndustryLab.txt") -or
    !(Test-Path -LiteralPath "$Game\Assembly-CSharp.dll")) { throw 'Нужна физическая копия игры с маркером IndustryLab.txt' }
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Memory',
        'System.IO.FileSystem','System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','System.ObjectModel',
        'Assembly-CSharp','UnityStubs','Waylith','Waylith.UnityCompat','mscorlib','netstandard','Mods\Harmony\Assemblies\0Harmony') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$Game\$name.dll")
    }
)
$trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($f in Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Sort-Object Name) {
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($f.FullName), $null, $f.Name)
    }
)
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
$build=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('IndustryProbe',$trees,$refs,$options)
$buffer=[IO.MemoryStream]::new()
try {
    $result=$build.Emit($buffer)
    if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    [IO.File]::WriteAllBytes($Output,$buffer.ToArray())
} finally { $buffer.Dispose() }
