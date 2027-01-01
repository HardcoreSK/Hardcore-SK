using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// A cell is 64 design units. The luminous parts line up with the
// existing scanner, clock and beacon effects at the centre of a cell.
public static partial class ImperialCluster
{
    const int Ink=0x0d0e10, Rim=0x494941, Light=0xe0dcc5, Hot=0xffac20;
    static Bitmap pic;
    static Graphics g;
    static string folder;
    static Color C(int i) => Color.FromArgb((i>>16)&255,(i>>8)&255,i&255);
    static void Begin(int cells=1){
        int d=cells*128;
        pic=new Bitmap(d,d,PixelFormat.Format32bppArgb);
        g=Graphics.FromImage(pic);
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.ScaleTransform(2,2);
    }
    static void At(float x,float y,float a,float b,float angle,Action paint){
        var s=g.Save(); g.TranslateTransform(x,y); g.RotateTransform(angle);
        g.ScaleTransform(a,b); paint(); g.Restore(s);
    }
    static PointF[] P(float[] a){
        var p=new PointF[a.Length/2];
        for(int i=0;i<p.Length;i++) p[i]=new PointF(a[i*2],a[i*2+1]);
        return p;
    }
    static void L(int tint,float width,params float[] dots){
        using var pen=new Pen(C(tint),width){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        g.DrawLines(pen,P(dots));
    }
    static void Paint(GraphicsPath shape,int high,int low,float line,float angle){
        using(shape){
            var box=shape.GetBounds(); box.Inflate(.55f,.55f);
            using var brush=new LinearGradientBrush(box,C(high),C(low),angle);
            g.FillPath(brush,shape);
            if(line>0){
                using var pen=new Pen(C(Ink),line){LineJoin=LineJoin.Round};
                g.DrawPath(pen,shape);
            }
        }
    }
    static void Panel(int high,int low,float line,params float[] dots){
        var p=new GraphicsPath();p.AddPolygon(P(dots)); Paint(p,high,low,line,67);
    }
    static void Disc(float x,float y,float a,float b,int high,int low,float line=0){
        var p=new GraphicsPath();p.AddEllipse(x-a,y-b,a*2,b*2); Paint(p,high,low,line,68);
    }
    static void Bolt(float x,float y,float r=1.6f){
        Disc(x,y,r,r,0xc3b89f,0x292a2a,.7f);
        L(Ink,.54f,x-r*.51f,y+r*.49f,x+r*.51f,y-r*.49f);
    }
    static void Arc(float x,float y,float a,float b,float from,float len,int tint,float width){
        using var p=new Pen(C(tint),width);g.DrawArc(p,x-a,y-b,a*2,b*2,from,len);
    }
    static void Save(string name){
        g.Dispose();
        var rand=new Random(823);
        for(int y=0;y<pic.Height;y++) for(int x=0;x<pic.Width;x++){
            var c=pic.GetPixel(x,y); if(c.A==0)continue;
            double v=1+(rand.NextDouble()+rand.NextDouble()-1)*.116+.018*Math.Cos(x*.9+y*.46);
            int Ch(int a)=>(int)Math.Min(255,a*v+.5);
            pic.SetPixel(x,y,Color.FromArgb(c.A,Ch(c.R),Ch(c.G),Ch(c.B)));
        }
        pic.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        pic.Dispose();
    }
    public static void Build(string output,string preview){
        folder=Path.Combine(output,"Things","Building","Mech"); Directory.CreateDirectory(folder);
        Assembler(); Beacon(); Clock(); Scanner();
        if(string.IsNullOrEmpty(preview))return;
        using var board=new Bitmap(868,456);
        using var ctx=Graphics.FromImage(board);
        ctx.Clear(C(0x363936));ctx.InterpolationMode=InterpolationMode.HighQualityBicubic;
        ctx.PixelOffsetMode=PixelOffsetMode.HighQuality;
        void Draw(string id,int x,int y,int side){
            using var sprite=new Bitmap(Path.Combine(folder,id+".png"));
            ctx.DrawImage(sprite,new Rectangle(x,y,side,side));
        }
        Draw("MechAssembler",36,36,384); Draw("MechAssembler",663,228,159);
        int i=0;
        foreach(var name in new[]{"MechDropBeacon","ActivatorCountdown","ActivatorProximity"}){
            Draw(name,464,24+i*140,128); Draw(name,635+i*75,98,53);i++;
        }
        board.Save(preview,ImageFormat.Png);
    }
}
