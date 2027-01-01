$ErrorActionPreference='Stop'
$refs='System.Numerics.Vectors','System.Drawing.Common','System.Drawing.Primitives','System.Collections','System.Linq','System.Runtime','System.ComponentModel.Primitives','System.Private.Windows.Core','System.Windows.Extensions','System.Private.Windows.GdiPlus','System.Runtime.InteropServices'
Add-Type -ReferencedAssemblies $refs -Path "$PSScriptRoot\Art.cs","$PSScriptRoot\Benches.cs","$PSScriptRoot\Helmet.cs"
[KurinWorkshop]::Build("$PSScriptRoot\Art")


