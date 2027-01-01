using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskAnty;

// Based on the 1.7 serializer check in Ratkin31/Explosion. Verse already
// serializes these four fields. Leave every other CE source and field alone.
[StaticConstructorOnStartup]
internal static class AntyExplosion
{
    static AntyExplosion()
    {
        if (VersionControl.CurrentMajor!=1 || VersionControl.CurrentMinor!=7) return;
        var method=AccessTools.DeclaredMethod(typeof(ExplosionCE), nameof(Explosion.ExposeData));
        if (method==null) return;
        new Harmony("hsk.anty.ce.explosionsave17").Patch(method, transpiler:
            new HarmonyMethod(typeof(AntyExplosion),nameof(Guard)){
                after=new[]{"hsk.ratkin.ce.explosionsave17"}, priority=Priority.Last
            });
    }

    private static bool OurPayload(ExplosionCE blast)
    {
        var def=blast.projectile ?? blast.weapon;
        return string.Equals(def?.modContentPack?.PackageIdPlayerFacing,
            "roo.antyracemod",StringComparison.OrdinalIgnoreCase);
    }

    // Only match a complete block of duplicate Look calls directly following the
    // base serializer and existing race-specific guards. Fail closed on IL changes.
    private static IEnumerable<CodeInstruction> Guard(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code=instructions.ToList();
        var original=AccessTools.DeclaredMethod(typeof(Explosion),nameof(Explosion.ExposeData));
        int pos=code.FindIndex(i=>i.Calls(original))+1;
        if(pos==0) return code;
        var branches=new List<Label>();
        while(pos+2<code.Count && code[pos].opcode==OpCodes.Ldarg_0 &&
            code[pos+1].opcode==OpCodes.Call && code[pos+1].operand is MethodInfo m && m.ReturnType==typeof(bool)
            && code[pos+2].opcode==OpCodes.Brtrue && code[pos+2].operand is Label label)
        {
            branches.Add(label);
            pos+=3;
        }
        int start=pos;
        foreach(var name in new[]{"startTick","cellsToAffect","damagedThings","addedCellsAffectedOnlyByDamage"})
        {
            int from=pos;
            var expected=name=="startTick"?typeof(Scribe_Values):typeof(Scribe_Collections);
            while(pos<code.Count && !(code[pos].operand is MethodInfo call &&
                call.DeclaringType==expected && call.Name=="Look"))pos++;
            if(pos>=code.Count) return code;
            var part=code.GetRange(from,++pos-from);
            if(part.Count(i=>i.opcode==OpCodes.Ldstr)!=1 || !part.Any(i=>i.LoadsConstant(name)) ||
                !part.Any(i=>i.opcode==OpCodes.Ldflda && i.operand is FieldInfo f &&
                    f.DeclaringType==typeof(Explosion) && f.Name==name) ||
                part.Any(i=>i.blocks.Count!=0 || i.labels.Count!=0 || i.opcode.FlowControl==FlowControl.Branch ||
                    i.opcode.FlowControl==FlowControl.Cond_Branch)) return code;
        }
        if(pos>=code.Count || branches.Any(b=>!code[pos].labels.Contains(b))) return code;
        var end=generator.DefineLabel();
        code[pos].labels.Add(end);
        code.InsertRange(start,new[]{
            new CodeInstruction(OpCodes.Ldarg_0),
            CodeInstruction.Call(typeof(AntyExplosion),nameof(OurPayload)),
            new CodeInstruction(OpCodes.Brtrue,end)
        });
        return code;
    }
}
