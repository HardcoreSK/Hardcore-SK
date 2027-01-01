using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static partial class BiotechInteriors
{
    public static void Build(string output,string preview){
        root=output;atlas.Clear();
        Toys();ToyBox();Board(false);Board(true);SideBoard();Desks();
        Cultivator();Bank();Processor();
        Encoder();Charger(false);Charger(true);
        if(!string.IsNullOrEmpty(preview))Preview(preview);
    }
    static void Preview(string target){
        using var board=new Bitmap(1480,1420);
        using var g=Graphics.FromImage(board);
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.Clear(C(0x2a292c));
        using var room=new SolidBrush(C(0x423e39));
        using var lab=new SolidBrush(C(0x303a40));
        g.FillRectangle(room,8,8,1464,460);g.FillRectangle(lab,8,476,1464,490);
        void Draw(int i,int x,int y,float scale=1,int tint=-1,string m=null){
            using var pic=new Bitmap(Name(atlas[i]));
            if(tint>=0){
                var dye=C(tint);using var mask=m==null?null:new Bitmap(Name(atlas[i]+m));
                for(int v=0;v<pic.Height;v++)for(int u=0;u<pic.Width;u++){
                    var c=pic.GetPixel(u,v);if(c.A==0)continue;
                    int k=mask==null?255:mask.GetPixel(u,v).R;
                    int T(int a,int d)=>a*(255-k+k*d/255)/255;
                    pic.SetPixel(u,v,Color.FromArgb(c.A,T(c.R,dye.R),T(c.G,dye.G),T(c.B,dye.B)));
                }
            }
            int w=(int)(pic.Width*scale),h=(int)(pic.Height*scale);
            g.DrawImage(pic,new Rectangle(x-w/2,y-h/2,w,h));
        }
        int[] material={0xeaba80,0xd3d9d3,0xeccba7,0xb6decf,0xdd8c7c};
        for(int i=0;i<5;i++)Draw(i,122+i*242,105,1.14f,material[i]);
        Draw(5,1348,105,1.16f,0xe3b48e,"_m");
        Draw(6,158,318,1.12f,0xe1b789,"m");
        Draw(7,451,324,1.1f,0xe1b789,"m");
        Draw(8,654,320,.94f,0xe1b789,"m");
        Draw(9,855,266,.91f,0xe6bc8b);Draw(11,855,410,.80f,0xe6bc8b);
        Draw(10,1137,340,.87f,0xdcdad5);Draw(12,1345,340,.87f,0xdcdad5);
        Draw(13,210,636,.95f);Draw(14,536,720,.93f);Draw(15,210,852,.68f);
        Draw(16,844,611);Draw(17,1144,710);Draw(18,844,809);
        Draw(19,1340,710,.85f);
        using var metal=new SolidBrush(C(0x373338));
        g.FillRectangle(metal,8,974,1464,438);
        Draw(20,155,1090,.61f);Draw(21,375,1192,.76f);Draw(22,155,1296,.61f);
        Draw(23,654,1090,.78f);Draw(24,902,1192,.78f);Draw(25,654,1296,.78f);
        Draw(26,1135,1098,.65f);Draw(27,1353,1190,.65f);Draw(28,1135,1285,.65f);
        board.Save(target,ImageFormat.Png);
    }
}
