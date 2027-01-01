using System;
using System.Drawing;
using System.Drawing.Drawing2D;

public static partial class ImperialHall
{
    // Instruments use their regular HSK non-complex shader and the timber tint.
    // The leg axes, shadows and vertical faces stay vertical when the board turns.
    static void Harp(){
        Begin(192,192);
        At(96,5,1.08f,1,0,()=>At(-96,0,1,1,0,()=>{
        // Plinth, cleats and rosette.
        Fill(Poly(68,112,75,107,116,106,129,111,130,118,123,123,73,124,67,120),0xce935c,0x56372a,2.4f);
        Fill(Poly(68,112,79,104,116,104,128,112,125,116,73,117),0xf4c184,0x916345,1.8f);
        Line(Glint,1.2f,74,115,119,114,124,112);
        Bez(0x965c2e,1.1f,75,112,83,103,91,117,99,108);
        Bez(Glint,.95f,75,113,83,104,91,118,99,109);
        for(int i=0;i<5;i++){
            int x=77+i*6;
            Fill(Round(x,119,3,7,1),Glint,Shadow,1);
        }
        // The soundboard connects the foot of the pillar to the left tuning volute.
        At(175,0,-.84f,1,0,()=>{
        Fill(Poly(68,109,72,97,96,60,117,34,120,31,122,42,110,66,89,108,81,114),0xd3996b,0x4c251b,2.6f,0,20);
        Fill(Poly(72,106,81,89,117,33,119,34,106,65,84,108),0xffdf9a,0xac6840,1.5f,0,30);
        Line(Glint,1.1f,72,109,88,84,108,49);
        Line(0x71412c,1.5f,81,108,101,70,113,49);
        for(int i=0;i<3;i++){
            int x=81+i*9,y=98-i*16;
            Fill(Oval(x,y,3.8f-i*.6f,4.4f-i*.6f),0x6a4834,0x251a19,1);
            Bez(0xffdca9,1,x-3,y,x-5,y+5,x+1,y+7,x+3,y+3);
        }
        });
        // The strings run between the neck and the inner edge of the soundboard.
        for(int j=0;j<13;j++){
            float x=83+2.31f*j;
            float y=34+(float)Math.Sin((j-1)*.33)*5;
            float bottom=42+1.94f*(x-81);
            Line(j%4==0?0x603320:0x493932,1.22f,x,y,x-.5f,bottom);
            Line(j%4==0?0xff9063:0xffe6aa,.68f,x-.43f,y,x-.98f,bottom);
            Stud(x-.7f,bottom,1.32f);
        }
        // Fluted pillar.
        Fill(Poly(113,28,125,28,123,78,127,109,121,114,112,111,116,76),0xf9d58a,0x8c4c27,2,0,15);
        Line(Glint,1.15f,115,40,118,77,115,106);
        Line(0x693b29,1.65f,121,43,120,74,123,104);
        Fill(Round(111,102,17,8,2),Glint,Shadow,1.3f);Stud(118,109,3);
        Fill(Round(111,36,16,6,2),Glint,Shadow,1.45f);
        var neck=new GraphicsPath();
        neck.AddBezier(70,36,79,16,94,44,109,25);
        neck.AddBezier(109,25,118,14,134,25,124,36);
        neck.AddBezier(124,36,111,29,111,48,93,43);
        neck.AddBezier(93,43,77,35,80,54,71,46);
        neck.CloseFigure();
        Fill(neck,0xffdb8b,0x965731,2.2f);
        Bez(Glint,1.4f,74,34,82,20,95,46,111,26,116,20,124,23,125,28);
        for(int i=0;i<9;i++){
            float x=81+3.7f*i;
            float y=34+5.4f*(float)Math.Sin((i-.75)*.54);
            Stud(x,y,1.5f);
        }
        Fill(Oval(75,38,7.3f,7.5f),Glint,Shadow,2);
        Gem(75,38,4,true);
        Fill(Oval(120,30,7.6f,7.6f),Glint,Shadow,1.7f);
        Gem(120,30,4.5f);
        Star(110,113,.56f,true);
        }));
        Save(J+"harp_south");
    }

    static int rotation;
    static float zStretch;
    static void Orient(float depth,Action body){
        At(112,101+depth,1,zStretch,rotation,body);
    }
    static void TurnedLeg(float x,float y,bool piano){
        double rad=rotation*Math.PI/180;
        float px=112+(float)(Math.Cos(rad)*x-Math.Sin(rad)*y);
        float py=101+zStretch*(float)(Math.Sin(rad)*x+Math.Cos(rad)*y);
        At(px,py,piano?1.14f:.98f,1,0,()=>{
            Fill(Poly(-6,0,6,0,6,10,3,23,5,29,4,36,-4,36,-5,29,-3,21,-6,10),piano?0x686061:0xc79563,piano?0x1e1d23:0x53352a,2.1f,0,19);
            Fill(Round(-5,31,10,5,1.8f),0xffdf91,0x865237,1.5f);
            Fill(Round(-5,17,10,5,2),0xeac288,0x67452b,1.45f);
            Line(piano?0xbdad9a:0xf6d994,1.15f,-2,23,-2,28);
        });
    }
    static GraphicsPath Cabinet(bool piano){
        var path=new GraphicsPath();
        if(piano){
            // Grand piano with a broad, curved treble belly and straight bass edge.
            path.AddLine(-83,70,-83,-49);
            path.AddBezier(-83,-49,-83,-98,-16,-98,13,-71);
            path.AddBezier(13,-71,34,-53,7,-24,53,-13);
            path.AddBezier(53,-13,82,-8,83,3,83,22);
            path.AddLine(83,22,83,70);
            path.AddLine(83,70,-83,70);
        }else{
            path.AddLine(-54,81,-54,-83);path.AddLine(-54,-83,-21,-83);
            path.AddBezier(-21,-83,25,-40,1,2,54,16);
            path.AddLine(54,16,54,81);path.AddLine(54,81,-54,81);
        }
        path.CloseFigure();return path;
    }
    static void CaseRim(bool piano,int border,float width){
        using var c=Cabinet(piano);using var pen=Stroke(border,width);g.DrawPath(pen,c);
    }
    static void Keys(float half,float y,int count,bool lower,bool reverse){
        float pitch=2*half/count;
        float height=lower?12:19;
        Fill(Round(-half-2,y-2,2*half+4,height+5,1),Ink,0x312826,1.2f);
        for(int i=0;i<count;i++){
            float x=-half+pitch*i;
            Fill(Round(x+.28f,y,pitch-.48f,height,.34f),reverse?0x635654:0xcbbfad,reverse?0x211c22:0xfff1cf);
            Line(reverse?0xb59c74:0xe6dbb9,.65f,x+.65f,y+height-.7f,x+pitch-.65f,y+height-.7f);
        }
        for(int i=0;i<count-1;i++){
            if(i%7==2||i%7==6)continue;
            float x=-half+(i+1)*pitch-.48f;
            Fill(Round(x-.72f,y-1,pitch*.68f,height*.62f+1,.45f),reverse?0xf9eac5:0x464042,reverse?0xaa9575:0x151318,.55f);
        }
        Line(0x5d2731,1.65f,-half,y-1,half,y-1);
    }
    static void ScoreRest(float half,float y,bool piano){
        Fill(Round(-half,y,half*2,11,1.7f),piano?0x4f4546:0xcd9164,piano?0x211e21:0x422521,1.65f);
        Line(0xffd698,1,-half+2,y+2,half-2,y+2);
        for(int j=-3;j<=3;j++)if(j!=0){
            float x=j*half/4;
            Fill(Poly(x-3,y+6,x,y+3,x+3,y+6,x,y+9),0x19191c,0x7f6851,.7f);
        }
        Gem(0,y+6,3.7f,true);
        Fill(Round(-half-2,y+10,half*2+4,3.4f,1),piano?0xffe7ac:0xf6cb78,0x614730,1);
    }
    static void Grand(){
        Fill(Cabinet(true),0x524e4b,0x262227,2.5f,0,36);
        At(0,-1,.925f,.91f,0,()=>{
            Fill(Cabinet(true),0xb58655,0x594030,1.75f,0,26);
            At(0,0,.953f,.944f,0,()=>Fill(Cabinet(true),0xe2ba75,0x885731,1.5f,0,68));
        });
        // Continuously staggered pinblock and cast struts.
        Fill(Poly(-70,-45,-54,-65,-29,-71,-14,-65,8,-54,12,-30,28,-11,53,-3,68,8,67,24,-70,24),0xbc904e,0x684128,1.5f);
        for(int j=0;j<31;j++){
            float x=-65+j*4.25f;
            float peak=x<0?-66+Math.Abs(x+30)*.57f:x<30?-52+x*1.63f:-3+(x-30)*.4f;
            Line(0x5c3828,1.85f,x*.8f-5,peak,x,23);
            Line(0xffda86,.95f,x*.8f-4.1f,peak,x+.8f,23);
            Stud(x*.8f-5,peak,1.35f);
        }
        foreach(int i in new[]{-1,0,1}){
            float x=-6+39*i,ty=i==1?-10:-54;
            Line(0x533423,6,x,ty,x+12,23);
            Line(Gold,4.1f,x-.2f,ty-.3f,x+12,23);
            Line(Glint,1.3f,x-1,ty-.3f,x+11,23);
        }
        for(int j=0;j<3;j++){
            float rx=-15+j*6, ry=-44+j*15;
            Fill(Oval(rx,ry,5.3f,5.3f),0xe1b671,0x996c49,1.2f);
            Fill(Oval(rx,ry,3.8f,3.8f),0x241d19);
        }
        Line(0x4f2d22,6,-57,-34,-10,-48,7,-34,21,-7,63,7);
        Line(0xe4b871,3.6f,-57,-34,-10,-48,7,-34,21,-7,63,7);
        // Partially raised, highly polished ebony lid. Its cast shadow lies over the bass strings.
        var lid=new GraphicsPath();lid.AddLine(-81,18,-81,-47);
        lid.AddBezier(-81,-47,-81,-81,-56,-88,-36,-84);
        lid.AddLine(-36,-84,-27,18);lid.CloseFigure();
        Fill(lid,0x655a58,0x262327,2.25f,0,18);
        Bez(0xd0b895,1.45f,-78,9,-79,-63,-80,-74,-42,-82);
        Line(0x171418,2,-40,-76,-32,18);
        Line(0xa18665,1.4f,-39,-72,-31,17);
        Fill(Poly(-77,-40,-75,-51,-41,-68,-40,-65),0x81766d);
        Fill(Poly(-77,-34,-77,-37,-41,-63,-41,-61),0x665c5d);
        for(int j=0;j<3;j++)Fill(Round(-84,-44+j*24,7,11,1),Glint,Shadow,1.3f);
        Fill(Round(-79,21,158,46,2),0x635b56,0x272327,2);
        Line(Gold,1.9f,-79,25,79,25);
        Keys(70,44,49,false,false);
        ScoreRest(38,25,true);
        for(int i=-1;i<=1;i+=2){
            Fill(Round(i*76-5,42,10,23,2),0x635a55,0x272126,1.75f);
            Stud(i*76,53,2.2f);
            for(int j=0;j<4;j++)Stud(i*52,31+j*2,.88f);
        }
        Line(0xd2a468,1.05f,-78,68,78,68);
        CaseRim(true,Ink,2.25f);
    }
    static void Clavier(){
        Fill(Cabinet(false),0x8f4b35,0x472722,2.4f,0,28);
        At(0,0,.94f,.95f,0,()=>Fill(Cabinet(false),0xe3bd73,0x9e5e3b,1.3f));
        At(0,0,.88f,.893f,0,()=>Fill(Cabinet(false),0xf5c286,0x9a5c43,1.35f,0,55));
        for(int j=0;j<23;j++){
            float x=-42+3.75f*j;
            float peak=x<-21?-67:x<0?-65+(x+21)*2.1f:x<20?-21+x*1.63f:12+(x-20)*.4f;
            Line(0x5a3626,1.35f,x*.90f-3,peak,x,39);
            Line(0xffdf9d,.68f,x*.90f-2.4f,peak,x+.6f,39);
            Stud(x*.90f-3,peak,1.1f);
        }
        Bez(0x532c23,5,-43,-55,-10,-64,-20,8,43,25);
        Bez(0xe19561,2.3f,-44,-56,-9,-64,-19,8,43,25);
        Fill(Oval(-24,-8,14,14),Glint,Shadow,1.6f);
        Fill(Oval(-24,-8,11,11),0x5b352f,0x261a21,1);
        Star(-24,-8,.55f,true);
        Fill(Round(-51,33,102,46,2),0x8c5639,0x582e27,1.6f);
        Fill(Round(-49,36,98,41,1),0x354746,0x203438,1.2f);
        Line(Glint,1.45f,-50,37,50,37);
        Keys(42,44,29,true,true);
        Keys(43,60,30,true,false);
        ScoreRest(27,25,false);
        Both(0,0,()=>{
            Line(Glint,1.05f,48,44,48,73);
            Stud(46,45,1.9f);Stud(46,55,1.9f);Stud(46,69,1.9f);
            Fill(Round(49,33,5,45,1),0xefab73,0x7c452c,1.5f);
        });
        for(int j=0;j<3;j++)Fill(Round(-55,-61+35*j,6,11,1.1f),Glint,Shadow,1.2f);
        Line(0xfcda95,1.15f,-49,78,49,78);
        CaseRim(false,Ink,2);
    }
    static void Instrument(bool piano,int dir){
        Begin(224,224);
        rotation=dir*90;zStretch=.912f;
        float x=piano?74:45, y=piano?60:72;
        TurnedLeg(-x,y,piano);TurnedLeg(x,y,piano);
        TurnedLeg(piano?-52:-42,piano?-62:-70,piano);
        if(!piano)TurnedLeg(6,-16,false);
        // Lyre and pedals.
        Orient(27,()=>{
            Fill(Round(-12,y-19,24,17,2),0x9a794b,0x351e1c,1.9f);
            for(int j=-1;j<=1;j++)Fill(Round(j*5-1.5f,y-11,3.2f,12,1.25f),0xffecad,0x925c2f,1.2f);
        });
        for(int k=16;k>0;k--){
            int d=k;
            Orient(k,()=>{
                int tint=14+2*(16-d);
                int rgb=piano?0x0f0d12+tint*0x010101:0x3e201b+tint*0x020101;
                Fill(Cabinet(piano),rgb,-1,d==16?3:d==7?1.5f:0);
                if(d==4)CaseRim(piano,Gold,1.5f);
                if(d==11)CaseRim(piano,piano?0x635043:0xbb7d4e,1);
            });
        }
        Orient(0,()=>{if(piano)Grand();else Clavier();});
        Save(J+(piano?"GrandPiano_":"Harpsichord_")+new[]{"south","west","north","east"}[dir]);
    }
    static void Instruments(){
        Harp();
        for(int i=0;i<4;i++)Instrument(true,i);
        for(int i=0;i<4;i++)Instrument(false,i);
    }
}
