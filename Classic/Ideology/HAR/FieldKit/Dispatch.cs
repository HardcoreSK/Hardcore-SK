using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Verse;
// Optional host component. Effective only for one startup of the selected HSK profile.
internal static class StartupHook{
 public static void Initialize(){
   if(!string.Equals(Path.GetFileName(Environment.ProcessPath),"RimWorld.exe",StringComparison.OrdinalIgnoreCase))return;
   AppDomain.CurrentDomain.AssemblyLoad+=Arrived;
 }
 static void Arrived(object sender,AssemblyLoadEventArgs e){
   if(e.LoadedAssembly.GetName().Name!="CombatExtended") return;
   AppDomain.CurrentDomain.AssemblyLoad-=Arrived;
   try{Route();}catch(Exception ex){Console.WriteLine("[HSK version] failed "+ex);}
 }
 static void Route(){
   var packs=LoadedModManager.RunningModsListForReading;
   if(!packs.Any(p=>p.PackageId=="hsk.local.fieldkit")||RimWorld.VersionControl.CurrentVersionStringWithoutBuild!="1.7")return;
   foreach(var pack in packs.Where(p=>p.PackageId=="ancot.ancotlibrary"||p.PackageId=="ancot.kiirorace")){
      var path=Path.Combine(pack.RootDir,"1.6");
      var updated=Path.Combine(pack.RootDir,"1.7");
      var list=pack.foldersToLoadDescendingOrder;
      var next=list.Select(x=>x==path||x.StartsWith(path+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)?updated+x.Substring(path.Length):x).ToArray();
      if(!next.Contains(updated)||next.Any(x=>!Directory.Exists(x))||pack.assemblies.loadedAssemblies.Count>0) continue;
      for(int i=0;i<list.Count;i++)list[i]=next[i];
      Console.WriteLine("[HSK version] "+pack.PackageId+" "+string.Join(" ",list));
   }
 }
}

