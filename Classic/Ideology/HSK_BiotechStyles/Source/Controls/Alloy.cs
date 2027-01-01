using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Generic;

// Original shapes on a 128-unit grid. Palette sorted by role, not by skill level.
// Shape and value carry the meaning even when RimWorld tints the whole button.
public static partial class BioControls
{
    const int Ink=0x100e13, Black=0x171d24, Dark=0x243544, Iron=0x546370,
        Bone=0xffefc6, Gold=0xf5c565, Copper=0xb36a31, Umber=0x57351d,
        Sun=0xffb032, Red=0xf45139, Sky=0x67c7ff, Mint=0x68f8df, Amethyst=0xbc93ff,
        Pink=0xff87a2, Green=0xb4eb66, White=0xfffdfa;
    static Graphics g;
    static int hue;
    static Random rand;
    static string root;
    static readonly List<string> files=new List<string>();
    const int Scale=3;
    const double Rad=Math.PI/180;
    static Color C(int c,int a=255)=>Color.FromArgb(a,(c>>16)&255,(c>>8)&255,c&255);
    static int Blend(int a,int b,double t)
    {
        int val=0;
        for(int p=0;p<=16;p+=8)val|=((int)(((a>>p)&255)*(1-t)+((b>>p)&255)*t))<<p;
        return val;
    }
    static PointF Pt(float x,float y,float a,float r)=>new PointF(
        (float)(x+r*Math.Cos(a*Rad)),(float)(y+r*Math.Sin(a*Rad)));
    static PointF[] P(params float[] coords)
    {
        var p=new PointF[coords.Length/2];
        for(int i=0;i<p.Length;i++)p[i]=new PointF(coords[i*2],coords[i*2+1]);
        return p;
    }
    static Pen Stroke(int col,float w,int alpha=255)=>new Pen(C(col,alpha),w) {
        StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round
    };
    static void Fill(int c,params float[] pt){using var b=new SolidBrush(C(c));g.FillPolygon(b,P(pt));}
    static void L(int c,float w,params float[] coords){using var p=Stroke(c,w);g.DrawLines(p,P(coords));}
    static void Wire(int c,float w,params float[] coords){L(Ink,w+4,coords);L(c,w,coords);}
    static void Ray(int c,float w,float x,float y,float angle,float near,float far,int a=255){
        using var p=Stroke(c,w,a);g.DrawLine(p,Pt(x,y,angle,near),Pt(x,y,angle,far));
    }
    static void Dot(int c,float x,float y,float r,int a=255){
        using var b=new SolidBrush(C(c,a));g.FillEllipse(b,x-r,y-r,r*2,r*2);
    }
    static void Arc(int c,float w,float x,float y,float r,float a=0,float extent=360,int alpha=255){
        using var p=Stroke(c,w,alpha);
        if(extent==360)g.DrawEllipse(p,x-r,y-r,r*2,r*2);
        else g.DrawArc(p,x-r,y-r,r*2,r*2,a,extent);
    }
    static void Curve(int c,float w,params float[] pt){
        using var p=Stroke(c,w);g.DrawBeziers(p,P(pt));
    }
    static void Shade(int top,int bottom,float x,float y,float w,float h){
        using var b=new LinearGradientBrush(new RectangleF(x-1,y-1,w+2,h+2),C(top),C(bottom),78);
        g.FillEllipse(b,x,y,w,h);
    }
    static void Inlay(int color,params float[] coords) {
        using var path=new GraphicsPath();
        path.AddPolygon(P(coords));
        Enamel(path,color);
    }
    static void Enamel(GraphicsPath path,int color,float border=4){
        var b=path.GetBounds();
        b.Inflate(2,2);
        using var gloss=new LinearGradientBrush(b,C(White),C(color),75);
        gloss.InterpolationColors=new ColorBlend(){
            Colors=new[]{C(Blend(White,color,.18)),C(Blend(color,White,.38)),C(color),C(Blend(color,Dark,.28)),C(Blend(color,Dark,.59))},
            Positions=new[]{0f,.26f,.49f,.65f,1f}
        };
        using var rim=Stroke(Ink,border);
        var shadow=g.Save();g.TranslateTransform(0,2);g.DrawPath(rim,path);g.Restore(shadow);
        g.DrawPath(rim,path);g.FillPath(gloss,path);
    }
    static void Gem(int c,float x,float y,float r){
        Inlay(c,x,y-r,x+r*.82f,y,x,y+r,x-r*.82f,y);
        Fill(Blend(c,White,.8),x-r*.82f,y,x,y-r,x,y);
        Fill(Blend(c,Dark,.48),x+r*.82f,y,x,y+r,x,y);
    }
    static void Burst(int c,float x,float y,float r,int rays=4,float angle=0,float inner=.27f){
        var q=new float[4*rays];
        for(int i=0;i<2*rays;i++){
            PointF pt=Pt(x,y,angle+i*180f/rays,i%2==0?r:r*inner);
            q[2*i]=pt.X;q[2*i+1]=pt.Y;
        }
        Fill(c,q);
    }
    static void Speck(int c,float x,float y,float r) {
        Burst(Ink,x,y,r+3,4,0,.4f);Burst(c,x,y,r);Dot(White,x,y,r*.2f);
    }
    static void Halo(int c,float x,float y,float radius,int opacity) {
        using var ring=new GraphicsPath();
        ring.AddEllipse(x-radius,y-radius,2*radius,2*radius);
        using var glow=new PathGradientBrush(ring) {
            CenterColor=C(c,opacity),SurroundColors=new[]{C(c,0)},CenterPoint=new PointF(x,y)
        };
        g.FillPath(glow,ring);
    }
    static void SignalDial() {
        // Four broken rings with raised brass pins. An open centre leaves room for silhouettes.
        Dot(Ink,64,65,58,224);
        Shade(0x88765a,0x151d27,8,7,112,112);
        Dot(Ink,64,64,54);
        Shade(0x25394a,0x070b12,11,11,106,106);
        Halo(hue,63,61,55,65);
        for(int n=0;n<4;n++){
            int a=90*n;
            Arc(Ink,9,64,64,54,a-34,68);
            Arc(0x583f30,6,64,64,54,a-34,68);
            Arc(n<2?0xa47643:0xd9ab63,3.8f,64,64,55,a-34,68);
            Arc(n<2?0xbb935c:0xffe6a1,1.3f,64,64,56,a-32,53);
            Arc(hue,1.6f,64,64,48,a-29,58,105);
            for(int t=-4;t<5;t++)Ray(0xe4c889,1,64,64,a+7*t,51,54,123);
            var pin=Pt(64,64,a+45,54);
            Dot(Ink,pin.X,pin.Y,6);
            Dot(0xa8723c,pin.X,pin.Y,4);
            Dot(Bone,pin.X-1,pin.Y-1,2);
            Arc(0x141619,1,64,64,55,a+8,15,175);
        }
        for(int n=0;n<40;n++){
            float r=rand.Next(36,55);
            Arc(White,1,64,64,r,rand.Next(360),rand.Next(1,9),rand.Next(8,50));
        }
    }

    static void Grain(Bitmap bmp) {
        var data=bmp.LockBits(new Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        var bytes=new byte[data.Stride*bmp.Height];
        Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
        for(int y=0;y<bmp.Height;y++)for(int x=0;x<bmp.Width;x++){
            int i=y*data.Stride+x*4;
            if(bytes[i+3]==0)continue;
            double u=x*128.0/bmp.Width,v=y*128.0/bmp.Height;
            var noise=(rand.NextDouble()+rand.NextDouble()-1)*14+2.7*Math.Sin(.43*u+.6*v)+Math.Sin(.94*v-.28*u);
            for(int channel=i;channel<i+3;channel++)
                bytes[channel]=(byte)Math.Clamp(bytes[channel]+noise*Math.Min(1,bytes[channel]/90.0),0,255);
        }
        Marshal.Copy(bytes,0,data.Scan0,bytes.Length);
        bmp.UnlockBits(data);
    }
    static void Render(string path,int size,int tint,bool seal,Action draw) {
        hue=tint;
        int seed=1945;foreach(char ch in path) seed=unchecked(seed*33+ch);
        rand=new Random(seed);
        using var big=new Bitmap(128*Scale,128*Scale,PixelFormat.Format32bppPArgb);
        using(g=Graphics.FromImage(big)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.ScaleTransform(Scale,Scale);
            if(seal)SignalDial();
            draw();
        }
        using var sprite=new Bitmap(size,size,PixelFormat.Format32bppArgb);
        using(var render=Graphics.FromImage(sprite)){
            render.InterpolationMode=InterpolationMode.HighQualityBicubic;
            render.PixelOffsetMode=PixelOffsetMode.HighQuality;
            render.DrawImage(big,new Rectangle(0,0,size,size),0,0,big.Width,big.Height,GraphicsUnit.Pixel);
        }
        Grain(sprite);
        string file=Path.Combine(root,"Textures",path+".png");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        sprite.Save(file,ImageFormat.Png);
        files.Add(file);
    }
}
