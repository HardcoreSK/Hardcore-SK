using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static partial class VeilControls
{
    // Preview only. UI names, language and tooltips still come from the live game.
    static void Sheet(string file,bool small){
        int pitch=small?45:123,line=small?45:132,top=small?0:61,foot=small?0:14;
        int[][] rows={
            Enumerable.Range(0,10).Concat(Enumerable.Range(34,4)).ToArray(),
            Enumerable.Range(10,12).ToArray(),
            Enumerable.Range(22,12).ToArray(),
            Enumerable.Range(38,14).ToArray()
        };
        using var img=new Bitmap(pitch*14+16,top+line*4+foot);
        using var gfx=Graphics.FromImage(img);
        gfx.InterpolationMode=InterpolationMode.HighQualityBicubic;
        gfx.PixelOffsetMode=PixelOffsetMode.HighQuality;
        gfx.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        gfx.Clear(C(0x171b23));
        using var accent=new SolidBrush(C(0xf5cda5));
        using var ink=new SolidBrush(C(0xe4e9e9));
        using var divider=new Pen(C(0x414459),1f);
        using var label=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        using var title=new Font("Segoe UI Semibold",21,FontStyle.Regular,GraphicsUnit.Pixel);
        using var fmt=new StringFormat(){Alignment=StringAlignment.Center};
        if(!small){
            gfx.DrawString("Способности, команды и псиоритуалы",title,accent,24,16);
            gfx.DrawString("HSK   /   ANOMALY",label,ink,img.Width-159,24);
            gfx.DrawLine(divider,25,55,img.Width-25,55);
        }
        for(int r=0;r<4;r++)for(int j=0;j<rows[r].Length;j++){
            int i=rows[r][j],cx=img.Width*(j*2+1)/(2*rows[r].Length),cy=r*line+top+(small?22:47);
            using var pic=Image.FromFile(files[i]);
            int size=small?(pic.Width==64?24:32):Math.Min(94,pic.Width);
            gfx.DrawImage(pic,new Rectangle(cx-size/2,cy-size/2,size,size),0,0,pic.Width,pic.Height,GraphicsUnit.Pixel);
            if(!small)gfx.DrawString(labels[i],label,ink,new PointF(cx,cy+47),fmt);
        }
        img.Save(file,ImageFormat.Png);
    }
}
