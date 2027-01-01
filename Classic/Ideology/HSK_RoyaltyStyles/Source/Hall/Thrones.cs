using System;
using System.Drawing;
using System.Drawing.Drawing2D;

public static partial class ImperialHall
{
    // Beaten, stepped metal base with a narrow polished edge and hand-cut inlay.
    static void BasePlate(float x,float y,float a,float b,float depth,bool steps=true){
        float r=7;
        Fill(Poly(x,y+r,x+r,y,x+a-r,y,x+a,y+r,x+a,y+b+depth-r,x+a-r,y+b+depth,x+r,y+b+depth,x,y+b+depth-r),135,57,2.4f,255);
        Fill(Poly(x,y+r,x+r,y,x+a-r,y,x+a,y+r,x+a,y+b-r,x+a-r,y+b,x+r,y+b,x,y+b-r),218,132,2,255,75);
        Line(248,1.3f,x+2,y+r,x+r+1,y+2,x+a-r,y+2);
        Line(86,1.2f,x+3,y+b-r,x+r,y+b-1,x+a-r,y+b-1,x+a-2,y+b-r);
        if(steps){
            Line(Ink,3,x+r+3,y+b+depth*.5f,x+a-r-3,y+b+depth*.5f);
            Line(Gold,1.25f,x+r+4,y+b+depth*.5f,x+a-r-4,y+b+depth*.5f);
            for(int j=0;j<4;j++)Stud(x+r+10+(a-2*r-20)*j/3,y+b+depth*.5f,1.9f);
        }
    }
    static void Star(float x,float y,float sz,bool gem){
        At(x,y,sz,sz,0,()=>{
            for(int i=0;i<8;i++){
                float len=i%2==0?18:13;
                At(0,0,1,1,i*45,()=>{
                    Fill(Poly(0,-len,3.8f,-5,0,-1,-3.8f,-5),Glint,0xae6d35,1.5f);
                    Fill(Poly(.2f,-len+2,2.4f,-5,.2f,-3),0x93532f);
                    Line(0xffedb5,.8f,-1.7f,-6,0,-len+3);
                });
            }
            Fill(Oval(0,0,7.3f,7.3f),Glint,Shadow,1.4f);
            if(gem)Gem(0,0,4.7f,true);else Stud(0,0,4);
        });
    }
    static void Feathers(){
        // All of the overlapping edge details sit behind the structural frame.
        for(int i=4;i>=0;i--){
            float x=47-i*1.1f, y=i*13+34;
            Fill(Poly(x-2,y+41,x+22,y+21,x+25,y-11,x+10,y+2,x-4,y+11),0xffd57f,0x985732,2,0,45);
            Fill(Poly(x+2,y+31,x+19,y+18,x+21,y+1,x+13,y+13),0x724329);
            Line(Glint,1.5f,x+1,y+13,x+16,y+3,x+22,y-5);
            Line(0xb07c45,1.2f,x+7,y+20,x+18,y+10);
        }
        Fill(Poly(46,114,58,98,63,106,58,129,46,132),168,85,2,255);
        Stud(55,112,3);
    }
    static void DrapedBack(bool front){
        var main=new GraphicsPath();
        main.AddPolygon(P(75,132,75,58,67,48,70,37,93,33,114,20,128,16,142,20,163,33,186,37,189,48,181,58,181,132));
        Fill(main,231,123,3,255,35);
        Line(252,1.6f,71,45,73,40,94,36,116,23,128,20,139,23,162,36,183,40);
        Fill(Poly(80,131,80,54,76,45,97,41,113,30,128,26,143,30,159,41,180,45,176,54,176,131),0xf3cb73,0x996538,2);
        Fill(Poly(84,127,84,53,82,49,100,45,116,35,128,32,140,35,156,45,174,49,172,53,172,127),front?0x5d2635:112,front?0x260d1f:66,1.7f,front?0:255);
        if(front){
            Fill(Round(89,54,78,79,11),0xa04850,0x541e34,1.5f,0,68);
            // Quilted silk, bounded by the brass rim.
            for(int y=59,j=0;y<129;y+=12,j++)
                for(int x=97+(j%2)*10;x<163;x+=20){
                    if(y<117&&x<154){
                        Line(0x561a2d,1.25f,x,y,x+10,y+12);
                        Line(0xc16b62,.78f,x,y+1.4f,x+10,y+13.4f);
                    }
                    if(y<117&&x>100){
                        Line(0x571b34,1.25f,x,y,x-10,y+12);
                        Line(0xb35f60,.78f,x,y+1.3f,x-10,y+13.3f);
                    }
                    Stud(x,y,1.55f);
                }
        }else{
            Fill(Poly(89,122,89,55,107,48,128,38,149,48,167,55,167,122),180,104,1.6f,255);
            Both(128,0,()=>{
                Bez(62,2,4,112,20,88,40,103,30,63);
                Bez(240,1,5,114,22,89,41,104,31,65);
                Bez(80,1.7f,32,103,15,134,3,104,21,99,29,97,27,110,21,107);
                Line(82,2,6,123,29,119,35,104);
                Line(219,1,6,124.5f,29,120.5f,35,106);
            });
            Star(128,79,1.7f,false);
        }
        Both(128,0,()=>{
            Fill(Poly(42,49,51,43,51,126,42,126),206,105,1.7f,255,0);
            Line(242,1.3f,44,52,44,117);
            Line(Gold,1.7f,49,57,49,118);
            for(int i=0;i<4;i++)Stud(46,60+i*15,2.1f);
            Fill(Poly(39,44,54,42,53,51,39,54),Glint,Shadow,1.4f);
            Stud(46,47,2);
        });
        // A warm gold fan carries the small enamel star above the occupant's head.
        Both(128,0,()=>{
            Fill(Poly(0,29,12,24,30,17,26,28,40,24,34,36,22,42,1,41),Glint,0xa8652a,1.95f);
            Line(Shadow,1.7f,6,38,24,31,36,28);
            Line(Glint,1.45f,9,38,23,33,33,30);
            Line(Shadow,1.25f,4,35,20,27,26,22);
        });
        Star(128,32,1.18f,true);
    }
    static void ThroneLeg(){
        Fill(Poly(40,127,61,126,60,143,56,151,59,157,61,161,40,161,43,150,41,143),211,105,2,255,24);
        Fill(Round(38,157,24,8,2),195,89,2,255);
        Fill(Round(41,154,18,4,1),Glint,Shadow,1.1f);
        Line(250,1.3f,44,138,48,145,46,152);Line(87,1.3f,56,139,53,149,55,153);
        Gem(50,145,5.1f);
    }
    static void ThroneFront(){
        BasePlate(38,86,180,96,10);BasePlate(47,87,162,83,9);
        BasePlate(57,92,142,67,8,false);
        Both(128,0,Feathers);
        DrapedBack(true);
        Fill(Round(71,116,114,36,4),177,72,2.3f,255);
        Fill(Poly(75,132,181,132,178,151,146,147,128,156,110,147,78,151),172,109,1.7f,255);
        Both(128,0,()=>{
            Line(62,2.2f,3,148,19,141,33,145,44,142);
            Line(255,1.1f,4,150,20,143,33,147,44,144);
        });
        Gem(128,148,6.6f,true);
        Fill(Round(84,111,88,25,7),0x7d263c,0x371427,2.2f);
        Fill(Round(84,107,88,24,8),0xd47d6d,0x702637,2);
        Line(0xffae89,1.55f,90,125,94,128,160,128,165,124);
        Bez(0x68273b,1.5f,93,110,110,115,146,114,162,110);
        Both(128,0,()=>{
            ThroneLeg();
            Fill(Poly(38,131,39,108,43,94,40,91,55,85,56,104,62,122,58,137,44,136),211,85,2.1f,255);
            Fill(Poly(39,92,43,87,54,90,61,119,58,126,39,125,37,121,42,104),229,159,1.85f,255,0);
            Line(246,1.55f,42,96,43,106,40,119,55,120);
            Line(102,1.55f,51,94,52,106,57,117);
            Fill(Oval(49,128,12,9.3f),Glint,Shadow,2);
            Fill(Oval(49,128,8,6.4f),194,93,1.35f,255);
            Stud(49,128,4.5f);
        });
        Fill(Poly(108,158,148,158,153,181,103,181),0x883b4a,0x50192b,1.4f);
        Line(Gold,1.5f,110,159,106,179,150,179,146,159);
        Gem(128,170,6);
    }
    static void ThroneBack(){
        BasePlate(38,64,180,110,8);BasePlate(47,66,162,91,8);
        BasePlate(57,72,142,74,8,false);
        Both(128,0,()=>{
            Fill(Poly(33,69,55,72,63,100,55,127,36,129),218,95,2,255);Stud(46,84,4);
        });
        At(0,24,1,1,0,()=>{
            Both(128,0,Feathers);DrapedBack(false);
            Fill(Round(75,115,106,16,4),188,80,2.1f,255);
            Line(240,1.3f,82,119,174,119);Line(Gold,2,83,126,173,126);
            Both(128,0,()=>{
                Fill(Poly(34,119,56,119,59,140,32,140),202,97,2,255,36);
                Fill(Round(31,130,30,11,2),188,96,2,255);Stud(45,124,3);
            });
            Gem(128,124,6,true);
        });
    }
    static void ThroneSide(){
        BasePlate(66,37,122,178,8);
        BasePlate(68,45,107,159,10);
        BasePlate(73,57,92,135,9);
        Fill(Poly(153,107,182,103,182,154,153,150),0x92394c,0x411626,1.4f);
        Line(Gold,1.5f,154,110,179,107,179,150,154,147);
        Gem(170,128,6);
        Fill(Poly(86,70,127,66,152,69,153,91,130,96,86,90),190,78,2,255);
        Fill(Round(86,66,68,12,4),223,111,2,255);
        Line(241,1.2f,92,68,149,69);Stud(146,72,3.5f);
        Fill(Round(83,100,74,64,9),0x803b43,0x401322,2.2f);
        Fill(Round(84,92,72,59,8),0xc77a6c,0x6a233a,2.4f,0,22);
        Line(0xf19c85,1.4f,148,99,153,104,153,143,149,147);
        Fill(Poly(75,17,91,15,104,39,108,84,105,150,99,175,76,176),208,103,2.6f,255,0);
        Fill(Poly(95,40,105,63,109,88,110,126,108,148,98,164,92,126),0xaa4b4d,0x4a1725,1.6f);
        for(int k=0;k<6;k++){
            float y=40+k*18;
            Fill(Poly(74,y,85,y+4,91,y+41,71,y+30,64,y-6),Glint,0x864723,2,0,45);
            Line(Shadow,1.5f,69,y+2,78,y+24,84,y+27);
        }
        Fill(Poly(73,27,81,12,97,29,93,43,78,40),Glint,Shadow,2);
        Gem(84,30,7,true);
        Fill(Round(88,146,67,37,4),181,76,2,255);
        Fill(Round(91,154,61,18,3),97,159,1.7f,255);
        Line(216,1.25f,95,170,148,170);
        for(int x=90;x<=145;x+=55)At(x-50,24,1,1,0,ThroneLeg);
        Fill(Round(74,136,84,19,6),200,95,2.2f,255);
        Fill(Poly(76,132,87,129,100,135,144,135,155,140,158,149,154,153,146,146,99,145,85,149,76,145),239,156,2.2f,255);
        Line(249,1.6f,83,132,101,138,144,138,151,141);
        Line(120,1.25f,99,143,144,143);
        Stud(83,142,7);Stud(151,147,6);
        Star(117,160,.77f,true);
    }
    static void Thrones(){
        foreach(string side in new[]{"south","east","north"}){
            Begin(256,256,512,true);
            if(side=="south")ThroneFront();else if(side=="east")ThroneSide();else ThroneBack();
            Save(F+"GrandThrone_"+side,"m");
        }
    }
}
