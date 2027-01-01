using CombatExtended;
using Verse;

namespace HskWorkshop;
// The magazine is paid for in the pack's work order or the construction bill.
// A save load, reinstallation or subsequent spawn must never supply another.
public sealed class FactoryLoad : ThingComp {
    bool issued;
    public override void PostSpawnSetup(bool respawningAfterLoad) {
        base.PostSpawnSetup(respawningAfterLoad);
        if(issued || respawningAfterLoad) return;
        issued=true;
        var mag=(parent as Building_TurretGunCE)?.CompAmmo;
        if(mag?.CurAmmoSet?.ammoTypes?.Count>0 && mag.CurMagCount==0){
            mag.ResetAmmoCount(mag.CurAmmoSet.ammoTypes[0].ammo);
        }
    }
    public override void PostExposeData(){
        base.PostExposeData();
        Scribe_Values.Look(ref issued,"HSKF_factoryLoad",true);
    }
}
