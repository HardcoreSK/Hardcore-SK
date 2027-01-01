# Windows, PowerShell 7. Original mechanoid cluster sprites for Royalty.
param([string]$Output = "$PSScriptRoot\..\..\Textures", [string]$Preview)
$ErrorActionPreference = 'Stop'
if (-not ('ImperialCluster' -as [type])) {
    $refs = 'System.Drawing.Common','System.Drawing.Primitives','System.Collections','System.Linq','System.Runtime','System.ComponentModel.Primitives','System.Private.Windows.Core','System.Windows.Extensions','System.Private.Windows.GdiPlus','System.Runtime.InteropServices'
    Add-Type -ReferencedAssemblies $refs -Path (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
}
[ImperialCluster]::Build([IO.Path]::GetFullPath($Output), $Preview)
