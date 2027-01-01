param([Parameter(Mandatory)][string]$GamePath,[switch]$CheckOnly)
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath $GamePath).Path
if ((Get-Content -LiteralPath "$game/Version.txt" -First 1) -notmatch '^1\.7\.'){throw 'Требуется RimWorld 1.7'}
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Runtime.Extensions','System.Diagnostics.Process','System.Threading','System.Memory','System.Runtime.InteropServices','System.ObjectModel','System.Diagnostics.TraceSource','System.IO.FileSystem','System.Collections.NonGeneric','Waylith','System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','System.Text.RegularExpressions','Assembly-CSharp','UnityStubs','Waylith.UnityCompat','netstandard','mscorlib','Mods/Core_SK/Assemblies/Core_SK') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
)
$code=[Microsoft.CodeAnalysis.SyntaxTree[]]@(foreach($file in Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.cs | Sort-Object Name){
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName))
})
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
$buffer=[IO.MemoryStream]::new()
try{
    $result=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('HSKRussianResearch',$code,$refs,$options).Emit($buffer)
    if(!$result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
    if (!$CheckOnly){ $out=[IO.Directory]::CreateDirectory((Join-Path (Split-Path $PSScriptRoot) Assemblies)); [IO.File]::WriteAllBytes("$($out.FullName)/HSKRussianResearch.dll",$buffer.ToArray()) }
}finally{$buffer.Dispose()}
