param(
    [string] $Game = 'G:\Games\HSK',
    [string] $Compiler = 'csc.exe'
)
$ErrorActionPreference = 'Stop'
# Roslyn 4.14+ and the RimWorld 1.7 client on .NET 10.
$Out = Join-Path (Split-Path -Parent $PSScriptRoot) 'Assemblies'
[void][System.IO.Directory]::CreateDirectory($Out)
$Files = @('System.Private.CoreLib.dll','System.Runtime.dll','System.Collections.dll',
           'System.Linq.dll','Assembly-CSharp.dll','UnityStubs.dll','Waylith.dll',
           'Waylith.UnityCompat.dll','netstandard.dll','mscorlib.dll',
           'Mods\Harmony\Assemblies\0Harmony.dll')
$References = foreach ($File in $Files) { '/r:' + (Join-Path $Game $File) }
& $Compiler /nologo /nostdlib+ /noconfig /target:library /langversion:latest /deterministic+ /optimize+ /utf8output /codepage:65001 @References ("/out:" + (Join-Path $Out 'HSKVileSaveOrder.dll')) (Join-Path $PSScriptRoot 'SaveOrder.cs')
if ($LASTEXITCODE -ne 0) { throw "Compiler returned $LASTEXITCODE" }
