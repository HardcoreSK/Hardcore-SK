using System;
using System.Drawing;
using System.Drawing.Drawing2D;

public static partial class PsyAtelier
{
    static void Word(string name,int c,Action mark){
        string id="WordOf"+name;
        Spell(id,c,()=>{
            // A cartouche with a speech tail. The floating mote uses just its centre.
            using var shape=new GraphicsPath();
            shape.AddBeziers(P(45,90,8,72,19,24,64,24,119,24,119,94,64,94));
            shape.AddLines(P(64,94,35,107,45,90));
            shape.CloseFigure();
            using var rim=Stroke(Ink,9);using var border=Stroke(Blend(c,White,.35),5);
            using var field=new SolidBrush(C(0x202335));g.FillPath(field,shape);
            g.DrawPath(rim,shape);g.DrawPath(border,shape);
            var st=g.Save();g.TranslateTransform(64,58);g.ScaleTransform(.7f,.7f);g.TranslateTransform(-64,-64);
            mark();g.Restore(st);
        });
        Render("Things/Mote/SpeechSymbols/"+id,64,c,false,()=>{
            var st=g.Save();g.TranslateTransform(64,64);g.ScaleTransform(1.13f,1.13f);g.TranslateTransform(-64,-64);
            mark();g.Restore(st);
        });
    }
    static void Words(){
        Word("Trust",Sky,()=>{
            // Overlapping hands with contrasting cuffs.
            Inlay(Gold,29,53,47,45,66,48,94,74,78,90,67,92,55,85,42,82,28,69);
            Inlay(Sky,49,60,67,42,78,41,95,49,103,63,90,76,69,60,56,68,49,67);
            Inlay(0x5c8798,22,51,35,45,46,74,32,83);
            Inlay(0x5c8798,92,43,105,46,110,61,97,70,88,64);
            Dot(Bone,35,72,3);Dot(Bone,101,58,3);
            L(Umber,3,80,87,68,78);L(Umber,3,69,90,59,82);
            L(White,3,54,60,68,47,77,46);
            Speck(Gold,62,31,11);
        });
        Word("Joy",Sun,()=>{
            Burst(Ink,64,64,48,10,-10,.6f);
            Burst(Gold,64,64,44,10,-10,.6f);
            Dot(Ink,64,64,32);Shade(Bone,Sun,35,35,58,58);
            Arc(Umber,5,51,59,6,194,154);Arc(Umber,5,77,59,6,194,154);
            Arc(Umber,6,64,61,20,27,126);
            Dot(White,44,48,3);
        });
        Word("Love",Pink,()=>{
            using var heart=new GraphicsPath();
            heart.AddBeziers(P(64,45,80,19,112,29,104,57,101,70,80,87,64,104,48,87,27,70,24,57,16,29,48,19,64,45));
            heart.CloseFigure();Enamel(heart,0xf65070,7);
            Curve(White,5,34,51,35,43,45,37,52,45);
            Fill(0xaa2853,65,57,80,78,65,97);
            Burst(Bone,86,52,12);
        });
        Word("Serenity",Mint,()=>{
            Inlay(0x60b093,19,62,43,63,63,83,86,61,109,61,98,83,82,92,46,91,28,80);
            Inlay(Mint,25,40,47,46,64,62,82,44,102,40,92,71,64,88,36,71);
            Inlay(Bone,64,23,79,51,76,67,64,83,50,67,49,51);
            Fill(Gold,64,34,70,61,64,76);
            Wire(Sky,5,43,99,84,99);
        });
        Word("Inspiration",Amethyst,()=>{
            // A luminous lamp and a small star in the glass.
            using var lamp=new GraphicsPath();
            lamp.AddBeziers(P(49,83,45,71,33,69,33,52,33,19,95,19,95,52,95,69,82,72,79,83));
            lamp.CloseFigure();Enamel(lamp,Gold,7);
            Inlay(0xbcb8db,46,82,82,82,76,98,65,104,52,98);
            L(Ink,3,51,93,78,89);
            Fill(Copper,49,63,68,72,77,58,69,80,58,79);
            Burst(White,63,52,22,4,0,.37f);
            for(int i=0;i<2;i++)Ray(Amethyst,5,64,55,180*i,37,48);
            Speck(White,93,30,10);
        });
    }
    static void Empire(){
        Render("UI/Icons/EntropyLimit/Limited",32,Sun,false,()=>{
            Arc(Ink,21,64,64,48);Arc(Gold,10,64,64,48);
            Bolt(65,64,1.15f,Sun);
            Wire(0xf14131,12,25,94,101,34);
        });
        Render("UI/Icons/EntropyLimit/Unlimited",32,Mint,false,()=>{
            Arc(Ink,18,64,64,47,45,270);Arc(Mint,10,64,64,47,45,270);
            Bolt(62,64,1.20f,Sun);
            Arrow(119,64,0,31,21,Mint);
        });
        Render("UI/Icons/Rituals/AnimaTreeLinking",128,Mint,true,()=>{
            for(int i=0;i<6;i++)Ray(Sky,3,64,62,i*36+180,31,42);
            Halo(0x68ffc7,64,49,38,190);
            Curve(Mint,6,40,38,33,69,73,55,57,88);
            Curve(Mint,5,88,39,103,56,71,55,65,77);
            Inlay(Mint,33,94,54,86,61,66,50,50,61,56,64,36,70,56,84,46,71,67,74,84,96,94,69,93,64,104,57,92);
            Gem(Gold,64,47,14);
            L(White,2,63,67,64,87,47,92);
            Dot(White,40,37,5);Dot(White,88,38,5);
            Dot(Bone,64,24,4);
        });
        Render("UI/Icons/Rituals/BestowCeremony",128,Gold,true,()=>{
            Inlay(Amethyst,37,86,45,74,65,67,84,76,92,86,94,98,34,98);
            L(Gold,4,43,78,63,95,85,78);
            Dot(Ink,64,65,17);Shade(Bone,0xb87847,50,50,28,28);
            Inlay(Gold,31,27,53,40,64,21,75,40,97,27,88,51,41,51);
            L(Bone,3,42,47,86,47);
            Gem(Mint,64,39,7);Gem(Amethyst,64,95,7);
            Speck(Bone,96,64,10);Speck(Bone,31,64,10);
        });
        Render("UI/Icons/RoyalFavor",128,Gold,false,()=>{
            // A small accolade medal. No dark ability bezel on the faction resource.
            Inlay(0xc23942,36,53,65,55,59,113,42,102,25,112);
            Inlay(0x9d1c48,63,54,92,56,103,112,85,102,69,114);
            L(Gold,4,42,60,35,103);L(Gold,4,89,65,96,103);
            Burst(Ink,64,54,54,12,15,.80f);Burst(Gold,64,54,49,12,15,.84f);
            Dot(Umber,64,54,39);Arc(Bone,3,64,54,37,158,150);
            Shade(0x405b68,0x151824,31,21,66,66);
            Inlay(Gold,35,37,53,50,64,30,75,50,93,37,85,67,43,67);
            L(Gold,5,47,73,81,73);Gem(Mint,64,55,10);
            Speck(White,99,26,10);
        });
    }
}
