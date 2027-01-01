// Author new HSK-scale game sprites in a 256-unit grid. No source pixels or imported images.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Linq;
public static partial class KurinWorkshop {
 static Graphics g;
 static Bitmap map;
 static string path;
 static Color C(string color)=>ColorTranslator.FromHtml("#"+color);
 static void Start(int res=256){
  map=new Bitmap(res,res,PixelFormat.Format32bppArgb);g=Graphics.FromImage(map);
  g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.ScaleTransform(res/256f,res/256f);
 }
 static void End(string name){
  g.Dispose();map.Save(Path.Combine(path,name+".png"),ImageFormat.Png);map.Dispose();
 }
 static void Line(string col,float size,params float[] xy){
  using var p=new Pen(C(col),size){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
  g.DrawLines(p,Points(xy));
 }
 static PointF[] Points(float[] xy)=>Enumerable.Range(0,xy.Length/2).Select(i=>new PointF(xy[2*i],xy[2*i+1])).ToArray();
 static void Poly(string top,string bottom,float width,params float[] xy){
  var pts=Points(xy);float lo=pts.Min(p=>p.Y)-1,hi=pts.Max(p=>p.Y)+1;
  using var fill=new LinearGradientBrush(new PointF(0,lo),new PointF(0,hi),C(top),C(bottom));
  using var pen=new Pen(C("111417"),width){LineJoin=LineJoin.Round};
  g.FillPolygon(fill,pts);if(width>0)g.DrawPolygon(pen,pts);
 }
 static void Box(float x,float y,float w,float h,string a,string b,float edge=1.6f)=>Poly(a,b,edge,x,y,x+w,y,x+w,y+h,x,y+h);
 static void Dot(float x,float y,float w,float h,string c){
  using var b=new SolidBrush(C(c));g.FillEllipse(b,x,y,w,h);
 }
 static void Head(string dir){
  Start(512);
  bool e=dir=="east",n=dir=="north";
  // Grayscale skin multiplied by HAR. Low brow, narrow chin, closed ink outline.
  using var outline=new GraphicsPath();
  if(e){
    // Side-view hair and goggles in the Kurin atlas sit to the left of the front-view centre.
    outline.AddBezier(92,121,92,101,103,89,121,89);
    outline.AddBezier(121,89,138,89,152,101,152,117);
    outline.AddBezier(152,117,152,127,144,131,145,140);
    outline.AddBezier(145,140,146,150,140,159,131,159);
    outline.AddBezier(131,159,121,159,92,144,92,121);
  }else{
    outline.AddBezier(96,117,96,96,108,84,128,84);
    outline.AddBezier(128,84,149,84,160,97,160,117);
    outline.AddBezier(160,117,158,138,152,154,128,156);
    outline.AddBezier(128,156,104,154,98,138,96,117);
  }
  outline.CloseFigure();
  using var shade=new PathGradientBrush(outline){CenterPoint=new PointF(124,114),CenterColor=C("FFFFFF"),SurroundColors=new[]{C(n?"AAAAAA":"BEBEBE")},FocusScales=new PointF(.49f,.47f)};
  using var rim=new Pen(C("151515"),3.6f);
  g.FillPath(shade,outline);g.DrawPath(rim,outline);
  if(!n){
    float y=e?133:127;
    foreach(float x in e?new float[]{130}:new float[]{113,143}){
      Dot(x-3.1f,y,6.2f,9,"171616");
      Line("1C1B1A",1.3f,x+(x<128?-4:4),y,x,y+1);
    }
    foreach(float x in e?new float[]{127}:new float[]{109,147}){
      Line("ACA59D",1.4f,x-2,y+11,x-4,y+13);Line("ACA59D",1.4f,x+2,y+11,x,y+13);
    }
  }
  End("Head_"+dir);
 }

 static void Gun(string name){
  bool sniper=name=="Sniper_Rifle",shorter=name=="Carbine",energy=name.Contains("Charge"),pump=name.Contains("Shotgun"),tech=name.StartsWith("Mechanic");
  string a=energy?"8A999C":shorter?"80816D":"777D7C",b=energy?"2B3841":"303736",lamp=tech?"E4AC56":"86D5D5";
  int front=shorter?179:sniper?174:pump?202:207;
  Start();
  if(shorter||tech) {g.TranslateTransform(11,0);}
  int tip=shorter||tech?231:248;
  Box(153,119,tip-153,pump?12:8,"686D6E","161B1E",2);
  Box(tip-15,117,pump?16:14,pump?15:12,"757C7B","181F24",2);
  for(int x=tip-12;x<tip-2;x+=4)Line("151B1B",1.9f,x,119,x,123);
  // Butt and cheek riser
  Poly(sniper?"896A4C":a,sniper?"42322A":b,2.1f,6,115,41,113,61,119,93,119,89,132,52,132,16,146,7,146);
  if(!sniper&&!energy)Poly("181D20","14191B",1,15,122,44,124,20,137,15,137);
  Box(5,115,5,32,"3D4447","181C20");
  Box(18,111,30,6,"636968","2C3234");
  Poly("494E50","171B1F",2,87,130,103,134,91,161,74,158);
  for(int y=141;y<156;y+=4)Line("676A68",1,90-(y-141)*.44f,y,96-(y-141)*.44f,y+2);
  Line("141919",3,93,144,111,144,115,134);
  Line("141919",2,102,134,104,139,106,140);
  // Distinct feed systems
  if(pump&&!energy){
   Box(125,130,81,6,"595F5C","181B1E");
   Box(150,127,44,13,"84674F","382820");
   for(int i=155;i<193;i+=5)Line("2B2522",2,i,130,i-1,138);
  }else if(energy){
   Poly("748484","23323C",2,112,128,141,127,145,151,121,154);
   for(int i=0;i<3;i++)Line(lamp,2,122+i*5,139,124+i*5,148);
  }else{
   int end=sniper?148:164;
   Poly("737670","272928",2,115,131,136,130,140,end-16,145,end-6,124,end,119,end-11);
   for(int i=0;i<3;i++)Line("353833",1.8f,120+5*i,135,126+5*i,end-6);
  }
  Poly(a,b,2.5f,61,117,77,109,front-13,109,front,116,front,128,143,130,137,136,78,136,66,131);
  Line("C1C3B6",1.6f,77,111,front-13,111);
  Line("242D30",2,66,125,137,125,145,128);
  Box(99,114,34,8,"191D20","323936",1);
  Line("898F8E",1.5f,103,116,125,116);
  Box(73,106,75,4,"5C625E","2E3336",1);
  for(int i=77;i<146;i+=5)Line("202123",1,i,106,i,109);
  if(energy){
   Poly("CFD2CC","566572",1.8f,140,110,front-8,110,front-1,116,front-1,128,151,131,140,126);
   Box(151,115,front-161,9,"172529","263A40",1);
   for(int x=155;x<front-13;x+=6)Line(lamp,2.6f,x,117,x-2,122);
   if(tech){Box(71,113,21,17,"8E826E","3C4240");Line("F0B85A",2,76,121,86,121);Line("F0B85A",2,81,116,81,126);}
  }else{
   for(int x=151;x<front-10;x+=7)Line("1B2224",3,x,116,x-1,121);
   if(!pump&&!sniper)Box(front-7,101,4,10,"646C69","171D20");
  }
  if(sniper){
   Line("242A26",5,83,104,83,97,125,97,125,104);
   Box(64,90,90,9,"6F7672","181C20");
   Box(57,88,18,13,"878D89","252F33");
   Poly("8B8D7D","222929",2,136,90,153,85,162,85,162,103,150,103,136,99);
   Box(100,85,11,15,"77796D","202422");
   Line("91B9B7",2,160,88,160,99);
  }else if(!pump||energy){
   Poly(a,b,2,80,105,83,96,105,96,111,105);
   Box(87,98,16,5,"253F46","151C20",1);
   Dot(98,99,3,2,lamp);
  }
  Dot(83,128,3,3,"AFAC9D");Dot(135,116,2,2,"A4A793");
  if(!tech){
   Poly("AD713D","713F25",.8f,74,115,81,118,89,115,82,123);
   Dot(80,118,2,2,"F2DAB0");
  }
  End(name);
 }
 public static void Build(string dir){
  path=dir;Directory.CreateDirectory(dir);foreach(var name in new[]{"","east","south","north"})Helmet(name);for(int i=0;i<4;i++){Bench(false,i);Bench(true,i);if(i<3)Emblem(i);}
  foreach(var d in new[]{"east","south","north"}) Head(d);
  foreach(var gun in new[]{"Assault_Rifle","Carbine","Shotgun","Sniper_Rifle","Charge_Rifle","Charge_Shotgun","Mechanic_Charge_Rifle"}) Gun(gun);
 }
}



