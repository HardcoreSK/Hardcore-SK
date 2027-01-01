using System;
using System.Linq;
using CombatExtended;
using RimWorld;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using HarmonyLib;
using Verse;

namespace HskWorkshop;
internal static class Quivers {
    internal static void Init(Harmony h){
        h.Patch(AccessTools.Method(typeof(PawnGenerator),"GenerateNewPawnInternal"),
            postfix:new HarmonyMethod(typeof(Quivers),nameof(Supply)){priority=Priority.Last});
    }
    // CE gives random special ammunition to ordinary escorts. Standardise only
    // newly generated Kiiro archers, leaving veterans and player equipment alone.
    static readonly ConditionalWeakTable<Game,HashSet<string>> names=new();
    static void Supply(Pawn __result,ref PawnGenerationRequest __0){
        // Personal CE loadout identifiers include the nickname. During setup,
        // disambiguate only freshly generated Kiiro player starters. Never
        // change an existing pawn, user's edit, or any Combat Extended data.
        if(__0.Context==PawnGenerationContext.PlayerStarter && Current.Game!=null && Find.GameInitData!=null
           && __result?.kindDef?.defName=="Kiiro_Colonist" && __result.Name is NameTriple original){
            var used=names.GetOrCreateValue(Current.Game);
            if(!used.Add(original.Nick)){
                string nick=original.First;
                if(!used.Add(nick)){
                    nick=original.First+" "+original.Last;
                    for(int i=2;!used.Add(nick);i++)nick=original.First+" "+original.Last+" "+i;
                }
                __result.Name=new NameTriple(original.First,nick,original.Last);
                Log.Message("[HSK FieldKit] distinct starter nickname for "+__result.ThingID);
            }
        }
        var pawn=__result;
        if(pawn?.Faction?.IsPlayer!=false||pawn.Spawned||pawn.inventory==null)return;
        if(pawn.kindDef?.defName is "Kiiro_Guerrilla" or "Kiiro_GuerrillaCaptain" or "Kiiro_GuerrillaMedic"
            or "Kiiro_GuerrillaSniper" or "Kiiro_WoundedSoldier" or "Kiiro_SCS"
            or "Kiiro_SCSSniper" or "Kiiro_SCSSmokeMaker"){
            Reserve(pawn);
            return;
        }
        if(pawn.kindDef?.defName is not ("Kiiro_Towner" or "Kiiro_Militia" or "Kiiro_MilitiaIII" or "Kiiro_MilitiaIV" or "Kiiro_MilitiaV"))return;
        var mag=pawn.equipment?.Primary?.TryGetComp<CompAmmoUser>();
        var basis=mag?.CurAmmoSet?.defName switch {"AmmoSet_Bolt"=>"Ammo_Bolt_Metallic","AmmoSet_Arrow"=>"Ammo_Arrow_Steel",_=>null};
        if(basis==null||mag.CurrentAmmo==null)return;
        var normal=mag.CurAmmoSet.ammoTypes.FirstOrDefault(x=>x.ammo.defName==basis)?.ammo;
        if(normal==null)return;
        var inv=pawn.inventory.innerContainer;
        foreach(var old in inv.Where(t=>t.def!=normal && mag.CurAmmoSet.ammoTypes.Any(x=>x.ammo==t.def)).ToList()){
            var stack=ThingMaker.MakeThing(normal);
            stack.stackCount=old.stackCount;
            if(inv.TryAdd(stack,true))old.Destroy();
            else stack.Destroy();
        }
        if(mag.CurrentAmmo!=normal)mag.ResetAmmoCount(normal);
        pawn.TryGetComp<CompInventory>()?.UpdateInventory();
    }
    // CE sometimes assigns no reserve. Use one reload of ordinary ammunition
    // within CE bulk and mass, never additional grenades or special rounds.
    static void Reserve(Pawn pawn){
        var gun=pawn.equipment?.Primary;
        var mag=gun?.TryGetComp<CompAmmoUser>();
        if(mag?.CurrentAmmo==null||!mag.HasMagazine||mag.CurMagCount<=0||mag.CurAmmoSet==null)return;
        var ammo=mag.CurAmmoSet.ammoTypes;
        var bag=pawn.inventory.innerContainer;
        if(bag.Any(t=>ammo.Any(a=>a.ammo==t.def)))return;
        var plain=ammo.FirstOrDefault(a=>a.ammo.defName.EndsWith("_FMJ",StringComparison.Ordinal)
            ||a.ammo.defName=="Ammo_12Gauge_Buck")?.ammo;
        var inventory=pawn.TryGetComp<CompInventory>();
        if(plain==null||inventory==null)return;
        var reload=ThingMaker.MakeThing(plain);
        reload.stackCount=Math.Min(mag.CurMagCount,plain.stackLimit);
        inventory.UpdateInventory();
        if(inventory.CanFitInInventory(reload,out int count)&&count>0){
            reload.stackCount=Math.Min(count,reload.stackCount);
            if(bag.TryAdd(reload,true)){inventory.UpdateInventory();return;}
        }
        if(!reload.Destroyed)reload.Destroy();
    }
}
