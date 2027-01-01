using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Original sprites, 64 model units per map cell. Relief stays lit from the
// upper left on every facing. Only marked surfaces take a stuff colour.
public static partial class BiotechInteriors
{
    const int Ink=0x171516;
    const string K="Things/Building/Childcare/", Pn="Things/Building/Production/", M="Things/Building/Misc/";
    static string root;
    static Bitmap surface,mask;
    static Graphics g,m;
    static List<string> atlas=new();
    static Color C(int i) => i<256 ? Color.FromArgb(i,i,i) : Color.FromArgb((i>>16)&255,(i>>8)&255,i&255);
    static PointF[] P(params float[] a){
        var points=new PointF[a.Length/2];
        for(int k=0;k<points.Length;k++)points[k]=new PointF(a[k*2],a[k*2+1]);
        return points;
    }
    static void Begin(int width,int height,bool dyed=false){
        Graphics Canvas(out Bitmap bmp) {
            bmp=new Bitmap(width*2,height*2,PixelFormat.Format32bppArgb);
            var t=Graphics.FromImage(bmp);
            t.SmoothingMode=SmoothingMode.AntiAlias;
            t.PixelOffsetMode=PixelOffsetMode.HighQuality;
            t.ScaleTransform(2,2);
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
        atlas.Add(path);
    }
}