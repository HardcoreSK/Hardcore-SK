using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Verse;

namespace HskLocal;

// These are personal and place names, never defNames, load IDs or arbitrary UI strings.
internal static class RussianNameLexicon
{
    private static readonly Dictionary<string,string> Personal = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string,string> Groups = new(StringComparer.OrdinalIgnoreCase)
    {
        ["concord"]="Союз", ["union"]="Союз", ["nation"]="Народ", ["confederacy"]="Конфедерация",
        ["confederation"]="Конфедерация", ["alliance"]="Альянс", ["covenant"]="Завет", ["treaty"]="Договор",
        ["pact"]="Пакт", ["coalition"]="Коалиция", ["federation"]="Федерация", ["league"]="Лига",
        ["compact"]="Соглашение", ["accord"]="Согласие", ["amalgamation"]="Объединение", ["unification"]="Единство",
        ["tribe"]="Племя", ["clan"]="Клан", ["house"]="Дом", ["kingdom"]="Королевство",
        ["empire"]="Империя", ["republic"]="Республика", ["horde"]="Орда", ["band"]="Банда",
        ["brotherhood"]="Братство", ["order"]="Орден", ["company"]="Компания", ["syndicate"]="Синдикат",
        ["town"]="Город", ["village"]="Деревня", ["fort"]="Форт", ["port"]="Порт", ["city"]="Город",
        ["outpost"]="Аванпост", ["colony"]="Колония", ["camp"]="Лагерь", ["station"]="Станция",
        ["bay"]="Залив", ["lake"]="Озеро", ["mount"]="Гора", ["island"]="Остров", ["sea"]="Море",
        ["river"]="Река", ["ocean"]="Океан", ["forest"]="Лес", ["valley"]="Долина", ["desert"]="Пустыня"
    };
    private static readonly Regex Token = new(
        @"<[^>]*>|\((?:\*|/)[^)]*\)|%%[^%]*%%|\[[^\]]*\]|\{[^}]*\}|[\p{L}\p{M}]+", RegexOptions.CultureInvariant);
    private static readonly Regex Roman = new(@"^(?:X{0,3}(?:IX|IV|V?I{0,3})|XL|L|C|D|M)$");
    private static readonly Regex Marked = new(
        @"(?<a><color=#D09B61(?:FF)?>|\(\*Name\))(?<s>[^<()\r\n]+)(?<b></color>|\(/Name\))", RegexOptions.IgnoreCase);
    private static readonly (string latin,string ru)[] Pairs =
    {
        ("shch","щ"),("sch","ш"),("tch","ч"),("dge","дж"),("igh","ай"),("eigh","ей"),
        ("zh","ж"),("sh","ш"),("ch","ч"),("kh","х"),("ts","ц"),("ph","ф"),("th","т"),
        ("ck","к"),("qu","кв"),("wh","у"),("ee","и"),("oo","у"),("ou","у"),("ai","ай"),
        ("ay","ей"),("ei","ей"),("ey","и"),("oy","ой"),("au","ау"),("ia","ия"),
        ("ya","я"),("ye","е"),("yu","ю"),("yo","ё"),("ja","я"),("ju","ю")
    };

    internal static void Load(string root)
    {
        foreach(string row in File.ReadLines(Path.Combine(root,"Source","RussianPersonalNames.tsv")))
        {
            if(row.Length==0 || row.StartsWith("#",StringComparison.Ordinal))continue;
            string[] pair=row.Split('\t');
            if(pair.Length==2 && pair[1].Length>0) Personal[pair[0]]=pair[1];
            else Log.Warning("[HSK names] Invalid dictionary row: "+row);
        }
    }

    private static bool Latin(char ch) => (ch>='A' && ch<='Z') || (ch>='a' && ch<='z') ||
        (ch>=0xc0 && ch<=0x024f) || (ch>=0x1e00 && ch<=0x1eff);
    internal static bool Needs(string value)
    {
        if(value!=null) foreach(char c in value) if(Latin(c)) return true;
        return false;
    }

    // Only fix confusable Latin letters inside otherwise Cyrillic words.
    private static string Mixed(string v)
    {
        const string src="ABCEHKMOPTXaceopxy";
        const string dst="АВСЕНКМОРТХасеорху";
        var s=new StringBuilder(v.Length);
        foreach(char ch in v)
        {
            int i=src.IndexOf(ch);
            s.Append(i<0?ch:dst[i]);
        }
        return s.ToString();
    }

    private static string Transcribe(string word)
    {
        string normalized=word.ToLowerInvariant().Replace("ł","л").Replace("æ","э").Replace("œ","ё")
            .Replace("ø","ё").Replace("ß","сс").Replace("ç","с").Replace("đ","д").Replace("ð","д")
            .Replace("þ","т").Replace("ı","и").Replace("č","ч").Replace("š","ш").Replace("ž","ж")
            .Replace("ñ","нь").Replace("ğ","г").Replace("ş","ш").Replace("ü","ю").Replace("ö","ё");
        var folded=new StringBuilder();
        foreach(char c in normalized.Normalize(NormalizationForm.FormD))
            if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)folded.Append(c);
        string s=folded.ToString();
        if(Personal.TryGetValue(s,out var known))return known;
        var result=new StringBuilder();
        for(int i=0;i<s.Length;i++)
        {
            char c=s[i];
            char next=i+1<s.Length?s[i+1]:'\0';
            bool matched=false;
            foreach(var pair in Pairs)
            {
                if(c!=pair.latin[0] || i+pair.latin.Length>s.Length ||
                    string.CompareOrdinal(s,i,pair.latin,0,pair.latin.Length)!=0)continue;
                result.Append(pair.ru);
                i+=pair.latin.Length-1;
                matched=true;
                break;
            }
            if(matched)continue;
            result.Append(c switch
            {
                'a'=>"а", 'b'=>"б", 'c'=>next is 'e' or 'i' or 'y'?"с":"к", 'd'=>"д",
                'e'=>i==0?"э":"е", 'f'=>"ф", 'g'=>"г", 'h'=>"х", 'i'=>"и",
                'j'=>"дж", 'k'=>"к", 'l'=>"л", 'm'=>"м", 'n'=>"н", 'o'=>"о",
                'p'=>"п", 'q'=>"к", 'r'=>"р", 's'=>"с", 't'=>"т", 'u'=>"у", 'v'=>"в",
                'w'=>"в", 'x'=>"кс", 'y'=>i>0 && "aeiou".Contains(s[i-1])?"й":"и", 'z'=>"з",
                _=>c.ToString()
            });
        }
        if(result.Length>0) result[0]=char.ToUpperInvariant(result[0]);
        return result.ToString();
    }

    private static string Word(string w, bool world)
    {
        if(!char.IsLetter(w[0]) || !Needs(w) || Roman.IsMatch(w))return w;
        if(world && w.Length>=2 && w.Length<=4 && Regex.IsMatch(w,"^[A-Z]+$"))
            return Transcribe(w).ToUpperInvariant();
        if(world && Groups.TryGetValue(w,out var group)) return group;
        if(Personal.TryGetValue(w,out var name))return name;
        foreach(char c in w)
            if(c>='А' && c<='я' || c=='Ё' || c=='ё')
            {
                string mixed=Mixed(w);
                return Needs(mixed)?Transcribe(mixed):mixed;
            }
        return Transcribe(w);
    }

    internal static string Name(string value, bool world=false)
    {
        if(!Needs(value))return value;
        if(!world && Personal.TryGetValue(value,out var exact))return exact;
        return Token.Replace(value,m=>Word(m.Value,world));
    }

    // Old quest titles and letters store resolved text. Never run phonetic
    // conversion on unmarked prose, technical codes, symbols or XML attributes.
    internal static string Text(string value)
    {
        if(!Needs(value))return value;
        // HSK event summaries sometimes serialize passions by enum name.
        // A pawn named Major in the same letter must still read as Майор.
        if(value.Contains("Навыки"))
        {
            int i=value.IndexOf("Навыки",StringComparison.Ordinal);
            value=value.Substring(0,i)+value.Substring(i).Replace("(Major)","(горячий интерес)")
                .Replace("(Minor)","(интерес)").Replace("(None)","(без интереса)");
        }
        value=Marked.Replace(value,m=>m.Groups["a"].Value+Name(m.Groups["s"].Value)+m.Groups["b"].Value);
        return Token.Replace(value,m=>{
            string word=m.Value;
            if(!char.IsUpper(word[0]) || !Latin(word[0]) || Roman.IsMatch(word))return word;
            int i=m.Index, end=i+word.Length;
            if(i>0 && (value[i-1]=='_' || char.IsDigit(value[i-1])) ||
                end<value.Length && (value[end]=='_' || char.IsDigit(value[end])))return word;
            if(word=="Concord")return "Союз";
            if(word=="Nation" && end<value.Length && value[end]==' ')return "Народ";
            return Personal.TryGetValue(word,out var replacement)?replacement:word;
        });
    }
}
