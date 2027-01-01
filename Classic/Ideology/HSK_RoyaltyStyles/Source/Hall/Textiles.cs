using System;
using System.Drawing;
using System.Drawing.Drawing2D;

public static partial class ImperialHall
{
    static void EndPost(float x,float top,float foot){
        Fill(Round(x-13,foot-2,26,8,2),0x935833,0x331d1a,2.1f);
        Fill(Poly(x-13,foot-2,x-6,foot-6,x+6,foot-6,x+13,foot-2,x+10,foot+2,x-10,foot+2),0xbd8750,0x754028,1.3f);
        Fill(Round(x-4.1f,top,8.2f,foot-top,2),0xc69b61,0x4e2d20,1.8f,0,20);
        Line(0x5b3628,1.05f,x+.7f,top+9,x+.5f,foot-9);
        Fill(Round(x-6,foot-12,12,10,1),Glint,Shadow,1.5f);
        Line(Shadow,1,x-5,foot-6,x+5,foot-6);
        Fill(Round(x-6,top-5,12,11,2),Glint,Shadow,1.6f);
        Gem(x,top-8,6,true);
    }
    static void Fold(float x,float y,float a,float b,int v,float lean){
        var path=new GraphicsPath();
        path.AddBezier(x,y,x+lean,y+b*.6f,x-3+lean,y+b*.66f,x-1,y+b);
        path.AddBezier(x-1,y+b,x+a*.15f,y+b+1,x+a*.76f,y+b+3,x+a,y+b-1);
        path.AddBezier(x+a,y+b-1,x+a+lean-3,y+b*.68f,x+a+lean,y+b*.6f,x+a,y);
        path.CloseFigure();Fill(path,v,75,1,255,1,61);
        Bez(v+11,1.3f,x+2,y+2,x+2+lean,y+b*.56f,x+lean-1,y+b*.6f,x+1,y+b-3);
        Bez(74,1.3f,x+a-1,y+11,x+a+lean-1,y+b*.4f,x+a+lean-4,y+b*.7f,x+a-1,y+b-3);
        Bez(46,4.2f,x-1,y+b-6,x+a*.25f,y+b-4,x+a*.65f,y+b-3,x+a,y+b-7);
        var trim=new GraphicsPath(); trim.AddBezier(x-1,y+b-6,x+a*.25f,y+b-4,x+a*.65f,y+b-3,x+a,y+b-7);
        trim.AddBezier(x+a,y+b-7,x+a*.65f,y+b,x+a*.25f,y+b-1,x-1,y+b-3);
        trim.CloseFigure();Fill(trim,Glint,0x996430,.45f);
    }
    static void Braid(float x,float y,float len){
        Line(0x392215,3.8f,x,y,x+1,y+len);
        Line(Glint,1.28f,x-.3f,y,x+.7f,y+len);
        Fill(Poly(x+1,y+len-3,x+6,y+len+8,x-4,y+len+8),Glint,0x985e32,1.3f);
        Line(Shadow,.8f,x+1,y+len+1,x+1,y+len+7);
        Stud(x+1,y+len,3.5f);
    }
    static void Valance(){
        var v=new GraphicsPath();
        v.AddLine(-55,0,52,0);
        v.AddBezier(52,0,32,28,21,30,0,18);
        v.AddBezier(0,18,-16,34,-36,25,-55,0);
        Fill(v,213,101,2,255);
        Both(0,0,()=>{
            Bez(84,2,3,7,18,19,32,14,47,3);
            Bez(238,1.35f,0,6,18,17,26,13,43,4);
            Bez(71,3.5f,1,16,19,27,34,25,49,3);
            Bez(Gold,2,2,16,20,27,36,23,49,3);
            Bez(Glint,1,4,16,20,25,32,23,48,3);
            Stud(26,21,2.4f);
        });
    }
    static void Drapes(){
        Begin(268,268,512,true);
        EndPost(79,48,145);EndPost(189,48,145);
        Fill(Round(67,43,134,8,4),0xffd690,0x744729,2);
        Line(Glint,1.3f,69,45,199,45);Stud(67,47,4.2f);Stud(201,47,4.2f);
        Fill(Poly(78,48,190,48,192,132,174,135,150,131,129,135,100,132,76,135),109,76,2,255);
        for(int i=0;i<10;i++){
            int side=(i<5?-1:1);
            int k=i<5?i:9-i;
            float x=79+i*11;
            Fill(Round(x+1,43,8,16,3),224,151,1.5f,255);
            Fold(x,51,11.55f,81-k%3*1.6f,223-9*(k%3),side*(5-k));
        }
        Both(134,49,()=>{
            Fill(Poly(49,4,58,4,53,43,60,78,50,82,43,51,45,41,38,28),202,103,1.5f,255,30);
            Bez(224,1.3f,46,16,59,39,44,41,55,76);
            Fill(Round(44,40,11,5,1.5f),Glint,Shadow,1.1f);
            Braid(48,43,20);
        });
        At(134,51,1,1,0,Valance);
        Braid(133,61,23);Star(134,56,.79f,true);
        Save(F+"Drape_south","m");
        Begin(268,268,512,true);
        At(0,8,1,1,0,()=>{
        EndPost(134,16,84);
        Fill(Poly(131,15,137,15,149,108,145,183,121,183,120,83),118,69,1.8f,255,0);
        for(int i=0;i<9;i++){
            float y=17+i*11;
            Fill(Poly(131,y,137,y,149,y+29,143,y+80,124,y+80,119,y+39),203-i%3*10,74,1.1f,255,6);
            Line(92,1,137,y+6,147,y+39,141,y+75);
            Fill(Round(121,y+72,24,3,1),Glint,Shadow,.7f);
        }
        Fill(Round(130,15,8,99,2),0xbb8354,0x5e371f,1.75f,0,5);
        Line(0xf6cb8d,1.2f,132,17,132,110);
        for(int i=0;i<10;i++)Fill(Round(129,18+i*9,10,7,2),229,117,1.2f,255,35);
        Both(134,0,()=>{
            Fill(Poly(3,105,14,107,9,142,15,182,6,186,3,146),210,72,1.5f,255,29);
            Line(216,1.1f,8,115,6,142,10,179);
            Line(105,1.3f,12,113,8,142,13,181);
            Fill(Round(4,140,7,5,1.3f),Glint,Shadow,1.3f);
            Braid(9,143,23);
        });
        EndPost(134,113,196);
        Fill(Round(124,109,20,7,2),Glint,Shadow,1.5f);
        Fill(Round(127,114,14,7,2),Glint,Shadow,1);
        Gem(134,115,5,true);
        });
        Save(F+"Drape_east","m");
    }
    static void Braziers(){
        foreach(bool cold in new[]{false,true}){
            Begin(64,64,128,true);
            int pale=cold?0x9fe0e9:Glint;
            int metal=cold?0x36647a:Shadow;
            // Keep coals unlit. The flame overlay and coloured light belong to the game.
            Fill(Poly(11,47,17,42,47,42,53,47,53,53,47,58,17,58,11,53),153,65,2.2f,255);
            Fill(Poly(11,47,17,39,47,39,53,47,47,53,17,53),212,106,1.8f,255);
            Fill(Oval(32,45,16,6.7f),145,77,1.5f,255);
            Fill(Poly(24,33,40,33,39,40,44,45,39,48,25,48,20,45,25,40),185,98,1.6f,255,18);
            Fill(Oval(32,42,10,3.5f),pale,metal,1.35f);
            Fill(Poly(8,21,56,21,53,32,43,41,21,41,11,32),198,66,2.4f,255,65);
            Fill(Oval(32,20,25,13),219,89,2.2f,255);
            Fill(Oval(32,19,21.5f,10.1f),53,24,1.6f);
            for(int j=0;j<3;j++)
            for(int i=-2;i<=2;i++){
                if(Math.Abs(i)==2&&j!=1)continue;
                float x=32+i*7+1-(j*3)%4,y=14+j*5.5f+i%2;
                Fill(Poly(x-4,y,x-2.5f,y-2.1f,x+2,y-2.4f,x+4,y+.6f,x+3,y+3,x-3,y+2.6f),79+(i+j)%3*8,26,1);
                Line(117,.8f,x-1.6f,y-1,x+.8f,y-1);
            }
            Both(32,0,()=>{
                Bez(pale,1.4f,1,30,13,30,22,25,23,20);
                Fill(Poly(14,32,24,25,22,32,12,40),pale,metal,1.35f);
                Fill(Poly(3,34,11,33,9,38,2,40),170,73,1.35f,255);
                if(cold){
                    Fill(Poly(20,29,25,24,27,11,30,21,27,31,20,36),143,65,1.6f,255);
                    Line(194,.85f,27,17,28,22,25,29);
                }else{
                    Fill(Poly(20,28,24,27,26,18,29,15,29,24,26,31,21,34),pale,metal,1.6f);
                    Stud(22,30,2.1f);
                }
            });
            Gem(32,35,5,cold);
            Save(M+(cold?"DarklightBrazier":"Brazier"),"_m");
        }
    }
}
