# Build-time sprite renderer. There is no assembly in the distributed mod.
param([string]$CoreTextures = "$PSScriptRoot\..\..\..\..\Mods\Core_SK\Textures")
$ErrorActionPreference = 'Stop'
$refs = @('System.Drawing.Common','System.Drawing.Primitives','System.Collections','System.Linq','System.Runtime','System.Xml.ReaderWriter','System.Xml.XDocument','System.ComponentModel.Primitives','System.Private.Windows.Core','System.Windows.Extensions','System.Private.Windows.GdiPlus','System.Runtime.InteropServices')
Add-Type -Path (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName -ReferencedAssemblies $refs
[Atelier]::Build((Resolve-Path "$PSScriptRoot\..").Path,(Resolve-Path $CoreTextures).Path)
