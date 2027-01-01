param([Parameter(Mandatory)][string]$GamePath,[switch]$CheckOnly)

$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
$root='G:\MyPrograms\HSK-Integration17\Races31'
if (!$CheckOnly) {
    if ($game -notin "$root\Combined\lab","$root\Template\lab" -or
        (@($root,(Split-Path -Parent $game),$game,"$game\Mods","$game\Mods\HSK_Custom_Compatibility","$game\Mods\HSK_Custom_Compatibility\Assemblies") | Get-Item | Where-Object LinkType)) {throw 'Expected isolated lab'}
    if(Get-Process RimWorld* -ErrorAction SilentlyContinue|Where-Object Path -eq "$game\RimWorld.exe"){throw 'Game running'}
    $outputDll="$game\Mods\HSK_Custom_Compatibility\Assemblies\RaceFleetProbe.dll"
    if((Test-Path -LiteralPath $outputDll) -and (Get-Item -LiteralPath $outputDll).LinkType){throw 'Unexpected link'}
}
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
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/CombatExtended/Assemblies/CombatExtended.dll")
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$mods/AlienRaces/1.7/Assemblies/AlienRace.dll")
)
$files=@("$PSScriptRoot\Probe.cs","$PSScriptRoot\Tests.cs","$PSScriptRoot\Blast.cs","$PSScriptRoot\Supply.cs","$PSScriptRoot\Culture.cs","$PSScriptRoot\Vat.cs")
$syntax = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach ($file in (Get-Item -Path $files | Sort-Object Name)) {
        $code = Get-Content -Raw -LiteralPath $file.FullName
        if ($file.Name -eq "Probe.cs" -and !$code.Contains("Supply.Export()")) {
            if (!$code.Contains("Tests.Audit();")) {throw "missing Probe.Summary insertion point"}
            $code=$code.Replace("Tests.Audit();","Tests.Audit(); if(Mode==""menu"" || Quick) Supply.Export();")
        }
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
    'RaceFleetProbe', $syntax, $refs, $options
)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) {
        throw ($result.Diagnostics -join [Environment]::NewLine)
    }
    if ($CheckOnly) {return}
    $output = [IO.Directory]::CreateDirectory("$game/Mods/HSK_Custom_Compatibility/Assemblies")
    [IO.File]::WriteAllBytes("$($output.FullName)/RaceFleetProbe.dll", $buffer.ToArray())
} finally {
    $buffer.Dispose()
}
