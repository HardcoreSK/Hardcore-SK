using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Verse;

namespace HskLocal;

// These are forms of a displayed name. Never pass them to Pawn.Name or to a name generator.
internal enum NameCase { Nominative, Genitive, Dative, Accusative, Instrumental, Prepositional }

internal static class RussianNameCases
{
    private static readonly Regex Part=new(@"[А-ЯЁа-яё]+(?:['’][А-ЯЁа-яё]+)*");
    private static readonly Regex Safe=new(@"^[А-ЯЁа-яё '’«»""‑-]+$");
    private static readonly Regex Adjective=new(@"(ый|чий|жий|щий|нний|жний|шний|зний|кий|гий|хий|шой|ской|цкой|ной|той|дой|бой|лой|зой|вой)$");

    internal static string Form(string name,Gender gender,NameCase form)
    {
        if(form==NameCase.Nominative || string.IsNullOrEmpty(name) || !Safe.IsMatch(name))return name;
        // A nickname that is a title agrees with its head noun, regardless of the owner.
        if(name is "Майор" or "Усатый Кондуктор")gender=Gender.Male;
        return Part.Replace(name,m=>{
            if(m.Length<2 || !char.IsUpper(m.Value[0]))return m.Value;
            return Word(m.Value,gender,form,m.Index>0 && name[m.Index-1]==' ');
        });
    }

    private static string Word(string word,Gender gender,NameCase form,bool surname)
    {
        string w=word.ToLowerInvariant();
        if(w is "коала" or "дюма" or "гарсиа" or "золя")return word;
        string stem=word.Substring(0,word.Length-1);
        char end=w[w.Length-1],prev=w[w.Length-2];
        string Pick(string gen,string dat,string acc,string ins,string prep) => form switch
        {
            NameCase.Genitive=>gen, NameCase.Dative=>dat, NameCase.Accusative=>acc,
            NameCase.Instrumental=>ins, NameCase.Prepositional=>prep, _=>""
        };
        bool Ends(string ending)=>w.EndsWith(ending,StringComparison.Ordinal);
        if(w.Length>3 && Ends("ая") && w is not ("папая" or "мизая" or "микая"))
        {
            string oblique="жшчщ".IndexOf(w[w.Length-3])>=0?"ей":"ой";
            return word.Substring(0,w.Length-2)+(form==NameCase.Accusative?"ую":oblique);
        }
        if(surname && w.Length>4 && (Ends("ова") || Ends("ева") || Ends("ёва") || Ends("ина") || Ends("ына")))
            return stem+(form==NameCase.Accusative?"у":"ой");
        if(end=='а')
        {
            if("еиоуыэю".IndexOf(prev)>=0)return word;
            bool soft="гкхжчшщ".IndexOf(prev)>=0;
            return stem+Pick(soft?"и":"ы","е","у","жчшщц".IndexOf(prev)>=0?"ей":"ой","е");
        }
        if(end=='я')
        {
            string loc=prev=='и' && w.Length>2?"и":"е";
            return stem+Pick("и",loc,"ю",w=="илья"?"ёй":"ей",loc);
        }
        if(gender==Gender.Female && end=='ь' && (w is "любовь" or "осень" or "тень" or "полынь"))
            return stem+Pick("и","и","ь","ью","и");
        if(gender!=Gender.Male)return word;

        if(end=='й' && w.Length>3 && (w=="синий" || Adjective.IsMatch(w)) &&
            w is not ("георгий" or "сергий" or "левкий" or "лукий"))
        {
            bool soft=Ends("ний") || Ends("чий") || Ends("жий") || Ends("щий");
            string ending=soft?Pick("его","ему","его","им","ем"):
                Pick("ого","ому","ого",prev=='и'?"им":"ым","ом");
            return word.Substring(0,w.Length-2)+ending;
        }
        if(end is 'й' or 'ь')return stem+Pick("я","ю","я","ем",Ends("ий")?"и":"е");
        if("бвгджзклмнпрстфхцчшщ".IndexOf(end)<0)return word;
        string root=w switch
        {
            "павел"=>"Павл","пётр"=>"Петр","лев"=>"Льв","пёс"=>"Пс","орёл"=>"Орл",
            "заяц"=>"Зайц","волчок"=>"Волчк","уголёк"=>"Угольк","огонёк"=>"Огоньк", _=>word
        };
        string instrumental=surname && (Ends("ов") || Ends("ев") || Ends("ёв") || Ends("ин") || Ends("ын"))
            ?"ым": "жчшщц".IndexOf(end)>=0 && !Ends("ич")?"ем":"ом";
        return root+Pick("а","у","а",instrumental,"е");
    }
}
