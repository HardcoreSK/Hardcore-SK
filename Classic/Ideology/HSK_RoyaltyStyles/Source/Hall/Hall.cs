using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Original sprites, 64 model units per map cell. Relief stays lit from the
// upper left on every facing. Only marked surfaces take a stuff colour.
public static partial class ImperialHall
{
    const int Ink=0x141317, Gold=0xcf974f, Glint=0xffe6a1, Shadow=0x704126;
    const string F="Things/Building/Furniture/", J="Things/Building/Joy/", M="Things/Building/Misc/";
    static string root;
    static Bitmap surface,mask;
    static Graphics g,m;
    static List<(string name,string dye)> atlas=new();
    static Color C(int i) => i<256 ? Color.FromArgb(i,i,i) : Color.FromArgb((i>>16)&255,(i>>8)&255,i&255);
    static PointF[] P(params float[] a){
        var points=new PointF[a.Length/2];
        for(int k=0;k<points.Length;k++)points[k]=new PointF(a[k*2],a[k*2+1]);
        return points;
    }
    static void Begin(int width,int height,int pixels=512,bool dyed=false){
        Graphics Canvas(out Bitmap bmp) {
            bmp=new Bitmap(pixels,pixels,PixelFormat.Format32bppArgb);
            var t=Graphics.FromImage(bmp);
            t.SmoothingMode=SmoothingMode.AntiAlias;
            t.PixelOffsetMode=PixelOffsetMode.HighQuality;
            t.ScaleTransform((float)pixels/width,(float)pixels/height);
            return t;
        }
        g=Canvas(out surface); mask=null; m=null;
        if(dyed){m=Canvas(out mask);m.Clear(Color.Black);}
    }
    static void At(float x,float y,float a,float b,float angle,Action body){
        var t=g.Save(); var z=m?.Save();
        foreach(var c in new[]{g,m}){
            if(c==null)continue;
            c.TranslateTransform(x,y); c.RotateTransform(angle); c.ScaleTransform(a,b);
        }
        body();g.Restore(t);m?.Restore(z);
    }
    static void Both(float x,float y,Action body){
        At(x,y,1,1,0,body);At(x,y,-1,1,0,body);
    }
    static GraphicsPath Poly(params float[] a){
        var path=new GraphicsPath();path.AddPolygon(P(a));return path;
    }
    static GraphicsPath Round(float x,float y,float width,float height,float r){
        var path=new GraphicsPath();
        r=Math.Min(r,Math.Min(width,height)*.5f);
        if(r<=.1f){path.AddRectangle(new RectangleF(x,y,width,height));return path;}
        float d=r*2;
        path.AddArc(x,y,d,d,180,90);path.AddArc(x+width-d,y,d,d,270,90);
        path.AddArc(x+width-d,y+height-d,d,d,0,90);path.AddArc(x,y+height-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    static GraphicsPath Oval(float x,float y,float a,float b){var path=new GraphicsPath();path.AddEllipse(x-a,y-b,a*2,b*2);return path;}
    static Pen Stroke(int col,float line) => new Pen(C(col),line){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
    static void Fill(GraphicsPath path,int top,int bottom=-1,float border=0,int dye=0,float angle=90,int edge=Ink){
        using(path){
            var bounds=path.GetBounds();bounds.Inflate(.25f,.25f);
            using Brush paint=bottom<0 ? new SolidBrush(C(top)) : new LinearGradientBrush(bounds,C(top),C(bottom),angle);
            g.FillPath(paint,path);
            if(m!=null && dye>=0){using var mb=new SolidBrush(Color.FromArgb(dye,0,0));m.FillPath(mb,path);}
            if(border>0){
                using var pen=Stroke(edge,border);g.DrawPath(pen,path);
                if(m!=null){using var mp=Stroke(0,border);m.DrawPath(mp,path);}
            }
        }
    }
    static void Line(int col,float width,params float[] a){
        using var p=Stroke(col,width);g.DrawLines(p,P(a));
    }
    static void Bez(int col,float width,params float[] a){
        using var p=Stroke(col,width);g.DrawBeziers(p,P(a));
    }
    static void Ring(int col,float width,float x,float y,float a,float b){
        using var p=Stroke(col,width);g.DrawEllipse(p,x-a,y-b,a*2,b*2);
    }
    static void Stud(float x,float y,float r){
        Fill(Oval(x,y,r,r),Glint,Shadow,r*.42f,0,65);
        Line(0xffefb5,.45f*r,x-.42f*r,y-.32f*r,x-.02f*r,y-.56f*r);
    }
    static void Gem(float x,float y,float size,bool cold=false){
        At(x,y,size,size,0,()=>{
            Fill(Poly(0,-1.34f,1,0,0,1.34f,-1,0),Glint,Shadow,.20f);
            Fill(Poly(0,-.96f,.71f,0,0,.96f,-.71f,0),cold?0x79f6fc:0xff9a72,cold?0x084d68:0x660d23,.15f);
            Fill(Poly(-.62f,0,0,-.87f,.1f,-.05f),cold?0xb5f5ff:0xffbe94);
            Line(0xfff9cd,.12f,-.36f,-.16f,-.1f,-.59f);
        });
    }
    static void Grain(Bitmap bmp,int strength){
        var dat=bmp.LockBits(new Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        byte[] raw=new byte[dat.Stride*dat.Height];Marshal.Copy(dat.Scan0,raw,0,raw.Length);
        Random random=new Random(771);
        for(int y=0;y<dat.Height;y++)for(int x=0;x<dat.Width;x++){
            int i=y*dat.Stride+x*4;if(raw[i+3]==0)continue;
            double j=(random.NextDouble()+random.NextDouble()-1)*strength+2*Math.Sin(x*.35+y*.17)+2*Math.Cos(y*.29-x*.06);
            for(int c=0;c<3;c++)raw[i+c]=(byte)Math.Clamp(Math.Round(raw[i+c]+j*Math.Min(1,raw[i+c]/92.0)),0,255);
        }
        Marshal.Copy(raw,0,dat.Scan0,raw.Length);bmp.UnlockBits(dat);
    }
    static string Name(string path)=>Path.Combine(root,path+".png");
    static void Save(string path,string suffix=null,int grain=16){
        g.Dispose();m?.Dispose();
        if(grain>0)Grain(surface,grain);
        Directory.CreateDirectory(Path.GetDirectoryName(Name(path)));
        surface.Save(Name(path),ImageFormat.Png);
        surface.Dispose();
        if(suffix!=null){
            mask.Save(Name(path+suffix),ImageFormat.Png);
            mask.Dispose();
        }
        atlas.Add((path,suffix));
    }
    public static void Build(string output,string preview){
        root=output;atlas.Clear();
        Thrones(); Drapes(); Braziers(); Instruments();
        if(!string.IsNullOrEmpty(preview))Preview(preview);
    }
    // Diagnostic swatches only. The game applies its own shader colours.
    static void TestTint(Bitmap pic,Bitmap stencil,Color dye){
        for(int y=0;y<pic.Height;y++)for(int x=0;x<pic.Width;x++){
            var c=pic.GetPixel(x,y);
            if(c.A==0)continue;
            int k=stencil.GetPixel(x,y).R;
            int Tone(int v,int tint) => (v*(255-k)+(v*tint/255)*k)/255;
            pic.SetPixel(x,y,Color.FromArgb(c.A,Tone(c.R,dye.R),Tone(c.G,dye.G),Tone(c.B,dye.B)));
        }
    }
    static void Preview(string file){
        using var board=new Bitmap(1500,1090);
        using var ctx=Graphics.FromImage(board);
        ctx.Clear(C(0x28272a));
        ctx.InterpolationMode=InterpolationMode.HighQualityBicubic;
        ctx.PixelOffsetMode=PixelOffsetMode.HighQuality;
        void Draw(int i,int column,int row,int cols,int side,int tint=-1){
            var entry=atlas[i];
            using var pic=new Bitmap(Name(entry.name));
            if(tint>=0){
                using var stencil=new Bitmap(Name(entry.name+entry.dye));
                TestTint(pic,stencil,C(tint));
            }
            int cx=(column*2+1)*750/cols;
            int cy=131+row*271;
            int dx=i==4?24:i==7?35:i==3?35:i<3?13:0;
            ctx.DrawImage(pic,new Rectangle(cx-side/2,cy-side/2+dx,side,side));
        }
        for(int k=0;k<5;k++)Draw(k,k,0,5,k==4?286:k>=3?364:281);
        Draw(5,0,1,5,170);
        Draw(6,1,1,5,170);
        Draw(7,2,1,5,352);
        Draw(0,3,1,5,281,0xddb984);
        Draw(3,4,1,5,364,0xad314a);
        for(int i=0;i<8;i++)Draw(8+i,i%4,2+i/4,4,295);
        board.Save(file,ImageFormat.Png);
    }
}
