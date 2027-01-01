# Rebuild only this hall set. PowerShell 7 on Windows. The game loads PNGs, not an assembly.
param([string]$Output = "$PSScriptRoot\..\..\Textures", [string]$Preview)
$ErrorActionPreference = 'Stop'
if (-not ('ImperialHall' -as [type])) {
    $refs = 'System.Drawing.Common','System.Drawing.Primitives','System.Collections','System.Linq','System.Runtime','System.ComponentModel.Primitives','System.Private.Windows.Core','System.Windows.Extensions','System.Private.Windows.GdiPlus','System.Runtime.InteropServices'
    Add-Type -ReferencedAssemblies $refs -Path (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
}
[ImperialHall]::Build([IO.Path]::GetFullPath($Output), $Preview)
