using System;
using UnityEngine;
using static System.MathF;

namespace HskBiotech;

// Colour layers only. Never burn a faction colour into the underlying chassis,
// invent opaque pixels for a targeting mask or paint over the age restriction grid.
internal static class Style
{
    internal static bool IsMask(string path)
    {
        if (path.Contains("/AllegianceOverlays/") || path.Contains("/VatGrownFetus_")
            || path.Contains("/Bodies/Naked_Child") || path.EndsWith("_Mask")
            || path.EndsWith("_m") || path.EndsWith("_northm") || path.EndsWith("_southm")
            || path.EndsWith("_eastm") || path.EndsWith("_westm")) return true;
        if (path.StartsWith("Terrain/Surfaces/Pollution") || path.Contains("RampPolluted")
            || path.EndsWith("PollutionOverlay") || path.StartsWith("World/Pollution/")) return true;
        return path.StartsWith("UI/Widgets/") || path.Contains("Distortion") ||
            path.Contains("GlassGlow") || path.Contains("GrowthVatGlow") ||
            path.Contains("HellsphereCannon_Aim") || path.Contains("LensFlare") ||
            path=="Other/PollutionCloudFade" || path=="Other/DeathrestBuildingConnection";
    }

    private static byte Byte(float f) => (byte)Math.Clamp((int)(f+.5f),0,255);
    private static float Sat(float f) => Math.Clamp(f,0,1);
    private static float Tone(Color32 c) => (c.r*3+c.g*6+c.b)*.1f;
    private static float Band(float x,float w) => Sat(1-Abs(x)/w);
    private static float Cycle(float x) => x-Floor(x);
    private static float Sqr(float x) => x*x;
    private static Color32 Tint(Color32 c,float r,float g,float b,float amount)
    {
        float a=Sat(amount);
        return new Color32(Byte(c.r+(r-c.r)*a),Byte(c.g+(g-c.g)*a),Byte(c.b+(b-c.b)*a),c.a);
    }
    private static float Noise(int x,int y)
    {
        uint h=unchecked((uint)x*0x9E3779B1u+(uint)y*0x85ebca77u);
        h^=h>>16;
        h=unchecked(h*0x7feb352du);
        return (h&1023)/1023f-.5f;
    }

    // Distance from silhouettes and existing black linework. The bevel normal also
    // follows inner plates and holes. This works independently for all body types.
    private static float[] Relief(Color32[] a,int w,int threshold)
    {
        float[] d=new float[a.Length];
        for(int p=0;p<a.Length;p++) d[p]=a[p].a<88 || Tone(a[p])<threshold ? 0f:1024f;
        for(int step=1;step>=-1;step-=2)
        for(int p=step>0?0:d.Length-1;p>=0 && p<d.Length;p+=step)
        {
            if(d[p]==0) continue;
            int x=p%w, k=p-step*w;
            d[p]=(x==0 || x==w-1 || k<0 || k>=d.Length) ? 1 :
                Min(d[p],Min(Min(d[k],d[p-step])+1,Min(d[k-1],d[k+1])+1.414214f));
        }
        return d;
    }

    // Sprite edges must tile. Use local wrapped height gradients to reveal the crust
    // of polluted ground. Keep terrain blend maps and opacity untouched.
    private static void Ground(string key,int w,int h,Color32[] a)
    {
        var l=new byte[a.Length];
        for(int i=0;i<l.Length;i++) l[i]=(byte)Tone(a[i]);
        bool ice=key.Contains("Ice") || key.Contains("Snow");
        bool rock=key.Contains("Rock") || key.Contains("Stone");
        for(int p=0;p<a.Length;p++)
        {
            var c=a[p];
            if(c.a==0) continue;
            int x=p%w,y=p/w;
            float relief=(l[x==0?p+w-1:p-1]-l[x+1==w?p-w+1:p+1]+
                l[y==h-1?p+w-a.Length:p+w]-l[y==0?p+a.Length-w:p-w])*.18f;
            float patina=Sat((118-l[p])*.017f);
            float light=.956f+Noise(x,y)*.052f;
            float glint=relief+Sat(relief*.17f)*5;
            if(ice) a[p]=Tint(c,c.r*light+glint-6,c.g*light+glint+3,c.b*light+glint+9,1);
            else a[p]=Tint(c,c.r*light+glint+3-patina*6,c.g*light+glint+3+patina*4,
                c.b*light+glint+(rock?5:-4)+patina*2,1);
        }
    }

    // No change to the shape, tiling, frame layout or alpha of effects.
    private static void Effect(string key,int w,int h,Color32[] a)
    {
        bool warm=key.Contains("Fire")||key.Contains("Blood")||key.Contains("Glow")||key.Contains("Burn");
        for(int p=0;p<a.Length;p++)
        {
            var c=a[p];
            if(c.a==0) continue;
            float pulse=.95f+.04f*Cos((p%w*3f/w+p/w*2f/h)*6.283185f);
            a[p]=new Color32(Byte(c.r*(warm?.992f:pulse*.952f)),Byte(c.g*pulse),
                Byte(c.b*(warm?pulse*.88f:.991f)),c.a);
        }
    }

    private static void Emblem(string key,int w,int h,Color32[] a)
    {
        bool xeno=key.Contains("/Xenotypes/");
        bool genes=key.Contains("/Genes/");
        bool dye=key.Contains("SkinColor") || key.Contains("HairColor") || key.Contains("Eyes");
        bool geneArrow=key.Contains("/Skills/") || key.Contains("/Chemicals/");
        float scale=Max(1,w/124f);
        var d=Relief(a,w,29);
        for(int p=0;p<a.Length;p++)
        {
            var c=a[p];
            if(c.a==0) continue;
            int x=p%w,y=p/w;
            float t=Tone(c);
            if(t<12) continue;
            float u=(x+.5f)/w, v=1-(y+.5f)/h;
            float dist=d[p]/scale;
            float nx=x==0 || x+1==w ? 0 : (d[p+1]-d[p-1])*.5f;
            float ny=y==0 || y+1==h ? 0 : (d[p+w]-d[p-w])*.5f;
            float light=(nx*.58f-ny*.81f)*Sat(1-dist/6);
            float flare=Band(u+.57f*v-.62f,.105f)+.52f*Band(u+.57f*v-.757f,.019f);
            float gray=(c.r+c.g+c.b)/3f;
            float sat=dye?1:1.21f;
            float gain=1.18f-.32f*v-.08f*u+.28f*light+.11f*flare;
            float metal=10+24*Band(dist-2.4f,1.56f)+8*flare;
            if(t>209) {gain-=.085f; metal*=.57f;}
            float cold=dye?0:(xeno?10:4);
            var col=Tint(c,(gray+(c.r-gray)*sat)*gain+metal-cold,
                (gray+(c.g-gray)*sat)*gain+metal,(gray+(c.b-gray)*sat)*gain+metal+cold,Sat((t-16)/45));
            // Gene type backgrounds are separate graphics. Do not frame the glyph twice.
            if(xeno && t>130)
            {
                float groove=Abs(dist-4.1f);
                col=Tint(col,55,72,87,.66f*Band(groove,1.24f));
                if(dist>5 && v<.4f)
                    col=Tint(col,255,255,255,.6f*Band(v+.28f*u-.41f,.033f));
            }
            else if(genes && !dye && !geneArrow && dist>5)
                col=Tint(col,255,244,208,.16f*Band(u+.53f*v-.65f,.042f));
            a[p]=col;
        }
    }

    public static void Paint(string path,int w,int h,Color32[] a)
    {
        if(path.StartsWith("Terrain/") || path=="Other/SnowPolluted"){Ground(path,w,h,a);return;}
        if(path.StartsWith("UI/") || path.StartsWith("World/")){Emblem(path,w,h,a);return;}
        if(path.StartsWith("Things/Mote/") || path.StartsWith("Things/Projectile/") ||
            path.StartsWith("Other/") || path.Contains("/Filth/")){Effect(path,w,h,a);return;}

        bool mech=path.Contains("/Mechanoid/");
        bool old=path.Contains("Ancient") || path.Contains("/Ruins/");
        bool plant=path.Contains("/Plant/") || path.Contains("/PoluxSeed/") || path.Contains("Toxipotato");
        bool animal=path.Contains("/Animal/") || path.Contains("FurCovered") || path.Contains("FurChild")
            || path.Contains("/Beards/") || path.Contains("/BodyAttachments/") || path.Contains("HeadAttachments")
            || path.Contains("/Bodies/") || path.EndsWith("/Ovum") || path.EndsWith("/Embryo");
        bool cloth=path.Contains("/Kid") && !path.Contains("KidHelmet") || path.Contains("Swaddled")
            || path.Contains("/Sash/") || path.Contains("Bandolier") || path.Contains("/BabyFood/");
        bool equipment=path.Contains("/Apparel/");
        bool helmet=path.Contains("Helmet") || path.Contains("GasMask");
        bool pack=path.Contains("Pack") || path.Contains("Headset");
        bool metal=path.Contains("/Building/");
        bool blood=path.Contains("Deathrest") || path.Contains("Hemo") || path.Contains("Pump/");
        bool weapon=path.Contains("/Equipment/");
        bool hazmat=path.Contains("Tox") || path.Contains("Pollution") || path.Contains("Wastepack");
        bool glass=path.Contains("Glass") || path.Contains("Window") || path.Contains("GrowthVat");
        bool east=path.EndsWith("_east") || path.EndsWith("_west");
        bool back=path.EndsWith("_north");
        bool home=path.Contains("Agrihand") || path.Contains("Lifter") || path.Contains("Fabricor")
            || path.Contains("Constructoid") || path.Contains("Cleansweeper") || path.Contains("Paramedic");
        bool ambulance=path.Contains("Paramedic");
        bool lifter=path.Contains("Lifter") || path.Contains("Fabricor");
        bool grower=path.Contains("Agrihand");
        bool builder=path.Contains("Constructoid");
        bool domed=path.Contains("Centipede") || path.Contains("PikemanClean");
        bool tripod=path.Contains("Lancer") || path.Contains("Tesseron") || path.Contains("Scyther");
        bool unpowered=path.Contains("HalfGestated") || path.Contains("KidHelmet") || path.Contains("HeavyPersonalShield");
        bool heavy=path.Contains("Warqueen") || path.Contains("Diabolus") || path.Contains("Apocriton")
            || path.Contains("Tunneler") || path.Contains("Centurion");
        bool apoc=path.Contains("Apocriton") || path.Contains("Warqueen");
        bool beard=path.Contains("Beard");
        bool snow=path.Contains("Snowy");
        int left=w,right=0,bottom=h,top=0;
        for(int p=0;p<a.Length;p++){
            if(a[p].a<40)continue;
            left=Math.Min(left,p%w);right=Math.Max(right,p%w);
            bottom=Math.Min(bottom,p/w);top=Math.Max(top,p/w);
        }
        if(left>right) {Effect(path,w,h,a);return;}
        int width=right-left+1,height=top-bottom+1;
        float unit=Max(.78f,Max(width,height)/100f);
        var d=Relief(a,w,plant?31:animal?44:metal?47:54);
        for(int y=bottom;y<=top;y++)
        for(int x=left;x<=right;x++)
        {
            int p=y*w+x;
            var c=a[p];
            if(c.a==0)continue;
            float l=Tone(c);
            if(l<13)continue;
            float u=(x-left+.5f)/width, v=1-(y-bottom+.5f)/height;
            float f=Abs(2*u-1), dist=d[p]/unit;
            float dx=x==0||x+1==w?0:(d[p+1]-d[p-1])*.5f;
            float dy=y==0||y+1==h?0:(d[p+w]-d[p-w])*.5f;
            float normal=.58f*dx-.8f*dy;
            float bevel=normal*Sat(1-dist/5.7f);
            float edge=Sat(1-dist/8);
            float noise=Noise(x,y);
            float light,shine,cool;
            float ink=0,led=0,gilt=0;
            if(plant)
            {
                float grain=Sin(u*71+v*26+6*Sin(9*u+v*5));
                bool bark=c.r>c.g+5 && c.g>c.b;
                light=1.12f-.24f*v+.25f*bevel-.18f*edge+.08f*grain+.096f*noise;
                shine=9*Band(dist-1.6f,1.32f)+Max(0,normal)*11;
                cool=snow?7:bark?-5:6;
                if(!snow && !bark && c.g>62){
                    float resin=Sat((l-82)*.013f)*Sat(1.34f-v);
                    led=resin*(.27f+.22f*Band(grain-.85f,.2f));
                }
            }
            else if(animal)
            {
                float wave=(u+.031f*Sin(6*v+7*u)+.36f*(u-.5f)*v)*(beard?78:133);
                float hair=(Sin(wave)+.52f*Sin(1.96f*wave+v*10)+.24f*Sin(3.2f*wave));
                light=.991f-.17f*v+.126f*bevel-.115f*edge+hair*(beard?.074f:.032f);
                shine=7*Band(dist-1.3f,.93f)+3*noise;
                cool=1.9f;
            }
            else if(cloth)
            {
                float pleat=Cos(21*u+1.6f*Sin(5*u+v*2));
                light=.96f-.172f*v-.12f*edge+.19f*bevel+.058f*pleat;
                shine=8*noise+15*Band(dist-1.3f,.94f)+((x+y)%3-1)*2;
                cool=3.5f;
                ink=.47f*Band(dist-3.1f,1.68f);
                gilt=.67f*Band(dist-3.05f,.85f)*Sat(.8f+Sin((u+v)*74));
                if(dist>4 && v>.7f && v<.8f) ink=Max(ink,.35f*Band(v-.759f,.022f));
            }
            else
            {
                float diagonal=u+.39f*v;
                float glint=Band(diagonal-.52f,.129f)+.62f*Band(diagonal-.693f,.026f);
                light=.965f-.27f*v-.097f*u+.425f*bevel-.245f*edge+.138f*glint+.037f*noise;
                shine=8+25*Band(dist-1.55f,.91f)+17*Band(dist-3.97f,1.26f)+noise*5;
                cool=hazmat?-3:old?-6:blood?2:9;
                if(old){
                    float rust=Noise(x/3,y/3)*.65f+noise*.56f+.15f*Sin(84*u+12*v);
                    gilt=Sat((rust-.28f)*3)*.58f;light+=rust*.164f;shine-=7;
                }
                if(glass)
                {
                    light=.985f-.11f*v+.21f*bevel+.142f*glint;
                    shine+=13*Band(diagonal-.5f,.035f);
                    cool=7;
                }
                else if((mech||equipment) && dist>1.3f && l>60)
                {
                    float arm=east?u:f;
                    float rise=back?-.108f:helmet?.155f:home?.126f:heavy?.288f:.206f;
                    float slope=arm*rise;
                    float line=v-(back?.47f:helmet?.494f:home?.618f:heavy?.574f:.53f)+slope;
                    float band=Abs(line);
                    float bay=heavy?.51f:home?.247f:.374f;
                    if(!mech)bay=helmet?.33f:.49f;
                    if(east)bay=.68f;
                    if(heavy && arm<.20f)line-=.038f;
                    ink=.6f*Band(dist-2.93f,1.06f);
                    if(!back && !home && !domed && !tripod && !unpowered && !pack)
                    {
                        ink=Max(ink,.94f*Sat(1.65f-band*(heavy?33:26)));
                        shine+=35*Band(line-.066f,.017f);
                        float slot=Abs(arm-bay);
                        if(slot<(heavy?.188f:.148f) && band<.055f){
                            ink=.96f;
                            led=Sat(((heavy?.177f:.124f)-slot)*31)*Sat((.036f-band)*81);
                        }
                        if(heavy && arm>.274f && arm<.782f && dist>3)
                            gilt=Max(gilt,.74f*Band(line+.069f,.013f));
                    }
                    if(!back && (domed || tripod || home || pack) && !unpowered)
                    {
                        if(ambulance)
                        {
                            // Preserve the paramedic's cross on both visible facings.
                            if(c.g>c.r+9 && c.b>c.r+6) led=.98f;
                            else if(east && Abs(u-.34f)<.137f && Abs(v-.48f)<.112f)
                            {
                                if(Abs(u-.34f)<.041f || Abs(v-.48f)<.032f) led=.98f;
                            }
                        }
                        else if(builder || grower)
                        {
                            float cap=grower?.31f:.67f;
                            if((arm<.47f || east) && Abs(v-cap)<.060f)
                            {
                                ink=.89f;
                                gilt=Sat((Cycle(9*u+3.4f*v)-.41f)*9)*.95f;
                            }
                        }
                        else if(lifter || pack)
                        {
                            float q=v-(pack?.49f:.64f);
                            if(Abs(q)<.052f && arm<.616f){
                                ink=.93f;
                                if(pack)gilt=Sat((Cycle(u*9)-.37f)*8)*.89f;
                                else led=Sat((.029f-Abs(q))*102)*Sat((.498f-arm)*24);
                            }
                        }
                        else if(domed || tripod)
                        {
                            float slot=Abs(arm-(east?.65f:domed?.57f:.317f));
                            float heightOnPlate=v-(domed?.358f:.289f)-slot*.29f;
                            if(slot<.067f && Abs(heightOnPlate)<.09f)
                            {
                                ink=.96f;
                                led=Sat((.045f-slot)*41)*Sat((.062f-Abs(heightOnPlate))*56);
                            }
                        }
                        else
                        {
                            float lamp=Abs(v-.62f)+arm*.232f;
                            if(lamp<.085f){ink=.93f;led=Sat((.067f-lamp)*51);}
                        }
                    }
                    if(!unpowered && !ambulance && (back || (!helmet && !home && !tripod && v>.63f)))
                    {
                        float ridge=back?v-.32f-arm*.088f:v-.747f+arm*.032f;
                        if(Abs(ridge)<.105f && arm<.417f)
                        {
                            float tooth=Band(Cycle((ridge+.102f)*19)-.5f,.433f);
                            ink=Max(ink,.88f*tooth*Sat((.412f-arm)*14));
                            if(back && arm<.122f)led=.89f*Band(ridge,.026f);
                        }
                    }
                    if(!unpowered && helmet && !back && !east && v>.656f && f<.21f && dist>2.5f)
                        ink=Max(ink,.8f*Band(Cycle(v*21)-.5f,.429f));
                    float bolt=Sqr((arm-.65f)*width*.5f/unit)+Sqr((line-.129f)*height/unit);
                    if(!ambulance && dist>2.4f && bolt<5.4f)
                    {
                        ink=.97f;
                        if(bolt<1.8f){ink=.08f;shine+=33;}
                    }
                    if(dist>5 && heavy && v<.25f && arm<.37f)
                        ink=Max(ink,.57f*Band(arm-.228f-.316f*v,.034f));
                }
                else if(metal && dist>2.45f && l>64)
                {
                    float ex=Min(u,1-u),ey=Min(v,1-v);
                    float inset=Min(Abs(ex-.116f),Abs(ey-.119f));
                    ink=.65f*Band(inset,.007f);
                    shine+=24*Band(inset-.009f,.006f);
                    if(ex>.156f && ex<.296f && ey<.101f)
                        ink=Max(ink,.91f*Band(Cycle(ex*42)-.5f,.38f));
                    if(ex<.172f && ey>.33f && ey<.413f)
                        ink=Max(ink,.86f*Band(Cycle(ey*45)-.5f,.38f));
                    float screw=Sqr(ex-.066f)+Sqr(ey-.065f);
                    if(screw<.00037f) ink=screw>.000092f?.94f:.06f;
                    if(Abs(ey-.121f)<.015f && ex>.38f)
                    {
                        ink=.9f;
                        led=.96f*Band(ey-.121f,.008f)*Sat((ex-.39f)*83);
                    }
                    if(blood && ex<.209f && ey>.143f)
                    {
                        float strut=Abs(ex+.12f*ey-.198f);
                        ink=Max(ink,.72f*Band(strut,.016f));
                        gilt=Max(gilt,.84f*Band(strut,.006f));
                    }
                    if(hazmat && ey>.131f && ey<.181f && ex>.16f && ex<.366f)
                    {ink=.85f;gilt=.89f*Sat(8*(Cycle((u+v*.54f)*19)-.45f));}
                    if(c.b>c.r+23 || c.r>c.g+51) {light=1.119f+Sin(y*2)*.061f;shine=0;ink=0;}
                }
                if(weapon && l>81 && dist>1.3f)
                {
                    if(u<.36f)ink=.61f*Band(Cycle(20*u+.77f*v)-.49f,.31f);
                    led=.9f*Band(v-.43f,.049f)*Band(u-.56f,.117f);
                }
                if(l<58) light=.73f+.22f*normal;
            }
            float strength=Sat((l-18)/54);
            var col=Tint(c,c.r*light+shine-cool,c.g*light+shine,c.b*light+shine+cool,strength);
            if(ambulance && c.g>c.r+9 && c.b>c.r+6 && l>100)
            {
                ink=0;
                led=.95f;
            }
            if(ink>0)col=Tint(col,18,23,30,ink*strength);
            if(gilt>0)col=old?Tint(col,144,72,33,gilt):Tint(col,243,183,83,gilt);
            if(led>0)
                col=plant?Tint(col,149,223,119,led):blood?Tint(col,251,54,76,led):
                    apoc?Tint(col,255,169,63,led):mech&&!home?Tint(col,255,88,45,led):
                    ambulance?Tint(col,42,197,174,led):home?Tint(col,85,243,194,led):Tint(col,76,229,248,led);
            a[p]=col;
        }
    }
}
