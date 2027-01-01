using System.IO;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static partial class PsyAtelier
{
    // Preview only. UI names and languages in the game still come from the active package.
    static void RussianTable(string path) {
        string[] labels={
            "Блокада боли","Оглушение","Бремя","Ослепляющая\nволна","Сброс\nнейроперегрева","Связь\nнейроперегрева",
            "Зов","Волна\nголовокружения","Фокусировка","Ярость",
            "Невидимость","Волна ярости","Волна агрессии","Нейрошторм","Телепортация\nобломков",
            "Длинный\nпрыжок","Прыжок","Хаотический\nпрыжок","Массовый\nхаотический прыжок","Прыжковый щит",
            "Вызов грозового\nшторма","Пылевая завеса","Солнечная\nбрешь","Стена из недр","Вызов волны",
            "Слово доверия","Слово радости","Слово любви","Слово\nбезмятежности","Слово\nвоодушевления",
            "Доверие","Радость","Любовь","Безмятежность","Воодушевление",
            "Предел\nвключён","Предел\nснят","Ритуал\nсвязывания","Награждение","Честь"
        };
        int[] order={0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,27,29,31,33,
                     26,28,30,32,34,35,36,37,38,39};
        const int pitch=154;
        using var img=new Bitmap(pitch*10+48,708);
        using var gfx=Graphics.FromImage(img);
        gfx.InterpolationMode=InterpolationMode.HighQualityBicubic;
        gfx.PixelOffsetMode=PixelOffsetMode.HighQuality;
        gfx.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        gfx.Clear(C(0x161e24));
        using var pen=new SolidBrush(C(0xe4e9e9));
        using var caption=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        using var head=new Font("Segoe UI Semibold",21,FontStyle.Regular,GraphicsUnit.Pixel);
        using var brass=new SolidBrush(C(0xf4cc83));
        using var divider=new Pen(C(0x39505c),1f);
        using var fmt=new StringFormat(){Alignment=StringAlignment.Center};
        gfx.DrawString("Пси-способности",head,brass,44,19);
        gfx.DrawString("HSK   /   ROYALTY",caption,pen,1410,26);
        gfx.DrawLine(divider,42,524,img.Width-42,524);
        gfx.DrawString("Знаки над персонажами",head,brass,44,543);
        gfx.DrawString("Ограничитель, ритуалы и честь",head,brass,818,543);
        for(int j=0;j<order.Length;j++){
            using var pic=Image.FromFile(files[order[j]]);
            int x=(j%10)*pitch+24+pitch/2;
            int y=j<30 ? (j/10)*153+109 : 615;
            int size=j<30?104:System.Math.Min(72,pic.Width);
            gfx.DrawImage(pic,new Rectangle(x-size/2,y-size/2,size,size),0,0,pic.Width,pic.Height,GraphicsUnit.Pixel);
            gfx.DrawString(labels[j],caption,pen,new PointF(x,y+(j<30?56:40)),fmt);
        }
        img.Save(path,ImageFormat.Png);
    }
}
