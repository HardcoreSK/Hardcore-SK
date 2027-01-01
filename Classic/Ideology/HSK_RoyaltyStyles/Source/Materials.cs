using System;
using UnityEngine;
using static System.MathF;

namespace HskRoyal;

// Draw in local sprite space. All numbers used for distances are relative to the visible
// sprite, never the canvas: a worn item, its body variants and the dropped item have
// different margins. In-game material and faction colour still come from the original masks.
internal static class Style
{
    internal static bool IsMask(string path)
    {
        foreach (var suffix in new[] { "_m", "_northm", "_southm", "_eastm", "_westm" })
            if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static byte Byte(float value) => (byte)Math.Clamp((int)(value + .5f), 0, 255);
    private static float Sat(float value) => Math.Clamp(value, 0f, 1f);
    private static float Band(float x, float width) => Sat(1 - Abs(x)/width);
    private static readonly int[] CarveAxes={0,1,2,3};
    private static float Sq(float x) => x*x;
    private static float Frac(float x) => x - Floor(x);
    private static float Luma(Color32 c) => (c.r*3 + c.g*6 + c.b)*.1f;

    // Integer noise avoids changes to the game RNG and to save reproducibility.
    private static float Grain(int x, int y)
    {
        uint h = unchecked((uint)x*0x9E3779B1u + (uint)y*0x85ebca77u);
        h ^= h >> 16;
        h = unchecked(h*0x7feb352du);
        return (h & 1023)/1023f - .5f;
    }

    private static Color32 Tint(Color32 c, float r, float g, float b, float weight)
    {
        float a = Sat(weight);
        return new Color32(Byte(c.r+(r-c.r)*a), Byte(c.g+(g-c.g)*a), Byte(c.b+(b-c.b)*a), c.a);
    }

    // Two chamfer sweeps. Edge distance and its normal drive bevels even on small,
    // asymmetric mechanical parts. Internal ink lines delimit separate plates.
    private static float[] Relief(Color32[] pixels, int w, int h, int cutoff)
    {
        float[] d = new float[pixels.Length];
        for (int i = 0; i < d.Length; i++)
            d[i] = pixels[i].a < 85 || Luma(pixels[i]) < cutoff ? 0f : 1000f;
        for (int step=1; step>=-1; step-=2)
        {
            for (int i=step==1 ? 0 : d.Length-1; i>=0 && i<d.Length; i+=step)
            {
                if (d[i]==0) continue;
                int x = i%w, k = i-step*w;
                bool edge = x==0 || x==w-1 || k<0 || k>=d.Length;
                d[i] = edge ? 1f : Min(d[i], Min(Min(d[k],d[i-step])+1,
                    Min(d[k-1],d[k+1])+1.414214f));
            }
        }
        return d;
    }

    private static void Energy(string path, Color32[] pixels, int w, int h)
    {
        bool warm = path.Contains("Flame") || path.Contains("Solar") || path.Contains("Bestow");
        bool field = path.Contains("Radius") || path.Contains("Scanning");
        bool mono = path.Contains("Flashstorm") || path.Contains("Solar") || path.Contains("Bestow");
        for (int i=0; i<pixels.Length; i++)
        {
            Color32 c = pixels[i];
            if (c.a==0) continue;
            float x = (i%w+.5f)/w-.5f, y = (i/w+.5f)/h-.5f;
            float ridges = .5f + .5f*Cos(6.283185f*(5*x+3*y));
            if (field) ridges = Sat(2*Cos(24*Atan2(y,x))+.75f);
            float light = .975f - ridges*.105f;
            // Keep the channel layout of single-channel effects and preserve every alpha.
            pixels[i] = mono ? new Color32(Byte(c.r*light), Byte(c.g*light), Byte(c.b*light), c.a) :
                new Color32(Byte(c.r*(warm?1.02f:light*.85f)),Byte(c.g*light),
                    Byte(c.b*(warm?light*.74f:1.04f)),c.a);
        }
    }

    public static void Paint(string path, int w, int h, Color32[] pixels)
    {
        if (path.StartsWith("Weather/") || path.StartsWith("Things/Mote/") || path.StartsWith("Things/Ethereal/"))
        {
            Energy(path,pixels,w,h);
            return;
        }
        bool hair = path.Contains("/Hairs/");
        bool cloth = path.Contains("Eltex") || path.Contains("Corset");
        bool plant = path.Contains("/Plant/");
        bool shrine = path.Contains("NatureShrine") || path.Contains("AnimusStone");
        bool wood = path.Contains("_Planks");
        bool building = path.Contains("/Building/");
        bool tool = path.Contains("/Item/");
        bool side = path.EndsWith("_east") || path.EndsWith("_west");
        bool back = path.EndsWith("_north");
        bool head = path.Contains("Helmet") || path.Contains("Skullcap");
        bool pack = path.Contains("Pack");
        bool royal = path.Contains("Prestige") || path.Contains("Samurai");
        bool locust = path.Contains("Locust");
        bool phoenix = path.Contains("Phoenix");
        bool recon = path.Contains("Recon");
        bool marine = path.Contains("Marine");
        bool shield = path.Contains("Broadshield");
        bool fire = path.Contains("Phoenix") || path.Contains("Grenadier");
        bool psychic = path.Contains("Eltex") || path.Contains("Psychic") || path.Contains("Psyfocus");
        bool armor = !building && !hair && !cloth && !plant && !tool;
        int left=w, right=0, bottom=h, top=0;
        for (int i=0; i<pixels.Length; i++)
        {
            if (pixels[i].a<110) continue;
            left=Math.Min(left,i%w); right=Math.Max(right,i%w);
            bottom=Math.Min(bottom,i/w); top=Math.Max(top,i/w);
        }
        if (left>right) return;
        int width=right-left+1, height=top-bottom+1;
        float unit=Max(1,Max(width,height)/100f);
        // A relief map for the natural symbols is sampled from unmodified pixels.
        Color32[] carving=shrine ? (Color32[])pixels.Clone() : null;
        float[] depth=Relief(pixels,w,h,plant?32:shrine?35:hair?72:62);
        for (int row=bottom; row<=top; row++)
        for (int col=left; col<=right; col++)
        {
            int p=row*w+col;
            Color32 c=pixels[p];
            if (c.a==0) continue;
            float u=(col-left+.5f)/width, v=1-(row-bottom+.5f)/height;
            float x=2*u-1, a=Abs(x), d=depth[p]/unit;
            float l=Luma(c);
            if (l<18) continue;
            float n=Grain(col,row);
            float dx=col>0 && col+1<w ? (depth[p+1]-depth[p-1])*.5f : 0;
            float dy=row>0 && row+1<h ? (depth[p+w]-depth[p-w])*.5f : 0;
            float normal=.59f*dx-.77f*dy;
            float bevel=normal*Sat(1-d/6);
            float edge=Sat(1-d/7);
            float light=1, shine=0, cool=0;
            float cyan=0, brass=0, ink=0;
            bool gold = c.r>88 && c.r>c.b*1.6f && c.g>c.b*1.25f && !plant && !wood;
            if (hair)
            {
                // Hair must stay tintable. Follow the curl around the crown and plaits.
                float curl=side ? (.76f-u)*v+.12f*Sin(6*v+u*3) : x*(.44f*v-.21f*v*v);
                float phase=(u-curl+.021f*Sin(7*u+v*5))*51;
                float strand=Sin(phase)+.35f*Sin(2.07f*phase+.3f)+.23f*Sin(4.2f*phase);
                float gleam=Band(v-.24f-.26f*a*a-.045f*Sin(phase),.147f);
                light=.816f-.203f*v-.14f*edge+.158f*bevel+.082f*strand+.187f*gleam;
                shine=12*Band(d-2,.94f)+5*n;
                cool=1.6f;
            }
            else if (plant)
            {
                // Silver-blue sap, darker bark and small highlights along leaf veins.
                bool leaf=c.g>c.r && c.b>c.r;
                bool snow=l>182 && Abs(c.r-c.g)<14;
                float veins=Sin(49*u+9*Sin(5*v)+14*v);
                light=.87f+.18f*bevel-.17f*v+.05f*veins+.07f*n;
                shine=(snow?36:leaf?19:3)+12*Band(d-1.6f,1);
                cool=leaf?19:snow?6:-4;
                if (leaf && l>125) cyan=Sat((l-125)*.008f)*(.31f+.46f*Band(veins-.86f,.21f));
            }
            else if (shrine)
            {
                float groove=Sin(43*v+6*Sin(8*u)+1.4f*Sin(19*u+v*17));
                light=.98f-.24f*v+.31f*bevel-.12f*edge+.063f*n+(wood?.12f*groove:.026f*groove);
                shine=(wood?10:17)*Band(d-2,1.3f)+Max(0,normal)*11;
                cool=wood?-7:8;
                int skip=Math.Clamp((int)(2.6f*unit),2,8);
                if (d>=1.5f && col>=skip && col+skip<w && row>=skip && row+skip<h)
                {
                    float intensity=0;
                    foreach (int dir in CarveAxes)
                    {
                        int offset=dir==0 ? skip : dir==1 ? skip*w : dir==2 ? skip*w+skip : skip*w-skip;
                        float diff=Min(Luma(carving[p-offset])-l,Luma(carving[p+offset])-l);
                        intensity=Max(intensity,wood?-Max(Luma(carving[p-offset])-l,Luma(carving[p+offset])-l):diff);
                    }
                    if (wood) brass=.36f*Sat((intensity-5)/10);
                    else cyan=Sat((intensity-17)/35)*.83f;
                }
                if (wood && c.g>c.r*.91f) {cool=3; light+=.10f;}
            }
            else if (cloth)
            {
                float folds=Sin(17*x+1.6f*v+2*Sin(3*x+v));
                float thread=(((row+col)%3)-1)*2.1f;
                light=.90f-.112f*v-.085f*a-.16f*edge+.189f*bevel+.044f*folds;
                shine=18*Band(d-1.65f,1.1f)+7*n+thread;
                cool=6;
                // Two corded edges and a lozenge clasp on the central seam.
                float seam=Abs(d-3.1f);
                ink=.60f*Band(seam,1.64f);
                brass=.86f*Band(seam,.82f);
                if (d>4.5f && !side)
                {
                    float line=v-(head?.27f:back?.33f:.66f)+a*(head?.22f:back?-.18f:.25f);
                    ink=Max(ink,.52f*Band(line,.032f));
                    brass=Max(brass,.96f*Band(line,.014f));
                    float gem=a+1.46f*Abs(line);
                    if (!back && gem<.158f) { ink=.9f; brass=Band(gem-.108f,.041f); cyan=Sat(1.75f-gem*16); }
                }
            }
            else
            {
                // Cold rolled steel. A wide reflection crosses the plate; two narrow
                // glints run parallel to the bevel. Leave engraved details legible.
                float ray=u+v*.39f;
                float spec=Band(ray-.53f,.104f)+.62f*Band(ray-.67f,.028f);
                bool screen=building && (c.b>c.r+23 || c.g>c.r+28);
                light=.89f-.21f*v-.072f*x-.24f*edge+.38f*bevel+.124f*spec+.028f*n;
                shine=6+26*Band(d-1.6f,1f)+13*Band(d-4.1f,1.05f)+4*n;
                cool=gold?-10:8;
                if (gold) {light+=.065f; shine+=spec*41; }
                if (shield && d>1.3f && l>80 && !side)
                {
                    float dist=Sqrt(Sq((u-.5f)*2)+Sq((v-.41f)*2.12f));
                    ink=.84f*Band(dist-.537f,.083f);
                    shine+=36*Band(dist-.614f,.04f);
                    cyan=.88f*Band(dist-.533f,.026f)+.72f*Sat(1-dist*5);
                    if (dist<.45f) shine+=22*Band(Sin((u-v)*22)*Sin((u+v)*18),.13f);
                }
                else if (armor && d>1.3f && l>80)
                {
                    float panel=side?u*.7f:a;
                    float rise = back ? -.078f : phoenix ? .32f : locust ? .12f : marine ? .17f : recon ? .26f : .23f;
                    float line=v-(head?.48f:pack?.63f:back?.40f:.57f)+panel*(head?(back?0:.21f):rise);
                    float band=Abs(line);
                    if (!gold)
                    {
                        ink=Max(ink,.58f*Band(d-3.05f,1.15f));
                        ink=Max(ink,.91f*Sat(1.7f-band*29));
                        if (royal) brass=.95f*Band(line-.024f,.017f);
                        else shine+=32*Band(line-.058f,.014f);
                    }
                    else ink=Max(ink,.51f*Band(d-3,1.15f));
                    float slot=Abs(panel-(side?.42f:head?.32f:.48f));
                    if (!back && slot<.141f && band<.051f && !gold)
                    {
                        ink=.96f;
                        cyan=Sat((.117f-slot)*30)*Sat((.031f-band)*84);
                    }
                    float bolt=Sq((panel-.64f)*width*.5f/unit)+Sq((line-.129f)*height/unit);
                    if (bolt<6 && d>2.6f)
                    {
                        ink=.91f;
                        if (bolt<2.1f) {ink=.1f; shine+=35;}
                    }
                    if (back && !gold && v>.25f && v<.4f && panel<.31f)
                    {
                        ink=Max(ink,.91f*Band(Frac(v*21)-.5f,.45f));
                        cyan=.86f*Band(panel-.24f,.06f)*Band(v-.342f,.026f);
                    }
                    if (head && !back && !side && !gold && v>.64f && panel<.19f)
                        ink=Max(ink,.81f*Band(Frac((v+.04f)*20)-.5f,.39f));
                    if (!head && !side && !gold && v>.69f && panel<.4f)
                    {
                        float slotY=Frac((v+.04f)*20);
                        ink=Max(ink,Sat((.36f-panel)*18)*.78f*Band(slotY-.44f,.42f));
                    }
                }
                if (building && !screen && d>3.5f && l>100 && width>53)
                {
                    float bx=Min(u,1-u), by=Min(v,1-v);
                    float inset=Min(Abs(bx-.132f),Abs(by-.122f));
                    ink=.59f*Band(inset,.007f);
                    shine+=23*Band(inset-.009f,.006f);
                    if (bx>.188f && bx<.306f && by<.102f)
                        ink=Max(ink,.76f*Band(Frac(bx*40)-.5f,.39f));
                    float bolt=Sq(bx-.077f)+Sq(by-.071f);
                    if (bolt<.00038f) ink=bolt>.00009f?.94f:.08f;
                    if (Abs(by-.12f)<.015f && bx>.396f)
                    {ink=.86f; cyan=.96f*Band(by-.12f,.009f);}
                }
                if (screen) {light=1.12f+.066f*Sin(row*2);shine=0;cool=8;}
                if (tool && d>1)
                {
                    light+=.05f;
                    if (u>.07f && u<.42f && l<194) ink=.62f*Band(Frac(22*u+v)-.5f,.32f);
                    if (Abs(u-.69f)<.019f) brass=.91f;
                }
            }
            float strength=Sat((l-20)/67);
            if (!plant && !wood && !hair && !cloth && !shrine && !gold && l<81)
                light=.74f+.22f*normal;
            Color32 output=Tint(c, c.r*light+shine-cool,c.g*light+shine,c.b*light+shine+cool,strength);
            if (ink>0) output=Tint(output,23,29,39,ink*strength);
            if (brass>0) output=Tint(output,240,179,93,brass*strength);
            if (cyan>0)
                output=locust?Tint(output,174,255,140,cyan) : fire ? Tint(output,255,90,29,cyan) :
                    psychic ? Tint(output,164,203,255,cyan) : Tint(output,74,237,251,cyan);
            pixels[p]=output;
        }
    }
}

