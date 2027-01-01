param([Parameter(Mandatory)][string]$Game)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Game).Path
if (!(Test-Path -LiteralPath "$root\biotech-test-only.txt") -or (Get-Item $root).LinkType) {
    throw 'Нужна физическая копия игры с маркером biotech-test-only.txt.'
}
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Memory',
            'System.Private.Xml','System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','System.ObjectModel',
            'System.Runtime.Extensions','System.IO.FileSystem','System.Collections.NonGeneric','System.Threading',
            'Assembly-CSharp','UnityStubs','Waylith','Waylith.UnityCompat','mscorlib','netstandard','Mods\Harmony\Assemblies\0Harmony') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$root\$name.dll")
    }
)
function Build-LabLibrary([string]$folder,[string]$name,[string]$mod) {
    $out = "$root\Mods\$mod\Assemblies"
    if (!(Test-Path -LiteralPath $out) -or (Get-Item $out).LinkType) { throw $out }
    $sources = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
        foreach ($file in Get-ChildItem -LiteralPath $folder -Filter '*.cs' | Sort-Object Name) {
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName),$null,$file.Name)
        }
    )
    if (!$sources.Count) {return}
    $opts = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
        [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
    $build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($name,$sources,$refs,$opts)
    $buffer = [IO.MemoryStream]::new()
    try {
        $result = $build.Emit($buffer)
        if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
        [IO.File]::WriteAllBytes("$out\$name.dll",$buffer.ToArray())
    } finally { $buffer.Dispose() }
}
Build-LabLibrary $PSScriptRoot 'BiotechQA' 'ZZ_ResearchProbe'
Build-LabLibrary "$PSScriptRoot\..\..\HSK_ResearchProgression\Source\Biotech" 'BiotechOnly' 'HSK_ResearchProgression'
