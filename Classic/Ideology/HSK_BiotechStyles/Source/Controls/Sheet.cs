using System;
using System.IO;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static partial class BioControls
{
    // Preview only. Actual interface captions and localisation come from the game.
    static void Sheet(string file,bool small){
        int pitch=small?45:139, line=small?45:142, top=small?0:64;
        using var img=new Bitmap(pitch*11,top+line*4);
        using var gfx=Graphics.FromImage(img);
        gfx.InterpolationMode=InterpolationMode.HighQualityBicubic;
        gfx.PixelOffsetMode=PixelOffsetMode.HighQuality;
        gfx.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        gfx.Clear(C(0x161e24));
        using var accent=new SolidBrush(C(0xf4cc83));
        using var ink=new SolidBrush(C(0xe4e9e9));
        using var divider=new Pen(C(0x39505c),1f);
        using var label=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        using var title=new Font("Segoe UI Semibold",21,FontStyle.Regular,GraphicsUnit.Pixel);
        using var fmt=new StringFormat(){Alignment=StringAlignment.Center};
        if(!small){
            gfx.DrawString("Способности, команды и режимы механоидов",title,accent,24,16);
            gfx.DrawString("HSK   /   BIOTECH",label,ink,img.Width-159,24);
            gfx.DrawLine(divider,25,55,img.Width-25,55);
        }
        for(int i=0;i<files.Count;i++){
            int cx=i%11*pitch+pitch/2,cy=i/11*line+top+(small?22:47);
            using var pic=Image.FromFile(files[i]);
            int size=small?(pic.Width==64?26:32):Math.Min(94,pic.Width);
            gfx.DrawImage(pic,new Rectangle(cx-size/2,cy-size/2,size,size),0,0,pic.Width,pic.Height,GraphicsUnit.Pixel);
            if(!small)gfx.DrawString(labels[i],label,ink,new PointF(cx,cy+47),fmt);
        }
        img.Save(file,ImageFormat.Png);
    }
}
