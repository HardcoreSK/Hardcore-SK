using System;
using System.Drawing;
using System.Drawing.Drawing2D;

public static partial class PsyAtelier
{
    static void Shield(int col) {
        Inlay(col,64,23,99,36,95,71,85,87,64,105,43,87,33,71,29,36);
        Fill(Blend(col,Black,.28),64,28,95,38,91,69,82,84,64,100);
        Fill(Blend(col,White,.58),33,38,64,28,59,35,38,42,38,70);
        Fill(0x172b37,64,34,88,43,85,67,77,80,64,91,51,80,43,67,40,43);
        L(0x587282,2,43,45,64,37,85,45);
    }
    static void Bolt(float x,float y,float zoom,int color) {
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(zoom,zoom);
        Inlay(color,-4,-35,19,-35,4,-9,21,-9,-14,36,-5,6,-21,6);
        Fill(Bone,-1,-31,10,-31,-10,-1,-16,1);
        Fill(White,-8,-2,14,-5,0,0,-12,16);
        g.Restore(st);
    }
    static void Eye(float x,float y,int iris,bool hide=false) {
        var st=g.Save();g.TranslateTransform(x,y);
        using var shape=new GraphicsPath();
        shape.AddBezier(-43,0,-15,-35,15,-35,43,0);
        shape.AddBezier(43,0,15,35,-15,35,-43,0);
        shape.CloseFigure();
        if(hide){
            using var eye=Stroke(iris,6);
            g.DrawPath(eye,shape);
            Arc(iris,5,0,0,12);
        }else{
            Enamel(shape,Bone);
            Dot(Ink,0,0,22);Dot(iris,0,0,18);Dot(Black,0,0,10);
            Arc(White,2,0,0,16,40,90);Dot(White,-6,-7,4);
        }
        g.Restore(st);
    }
    static void Waves(float x,float y,float angle,float radius,int color){
        Arc(Ink,8,x,y,radius,angle-30,60);
        Arc(Ink,8,x,y,radius+11,angle-29,58);
        Arc(color,5,x,y,radius,angle-30,60);
        Arc(Blend(color,White,.23),5,x,y,radius+11,angle-29,58);
    }
    static void Fury(float size) {
        var st=g.Save();g.TranslateTransform(64,64);g.ScaleTransform(size,size);
        Halo(Red,0,0,48,140);
        Inlay(Red,-38,-29,-24,-14,-13,-23,0,-15,13,-23,24,-14,38,-29,32,1,25,11,25,20,8,36,0,32,-8,36,-25,20,-25,11,-32,1);
        Fill(0x89242c,0,-14,15,-20,22,-9,32,-17,27,6,17,14,9,26,0,31);
        Fill(0xffad59,-35,-22,-25,-10,-4,-2,-17,-1,-30,-7);
        Fill(Ink,-29,-5,-4,4,-10,11,-21,10);
        Fill(Ink,29,-5,4,4,10,11,21,10);
        L(Bone,3,-23,1,-12,5);L(Bone,3,23,1,12,5);
        Fill(Ink,-17,15,0,10,17,15,10,28,1,21,-10,28);
        Fill(Bone,-16,15,-6,13,-12,25);Fill(Bone,16,15,6,13,12,25);
        Gem(Sun,0,-13,7);
        g.Restore(st);
    }
    static void Mind() {
        Spell("Painblock",Mint,()=>{
            Shield(Mint);
            Fill(Gold,57,44,71,44,71,56,82,56,82,68,71,68,71,78,57,78,57,68,46,68,46,56,57,56);
            Fill(Bone,57,44,71,44,71,48,61,48,61,60,46,60,46,56,57,56);
            L(White,2,51,61,61,61,64,54,67,66,71,61,78,61);
            Speck(White,91,36,10);
        });
        Spell("Stun",Sun,()=>{
            Arc(0xff7c36,5,64,60,32,202,48);
            Arc(0xff7c36,5,64,60,32,22,48);
            var st=g.Save();g.TranslateTransform(62,59);g.RotateTransform(-21);g.ScaleTransform(1,.34f);
            Arc(Gold,8,0,0,39);g.Restore(st);
            Bolt(64,65,1.12f,Sun);
            Speck(Bone,40,36,12);Speck(Bone,93,76,11);Speck(White,95,34,8);
        });
        Spell("Burden",Gold,()=>{
            Arc(Ink,15,64,56,17);
            Arc(Gold,9,64,56,17);
            Arc(Bone,2,64,56,21,204,120);
            Inlay(0xacafb5,40,56,88,56,103,91,98,96,30,96,25,91);
            Fill(0x3c4653,48,61,84,61,95,88,34,88);
            Fill(Gold,58,62,70,62,70,71,82,71,64,87,46,71,58,71);
            Inlay(Gold,23,35,34,35,34,23,41,23,41,35,50,35,36,51);
            Inlay(Gold,78,35,88,35,88,23,95,23,95,35,105,35,91,51);
            Dot(Bone,34,90,2);Dot(Bone,94,90,2);
        });
        Spell("BlindingPulse",Gold,()=>{
            for(int i=0;i<12;i++)
                if(i%6!=0) Ray(Gold,5,64,64,i*30,33,44);
            Eye(64,64,Sun);
            Halo(0xffcc48,64,64,24,76);
            Burst(0xffb52b,64,64,19,6,30,.56f);
            Burst(White,64,64,33,4,0,.24f);Dot(White,64,64,6);
        });
        Spell("EntropyDump",Red,()=>{
            // A hot neural sink feeding a second vessel.
            Arc(0xff7450,7,43,65,21,40,280);
            Arc(Mint,7,85,65,21,222,273);
            Arrow(95,65,0,57,18,Gold);
            for(int i=0;i<3;i++){
                float x=42+12*i,y=39-3*i;
                Curve(Red,5,x,y,x+5,y-7,x-5,y-7,x,y-14);
            }
            Arc(Red,4,43,65,32,55,65);
            L(Mint,4,75,92,84,100,93,92);
        });
        Spell("EntropyLink",Mint,()=>{
            var st=g.Save();g.TranslateTransform(64,64);g.RotateTransform(-42);
            for(int i=0;i<2;i++){
                int c=i==0?Sun:Mint;
                g.RotateTransform(180);
                using var p=new GraphicsPath();p.AddArc(-47,-17,34,34,90,180);
                p.AddArc(-22,-17,34,34,270,180);p.CloseFigure();
                using var shadow=Stroke(Ink,16);using var metal=Stroke(c,10);
                g.DrawPath(shadow,p);g.DrawPath(metal,p);
                L(Blend(c,White,.7),2,-34,-19,-7,-19);
            }
            L(Mint,10,-18,17,-2,17);
            Wire(White,3,-12,0,11,0);
            g.Restore(st);
            Speck(White,36,41,11);Speck(Gold,96,89,9);
        });
        Spell("Beckon",Amethyst,()=>{
            // Finger curled toward the palm.
            var st=g.Save();g.TranslateTransform(-6,0);
            using var hand=new GraphicsPath();
            hand.AddLines(P(44,100,40,87,26,66));
            hand.AddBezier(26,66,20,55,33,49,39,56);
            hand.AddLine(39,56,47,64);hand.AddLine(47,64,47,40);
            hand.AddBezier(47,40,47,16,79,18,79,34);
            hand.AddBezier(79,34,79,47,70,47,66,39);
            hand.AddBezier(66,39,63,35,60,40,60,46);
            hand.AddLines(P(60,46,60,56,71,52,81,56,91,57,93,66,94,78,83,98));
            hand.CloseFigure();Enamel(hand,Bone);
            L(Umber,3,60,56,61,65,68,68);L(Umber,3,72,56,72,66);L(Umber,3,82,59,82,68);
            Inlay(Amethyst,46,90,84,90,81,101,46,101);
            Gem(Gold,65,94,7);
            g.Restore(st);
            Arrow(76,43,180,26,13,Amethyst);
        });
        Spell("NauseaPulse",Green,()=>{
            // A single continuous, tightening spiral.
            var p=new PointF[136];
            for(int i=0;i<p.Length;i++){
                float r=3+i*.255f;
                p[i]=Pt(64,64,i*5.7f-20,r);
            }
            using var trace=Stroke(Ink,12);g.DrawLines(trace,p);
            using var line=Stroke(Green,7);g.DrawLines(line,p);
            Arc(Bone,4,64,64,42,205,90);Arc(Bone,4,64,64,42,15,82);
            Dot(White,64,64,5);
            Dot(Green,22,64,5);Dot(Green,95,34,5);
        });
        Spell("Focus",Mint,()=>{
            for(int i=0;i<4;i++){
                int a=i*90;
                Arc(Gold,6,64,64,34,a+16,57);
                Ray(Mint,6,64,64,a,26,44);
            }
            Eye(64,64,Mint);
            Burst(White,64,64,15,4,0,.29f);
        });
        Spell("Berserk",Red,()=>Fury(1.13f));
        Spell("Invisibility",Sky,()=>{
            Eye(64,63,Sky,true);
            Wire(Bone,9,29,97,96,28);
            L(White,2,29,94,94,27);
            Speck(Sky,46,30,9);Speck(Sky,83,97,10);
        });
        Spell("BerserkPulse",Red,()=>{
            Waves(64,64,0,33,Red);Waves(64,64,180,33,Red);Fury(.82f);
            Arc(Sun,3,64,64,37,255,30);Arc(Sun,3,64,64,37,75,30);
        });
        Spell("AnimalBerserkPulse",Red,()=>{
            // A hunting hound rather than the human frenzy mask.
            Waves(64,62,0,33,Red);Waves(64,62,180,33,Red);
            Inlay(Bone,31,25,52,43,64,38,76,43,97,25,92,61,87,77,73,98,55,98,40,77,36,61);
            Fill(Umber,38,36,55,51,46,64,64,60,82,64,73,51,90,36,86,67,70,86,58,86,42,67);
            Fill(Ink,40,60,59,68,56,76,45,71);
            Fill(Ink,88,60,69,68,72,76,83,71);
            L(Red,4,45,64,55,69);L(Red,4,83,64,73,69);
            Fill(Ink,54,84,74,84,64,94);Fill(White,59,78,64,64,69,78);
        });
        Spell("Neuroquake",Amethyst,()=>{
            for(int i=0;i<8;i++){
                int angle=i*45+14;
                Arc(Amethyst,6,64,64,40,angle,23);
                Ray(White,3,64,64,angle-6,32,45);
            }
            using var brain=new GraphicsPath();
            brain.AddBeziers(P(66,32,49,21,35,38,42,45,26,47,27,65,37,69,27,84,41,94,51,89,56,100,65,99,70,92,
                               88,99,97,82,92,72,109,66,93,43,87,47,94,36,78,22,66,32));
            brain.CloseFigure();Enamel(brain,Amethyst);
            L(0x4d286f,4,41,45,49,50,47,58);L(0x4d286f,4,89,50,80,52,77,59);
            L(0x4d286f,4,37,71,51,72,54,80);L(0x4d286f,4,91,72,83,69,77,74);
            Wire(White,5,68,26,56,63,72,60,59,101);
        });
    }
}
