param([Parameter(Mandatory)][string]$GamePath,[switch]$WithMenu,[switch]$CheckOnly)

$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
if ($game -ne 'G:\MyPrograms\HSK-Integration17\LogisticsLab\lab' -or
    (Get-Item "$game\Mods\ZZ_IntegTest").LinkType) {throw 'Expected isolated lab'}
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
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Core_SK/Assemblies/Core_SK.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/HSK-kebab-limits/1.7/Assemblies/HSKKebabLimits.dll")
    if($WithMenu){
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/Core_SK/Assemblies/ArchitectSense.dll")
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$game/Mods/HSK_Logistics/Assemblies/HSKLogistics.dll")
    }

)
$files=@("$PSScriptRoot\Probe.cs","$PSScriptRoot\Controlled.cs")
if($WithMenu){$files+="$PSScriptRoot\Extra.cs";$files+="$PSScriptRoot\ProbeMenu.cs";$files+="$PSScriptRoot\Checks.cs";$files+="$PSScriptRoot\WindowCheck.cs";$files+="$PSScriptRoot\HandlingCheck.cs";$files+="$PSScriptRoot\MergeCheck.cs"}
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-Item -Path $files | Sort-Object Name)) {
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
    if ($CheckOnly) {return}
    $output = [IO.Directory]::CreateDirectory("$game/Mods/ZZ_IntegTest/Assemblies")
    [IO.File]::WriteAllBytes("$($output.FullName)/LabProbe.dll", $buffer.ToArray())
} finally {
    $buffer.Dispose()
}
