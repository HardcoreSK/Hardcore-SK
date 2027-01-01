# Rebuild the 44 original Biotech controls in the local mod. No game assets needed.
param([string] $PreviewDirectory)
$ErrorActionPreference = 'Stop'
$refs = @('System.Drawing.Common','System.Drawing.Primitives','System.Collections','System.Linq','System.Runtime','System.ComponentModel.Primitives','System.Private.Windows.Core','System.Windows.Extensions','System.Private.Windows.GdiPlus','System.Runtime.InteropServices')
Add-Type -Path (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName -ReferencedAssemblies $refs
$mod = (Resolve-Path -LiteralPath "$PSScriptRoot\..\..").ProviderPath
[BioControls]::Build($mod,$PreviewDirectory)


