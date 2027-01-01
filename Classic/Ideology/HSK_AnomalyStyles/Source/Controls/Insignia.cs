using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;

// Independent geometry, shared 128-unit construction grid with the HSK Biotech controls.
public static partial class VeilControls
{
    static readonly List<string> labels = new List<string>();
    const int Blood=0xf72c4e, Amber=0xff994f, Silver=0xc6d8df, Ether=0x75f5ed,
        Violet=0xc6afff, Pale=0xf7dfcf, Oxide=0x4c273d, Soot=0x100e19;
    static void Place(float x,float y,float zoom,float angle,Action draw){
        var s=g.Save(); g.TranslateTransform(x,y);g.RotateTransform(angle);
        g.ScaleTransform(zoom,zoom);g.TranslateTransform(-64,-64);draw();g.Restore(s);
    }
    static void Obsidian(){
        // Asymmetrical broken ring around abilities, exposed silver edges, four floating shards.
        Dot(Ink,64,65,58);
        Shade(0x443446,Soot,9,9,110,110);
        Halo(hue,64,65,55,76);
        for(int i=0;i<4;i++){
            int a=90*i;int metal=i<2?0x67718a:Silver;
            Arc(Ink,9,64,64,54,a+10,70);
            Arc(0x36333d,6,64,64,54,a+10,70);
            Arc(metal,3,64,64,55,a+10,60);
            Arc(White,1,64,64,56,a+12,32,175);
            Arc(hue,1.5f,64,64,48,a+12,60,120);
            for(int j=0;j<5;j++)Ray(Soot,1,64,64,a+25+j*8,50,54);
            Ray(Ink,3,64,64,a+51,49,58);Ray(White,1,64,64,a+53,49,57,134);
            Place(64,64,1,a,()=>{Inlay(hue,54,10,64,6,74,10,64,16);Dot(White,62,10,2);});
        }
    }
    static void Lockplate(){
        // The clipped silhouette is reserved for interactive map commands.
        Inlay(0x718796,23,8,105,8,120,23,120,105,105,120,23,120,8,105,8,23);
        Fill(Soot,26,13,102,13,115,26,115,102,102,115,26,115,13,102,13,26);
        Halo(hue,64,62,59,70);
        foreach(int a in new[]{0,180})Place(64,64,1,a,()=>{
            Inlay(0x9e7957,11,45,11,24,24,11,48,11,41,18,28,18,18,28,18,38);
            Dot(Ink,22,22,5);Dot(Silver,22,22,3);L(Iron,1.6f,20,24,24,20);
            Inlay(0x4b4352,81,12,104,12,117,25,117,42,110,34,110,28,100,18,86,18);
            L(hue,3,96,19,100,19,108,27,108,34);
            for(int i=0;i<3;i++)L(i==1?hue:Iron,1.8f,16,56+8*i,21,52+8*i);
            L(Silver,1.6f,12,75,12,93);
        });
    }
    static void Sigil(){
        // A diamond with open corners. Keep the four corners transparent to show the ritual button.
        Fill(Ink,64,4,124,64,64,124,4,64);
        Fill(0x211727,64,10,118,64,64,118,10,64);
        Halo(hue,64,64,52,81);
        for(int i=0;i<4;i++)Place(64,64,1,90*i,()=>{
            Inlay(i%2==0?Gold:Silver,16,57,45,23,56,17,50,24);
            Gem(hue,64,14,7);
            L(White,1.4f,30,40,44,25);
            L(hue,2,24,54,34,40);
            Dot(Pale,64,25,2.4f);
        });
    }
    static void Mark(string name,string label,int c,Action draw,int size=128){
        labels.Add(label);
        Render("UI/"+name,size,c,draw);
    }
    static void Gift(string n,string l,int c,Action a)=>Mark("Abilities/"+n,l,c,()=>{Obsidian();a();});
    static void Cmd(string n,string l,int c,Action a)=>Mark("Commands/"+n,l,c,()=>{Lockplate();a();});
    static void Rite(string n,string l,int c,Action a)=>Mark("PsychicRituals/PsychicRitual_"+n,l,c,()=>{Sigil();Place(64,64,.91f,0,a);});
    static void Disc(int c,float x,float y,float r){
        Dot(Ink,x,y,r+2.6f);Shade(Blend(c,White,.67),Blend(c,Dark,.28),x-r,y-r,2*r,2*r);
        Arc(White,1.8f,x,y,r*.78f,205,61);
    }
    static void Hum(int c){
        Inlay(c,31,96,34,78,43,69,55,64,73,64,85,69,94,78,97,96);
        Disc(c,64,43,18);
    }
    static void Arrow(int c)=>Inlay(c,29,55,65,55,65,37,99,64,65,91,65,73,29,73);
    static void Drop(int c){
        Inlay(c,64,23,88,62,90,77,82,91,65,99,47,92,38,77,40,62);
        Curve(White,4,49,79,44,71,47,66,54,57);
    }
    static void Slash(){
        Wire(Blood,9,34,95,96,32);L(Pink,2,33,92,92,32);
    }
    static void X(){
        Wire(Red,9,39,39,89,89);Wire(Blood,10,39,89,89,39);
        L(Pink,2,39,87,87,39);
    }
    static void Eye(int c){
        using var shape=new GraphicsPath();
        shape.AddBeziers(P(22,64,50,27,78,27,106,64,78,101,50,101,22,64));shape.CloseFigure();
        Enamel(shape,Bone);Disc(c,64,64,20);
        Fill(Soot,64,45,72,61,64,84,56,61);Dot(White,57,56,4.7f);
        Halo(c,62,63,26,52);
    }
    static void Skull(int c){
        Inlay(c,44,79,33,67,34,46,46,33,64,28,83,33,94,46,95,67,84,79,81,97,47,97);
        Fill(Ink,38,54,61,62,56,70,43,70);Fill(Ink,90,54,67,62,72,70,85,70);
        Fill(Ink,64,69,70,81,58,81);L(Ink,4,58,89,58,97);L(Ink,4,70,89,70,97);
        Dot(Blood,51,63,3.8f);Dot(Blood,77,63,3.8f);
    }
    static void Portal(int c){
        Dot(Soot,64,64,35);Arc(c,7,64,64,32,195,297);
        Arc(White,2,64,64,36,231,96);
        Arc(c,5,64,64,20,15,262);
        Speck(White,64,64,14);
    }
    static void Heart(int c){
        using var s=new GraphicsPath();
        s.AddBeziers(P(64,43,35,12,0,56,64,101,128,56,93,12,64,43));s.CloseFigure();Enamel(s,c);
        Arc(White,4,47,53,11,205,65);
    }
    public static void Build(string mod,string proof){
        root=mod;files.Clear();labels.Clear();Abilities();Commands();Icons();Rituals();
        if(files.Count!=52)throw new InvalidOperationException("Expected 52 controls");
        if(!string.IsNullOrEmpty(proof)){
            Directory.CreateDirectory(proof);
            Sheet(Path.Combine(proof,"AnomalyControls.png"),false);
            Sheet(Path.Combine(proof,"Small.png"),true);
        }
    }
}
