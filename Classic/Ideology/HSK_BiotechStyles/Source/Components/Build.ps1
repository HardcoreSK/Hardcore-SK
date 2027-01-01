# Windows, PowerShell 7. Biotech gene sockets, capsules, chips and subcores.
param([string]$Output = "$PSScriptRoot\..\..\Textures", [string]$Preview)
$ErrorActionPreference = 'Stop'
if (-not ('BiotechParts' -as [type])) {
    $refs = 'System.Numerics.Vectors','System.Drawing.Common','System.Drawing.Primitives','System.Collections','System.Linq','System.Runtime','System.ComponentModel.Primitives','System.Private.Windows.Core','System.Windows.Extensions','System.Private.Windows.GdiPlus','System.Runtime.InteropServices'
    Add-Type -ReferencedAssemblies $refs -Path (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
}
[BiotechParts]::Build([IO.Path]::GetFullPath($Output), $Preview)
