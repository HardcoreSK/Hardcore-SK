using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Xml.Linq;

// All positions are in units of 1/64 tile. Use the same light from upper left
// on every facing. Only the dedicated mask canvas carries paint channels.
public static partial class Atelier {
    static string root, core, file;
    static Bitmap canvas;
    static Graphics g;
    static Random rng;
    static int scale;
    static readonly XElement patch = new XElement("Patch");
    static readonly string[] styles = {"Morbid","Totemic","Rustic","Spikecore","Techist"};
    static readonly string[] facings = {"_north","_east","_south"};
    const string prefix="HSK/Interiors/";
    static Color C(int v) => v<256 ? Color.FromArgb(v,v,v) : Color.FromArgb(v>>16,(v>>8)&255,v&255);
    static void Begin(string name,int w=64,int h=64,int dpi=2) {
        file=Path.Combine(root,"Textures",prefix+name+".png");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        scale=dpi;
        canvas=new Bitmap(w*dpi,h*dpi,PixelFormat.Format32bppArgb);
        g=Graphics.FromImage(canvas);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.ScaleTransform(dpi,dpi);
        rng=new Random(name.Aggregate(17,(a,b)=>unchecked(a*31+b)));
    }
    static void End(bool grain=true) {
        g.Dispose();
        if(grain){
            // Fine mineral grain and broader mottling are baked into the new surface.
            var data=canvas.LockBits(new Rectangle(0,0,canvas.Width,canvas.Height), ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            byte[] b=new byte[data.Stride*data.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0,b,0,b.Length);
            for(int y=0;y<data.Height;y++)
                for(int x=0;x<data.Width;x++){
                    int i=y*data.Stride+x*4;
                    if(b[i+3]==0)continue;
                    double u=(double)x/scale,v=(double)y/scale;
                    double k=(rng.NextDouble()+rng.NextDouble()-1)*17+2.6*Math.Sin(.21*u+.14*v)+2*Math.Cos(.45*v-.23*u)+2*Math.Sin(1.7*u+.37*v);
                    for(int j=0;j<3;j++) b[i+j]=(byte)Math.Clamp((int)(b[i+j]+k*Math.Min(1,b[i+j]/80.0)),0,255);
                }
            System.Runtime.InteropServices.Marshal.Copy(b,0,data.Scan0,b.Length);
            canvas.UnlockBits(data);
        }
        canvas.Save(file,ImageFormat.Png);
        canvas.Dispose();
    }
    static void Use(string path,float x=0,float y=0,float w=64,float h=64) {
        using var img=Image.FromFile(Path.Combine(core,"Things/Building",path+".png"));
        g.DrawImage(img,x,y,w,h);
    }
    static void Place(float x,float y,float sx,float sy,Action body,float angle=0){
        var s=g.Save();
        g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(sx,sy);
        body();g.Restore(s);
    }
    static PointF[] P(float[] v){
        var p=new PointF[v.Length/2];
        for(int i=0;i<p.Length;i++)p[i]=new PointF(v[2*i],v[2*i+1]);
        return p;
    }
    static void Line(int ink,float thick,params float[] coords){
        using var pen=new Pen(C(ink),thick){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.DrawLines(pen,P(coords));
    }
    static void Poly(int ink,params float[] coords){
        using var brush=new SolidBrush(C(ink));g.FillPolygon(brush,P(coords));
    }
    static void Rect(int ink,float x,float y,float w,float h){
        using var brush=new SolidBrush(C(ink));g.FillRectangle(brush,x,y,w,h);
    }
    static void Oval(int ink,float x,float y,float rx,float ry){
        using var brush=new SolidBrush(C(ink));g.FillEllipse(brush,x-rx,y-ry,2*rx,2*ry);
    }
    static void Ring(int ink,float x,float y,float r,float w,float ratio=1){
        using var pen=new Pen(C(ink),w);g.DrawEllipse(pen,x-r,y-r*ratio,2*r,2*r*ratio);
    }
    static void Fade(int a,int b,float x,float y,float w,float h,bool across=false){
        var box=new RectangleF(x,y,w,h);
        using var brush=new LinearGradientBrush(box,C(a),C(b),across?0f:90f);
        g.FillRectangle(brush,box);
    }
    static void Cut(int ink,float x,float y,float w,float h,float r){
        Poly(ink,x+r,y,x+w-r,y,x+w,y+r,x+w,y+h-r,x+w-r,y+h,x+r,y+h,x,y+h-r,x,y+r);
    }
    static void Rim(float x,float y,float w,float h,float r,int a=216,int b=71,float l=1.5f){
        Line(a,l,x,y+h-r,x,y+r,x+r,y,x+w-r,y);
        Line(b,l,x+w-r,y,x+w,y+r,x+w,y+h-r,x+w-r,y+h,x+r,y+h,x,y+h-r);
    }
    static void Stud(float x,float y,float r=2){
        Oval(29,x,y+.5f,r+.7f,r+.7f);Oval(134,x,y,r,r);
        Oval(229,x-.24f*r,y-.32f*r,.65f*r,.57f*r);
        Line(56,.6f,x-.43f*r,y+.45f*r,x+.43f*r,y-.45f*r);
    }
    static void Cab(float x,float y,float r,int tone=0x70b9ae){
        Poly(31,x-r,y,x,y-r,x+r,y,x,y+r);
        Poly(tone,x-r*.68f,y,x,y-r*.72f,x+r*.68f,y,x,y+r*.72f);
        Line(230,.68f,x-r*.52f,y,x,y-r*.52f);
    }
    static void Style(string id,bool complex=false,bool menu=false,bool building=false) {
        string path="Defs/"+(building?"ThingDef":"ThingStyleDef")+"[defName=\""+id+"\"]";
        void Op(string op,string target,string tag,string val){
            patch.Add(new XElement("Operation",new XAttribute("Class","PatchOperation"+op),
                new XElement("xpath",path+target),new XElement("value",new XElement(tag,val))));
        }
        Op("Replace","/graphicData/texPath","texPath",prefix+id);
        if(complex)Op("Add","/graphicData","shaderType","CutoutComplex");
        if(menu)Op("Replace","/uiIconPath","uiIconPath",prefix+id+"_MenuIcon");
    }
    public static void Build(string mod,string textures){
        root=mod;core=textures;
        Chairs();Tables();Fixtures();Art();Altars();Slabs();Studio();Terrain();
        new XDocument(patch).Save(Path.Combine(root,"Patches/Styles.xml"));
    }
}
