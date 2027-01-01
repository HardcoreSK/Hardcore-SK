$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$references=@('System.Drawing.Common','System.Drawing.Primitives','System.Private.Windows.Core','System.Private.Windows.GdiPlus','System.ComponentModel.Primitives','System.Runtime','System.Collections','System.Linq','System.IO.FileSystem','System.Numerics.Vectors','System.ComponentModel.TypeConverter','System.ObjectModel') | ForEach-Object {"$PSHOME\$_.dll"}
Add-Type -Path "$PSScriptRoot\Style.cs" -ReferencedAssemblies $references
[LunaArt]::Build("$PSScriptRoot\Style")
