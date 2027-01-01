// Standalone original vector art. All dimensions below use logical pixels.
// Render four samples per output pixel, retain alpha at exterior edges.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Globalization;
public sealed class ContainmentArt
{
    readonly string root;
    Graphics g;
    readonly List<string> files = new List<string>();
    const int K=0x100F15, D=0x252731, G=0x4D5459, L=0x849294, H=0xBDCAC1;
    const int Ox=0x6E352A, Cu=0xB46840, Gold=0xE2A44A, W=0xF6DB8E;
    const int R=0xCC3640, Rub=0x691933, Glow=0xFFA17C, Teal=0x51D7CD, Deep=0x1C4E58;
    public ContainmentArt(string path){root=path;}
    static Color C(int i)=>Color.FromArgb(255,i>>16,(i>>8)&255,i&255);
    static Pen Edge(int c,float t)=>new Pen(C(c),t){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
    static PointF[] Pts(float[] p){
        PointF[] q=new PointF[p.Length/2];for(int i=0;i<q.Length;i++)q[i]=new PointF(p[2*i],p[2*i+1]);return q;
    }
    void Line(int ink,float thick,params float[] dots){using var p=Edge(ink,thick);g.DrawLines(p,Pts(dots));}
    void Poly(int f,int edge,float t,params float[] dots){
        var pts=Pts(dots);using var b=new SolidBrush(C(f));g.FillPolygon(b,pts);
        if(t>0){using var p=Edge(edge,t);g.DrawPolygon(p,pts);}
    }
    void Box(float x,float y,float w,float h,int f,int edge=K,float t=1.6f,float c=2){
        c=Math.Min(c,Math.Min(w,h)/2);
        Poly(f,edge,t,x+c,y,x+w-c,y,x+w,y+c,x+w,y+h-c,x+w-c,y+h,x+c,y+h,x,y+h-c,x,y+c);
    }
    void Circle(float x,float y,float r,int f,int edge=K,float t=1.5f){
        if(f>=0){using var b=new SolidBrush(C(f));g.FillEllipse(b,x-r,y-r,2*r,2*r);}
        if(t>0){using var p=Edge(edge,t);g.DrawEllipse(p,x-r,y-r,2*r,2*r);}
    }
    void Arc(float x,float y,float r,float a,float sweep,int ink,float t=1.4f){
        using var p=Edge(ink,t);g.DrawArc(p,x-r,y-r,2*r,2*r,a,sweep);
    }
    void At(float x,float y,float angle,Action draw,float scale=1){
        var state=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(scale,scale);draw();g.Restore(state);
    }
    void Bolt(float x,float y,float r=2){Circle(x,y,r,D,K,.8f);Circle(x-.25f,y-.5f,.56f*r,L,K,0);Line(H,.5f,x-.45f*r,y-.5f*r,x+.12f*r,y-.5f*r);}
    void Plate(float x,float y,float w,float h,int f=G,float c=5,bool bolt=true){
        Box(x,y,w,h,D,K,2.1f,c);Box(x+1.5f,y+1,w-3,h-4,f,K,0,c-.6f);
        Line(f==L?H:L,1.3f,x+2,y+c,x+c,y+2,x+w-c,y+2);
        Line(0x171C22,1,x+4,y+h-3,x+w-4,y+h-3);
        if(bolt&&w>=21&&h>=21)foreach(var a in new[]{x+5,x+w-5})foreach(var b in new[]{y+5,y+h-7})Bolt(a,b,1.4f);
    }
    void Hazard(float x,float y,int n){
        Box(x,y,7*n+4,7,K,K,.7f,1);
        for(int i=0;i<n;i++){float u=x+2+7*i;Poly(Gold,K,0,u,y+6,u+3,y+1,u+7,y+1,u+4,y+6);}
    }
    void Grate(float x,float y,int n,float w){
        Box(x,y,w,n*5+5,0x19191D,K,1,1);
        for(int i=0;i<n;i++){float a=y+4+i*5;Line(G,2,x+3,a,x+w-3,a);Line(L,.65f,x+3,a-1,x+w-3,a-1);}
    }
    void Pipe(params float[] p){
        Line(K,8,p);Line(Ox,5,p);float[] q=(float[])p.Clone();for(int i=0;i<q.Length;i++)q[i]-=.9f;Line(Cu,2,q);Line(0xEAA368,.65f,q);
    }
    void Glass(float x,float y,float w,float h,int col){
        Box(x,y,w,h,K,K,1,2);Box(x+2,y+2,w-4,h-4,col,K,0,1);
        Line(H,.8f,x+3,y+3,x+w-4,y+3);Line(0x201F29,1,x+3,y+h-3,x+w-4,y+h-3);
    }
    void Gem(float x,float y,float size,int col=R){
        At(x,y,0,()=>{
            Poly(K,K,1,-9,-3,0,-15,9,-3,5,8,0,14,-6,9);
            Poly(col,K,0,0,-13,7,-3,0,11,-7,-3);
            Poly(col==R?Rub:Deep,K,0,7,-3,0,11,0,1);
            Poly(col==R?Glow:0xC0FFF1,K,0,-7,-3,0,-13,-2,-3,0,1);
            Line(H,.8f,-5,-4,0,-11);
        },size);
    }
    void Wheel(float x,float y,float r,bool fan){
        At(x,y,0,()=>{
            Circle(0,0,30,D,K,2);Circle(0,-1,27,G,K,1);Arc(0,-1,26,202,105,H,1.5f);
            Circle(0,0,21,0x191B23,K,1.6f);
            for(int j=0;j<8;j++)At(0,0,j*45,()=>{
                Bolt(0,-24,1.4f);
                if(fan)Poly(L,K,1,-3,-9,-10,-15,-4,-19,1,-19,3,-10);
                else Arc(0,0,17,-15,30,j%2==0?Cu:Gold,2.8f);
            });
            Circle(0,0,fan?7:13,fan?L:D);if(fan)Bolt(0,0,3.8f);else Gem(0,0,.76f);
        },r/30);
    }
    void Render(string path,int w,int h,Action paint,int turn=0){
        int width=turn%2!=0?h:w, height=turn%2!=0?w:h;
        using var src=new Bitmap(width*4,height*4,PixelFormat.Format32bppPArgb);
        using (g=Graphics.FromImage(src)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(4,4);
            g.TranslateTransform(width*.5f,height*.5f);g.RotateTransform(turn*90);g.TranslateTransform(w*-.5f,h*-.5f);paint();
        }
        using var dst=new Bitmap(width*2,height*2,PixelFormat.Format32bppArgb);
        using(var dd=Graphics.FromImage(dst)){
            dd.CompositingMode=CompositingMode.SourceCopy;dd.InterpolationMode=InterpolationMode.HighQualityBicubic;
            dd.PixelOffsetMode=PixelOffsetMode.HighQuality;dd.DrawImage(src,new Rectangle(0,0,dst.Width,dst.Height),0,0,src.Width,src.Height,GraphicsUnit.Pixel);
        }
        string output=Path.Combine(root,path+".png");Directory.CreateDirectory(Path.GetDirectoryName(output));
        dst.Save(output,ImageFormat.Png);files.Add(output);
    }
    void Multiple(string id,int w,int h,Action paint,int turns=4){
        var names=new[]{"south","east","north","west"};
        for(int j=0;j<turns;j++)Render("Things/Building/"+id+"/"+id+"_"+names[j],w,h,paint,j==1?3:j==3?1:j);
    }
    void Platform(){
        Plate(7,7,178,178,0x55585B,14,false);
        Box(13,13,166,166,0x787973,K,2,16);
        Box(21,21,150,150,0x535960,D,2,17);
        Box(24,24,144,144,0x62686B,L,1,15);
        for(int i=0;i<4;i++)At(96,96,i*90,()=>{
            Line(D,2,-65,-63,-35,-34,-35,0);Line(L,.9f,-66,-61,-37,-33);
            Line(D,1,0,-70,0,-52);Line(L,1,1,-70,1,-52);
            Plate(-42,-84,84,15,G,3,false);Hazard(-23,-80,6);
            for(int p=-1;p<2;p+=2){Bolt(33*p,-77);Bolt(53*p,-64);}
            Poly(G,K,2,-88,-72,-88,-84,-84,-89,-72,-89,-44,-61,-44,-54,-53,-44,-61,-44);
            Line(L,1.5f,-85,-76,-85,-82,-81,-86,-74,-86,-54,-66);
            Circle(-74,-74,9,K,G,1);Circle(-74,-74,6,Cu,K,1);Circle(-74,-74,3,D,K,1);
            Plate(-63,-63,14,14,L,3,false);Bolt(-56,-56);
            Arc(0,0,47,10,70,D,3);Arc(0,0,45,10,70,L,1);
            Arc(0,0,39,26,38,Ox,2);Line(D,2,0,-49,0,-40);Line(Gold,1,0,-48,0,-44);
        });
        Circle(96,96,23,0x52565C,D,1.5f);
        Line(0x373A43,3,80,96,96,75,112,96,96,117,80,96);Line(0x969187,1,81,96,96,77,111,96);
        Circle(96,96,6,G,D,1);
    }
    void Signal(bool shard){
        if(shard){
            Plate(4,34,56,26,G,5);Plate(11,35,42,19,L,4,false);
            Pipe(5,43,5,29,18,29);Pipe(59,43,59,29,46,29);
            Circle(32,32,20,D);Circle(32,32,17,L);Circle(32,32,14,Deep);
            Gem(32,29,1.17f);
            Arc(32,32,22,182,74,Teal,2);Arc(32,32,22,284,73,Teal,2);Hazard(20,51,3);
        }else{
            Plate(8,29,48,30);Circle(32,30,22,D,K,2);
            Circle(32,30,19,L);Circle(32,30,16,Ox);Circle(32,30,13,0xBD5D29);
            Circle(31,28,10,Gold,K,0);Arc(31,28,8,190,126,0xFFEEAD,3);
            Glass(21,48,22,7,Gold);
        }
    }
    void ShardLight(){
        Plate(8,32,48,25);Circle(32,38,18,D);Circle(32,38,14,Ox);
        Gem(32,23,1.37f);Line(R,2,24,35,32,40,40,35);
        for(int i=-1;i<2;i+=2){Plate(28+i*17,26,8,21,L,2,false);Bolt(32+i*17,33,1.8f);}
    }
    void Inhibitor(){
        Plate(7,28,50,96,G);Grate(15,86,5,34);Glass(18,115,28,6,Teal);
        Pipe(16,87,16,52,29,39);Pipe(48,87,48,52,35,39);
        Plate(19,24,26,53,L,6);Box(25,34,14,31,D);for(int i=0;i<4;i++)Glass(26,35+i*7,12,7,Teal);
        Poly(G,K,2,3,13,61,13,57,27,43,34,21,34,7,27);Line(H,2,7,16,57,16);Line(L,2,9,24,22,31,42,31,55,24);
        Circle(32,17,13,Deep);Circle(32,17,9,L);Gem(32,17,.62f,Teal);
        Hazard(16,77,4);
    }
    void Spinner(){
        Plate(34,34,124,124,G,9);Plate(40,40,112,108,D,7,false);
        Pipe(56,61,56,47,79,47,86,56);Pipe(130,131,109,131,99,122);
        Wheel(95,93,45,false);
        foreach(int j in new[]{0,1,2,3})At(95,93,j*90+45,()=>{
            Box(-7,24,14,30,L);Circle(0,45,14,D);Circle(0,45,10,L);
            Circle(0,45,7,new[]{0x79B7A1,0xA8303F,0x7F9ECD,0xE4BB73}[j]);Arc(0,45,5,190,84,H,1.25f);
        });
        Plate(71,129,50,23,L,4,false);Glass(76,134,25,11,Deep);Line(Teal,1.6f,79,140,84,140,88,137,93,142,98,139);Bolt(111,139,3);
    }
    void Shaper(){
        Plate(5,12,214,79,G,8);Plate(32,23,160,50,L,4,false);
        for(int j=0;j<10;j++){float x=66+9*j;Box(x,23,7,48,D,K,1,1);Line(G,3,x+3,27,x+3,66);}
        Plate(4,6,66,79,G);Wheel(36,43,27,true);
        Pipe(13,73,13,87,52,87,52,73);Pipe(54,22,54,10,123,10,123,19);
        Plate(146,7,69,76,G);Grate(187,17,7,20);Plate(155,15,28,44,D,4,false);Gem(169,36,1.24f);
        Pipe(124,29,143,29,143,51,124,51);Glass(156,64,43,11,Teal);Hazard(86,75,7);
    }
    void Generator(){
        Plate(5,6,182,117,G,8);Plate(22,16,134,91,D,7,false);
        Pipe(44,119,44,106,82,106,82,14,39,14);Pipe(146,14,110,14,110,115,152,115);
        Plate(10,11,50,106,0x535961,13,false);
        Wheel(35,42,21,false);Grate(19,72,5,32);Glass(21,105,28,8,R);
        Plate(68,16,48,96,G,12,false);
        for(int j=0;j<6;j++){float y=25+13*j;Box(65,y,54,11,D,K,1,3);Box(68,y+1,48,6,L,K,0);Line(H,1,72,y+2,109,y+2);}
        Plate(81,22,22,84,D,5,false);Glass(85,28,14,70,R);
        for(int j=0;j<5;j++)Line(K,3,84,38+13*j,100,38+13*j);
        Plate(126,4,54,119,0x515C56,10,false);
        for(int t=0;t<3;t++){int x=134+t*7;Line(t==0?L:0x667069,5,x,12,x,103);}
        for(int j=0;j<2;j++){int y=18+j*68;Plate(123,y,60,13,D,3,false);Bolt(129,y+6);Bolt(177,y+6);Hazard(141,y+3,3);}
        Wheel(153,58,21,true);
        foreach(int x in new[]{18,52,134,171})Bolt(x,113,2);
    }
    void Electro(){
        Plate(31,35,130,80,G,5);Pipe(48,31,76,31,76,56,120,56);
        Plate(41,23,45,79,D);Grate(49,33,6,28);
        Plate(90,17,61,83,G,8);Wheel(120,49,26,true);
        for(int j=0;j<5;j++)Glass(96+j*10,74,9,16,Teal);
        Pipe(77,102,77,83,142,83,142,107);Plate(35,76,53,33,D,3,false);
        for(int j=0;j<4;j++)Box(38+12*j,79,10,26,Cu,K,1.4f,3);
        Hazard(96,94,5);
    }
    void Harvester(bool mask){
        if(mask)Box(0,0,128,192,0,0,0,0);
        else{
            Plate(19,27,90,138,G,7);Plate(23,32,82,74,D,5);
            Plate(27,107,74,53,L,6);Pipe(36,101,36,117,43,117);Pipe(92,101,92,117,85,117);
            Wheel(64,125,24,false);Grate(30,132,3,13);Grate(85,132,3,13);
            Hazard(44,149,5);
            for(int j=0;j<5;j++){int x=34+15*j;Bolt(x,42,1.5f);Bolt(x,94,1.5f);}
        }
        for(int j=0;j<5;j++){
            float y=48+j*9;
            if(mask)Box(37,y+1,54,4,0xFFFFFF,0,0,2);
            else{Box(30,y-1,68,8,K,K,.5f);Box(33,y,62,6,Ox,K,0);Line(R,3,37,y+3,91,y+3);Line(Glow,1,38,y+2,90,y+2);}
        }
    }
    void Syringe(int f,int shade,int emblem){
        At(31,31,18,()=>{
            Box(-10,-19,20,39,0x899496,K,2.1f,4);Box(-8,-14,16,31,shade,K,1);
            Box(-6,-13,11,28,f,K,0,2);Line(0xE2E9D7,1.9f,-5,-11,-5,9);
            Box(-12,-19,24,7,G,K,1.8f);Box(-7,-23,14,5,Cu,K,1.5f);Box(-4,-29,8,7,D,K,1.6f);
            Box(-12,14,24,10,D,K,2.2f,3);Line(L,1.8f,-9,16,8,16);
            Box(-5,21,10,5,Cu,K,1.5f);
            for(int i=0;i<4;i++)Line(K,1,4,5+i*2,8,5+i*2);
            Circle(0,-3,6.6f,D,K,1);Circle(0,-3,5.5f,-1,Cu,1);
            switch(emblem){
                case 0:Line(H,2,-3,-3,3,-3);Line(H,2,0,-6,0,0);break;
                case 1:Line(f,2,-3,-2,0,-5,3,-2);Line(f,1,0,-3,0,0);break;
                case 2:Poly(Glow,K,0,0,-7,3,-2,0,1,-3,-2);break;
                case 3:Line(Teal,1.4f,-3,-5,3,-5,-3,-1,3,-1);break;
                default:Circle(0,-3,3,0xB6A1E3,K,0);Circle(0,-3,1.3f,K,K,0);break;
            }
        });
    }
    void Mineral(bool dark,int count){
        for(int n=0;n<count;n++){
            float x=count==1?32:count==2?22+n*19:20+n*12;
            float y=count==1?32:n==1?24:38;
            At(x,y,count==1?-29:n==2?29:n==0?-40:-8,()=>{
                if(dark){
                    Poly(D,K,2.3f,0,-23,10,-7,7,5,11,20,-7,11,-11,-3);
                    Poly(0x54444D,K,0,0,-19,7,-6,1,1,-6,-2);
                    Poly(0x856771,K,0,0,-19,1,1,-6,-2);
                    Line(R,1.8f,-6,-2,0,1,1,9,8,16);Line(Glow,.8f,-5,-2,0,1);
                    Line(L,1,-8,-3,-1,-18);
                }else{
                    Poly(0x654646,K,2.1f,-8,-17,7,-13,14,-4,12,10,4,17,-9,13,-13,4);
                    Poly(0xBE9482,K,0,-7,-15,6,-11,11,-5,1,0,-8,-4);
                    Poly(0x946560,K,0,-10,-3,2,1,4,14,-8,11);
                    Poly(0x382C36,K,0,5,2,12,-2,10,9,5,13);
                    Line(0xF5D6A9,1.8f,-7,-13,-7,-5,0,-2);Line(0x8B2735,2,-9,4,-3,3,1,8,8,6);
                    Line(0xF88D78,1,-7,4,-3,3,1,7);
                }
            },count==1?1:.92f);
        }
    }
    void Cube(){
        Poly(0x985922,K,2,32,9,52,20,52,43,32,55,12,43,12,20);
        Poly(0xEDAA33,K,0,13,21,32,32,32,53,13,42);
        Poly(0xFFF49A,K,0,32,10,50,20,32,31,14,20);
        Poly(0xFFD449,K,0,32,13,45,20,32,28,19,20);
        Line(0xFFEB89,1.2f,16,24,16,40,29,48,29,34,21,29,21,36,25,38);
        Line(Gold,1.5f,36,47,48,40,48,25,36,33,36,41,43,37,43,33);
        Line(0xFFFBE4,2,14,20,32,31,50,20);Line(0xFFE170,2,32,32,32,51);
    }
    // The heater's vents and exhaust remain in the same position in both states.
    void Atmosphere(bool lit){
        Plate(4,4,184,184,D,14);
        Plate(8,9,108,116,G,8);Plate(121,10,62,171,G,9);
        Grate(14,132,9,95);
        foreach(var p in new[]{(48,31),(90,55),(48,84)}){
            int x=p.Item1,y=p.Item2;
            Circle(x,y+7,23,D,K,3);Circle(x,y,22,Ox,K,2.2f);
            Arc(x,y,20,155,172,Cu,3);Circle(x,y,17,D,K,2);
            for(int j=-2;j<3;j++){
                float h=14-j*j;
                Line(lit?R:K,5,x+j*6,y-h,x+j*6,y+h);
                Line(lit?Gold:G,2,x+j*6,y-h,x+j*6,y+h-3);
            }
        }
        Hazard(55,112,7);
        Wheel(152,41,26,true);Glass(136,76,32,12,lit?Gold:Teal);
        Pipe(111,171,150,171,150,101,132,101,132,151,111,151);
        Bolt(149,122,5); Bolt(132,133,4);
    }
    void Frenzy(){
        Plate(33,35,62,64,D);
        Pipe(64,85,64,100);
        foreach(int sign in new[]{-1,1}) At(64,39,0,()=>{
            g.ScaleTransform(sign,1);
            Poly(G,K,3,14,9,35,12,45,-13,36,-32,23,-36,30,-15,21,-6,9,-7);
            Line(H,1,34,8,42,-14,34,-30);Line(R,3,24,3,34,-8,32,-19);
        });
        Circle(64,53,30,G,K,3);Circle(64,51,25,D,K,2);
        Arc(64,51,21,24,132,Cu,3);Arc(64,51,21,204,132,Cu,3);
        Gem(64,51,1.42f);Bolt(40,52);Bolt(88,52);
        Hazard(44,86,5);
    }
    void Suppressor(int dir){
        bool horizontal=dir%2==0;
        float px=horizontal?64:dir==1?69:59, py=horizontal?43:53;
        At(64,64,dir*90,()=>{
            Plate(-61,-19,122,39,G,8);
            for(int s=-1;s<2;s+=2){
                At(s*47,0,45,()=>Box(-8,-27,16,54,D,K,2,4));
                At(s*47,0,-45,()=>Box(-8,-27,16,54,G,K,2,4));
                Pipe(s*58,0,s*21,0);Bolt(s*53,0,3.8f);
            }
            Circle(0,0,29,G,K,3);Circle(0,0,23,D,K,2);
            Arc(0,0,20,38,104,Teal,2.7f);
        });
        Circle(px,py,22,D,K,2);
        Circle(px,py-2,19,Deep,K,1);Circle(px-1,py-4,17,0x4698A0,K,0);
        Circle(px-3,py-7,13,0xA7E9DE,K,0);Arc(px-2,py-6,11,190,108,0xEBFEFA,3.2f);
        Line(Deep,1,px-17,py-6,px-11,py,px-4,py-2,px+2,py+6,px+10,py+4,px+14,py+8);
    }
    void Extra(string b){
        Render(b+"AtmosphericHeater/AtmosphericHeater_A",192,192,()=>Atmosphere(false));
        Render(b+"AtmosphericHeater/AtmosphericHeater_B",192,192,()=>Atmosphere(true));
        Render(b+"FrenzyInducer",128,128,Frenzy);
        for(int j=0;j<4;j++)
            Render(b+"SleepSuppressor/SleepSuppressor_"+new[]{"south","west","north","east"}[j],128,128,()=>Suppressor(j));
        Render(b+"HoldingSpot",192,192,()=>{
            // Draw only the perimeter of the empty holding spot.
            for(int j=0;j<4;j++)At(96,96,j*90,()=>{
                Line(K,8,-78,-79,78,-79);Line(G,4,-78,-79,78,-79);
                Circle(-79,-79,12,D,K,2);Circle(-79,-79,7,L,K,1);
                Circle(-79,-79,4,K,K,0);Line(H,2,-63,-80,-49,-80);
            });
        });
        Render(b+"Security/IEDDeadlife",64,64,()=>{
            Plate(7,40,50,16,G);Box(14,34,36,18,D);Circle(32,36,14,G,K,2);Circle(32,36,10,D);Gem(32,35,.6f,Teal);
            Bolt(12,48); Bolt(52,48);
        });
        string t=b+"TacticalTurret/TacticalTurret_";
        Render(t+"Base",64,64,()=>{
            for(int j=0;j<3;j++) At(32,32,120*j,()=>{Box(-5,-20,10,18,G);Bolt(0,-16,2);});
            Circle(32,32,13,D,K,2);Circle(32,32,9,Cu);
        });
        void Gun(){
            Box(30,28,25,8,D);Line(L,1,35,30,53,30);
            Box(48,26,8,12,G);Box(8,22,28,20,G,K,2,3);
            Box(12,25,16,13,D);Line(Cu,2,16,28,16,35);Line(Cu,2,21,28,21,35);Bolt(31,32);
        }
        Render(t+"Top",64,64,Gun);
        Render(t+"Packed_Projectile",64,64,()=>{Plate(9,2,46,60,D,4);Hazard(17,52,4);At(32,32,-90,()=>{g.TranslateTransform(-32,-32);Gun();});});
    }
    void Make(){
        string b="Things/Building/",i="Things/Item/";
        Render(b+"HoldingPlatform/HoldingPlatform",192,192,Platform);
        Render(b+"ProximityDetector",64,64,()=>Signal(false));
        Render(b+"ShardInhibitor/ShardInhibitor",64,64,()=>Signal(true));
        Render(b+"ShardBeacon",64,64,ShardLight);
        Multiple("SerumCentrifuge",192,192,Spinner,3);
        Multiple("ElectricInhibitor",64,128,Inhibitor);
        Multiple("BioferriteGenerator",192,128,Generator);
        Multiple("Electroharvester",192,128,Electro);
        Multiple("BioferriteShaper",224,96,Shaper);
        for(int n=0;n<3;n++)foreach(bool m in new[]{false,true}){
            string d=new[]{"south","east","north"}[n];
            Render(b+"BioferriteHarvester/BioferriteHarvester_"+d+(m?"m":""),128,192,()=>Harvester(m),n==1?3:n);
        }
        foreach(string name in new[]{"Shard","Bioferrite"})for(int j=0;j<3;j++)
            Render(i+"Resource/"+name+"/"+name+"_"+(char)(97+j),64,64,()=>Mineral(name=="Shard",j+1));
        string[] ids={"GhoulResurrection","Juggernaut","Metalblood","Mindnumb","Voidsight"};
        int[] cols={0xA7BAAE,0xEFC833,0xAC5E2E,0x96E4EE,0x463558},shadows={0x4C6B66,0xAF6826,0x6E2525,0x488EAD,0x21182B};
        for(int j=0;j<5;j++)Render(i+"Serum/Serum"+ids[j],64,64,()=>Syringe(cols[j],shadows[j],j));
        Render(i+"Special/GoldenCube",64,64,Cube);
        Extra(b);
    }
    public static void Build(string root,string preview){
        var art=new ContainmentArt(root);art.Make();
        if(art.files.Count!=53)throw new InvalidOperationException("Workshop sprite count");
        if(string.IsNullOrEmpty(preview))return;
        using var img=new Bitmap(900,9*145);
        using var gr=Graphics.FromImage(img);gr.Clear(C(0x30383D));gr.InterpolationMode=InterpolationMode.HighQualityBicubic;
        using var face=new Font("Segoe UI",8);
        for(int j=0;j<art.files.Count;j++){
            using var bm=new Bitmap(art.files[j]);int x=(j%6)*150,y=(j/6)*145;
            float z=125f/Math.Max(bm.Width,bm.Height);int w=(int)(z*bm.Width),h=(int)(z*bm.Height);
            gr.DrawImage(bm,x+(150-w)/2,y+(126-h)/2,w,h);
            gr.DrawString(Path.GetFileNameWithoutExtension(art.files[j]),face,Brushes.White,x+6,y+126);
        }
        img.Save(preview,ImageFormat.Png);
    }
}

