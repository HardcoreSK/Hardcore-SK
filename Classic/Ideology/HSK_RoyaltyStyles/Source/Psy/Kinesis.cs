using System;
using System.Drawing;
using System.Drawing.Drawing2D;

public static partial class PsyAtelier
{
    static void Portal(float x,float y,float zoom,float angle,int color){
        var st=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(zoom*.57f,zoom);
        Dot(Ink,0,0,34);
        Halo(color,0,0,35,142);
        Arc(color,8,0,0,30);
        Arc(White,3,0,0,27,125,155);
        Arc(color,3,0,0,16,0,165);
        g.Restore(st);
    }
    static void Arrow(float x,float y,float angle,float length,float width,int c){
        var st=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);
        Inlay(c,0,0,-width,-width*.88f,-width,-4,-length,-4,-length,4,-width,4,-width,width*.88f);
        Fill(Blend(c,White,.6),-1,0,-width,-width*.88f,-width,0);
        g.Restore(st);
    }
    static void Rock(float x,float y,float zoom){
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(zoom,zoom);
        Inlay(0xadaba6,-21,-8,-11,-19,8,-17,21,-4,18,14,-4,19,-22,7);
        Fill(0xe2caa7,-19,-7,-9,-17,9,-14,3,-3,-9,3);
        Fill(0x73626a,-8,3,3,-3,19,-4,16,11,-3,16);
        Fill(0x4c4652,3,-3,8,-16,20,-4,17,6);
        L(Bone,2,-18,-8,-8,1,2,-4);
        L(0x463c43,2,-7,4,-4,16);
        g.Restore(st);
    }
    static void Cloud(float x,float y,float zoom,int color) {
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(zoom,zoom);
        using var shape=new GraphicsPath();
        shape.AddBeziers(P(-29,17,-48,17,-48,-10,-31,-10,-30,-24,-14,-32,-3,-21,6,-36,30,-32,30,-13,
                           49,-15,52,17,32,17));
        shape.CloseFigure();Enamel(shape,color);
        Curve(Blend(color,Black,.38),3,-29,-8,-17,-9,-15,3,-21,7);
        Curve(Blend(color,Black,.38),3,29,-12,22,-14,14,-9,18,-2);
        Curve(White,2,3,-21,10,-30,23,-25,24,-19);
        g.Restore(st);
    }
    static void Kinesis(){
        Spell("Chunkskip",Sky,()=>{
            Portal(65,86,.95f,87,Sky);
            Rock(44,59,.86f);Rock(81,40,.75f);Rock(80,77,1.05f);
            Arc(White,3,65,86,26,55,64);
            Speck(Sky,46,31,9);Speck(Mint,101,57,7);
        });
        Spell("Farskip",Amethyst,()=>{
            Dot(Ink,61,65,39);
            Shade(Sky,0x293f69,24,28,74,74);
            var ball=g.Save();g.TranslateTransform(61,65);g.RotateTransform(-29);
            using(var axis=Stroke(Black,3)){
                g.DrawEllipse(axis,-16,-36,32,72);
                g.DrawEllipse(axis,-34,-15,68,30);
                g.DrawLine(axis,-37,0,37,0);
                g.DrawLine(axis,0,-36,0,36);
            }
            Arc(Bone,3,0,0,37);
            g.Restore(ball);
            Curve(Ink,10,26,95,34,76,51,60,90,35);
            Curve(Amethyst,6,26,95,34,76,51,60,90,35);
            Arrow(98,27,-37,42,18,Gold);
            Speck(White,33,83,10);
        });
        Spell("Skip",Sky,()=>{
            Portal(41,63,1.18f,9,Sky);Portal(87,63,1.18f,9,Mint);
            Arrow(96,65,0,61,19,Bone);
            Speck(White,48,31,9);Speck(White,79,97,9);
        });
        Spell("SkipChaos",Amethyst,()=>{
            Portal(50,66,1.03f,-18,Amethyst);
            Arrow(91,32,-38,44,16,Mint);
            Arrow(99,85,31,51,18,Gold);
            Speck(White,48,64,13);
            Speck(Amethyst,29,39,7);Speck(White,65,103,7);
        });
        Spell("SkipChaosMass",Amethyst,()=>{
            var st=g.Save();g.TranslateTransform(64,64);g.RotateTransform(20);
            for(int i=0;i<4;i++){
                Arrow(43,0,0,30,17,i%2==0?Amethyst:Mint);
                g.RotateTransform(90);
            }
            g.Restore(st);
            Burst(White,64,64,20,4,-25,.32f);Dot(Gold,64,64,7);
        });
        Spell("BulletShield",Sky,()=>{
            // A ricochet at the boundary, with a pair of hexagonal shield cells.
            Halo(Sky,64,71,42,124);
            Arc(Ink,9,65,70,34);Arc(Sky,6,65,70,34);
            Arc(White,2,65,70,34,196,104);
            for(int i=0;i<3;i++){
                float x=i==2?76:56,y=57+i%2*23+(i==2?12:0);
                L(Mint,2,x-13,y,x-6,y-11,x+6,y-11,x+13,y,x+6,y+11,x-6,y+11,x-13,y);
            }
            Inlay(Gold,21,54,30,39,42,37,48,48,41,55);
            Wire(Bone,5,50,45,66,23,82,28);
            Speck(White,50,45,13);
            Arc(Mint,4,65,70,27,11,52);
        });
        Spell("Flashstorm",Sky,()=>{
            Cloud(63,55,.94f,0x99a6de);
            Bolt(65,75,.9f,Sun);
            Bolt(36,74,.43f,Sky);Bolt(93,74,.44f,Sky);
        });
        Spell("Smokepop",0xc7d2ca,()=>{
            Cloud(55,51,.74f,0x90a7aa);
            Cloud(74,76,.78f,0xc0c7b9);
            Curve(Black,11,49,100,14,100,11,59,45,60,69,61,55,88,42,77);
            Curve(Bone,6,49,100,14,100,11,59,45,60,69,61,55,88,42,77);
            Curve(Black,9,69,77,108,52,106,108,72,97);
            Curve(0xbbcfdb,5,69,77,108,52,106,108,72,97);
        });
        Spell("SolarPinhole",Sun,()=>{
            Halo(Sun,64,64,51,178);
            Burst(0xf9762a,64,64,41,12,15,.53f);
            Burst(Gold,64,64,45,6,0,.37f);
            Burst(Bone,64,64,40,6,30,.53f);
            Dot(White,64,64,19);
            Dot(0x8a3920,64,64,13);Dot(Black,64,64,10);
            Arc(Sun,2,64,64,11,0,190);
        });
        Spell("Wallraise",Mint,()=>{
            // Warm stone is separate from the lifting field.
            void Brick(float x,float y,float w){
                Inlay(0xd0b392,x,y,x+w-2,y,x+w,y+15,x+1,y+15);
                Fill(Bone,x+1,y+2,x+w-3,y+1,x+w-6,y+4,x+4,y+5);
                L(0x907059,1.5f,x+w-6,y+7,x+w-14,y+11);
            }
            Brick(39,44,24);Brick(65,44,23);
            Brick(30,62,20);Brick(52,62,26);Brick(80,62,19);
            Brick(31,80,33);Brick(66,80,31);
            Arrow(64,19,-90,22,12,Mint);
            Arrow(26,42,-90,18,10,Mint);Arrow(101,42,-90,18,10,Mint);
        });
        Spell("Waterskip",0x35bbf6,()=>{
            using var drop=new GraphicsPath();
            drop.AddBeziers(P(64,18,60,31,38,47,38,66,38,96,90,96,90,66,90,46,70,33,64,18));
            drop.CloseFigure();Enamel(drop,0x2fbff2);
            Curve(White,5,60,41,56,48,42,61,50,71);
            Arc(Mint,4,65,63,18,16,60);
            Curve(Mint,4,28,82,33,100,83,108,99,81);
            Dot(Sky,28,68,5);Dot(Sky,98,60,4);Dot(Sky,103,73,3);
        });
    }
}
