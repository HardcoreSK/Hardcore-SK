# Run in a new PowerShell 7 process. The output must be empty or absent.
param(
    [string]$Sources=(Join-Path $PSScriptRoot '..\Sources'),
    [string]$Output=(Join-Path $PSScriptRoot '..\Rebuilt'),
    [switch]$Draw
)
$ErrorActionPreference='Stop'
if ($Draw) { & "$PSScriptRoot\Draw.ps1" }
python -B "$PSScriptRoot\Package.py" "$Sources" "$Output"
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
python -B "$PSScriptRoot\Verify.py" "$Output"
if ($LASTEXITCODE -ne 0) {throw 'Verification failed'}
