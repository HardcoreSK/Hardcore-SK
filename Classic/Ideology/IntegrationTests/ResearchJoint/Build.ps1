#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$GamePath,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GamePath).Path
if (!(Test-Path -LiteralPath "$root/RimWorld.exe")) { throw 'Проверьте путь к стенду' }
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
  foreach($lib in 'System.Private.CoreLib','System.Runtime','System.Linq','System.Collections','System.Collections.NonGeneric','System.ObjectModel','System.IO.FileSystem','System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','System.Memory','System.Runtime.Extensions','netstandard','mscorlib','Waylith','Assembly-CSharp','UnityStubs','Waylith.UnityCompat','Mods/Harmony/Assemblies/0Harmony','Mods/CombatExtended/Assemblies/CombatExtended','Mods/Vehicle-Framework/1.7/Assemblies/Vehicles','Mods/Vehicle-Framework/1.7/Assemblies/SmashTools','Mods/Vehicle-Framework/1.7/Assemblies/CoreLib'){
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$root/$lib.dll")
  }
)
$tree=[Microsoft.CodeAnalysis.SyntaxTree[]]@(foreach($file in Get-ChildItem "$PSScriptRoot/QA/*.cs"|Sort-Object Name){
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName))
})
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
$build=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('ResearchJointProbe',$tree,$refs,$options)
$buffer=[IO.MemoryStream]::new()
try{
 $result=$build.Emit($buffer)
 if(!$result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
 [IO.File]::WriteAllBytes($Output,$buffer.ToArray())
}finally{$buffer.Dispose()}

