using System;
using UnityEngine;
using static System.MathF;

namespace HskAnomaly;

internal static class Style
{
    // Hidden codex entries must never reveal the coloured illustration. Directional
    // suffixes without an underscore are used by Graphic_Multi's recolour masks.
    internal static bool IsMask(string path)
    {
        if (path.EndsWith("_Silhouette") || path.EndsWith("Outline") ||
            path.EndsWith("_Mask") || path.EndsWith("_m") || path.EndsWith("_northm") ||
            path.EndsWith("_southm") || path.EndsWith("_eastm") || path.EndsWith("_westm") ||
            path.EndsWith("InternalDustMask") || path.EndsWith("BioferritePlateFloor") ||
            path == "Things/Building/Cable") return true;
        if (path.StartsWith("Things/Mote/"))
            return !(path.Contains("CandleCluster") || path.Contains("CandleSingle") ||
                path.Contains("Clipboard") || path.Contains("MetalShard") ||
                path.Contains("MeatPiece") || path.Contains("RubbleRock"));
        return path.Contains("/Overlays/") || path.Contains("/Bodies/") ||
            path.Contains("/Heads/") || path.Contains("/Hairs/") ||
            path.Contains("FloorEtching") || path.Contains("RevenantBloodPool") ||
            path.Contains("AnomalyEndGameFloor") || path.Contains("ResearchBackground_") ||
            path.EndsWith("PsychicRitualButtonBackground");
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

    // Do not bevel the boundaries of adjacent terrain or the frames of a linked atlas.
    private static void Tile(string path,int w,int h,Color32[] a)
    {
        bool flesh=path.Contains("Flesh");
        int tile=path.EndsWith("_Atlas") ? w/4 : w;
        int rows=path.EndsWith("_Atlas") ? h/4 : h;
        var heights=new byte[a.Length];
        for(int p=0;p<a.Length;p++) heights[p]=Byte(Tone(a[p]));
        for(int p=0;p<a.Length;p++)
        {
            var c=a[p];
            if(c.a==0) continue;
            int x=p%w%tile,y=p/w%rows;
            float gradient=heights[x==0?p+tile-1:p-1]-heights[x+1==tile?p-tile+1:p+1]
                +heights[y+1==rows?p-(rows-1)*w:p+w]-heights[y==0?p+(rows-1)*w:p-w];
            float gain=.96f+.079f*Noise(x,y)+.036f*Noise(x/4,y/4);
            float spec=gradient*.21f+Min(10,Max(0,gradient)*.14f);
            float ink=Sat(heights[p]/46f);
            a[p]=Tint(c,c.r*gain+spec+(flesh?10:-3),c.g*gain+spec+(flesh?-4:1),
                c.b*gain+spec+(flesh?-2:8),ink);
        }
    }

    // Directional relief from the source linework, with three families of surfaces.
    // Material grain is deterministic and independent of RimWorld's simulation RNG.
    internal static void Paint(string path,int w,int h,Color32[] a)
    {
        if(path.StartsWith("Terrain/") || path.EndsWith("_Atlas"))
        {
            Tile(path,w,h,a);
            return;
        }
        bool codex=path.Contains("/CodexEntries/");
        bool emblem=path.StartsWith("UI/") || path.StartsWith("World/");
        bool metal=path.Contains("Metalhorror") || path.Contains("MetalHorror") || path.Contains("Nociosphere");
        bool voidstone=path.Contains("Monolith") || path.Contains("Obelisk") || path.Contains("Void") ||
            path.Contains("Noctolith") || path.Contains("Gray") || path.Contains("Archotech");
        bool cloth=path.Contains("/Apparel/") && !path.Contains("Mask");
        bool flesh=path.Contains("Flesh") || path.Contains("PitGate") || path.Contains("Burrow") ||
            path.Contains("Harbinger") || path.Contains("MeatPiece") || path.Contains("RevenantSmear");
        bool animal=path.Contains("/Pawn/") && !path.Contains("/Humanlike/") && !path.Contains("/Attachments/");
        bool organic=!metal && !voidstone && (flesh || animal || codex);
        bool pale=path.Contains("Sightstealer") || path.Contains("Revenant") || path.Contains("Noctol");
        bool gold=path.Contains("Cube") || path.Contains("Candle");
        var d=Relief(a,w,voidstone?12:25);
        float scale=Max(1,Min(w,h)/(emblem?116f:162f));
        for(int p=0;p<a.Length;p++)
        {
            Color32 c=a[p];
            if(c.a==0) continue;
            float t=Tone(c);
            if(t<4) continue;
            int x=p%w,y=p/w;
            float u=(x+.5f)/w,v=1-(y+.5f)/h;
            float dist=d[p]/scale;
            float nx=x==0 || x+1==w ? 0 : (d[p+1]-d[p-1])*.5f;
            float ny=y==0 || y+1==h ? 0 : (d[p+w]-d[p-w])*.5f;
            float bevel=(nx*.58f-ny*.81f)*Sat(1-dist/7);
            float rim=Band(dist-1.6f,1.35f), shade=Sat(1-dist/4);
            float grain=Noise(x,y)*.72f+Noise(x/3,y/3)*.51f;
            float gray=(c.r+c.g+c.b)/3f;
            float gain=1.095f-.18f*v-.056f*u;
            float r,g,b;
            if(organic)
            {
                // Strands follow the folds of the hide. Reduce their contrast near eyes and joints.
                float fold=dist+.78f*Sin(16*u+9*v)+.46f*Sin(27*v-21*u);
                float ripple=Sin(fold*1.63f)*Sat(1-dist/17)*Sat((dist-1)*.5f);
                float tissue=(flesh?1:.56f)*Sat((162-t)/96);
                float vein=Sqr(Sat((Cos(fold*.68f+Sin(u*35-v*19))-.86f)*7))*tissue;
                gain+=.34f*bevel-.17f*shade+.087f*grain+.088f*ripple-.11f*vein;
                float glint=Max(0,bevel)*28+rim*(pale?10:4);
                r=(c.r+(c.r-gray)*.19f)*gain+glint+(pale?-3:9)+vein*9;
                g=(c.g+(c.g-gray)*.15f)*gain+glint+(pale?4:-3)-tissue*4;
                b=c.b*gain+glint+(pale?10:2)+shade*5;
            }
            else if(cloth)
            {
                float weave=((x^y)&1)==0?.025f:-.025f;
                gain+=weave+.18f*bevel+.068f*grain-.16f*shade;
                float seam=Band(dist-3.1f,1.05f)*Sat(.75f+grain);
                r=c.r*gain+seam*22;
                g=c.g*gain+seam*17;
                b=c.b*gain+seam*12+shade*5;
            }
            else
            {
                // Cold rolled steel, gold leaf and the violet glass of the void.
                float line=u+.52f*v;
                float sheen=Band(line-.65f,.14f)+.67f*Band(line-.81f,.024f);
                float edge=Max(0,bevel);
                float worn=rim*Sat(.62f+grain);
                gain+=.29f*bevel-.15f*shade+.082f*grain+.13f*sheen;
                float glint=11*sheen+edge*(voidstone?41:26)+worn*19;
                float gloss=Sat((191-t)/117);
                r=c.r*gain+glint+gloss*(gold?19:voidstone?3:-4);
                g=c.g*gain+glint+gloss*(gold?5:voidstone?0:4);
                b=c.b*gain+glint+gloss*(gold?-11:voidstone?13:9);
                if(voidstone && t<143)
                {
                    float fissure=Band(dist-2.2f,1.2f)*Sat(.7f*Sin(18*v-9*u)+.38f);
                    r+=fissure*39; g+=fissure*4; b+=fissure*10;
                }
                if(metal) {r+=worn*14; g+=edge*15; b+=edge*19;}
            }
            a[p]=Tint(c,r,g,b,Sat((t-4)/(voidstone?17:31))*(t>218?.56f:1));
        }
    }
}
