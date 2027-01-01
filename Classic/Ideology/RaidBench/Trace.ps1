param([Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Tag,[int]$Seconds=15)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$case="$root\$Tag"
$end=[DateTime]::Now.AddMinutes(6)
while (!(Test-Path "$case\proof.txt") -or !(Select-String -Path "$case\proof.txt" -Pattern '^PROFILE' -Quiet)){
    if ([DateTime]::Now -gt $end -or ((Test-Path "$case\proof.txt") -and (Select-String -Path "$case\proof.txt" -Pattern '^DONE' -Quiet))){throw 'No trace window'}
    Start-Sleep -Milliseconds 100
}
$idLab=[int](Get-Content "$case\id.txt")
$exe="$root\lab\RimWorld.exe"
if ((Get-Process -Id $idLab).Path -ne $exe -or $exe -ne 'G:\MyPrograms\HSK-Integration17\Raid540\lab\RimWorld.exe'){throw "Unexpected process"}
$d="$root\tools"
& "$d\dotnet\dotnet.exe" "$d\trace\tools\net8.0\any\dotnet-trace.dll" collect --process-id $idLab --duration "00:00:00:$Seconds" -o "$case\cpu.nettrace" --format Speedscope --profile dotnet-sampled-thread-time,dotnet-common > "$case\trace.log"
Get-Content "$case\trace.log" -Tail 6
Get-Item "$case\cpu*" | Select-Object Name,Length
