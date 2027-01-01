using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;

public static partial class BioControls
{
    static readonly List<string> labels = new List<string>();
    const int Blood=0xfb375d, Lime=0xb6ed56, Steel=0x9dbcce;
    static void Place(float x,float y,float zoom,float angle,Action draw){
        var s=g.Save(); g.TranslateTransform(x,y);g.RotateTransform(angle);
        g.ScaleTransform(zoom,zoom);g.TranslateTransform(-64,-64);draw();g.Restore(s);
    }
    static void Pad(){
        // Industrial enamel inset with two insulated cable rails.
        Fill(Ink,26,6,102,6,122,26,122,102,102,122,26,122,6,102,6,26);
        Inlay(0x5c6e7c,27,9,101,9,119,27,119,101,101,119,27,119,9,101,9,27);
        Fill(0x111921,29,13,99,13,115,29,115,100,100,115,28,115,13,100,13,29);
        Halo(hue,61,60,54,78);
        foreach(int a in new[]{0,180})Place(64,64,1,a,()=>{
            Inlay(Copper,25,11,45,11,40,17,28,17,17,28,17,41,11,45,11,25);
            L(Bone,1.8f,13,34,13,26,26,13,34,13);
            Dot(Ink,23,23,5);Dot(Gold,23,23,3);
            L(hue,3,102,22,108,28,108,41);
            for (int i=0;i<4;i++)L(i==0?Gold:Iron,2,43+i*7,110,46+i*7,110);
            L(Steel,1,16,60,16,85);
        });
    }
    static void Make(string path,string label,int c,Action draw,bool small=false){
        labels.Add(label);
        bool spell=path.StartsWith("Abilities/");
        Render("UI/"+path,small?64:128,c,spell,()=>{
            if(!spell&&!small)Pad();
            if(small)Place(64,64,1.18f,0,draw);else draw();
        });
    }
    static void Ability(string n,string l,int c,Action a)=>Make("Abilities/"+n,l,c,a);
    static void Cmd(string n,string l,int c,Action a,bool small=false)=>Make("Gizmos/"+n,l,c,a,small);
    static void Icon(string n,string l,int c,Action a,bool small=false)=>Make("Icons/"+n,l,c,a,small);
    static void Disc(int c,float x,float y,float r){
        Dot(Ink,x,y,r+2.6f);Shade(Blend(c,White,.67),Blend(c,Dark,.28),x-r,y-r,2*r,2*r);
        Arc(White,1.8f,x,y,r*.78f,205,61);
    }
    static void Hum(int c){
        Inlay(c,31,96,34,78,43,69,55,64,73,64,85,69,94,78,97,96);
        Disc(c,64,43,18);
    }
    static void Bot(int c){
        Inlay(0x899aa3,30,49,42,33,86,33,98,49,98,80,81,91,47,91,30,80);
        Inlay(0x434e61,22,57,33,49,41,83,27,79);
        Inlay(0x434e61,106,57,95,49,87,83,101,79);
        Fill(Ink,38,53,90,53,82,74,46,74);
        Wire(c,8,50,62,78,62); Dot(White,62,61,4);
        L(Dark,4,54,91,54,84,74,84,74,91);
        Halo(c,62,63,29,110);
    }
    static void Bolt(int c)=>Inlay(c,63,22,90,22,71,55,93,55,43,109,55,69,33,69);
    static void Plus(int c)=>Inlay(c,54,33,74,33,74,54,95,54,95,74,74,74,74,95,54,95,54,74,33,74,33,54,54,54);
    static void Arrow(int c)=>Inlay(c,31,55,65,55,65,38,97,64,65,90,65,73,31,73);
    static void Helix(int c,int d){
        float[] p={42,28,43,60,85,66,86,100};
        float[] q={86,28,85,60,43,66,42,100};
        foreach(float y in new[]{34,47,81,94})Wire(Bone,3.8f,45,y,83,y);
        Curve(Ink,15,p);Curve(c,10,p);Curve(Ink,15,q);Curve(d,10,q);
    }
    static void Nucleus(){
        Disc(0xe292a7,64,64,34); Dot(0x76284c,62,66,21);
        Curve(Bone,12,51,65,57,48,77,57,69,73);
        Dot(Bone,62,76,5);Speck(White,86,37,8);
    }
    static void Gear(int c){
        for(int i=0;i<8;i++)Ray(Ink,19,64,64,i*45,25,33);
        for(int i=0;i<8;i++)Ray(c,13,64,64,i*45,23,33);
        Dot(c,64,64,31); Dot(Black,64,64,21);Arc(Bone,2,64,64,28,188,109);
    }
    static void Tool(int c){
        Inlay(c,23,91,57,57,57,41,69,28,86,24,73,42,85,55,104,40,99,59,86,71,70,71,36,105,24,103);
        Dot(Black,34,94,5); L(White,3,39,84,59,64);
    }
    static void Brackets(int c){
        foreach(var a in new[]{0,90,180,270})Place(64,64,1,a,()=>Wire(c,5,30,48,30,30,48,30));
    }
    static void Heart(int c){
        using var s=new GraphicsPath();
        s.AddBeziers(P(64,43,35,12,0,56,64,101,128,56,93,12,64,43));s.CloseFigure();Enamel(s,c);
        Arc(White,4,47,53,11,205,65);
    }
    public static void Build(string mod,string proof){
        root=mod;files.Clear();labels.Clear();Abilities();Adopt();Commands();Actions();
        if(files.Count!=44)throw new InvalidOperationException("Expected 44 controls");
        if(!string.IsNullOrEmpty(proof)){
            Directory.CreateDirectory(proof);
            Sheet(Path.Combine(proof,"BioControls.png"),false);
            Sheet(Path.Combine(proof,"Small.png"),true);
        }
    }
}

