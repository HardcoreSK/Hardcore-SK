using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using static System.Math;

public sealed class BiotechParts
{
    const string Ink="10131B", Dark="252C35", Silver="BEC7CF", Snow="FAFAF2", Bronze="B16F3B", Gold="FFE08C", Ice="72EBFF";
    Graphics g;
    readonly string folder;
    int count;
    readonly Bitmap gallery=new Bitmap(7*144,3*144);
    BiotechParts(string folder) { this.folder=folder; }
    static Color C(string value)=>Color.FromArgb(Convert.ToInt32(value,16)|unchecked((int)0xff000000));
    static PointF[] Coords(float[] f)
    {
        PointF[] p=new PointF[f.Length/2];
        for(int i=0;i<p.Length;i++) p[i]=new PointF(f[i*2],f[i*2+1]);
        return p;
    }
    void Shape(GraphicsPath path, string fill, string end, float line)
    {
        if(end!=null){
            using var brush=new LinearGradientBrush(path.GetBounds(),C(fill),C(end),77f);
            g.FillPath(brush,path);
        } else { using var brush=new SolidBrush(C(fill)); g.FillPath(brush,path); }
        if(line>0) { using var edge=new Pen(C(Ink),line){LineJoin=LineJoin.Round}; g.DrawPath(edge,path); }
    }
    void P(string color,string end,float size,params float[] f)
    {
        using var path=new GraphicsPath();
        path.AddPolygon(Coords(f)); Shape(path,color,end,size);
    }
    void E(float x,float y,float a,float b,string color,string end=null,float size=0)
    {
        using var path=new GraphicsPath();
        path.AddEllipse(x-a,y-b,2*a,2*b); Shape(path,color,end,size);
    }
    void L(string color,float size,params float[] f)
    {
        using var pen=new Pen(C(color),size){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.DrawLines(pen,Coords(f));
    }
    void Plate(float x,float y,float w,float h,float r,string a,string b,float s)
        =>P(a,b,s,x+r,y,x+w-r,y,x+w,y+r,x+w,y+h-r,x+w-r,y+h,x+r,y+h,x,y+h-r,x,y+r);
    void Both(Action paint)
    {
        paint(); var t=g.Save(); g.TranslateTransform(128,0); g.ScaleTransform(-1,1); paint(); g.Restore(t);
    }
    void Render(string path,Action paint)
    {
        using var bitmap=new Bitmap(512,512);
        using var canvas=Graphics.FromImage(bitmap);
        g=canvas;
        g.ScaleTransform(4,4);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        paint();
        using var result=new Bitmap(128,128);
        using(var target=Graphics.FromImage(result)){
            target.InterpolationMode=InterpolationMode.HighQualityBicubic;
            target.PixelOffsetMode=PixelOffsetMode.HighQuality;
            target.DrawImage(bitmap,0,0,128,128);
        }
        var file=Path.Combine(folder,path+".png");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        result.Save(file,ImageFormat.Png);
        using var sheet=Graphics.FromImage(gallery);
        sheet.DrawImageUnscaled(result,8+144*(count%7),8+144*(count/7));
        count++;
    }

    // Different perimeter and inlay for each gene family. Signs are overlaid by the game.
    void Socket(int kind,float s,string a,string b,float pen)
    {
        var t=g.Save();
        g.TranslateTransform(64,64);g.ScaleTransform(s,s);g.TranslateTransform(-64,-64);
        using var q=new GraphicsPath();
        if(kind==0){
            q.AddBezier(64,5,106,5,104,23,120,56);
            q.AddBezier(120,56,126,69,106,107,96,116);
            q.AddBezier(96,116,85,126,43,126,32,116);
            q.AddBezier(32,116,22,107,2,69,8,56);
            q.AddBezier(8,56,24,23,22,5,64,5);
        } else if(kind==1) q.AddPolygon(Coords(new float[]{34,6,94,6,123,64,94,122,34,122,5,64}));
        else q.AddPolygon(Coords(new float[]{34,6,94,6,101,18,111,18,123,41,117,51,124,64,117,77,123,87,111,110,101,110,94,122,34,122,27,110,17,110,5,87,11,77,4,64,11,51,5,41,17,18,27,18}));
        Shape(q,a,b,pen);
        g.Restore(t);
    }
    void Gene(int k)
    {
        string lo=k==0?"505264":k==1?"17445F":"914A24";
        string hi=k==0?Snow:k==1?"8EEFFF":"FFF599";
        string mid=k==0?"AEAFBC":k==1?"3295BC":"F0A340";
        Socket(k,1,hi,lo,5);
        Socket(k,.929f,mid,lo,1.8f);
        Socket(k,.849f,lo,hi,3);
        Socket(k,.78f,k==0?"888E9B":k==1?"385F72":"A57331",k==0?"BAC4CC":k==1?"5993A0":"D5B154",1.3f);
        Both(()=>{
           L(lo,2.1f,47,5,50,12,45,17);
           L(lo,2.1f,48,122,51,115,47,110);
           if(k!=0){
               L(hi,2,34,12,18,43);
               L(hi,2,34,116,20,89);
               P(Dark,lo,2,6,64,13,51,18,64,13,77);
               E(13,64,2.6f,3.8f,hi,mid);
           } else {
               E(13,64,5,5,hi,lo,2); L(Dark,1.6f,11,66,15,62);
           }
        });
        if(k==2) {P(Gold,Bronze,2,50,6,64,3,78,6,64,17);P(Snow,Gold,0,57,7,64,5,70,7,64,12);}
        else L(hi,2.2f,53,8,75,8);
        L(hi,2.2f,54,116,74,116);
    }
    void Core(int k)
    {
        string mid=k==0?Ice:k==1?"FF6367":"FFC34D",lo=k==0?"214566":k==1?"72162E":"92461D";
        Plate(25,62,78,50,13,Silver,Dark,6);
        Plate(34,80,60,37,8,"8292A1",Dark,5);
        for(int i=0;i<5;i++)L(i==2?mid:Gold,4,44+10*i,108,44+10*i,115);
        E(64,56,43,45,Silver,Dark,6);E(64,55,36,39,Ink,"46545D",2.5f);
        E(64,54,30,33,mid,lo,3);
        for(int r=-2;r<=2;r++)for(int j=-2;j<=2;j++){
            float x=64+12*j+(r%2)*6,y=54+11*r;
            if(Pow(x-64,2)+Pow(y-54,2)>640)continue;
            P(lo,mid,1.1f,x-3,y-5,x+3,y-5,x+6,y,x+3,y+5,x-3,y+5,x-6,y);
        }
        Both(()=>{
            P(Snow,"697280",4,15,65,21,45,32,50,37,76,51,90,44,106,22,99,15,85);
            L(Snow,3,20,66,24,54,29,55);L(Dark,3,21,77,29,84,38,86);
            L(Dark,3,22,86,30,92,37,93);
        });
        Plate(49,83,30,16,5,Dark,Ink,2);
        for(int i=0;i<=k;i++) L(mid,4,64-6*k+12*i,89,64-6*k+12*i,93);
        E(51,36,6,4,Snow);E(61,32,2.5f,2.5f,Snow);
    }
    void Chip(int k)
    {
        string hue=k==0?Ice:k==1?"FF9550":"CC95FF";
        if(k==0){
            E(64,58,43,44,Silver,"4A5862",6);
            Plate(33,63,62,50,7,Silver,"687C87",5);
            Both(()=>{L(Dark,4,29,46,22,43,16,31);E(16,30,5,5,Ice,null,3);});
        } else if(k==1){
            P(Silver,"52626A",6,8,36,45,36,50,21,91,21,91,36,112,36,117,44,117,84,108,92,90,92,86,108,45,108,45,91,8,91,22,78,35,78,35,50,22,50);
            L(Snow,3,23,42,49,42,55,28,84,28);
        } else {
            Plate(15,21,98,78,16,Silver,"62657B",6);
            Both(()=>{for(int j=0;j<4;j++)L(Ink,5,11,42+13*j,26,42+13*j);});
            L(Snow,3,22,43,36,28,94,28);
        }
        Plate(44,84,40,31,6,Dark,Ink,4);
        for(int i=0;i<4;i++)L(Gold,4,52+8*i,97,52+8*i,110);
        Plate(36,30,56,60,12,"53636C",Dark,4);
        E(64,58,20,20,"344454",Ink,2);
        E(64,58,14,14,hue,"162432",3);
        E(61,55,7,7,Snow,hue);
        for(int j=0;j<3;j++)L(hue,2.4f,56+8*j,81,59+8*j,81);
    }
    void Vial(int index)
    {
        bool serum=index==6;
        string hue=serum?"FD6079":index==7?"FFCF66":Ice;
        string shadow=serum?"611C40":index==7?"8B421F":"22567A";
        g.TranslateTransform(64,64);g.RotateTransform(serum?-18:27);
        g.TranslateTransform(-64,-64);
        Plate(35,10,58,108,10,Dark,Ink,5);
        Plate(40,26,48,73,4,shadow,hue,3);
        Both(()=>{L(Silver,4,39,36,39,84);});
        if(index<6){
            for(int j=0;j<5;j++){
                float y=40+10*j;
                L(Dark,2,52,y,76,y);
                E((j%2==0?52:76),y,3,3,Snow);
            }
            L(Snow,3,53,40,75,50,53,60,75,70,53,80);
        } else {
            P(Snow,hue,3,64,37,78,66,64,79,50,66);
            E(64,64,6,6,shadow);
        }
        Plate(34,10,60,20,6,Snow,"586777",4);
        Plate(34,90,60,20,5,Silver,"516476",4);
        L(hue,4,49,98,79,98);
        L(Snow,2.1f,45,34,45,73);
        for(int j=0;j<6;j++)L(Dark,2,45+7*j,17,45+7*j,22);
        if(index<6) for(int j=0;j<=index;j++)L(hue,2.8f,46+7*j,110,46+7*j,114);
    }
    void Blood(int count)
    {
        for(int j=count;j>=0;j--){
            var transform=g.Save();
            g.TranslateTransform(64-(j-count*.5f)*22,64-(j-count*.5f)*10);
            float s=1-count*.105f;g.ScaleTransform(s,s);g.TranslateTransform(-64,-64);
            Plate(54,10,20,31,4,Silver,"727E86",4);
            E(64,19,4,4,Dark);
            Plate(26,26,76,79,9,Snow,"9CA5B0",5);
            Plate(33,37,62,61,6,"D4424A","68182A",3);
            L("FF9694",3,40,53,40,45,61,45);
            L("B15D65",2,78,88,92,88);
            L(Snow,3,78,59,93,59);
            L(Snow,3,86,52,86,66);
            Plate(55,103,18,12,2,Silver,"718299",4);
            g.Restore(transform);
        }
    }
    void Germ()
    {
        Both(()=>{for(int j=0;j<3;j++)L(Ink,6,52,44+15*j,30,41+15*j,17,54+15*j);});
        P(Silver,"5E7C82",6,45,14,83,14,98,34,74,83,72,109,64,118,56,109,54,83,30,34);
        E(64,42,23,23,"95EBE0","196375",4);
        E(64,42,14,14,Dark,Ink);E(64,42,9,9,Snow,Ice);
        L(Ice,5,64,73,64,102);E(52,30,4,4,Snow);
    }
    public static void Build(string output,string preview)
    {
        var a=new BiotechParts(output);
        using(var bg=Graphics.FromImage(a.gallery)) bg.Clear(C("252A30"));
        const string r="Things/Item/Resource/", s="Things/Item/Special/";
        var names=new[]{"Endogene","Xenogene","ArchiteGene"};
        var cores=new[]{"Basic","Regular","High"};
        var chips=new[]{"Signal","Powerfocus","Nanostructuring"};
        for(int j=0;j<3;j++)a.Render("UI/Icons/Genes/GeneBackground_"+names[j],()=>a.Gene(j));
        for(int j=0;j<3;j++)a.Render(r+"Subcore"+cores[j],()=>a.Core(j));
        a.Render(s+"Xenogerm",a.Germ);
        for(int j=0;j<3;j++)a.Render(r+chips[j]+"Chip",()=>a.Chip(j));
        for(int j=0;j<3;j++)a.Render(r+"HemogenPack/HemogenPack_"+(char)(97+j),()=>a.Blood(j));
        a.Render(r+"ArchiteCapsule",()=>a.Vial(7));
        for(int j=0;j<6;j++)a.Render(s+"Genepack/Genepack_"+(char)(97+j),()=>a.Vial(j));
        a.Render(r+"DeathrestCapacitySerum",()=>a.Vial(6));
        if(!string.IsNullOrEmpty(preview)) a.gallery.Save(preview,ImageFormat.Png);
        a.gallery.Dispose();
    }
}

