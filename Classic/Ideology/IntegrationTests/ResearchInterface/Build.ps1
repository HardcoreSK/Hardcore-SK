param([Parameter(Mandatory)][string]$Lab)
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath $Lab).Path
if (!(Test-Path "$game/InterfaceLab.txt")){throw 'Требуется метка InterfaceLab.txt в физической копии игры'}
$probe="$game/Mods/InterfaceProbe"
[void][IO.Directory]::CreateDirectory("$probe/About")
[void][IO.Directory]::CreateDirectory("$probe/Assemblies")
Set-Content -LiteralPath "$probe/About/About.xml" -Value '<ModMetaData><name>Проверка исследований</name><author>HSK local</author><packageId>local.interface.probe</packageId><supportedVersions><li>1.7</li></supportedVersions><description>Только для изолированных испытаний.</description></ModMetaData>'
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach ($name in 'System.Runtime.Extensions','System.Diagnostics.Process','System.Threading','System.Memory','System.Runtime.InteropServices','System.ObjectModel','System.Diagnostics.TraceSource','System.IO.FileSystem','System.Collections.NonGeneric','Waylith','System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Reflection.Emit.ILGeneration','System.Reflection.Primitives','System.Text.RegularExpressions','Assembly-CSharp','UnityStubs','Waylith.UnityCompat','netstandard','mscorlib','Mods/Harmony/Assemblies/0Harmony') {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/$name.dll")
    }
)
$code=[Microsoft.CodeAnalysis.SyntaxTree[]]@(foreach($file in Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.cs | Sort-Object Name){
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName))
})
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
$buffer=[IO.MemoryStream]::new()
try{
    $result=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('InterfaceProbe',$code,$refs,$options).Emit($buffer)
    if(!$result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
    [IO.File]::WriteAllBytes("$probe/Assemblies/InterfaceProbe.dll",$buffer.ToArray())
}finally{$buffer.Dispose()}
