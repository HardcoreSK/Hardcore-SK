using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.Grammar;
using Lex = HskLocal.RussianNameLexicon;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class RussianNames
{
    static RussianNames()
    {
        if(LanguageDatabase.activeLanguage?.folderName.Split(' ')[0]!="Russian") return;
        var mod=LoadedModManager.RunningModsListForReading.First(m=>m.PackageId.Equals("hsk.local.russiannames",StringComparison.OrdinalIgnoreCase));
        Lex.Load(mod.RootDir);
        var h=new Harmony("hsk.custom.russiannames");
        HarmonyMethod Patch(string name)=>new HarmonyMethod(typeof(RussianNames),name);
        // Keep the original bio, hediff references, relation IDs and HAR name generators intact.
        // Clone before assignment: a solid backstory can share its NameTriple with other games.
        h.Patch(AccessTools.PropertySetter(typeof(Pawn),"Name"),prefix:Patch(nameof(Assign)));
        h.Patch(AccessTools.Method(typeof(PawnBioAndNameGenerator),"GeneratePawnName"),postfix:Patch(nameof(Generated)));
        h.Patch(AccessTools.Method(typeof(PawnBioAndNameGenerator),"GenerateFullPawnName"),postfix:Patch(nameof(Generated)));
        h.Patch(AccessTools.PropertyGetter(typeof(Name),"UsedThisGame"),prefix:Patch(nameof(Used)));
        foreach(string method in new[]{"NameWordIsUsed","NameSingleIsUsed"})
            h.Patch(AccessTools.Method(typeof(NameUseChecker),method),prefix:Patch(nameof(UsedWord)));
        h.Patch(AccessTools.Method(typeof(NameTriple),"ExposeData"),postfix:Patch(nameof(LoadTriple)));
        h.Patch(AccessTools.Method(typeof(NameSingle),"ExposeData"),postfix:Patch(nameof(LoadSingle)));
        h.Patch(AccessTools.Method(typeof(Pawn_StoryTracker),"ExposeData"),postfix:Patch(nameof(BirthName)));
        h.Patch(AccessTools.Method(typeof(NameGenerator),"GenerateName",
            new[]{typeof(GrammarRequest),typeof(Predicate<string>),typeof(bool),typeof(string),typeof(string)}),
            prefix:Patch(nameof(Validate)),postfix:Patch(nameof(Resolved)));
        h.Patch(AccessTools.Method(typeof(FactionGenerator),"NewGeneratedFaction",
            new[]{typeof(PlanetLayer),typeof(FactionGeneratorParms)}),postfix:Patch(nameof(GeneratedFaction)));
        h.Patch(AccessTools.Method(typeof(SettlementNameGenerator),"GenerateSettlementName"),postfix:Patch(nameof(GeneratedSettlement)));
        h.Patch(AccessTools.Method(typeof(IdeoGenerator),"GenerateIdeo"),postfix:Patch(nameof(GeneratedIdeo)));
        h.Patch(AccessTools.Method(typeof(QuestManager),"Add"),prefix:Patch(nameof(QuestAdded)));
        h.Patch(AccessTools.Method(typeof(LetterStack),"ReceiveLetter",new[]{typeof(Letter),typeof(string),typeof(int),typeof(bool)}),
            prefix:new HarmonyMethod(typeof(RussianNameContext),nameof(RussianNameContext.Received)));
        h.Patch(AccessTools.Method(typeof(Messages),"Message",new[]{typeof(Message),typeof(bool)}),
            prefix:new HarmonyMethod(typeof(RussianNameContext),nameof(RussianNameContext.MessageSent)));
        h.Patch(AccessTools.Method(typeof(ScribeLoader),"InitLoading",new[]{typeof(string)}),
            postfix:new HarmonyMethod(typeof(RussianNameHistory),nameof(RussianNameHistory.LoadHistory)));
    }

    private static Name Local(Name original)
    {
        if(original is NameTriple t && t!=NameTriple.Invalid)
        {
            if(!Lex.Needs(t.First) && !Lex.Needs(t.Last) && !(t.NickSet && Lex.Needs(t.Nick)))return t;
            return new NameTriple(Lex.Name(t.First)??"",t.NickSet?Lex.Name(t.Nick):null,Lex.Name(t.Last)??"");
        }
        if(original is NameSingle s && Lex.Needs(s.Name))return new NameSingle(Lex.Name(s.Name),s.Numerical);
        return original;
    }

    private static void Generated(ref Name __result)=>__result=Local(__result);
    private static void Assign(Pawn __instance,ref Name __0)
    {
        // Player edits to an already named pawn are accepted as entered.
        if(__instance.Name==null) __0=Local(__0);
    }

    // Test a new English bio against the forms already visible on the map.
    private static bool Used(Name __instance,ref bool __result)
    {
        var mapped=Local(__instance);
        if(ReferenceEquals(__instance,mapped))return true;
        foreach(var n in NameUseChecker.AllPawnsNamesEverUsed)
            if(n.ConfusinglySimilarTo(mapped)){__result=true;return false;}
        __result=false;
        return false;
    }
    private static void UsedWord(ref string __0)=>__0=Lex.Name(__0);

    // LoadingVars precedes cross references and insertion into collections.
    // These hooks also see dead, travelling, mothballed and off-map pawns and tales.
    private static void LoadTriple(NameTriple __instance, ref string ___firstInt,ref string ___nickInt,ref string ___lastInt)
    {
        if(Scribe.mode!=LoadSaveMode.LoadingVars)return;
        if(!Lex.Needs(___firstInt) && !Lex.Needs(___lastInt) && !Lex.Needs(___nickInt))return;
        // The implicit short name is selected by hashing the original spelling.
        if(string.IsNullOrEmpty(___nickInt) && !string.IsNullOrEmpty(___firstInt) && !string.IsNullOrEmpty(___lastInt))
            ___nickInt=__instance.Nick;
        ___firstInt=Lex.Name(___firstInt);
        ___nickInt=Lex.Name(___nickInt);
        ___lastInt=Lex.Name(___lastInt);
    }
    private static void LoadSingle(ref string ___nameInt)
    {
        if(Scribe.mode==LoadSaveMode.LoadingVars)___nameInt=Lex.Name(___nameInt);
    }
    private static void BirthName(Pawn_StoryTracker __instance)
    {
        if(Scribe.mode==LoadSaveMode.LoadingVars)__instance.birthLastName=Lex.Name(__instance.birthLastName);
    }

    private static bool IsPlace(string id)
    {
        return id.StartsWith("NamerFaction",StringComparison.Ordinal) ||
               id.StartsWith("NamerSettlement",StringComparison.Ordinal) ||
               id.StartsWith("NamerInitialSettlement",StringComparison.Ordinal) ||
               id.StartsWith("NamerTrader",StringComparison.Ordinal) ||
               id is "NamerWorld" or "NamerMountainRange" or "NamerArchipelago" or "NamerIsland"
                   or "NamerPeninsula" or "NamerBay" or "NamerLake" or "NamerSea" or "NamerOcean"
                   or "NamerDesert" or "NamerSwamp" or "NamerTropicalRainforest" or "NamerForest"
                   or "NamerBorealForest" or "NamerAridShrubland" or "NamerIceSheet" or "NamerTundra"
                   or "NamerMeteoriteCrater" or "NamerArtificialChannel" or "NamerVolcano";
    }

    // Do not touch weapon names, book titles or arbitrary grammar requests.
    private static void Validate(GrammarRequest request,string rootKeyword,ref Predicate<string> validator,out int __state)
    {
        __state=0;
        if(rootKeyword=="questName" && RimWorld.QuestGen.QuestGen.Working)
        {
            __state=3;
            var validate=validator;
            if(validate!=null)validator=text=>validate(RussianNameContext.GeneratedTitle(text));
            return;
        }
        var includes=request.IncludesAllowNull;
        if(includes==null || includes.Count==0)return;
        string id=includes[0]?.defName;
        if(id==null)return;
        if(IsPlace(id))__state=2;
        else if(id.StartsWith("NamerPerson",StringComparison.Ordinal) || id.StartsWith("NamerAnimal",StringComparison.Ordinal)
            || id.StartsWith("NamerDeity",StringComparison.Ordinal) || id.StartsWith("NamerIdeo",StringComparison.Ordinal))__state=1;
        if(__state==0 || validator==null)return;
        var check=validator;
        bool place=__state==2;
        validator=text=>check(Lex.Name(text,place));
    }
    private static void Resolved(int __state,ref string __result)
    {
        if(__state==3)__result=RussianNameContext.GeneratedTitle(__result);
        else if(__state!=0)__result=Lex.Name(__result,__state==2);
    }
    private static void GeneratedSettlement(ref string __result)=>__result=Lex.Name(__result,true);
    private static void GeneratedFaction(Faction __result)
    {
        if(__result?.def!=null && !__result.IsPlayer && __result.HasName)__result.Name=Lex.Name(__result.Name,true);
    }
    private static void GeneratedIdeo(Ideo __result)
    {
        if(__result==null || __result.initialPlayerIdeo)return;
        __result.name=Lex.Name(__result.name);
        __result.adjective=Lex.Name(__result.adjective);
        __result.memberName=Lex.Name(__result.memberName);
        __result.MakeMemeberNamePluralDirty();
        __result.description=RussianNameHistory.Lore(__result.description);
        __result.descriptionTemplate=RussianNameHistory.Lore(__result.descriptionTemplate);
        if(__result.foundation is IdeoFoundation_Deity foundation)
            foreach(var deity in foundation.DeitiesListForReading)deity.name=Lex.Name(deity.name);
    }
    private static void QuestAdded(Quest quest)
    {
        if(quest==null || quest.hidden || quest.hiddenInUI)return;
        quest.name=Lex.Text(quest.name);
        string desc=quest.description.RawText;
        string localized=Lex.Text(desc);
        if(localized!=desc)quest.description=localized;
        RussianNameContext.NewQuest(quest);
    }
}
