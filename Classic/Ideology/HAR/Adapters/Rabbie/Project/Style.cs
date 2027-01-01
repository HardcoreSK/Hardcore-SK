// All art is generated from geometry. No source pixels or fonts required.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public static class LunaArt {
 static Graphics g;
 static Bitmap canvas;
 const string ink="151a21", hi="f8f3df", frame="cdcabe", light="91eee0", teal="337d80", dark="283339", grey="68747b", blue="67c7e9", gold="f7ba59";
 static Color C(string value)=>Color.FromArgb(255, Convert.ToInt32(value.Substring(0,2),16),Convert.ToInt32(value.Substring(2,2),16),Convert.ToInt32(value.Substring(4,2),16));
 static SolidBrush B(string v)=>new SolidBrush(C(v));
 static Pen P(string v,float w)=>new Pen(C(v),w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
 static string dir;
 static void Start(int w=128,int h=128,int scale=1){
    canvas=new Bitmap(w*scale,h*scale,PixelFormat.Format32bppArgb);g=Graphics.FromImage(canvas);
    g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.ScaleTransform(scale,scale);
 }
 static void End(string name){
    var file=Path.Combine(dir,name+".png"); Directory.CreateDirectory(Path.GetDirectoryName(file));
    g.Dispose();canvas.Save(file,ImageFormat.Png);canvas.Dispose();
 }
 static void E(float x,float y,float a,float b,string v,float line=0){
    using(var brush=B(v))g.FillEllipse(brush,x-a,y-b,a*2,b*2);
    if(line>0)using(var pen=P(ink,line))g.DrawEllipse(pen,x-a,y-b,a*2,b*2);
 }
 static void L(float x,float y,float x2,float y2,string v,float line){
    using(var pen=P(v,line))g.DrawLine(pen,x,y,x2,y2);
 }
 static void F(string v,float width,params float[] points){
    var ps=new PointF[points.Length/2];for(int i=0;i<ps.Length;i++)ps[i]=new PointF(points[2*i],points[2*i+1]);
    using(var brush=B(v))g.FillPolygon(brush,ps);
    if(width>0)using(var pen=P(ink,width))g.DrawPolygon(pen,ps);
 }
 static void Box(float x,float y,float w,float h,string v,float border=2,float c=3){
    c=Math.Min(c,Math.Min(w,h)/2);
    F(v,border,x+c,y,x+w-c,y,x+w,y+c,x+w,y+h-c,x+w-c,y+h,x+c,y+h,x,y+h-c,x,y+c);
 }
 static void Bolt(float x,float y,float d=2.3f){E(x,y,d,d,grey,1.3f);L(x-d*.48f,y+d*.48f,x+d*.48f,y-d*.48f,ink,.9f);}
 static void Panel(float x,float y,float w,float h){
    Box(x,y+6,w,h,dark,3,6);Box(x,y,w,h,frame,3,6);
    L(x+6,y+2,w+x-6,y+2,hi,1.6f);L(x+7,y+h-3,x+w-7,y+h-3,"8b9090",3);
    Bolt(x+5,y+6);Bolt(x+w-5,y+6);
 }
 static void Vent(int x,int y,int w,int h,int n){
    Box(x,y,w,h,ink,1);float d=(h-5f)/n;
    for(int i=0;i<n;i++){
      float yy=y+2+d*i;Box(x+3,yy,w-6,d-1,grey,0,1.5f);L(x+5,yy+1,x+w-5,yy+1,i==0?light:"a9b5b4",1.3f);
    }
 }
 static void Reactor(float x,float y,float radius){
    var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(radius/30,radius/30);
    E(0,0,30,30,dark,3);E(0,-2,26,26,"899999",2); E(0,-2,21,21,"254652",2);
    for(int i=0;i<8;i++){
      F(teal,1.4f, -3,-9,1,-20,11,-16,3,-7);
      L(1,-18,8,-16,light,2);g.RotateTransform(45);
    }
    E(0,-2,11,11,dark,2);E(0,-3,7,7,light,1.5f);E(-2,-6,2,2,hi);g.Restore(st);
 }
 static void Vessel(int x,int y,int w,int h){
    Box(x,y,w,h,grey,2.5f,6);Box(x+3,y+1,w-9,h-7,frame,0);L(x+6,y+4,x+6,y+h-9,hi,2);
    for(int i=0;i<2;i++)Box(x-1,y+4+i*(h-15),w+2,6,dark,1.5f,1);
    Box(x+w/2-5,y+12,10,h-24,dark,1.5f);Box(x+w/2-3,y+16,6,h-30,blue,0);L(x+w/2-1,y+17,x+w/2-1,y+h-17,light,2);
 }
 static void Plant(bool large){
    Start(128,128,large?6:2);
    if(large){
      Panel(4,6,120,112);
      for(int y=15;y<109;y+=48){
        Vessel(11,y,20,45);Vessel(97,y,20,45);
        Box(25,y+9,78,11,dark);L(27,y+12,100,y+12,grey,3);
      }
      Box(34,12,60,99,dark,2.6f,7);Vent(39,16,50,24,4);
      Reactor(64,62,31);Vent(39,87,50,17,3);Box(44,102,40,12,teal);L(49,106,79,106,light,2);
      for(int i=0;i<3;i++){E(14+i*6,110,2,2,gold,1);E(102+i*6,110,2,2,gold,1);}
    } else {
      Panel(15,18,98,87);
      Box(19,26,62,68,grey,2.8f,7);Reactor(50,56,28);
      Vent(23,78,54,18,3);Vessel(85,31,23,63);
      Box(36,16,28,8,teal); L(42,19,58,19,light,2);
      Box(33,101,41,9,dark);L(38,105,66,105,light,2);
      for(int i=0;i<3;i++)E(89+i*6,101,2,2,gold,1);
    }
    End("Things/Building/CantMinified/"+(large?"PlanetariumMassrefinery":"Planetariumrefinery"));
 }
 static void Crystal(float x,float y,float r,bool brain){
    var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(r/20,r/20);
    F(brain?"b36794":"2679aa",3.3f,-19,0,-12,-14,2,-23,14,-14,21,4,11,15,-9,18);
    F(brain?"f39bb4":blue,0,-17,-1,-11,-13,1,-21,8,-13,2,3);
    F(brain?"ffe1cd":"d1f6fc",0,-10,-12,1,-20,6,-14,0,-6);
    F(brain?"d577a1":"439abe",0,8,-12,13,-12,19,3,9,10,3,3);
    F(brain?"6b405d":"154767",0,-14,4,1,6,10,13,-8,16);
    L(-7,-12,-2,-16,hi,2);g.Restore(st);
 }
 static void Items(){
    for(int i=0;i<3;i++){
      Start();Box(27,52,74,40,dark,4,9);Box(28,45,72,37,frame,4,7);Box(34,50,60,26,"2d535d",2);
      if(i>0)Crystal(48,50,16,false);if(i>1)Crystal(75,47,19,false);
      Crystal(i>0?67:64,61,17,false);L(51,87,77,87,light,3);
      End("Things/Drugs/Planetarium/Planetarium_"+(char)(65+i));
      if(i==2)continue;
      Start();if(i>0)Crystal(48,61,19,true); Crystal(i>0?76:64,65,23,true);
      End("Things/Drugs/Braincrystal/Braincrystal_"+(char)(65+i));
      Start();if(i>0)Cup(41,57);Cup(i==0?64:80,i==0?66:76);End("Things/Drugs/PLtea/PLtea_"+(char)(65+i));
    }
    for(int i=0;i<2;i++){
      Start();
      for(int j=0;j<=i;j++){
        var st=g.Save();g.TranslateTransform(64-19*i+38*j,61+10*j);
        F("8bb5c0",4,-23,-24,23,-24,15,28,-15,28);
        F("417391",0,-18,-10,18,-10,13,24,-12,24);
        L(-15,-8,14,-8,light,4);L(-12,-19,-8,14,hi,3);
        L(8,0,19,-37,ink,5);E(19,-26,10,10,gold,2);L(18,-27,23,-30,hi,2);
        g.Restore(st);
      }
      End("HSK_Rabbie/Cocktail/Cocktail_"+(char)(65+i));
    }
    Start();Panel(30,27,68,65);Reactor(64,59,25);L(53,91,75,91,light,3);End("Things/Resource/LuminousCore/LuminousCore");
    Start();Box(47,32,34,14,grey,4);Box(24,43,80,54,dark,4,7);Box(24,39,80,26,grey,4);
    for(int i=0;i<2;i++)Box(34+47*i,58,13,16,gold,3);Box(50,47,28,12,teal,2);L(55,52,73,52,light,2);Vent(49,72,30,17,3);End("Things/Resource/ToolBox/ECbox");
 }
 static void Cup(float x,float y){
    var st=g.Save();g.TranslateTransform(x,y);
    E(20,0,13,15,frame,3);E(21,0,6,7,dark,2);
    F("999d9e",3,-23,-15,22,-15,16,20,9,24,-10,24,-17,20);
    F(frame,0,-20,-12,12,-12,8,20,-13,17);Box(-11,1,18,14,teal,2);L(-7,7,3,7,light,2);
    E(0,-16,23,9,hi,3);E(0,-15,18,6,"815628",2);L(-8,-17,2,-19,gold,2);g.Restore(st);
 }
 static void Face(int type,string direction){
    Start(256,256);
    int h=type%3;float shift=direction=="east"?-6:0;
    var eyes=new[]{"346578","795367","4b4239","64462a","546c61","446987"};
    var skins=new[]{"ffe9d5","ffeddd","f3ddd2","f6dfd0"};
    string skin=skins[type%4];
    var state=g.Save();g.TranslateTransform(128+shift,126);
    E(0,1,31+h,36,"ceaa9e",4);E(-1,-2,29+h,32,skin);
    if(direction!="north"){
      for(int j=0;j<(direction=="east"?1:2);j++){
        var x=direction=="east"?19:(j==0?-15:15);float y=13+h;
        E(x,y,5,7,ink);E(x,y+1,3.8f,5.6f,eyes[type%6]);E(x-1,y-2,1.6f,1.7f,hi);
        L(x-6,y-6,x+5,y-6,ink,2.7f);L(x-5,y-12,x+5,y-(type%2==0?13:11),"74574c",2.4f);
      }
    }
    g.Restore(state);End("Rabbielike/Heads/Custom_"+type+"_"+direction);
 }
 static void Bench(bool tailor,int rot){
    bool side=rot%2==1;
    Start(side?128:256,side?256:128,2);
    g.TranslateTransform(side?64:128,side?128:64);
    g.RotateTransform(rot*90);g.TranslateTransform(-128,-64);
    Panel(10,18,236,87);Box(17,26,222,70,dark,2,5);
    Box(73,30,116,62,"465359",2);
    for(int i=0;i<10;i++)L(81+i*11,35,81+i*11,86,"647276",1);
    for(int i=0;i<5;i++)L(79,37+i*11,184,37+i*11,"647276",1);
    Box(77,100,103,10,teal);L(83,103,174,103,light,2);
    if(tailor){
       for(int i=0;i<3;i++){Box(23,34+i*19,41,17,i==0?"c18a51":i==1?teal:frame,2);L(30,38+i*19,49,38+i*19,hi,2);}
       F("6fabb3",2,88,41,144,36,160,50,157,83,98,85);
       for(int i=0;i<6;i++)L(100+i*8,78,104+i*8,78,hi,1.3f);
       Box(174,36,51,49,grey,3,5);Box(156,30,66,23,frame,3,5);L(165,55,165,68,ink,4);Box(196,40,17,6,teal,1.5f);E(199,67,10,10,dark,2);E(199,67,6,6,gold,2);
    }else{
       Vent(24,33,39,55,7);Panel(196,32,36,33);
       Box(200,40,28,16,teal);L(204,45,220,45,light,2);L(204,51,211,51,light,2);
       for(int i=0;i<3;i++)E(201+i*12,81,4,4,i==2?gold:light,1.8f);
       Box(78,56,105,14,dark,2);Box(89,52,80,11,grey,2);
       for(int i=0;i<2;i++){Box(89+i*64,42,18,36,frame,2);Bolt(98+i*64,51);}
       Box(113,28,35,45,grey,3);Box(117,31,27,29,frame,2); L(124,48,138,48,teal,5);L(130,73,130,82,hi,3);
       Box(42,94,23,10,grey);Box(192,96,23,10,grey);
    }
    End("Things/Building/Production/"+(tailor?"Moontailorbench":"Moonmachiningtable")+"_"+new[]{"south","west","north","east"}[rot]);
 }
 static void Helmet(bool heavy,string direction){
    bool item=direction=="",side=direction=="east",back=direction=="north";
    Start(256,256);
    if(item){g.TranslateTransform(128,128);g.ScaleTransform(1.97f,1.97f);g.TranslateTransform(-128,-128);}
    string metal=heavy?frame:"909385";
    F(dark,4,85,118,92,96,111,85,145,85,164,97,171,119,164,144,151,154,149,130,107,130,108,151,91,144);
    F(metal,4,86,118,95,98,112,86,144,86,162,98,170,118,163,129,92,129);
    L(101,100,113,92,hi,3);L(113,92,140,92,hi,3);
    F(grey,2,113,87,143,87,152,119,104,119);
    if(back){
       Box(89,117,78,21,dark,3);Vent(104,112,48,24,3);Box(120,134,16,9,teal,2);
    }else{
       if(heavy){
          F("315765",3,side?123:94,124,165,124,side?166:161,153,149,168,113,168,side?120:95,152);
          F(teal,0,side?125:98,127,162,127,154,153,side?130:103,147); L(side?137:110,131,157,131,light,3);
          Box(side?130:112,155,31,16,metal,3);Vent(side?134:116,157,23,12,2);
       }
       Box(84,113,88,15,dark,3);
       if(side){Box(89,108,32,31,metal,3);E(104,123,9,9,dark,2);Bolt(104,123,4);Box(147,109,32,17,grey,3);Box(171,110,9,15,light,2);}
       else{
          for(int i=0;i<2;i++){Box(84+i*75,119,13,28,metal,3);Bolt(91+i*74,134);L(100+i*46,119,109+i*46,119,gold,2.4f);}
          Box(113,98,30,29,grey,3);E(128,112,11,11,dark,2);E(128,112,7,7,teal,2);E(126,110,3.8f,3.8f,light);
       }
    }
    End("Rabbielike/Apparel/RB_"+(heavy?"Regular":"")+"Infantryhelmet"+(item?"":"_"+direction));
 }
 static void Gun(string k,bool ec){
    bool scope=k=="DMR"||k=="CH",heavy=k=="MG",pistol=k=="HG",compact=k=="PDW",shotgun=k=="SG",rocket=k=="AT";
    Start(256,256,2);string trim=ec?teal:frame;
    if(pistol){g.TranslateTransform(-96,-156);g.ScaleTransform(1.8f,2.1f);}
    if(compact){g.TranslateTransform(-7,-25);g.ScaleTransform(1.24f,1.2f);}
    int len=pistol?163:compact?192:scope?241:heavy?232:225;
    if(!pistol){
      if(!rocket){
        F(dark,4,16,119,81,119,88,133,44,138,28,152,16,150);
        F(trim,3,19,116,61,116,61,131,38,132,27,146,19,146);
        Box(13,116,8,36,grey,3);L(24,121,54,121,hi,1.8f);Bolt(32,128);
      }
      Box(143,118,len-145,9,grey,3);Box(len-18,115,22,15,dark,3);
      L(len-13,119,len-2,119,grey,2);
    }
    E(110,139,14,9,ink);E(110,139,10,6,grey);L(109,135,107,140,ink,2);
    F(dark,3,85,131,104,132,93,164,75,161);L(88,142,82,155,grey,3);
    if(!pistol&&!rocket&&!shotgun){
       if(heavy){Box(118,132,39,30,"73745d",3);L(123,143,152,143,dark,3);}
       else if(scope||compact)Box(119,132,23,17,grey,3);
       else F(grey,3,121,132,141,132,148,162,128,165);
    }
    if(rocket){
       Box(16,111,177,24,grey,4);Box(12,104,13,38,dark,3);Box(33,110,48,26,trim,3);
       F("757951",3,170,124,187,110,211,107,240,123,214,137,186,135);
       L(207,111,207,132,gold,4);
    }else{
       Box(74,114,compact?94:79,23,dark,3);Box(71,110,pistol?92:79,18,trim,3);
       L(79,114,136,114,hi,2);Box(98,116,24,8,dark,1);Bolt(84,122);
       if(!pistol){
          int w=compact?33:scope?40:heavy?53:58;
          Box(145,112,w,21,grey,3);for(int i=151;i<140+w;i+=6)L(i,117,i,126,dark,2.5f);
          if(shotgun){Box(129,131,83,8,grey,3);Box(149,129,39,14,"8b745a",2);}
          if(ec&&k=="AR"){Box(133,131,66,16,dark,3);Box(182,132,16,13,grey,2);L(140,138,172,138,gold,3);}
       }
    }
    if(scope||rocket){
       Box(90,99,47,12,grey,2);Box(75,91,71,12,dark,3);Box(70,88,15,18,grey,3);
       Box(133,86,25,22,grey,3);Box(150,87,9,20,teal,2);E(108,96,8,8,grey,2);Bolt(108,96,3);
       if(scope){L(172,134,184,151,dark,4);L(182,150,210,150,dark,4);}
    }else if(!pistol)Box(92,99,19,11,grey,3);
    if(ec||k=="CH"){Box(124,116,17,7,teal,1.6f);L(127,119,137,119,light,2);}
    End("Things/Weapons/"+(k=="CH"?"RB_ChargedBoltaction":compact?"RB_PDW":"RB_F_"+k+(ec?"EC":"")));
 }
 static void Ear(bool left, int variant, string direction, bool rear){
   Start(270,270);
   bool north=direction=="north",side=direction=="east" || direction=="west";
   bool mirrored=side?direction=="west":(left==north);
   g.TranslateTransform(side?(rear?135:(mirrored?158:112)):(mirrored?112:158),108);
   if(mirrored)g.ScaleTransform(-1,1);
   if(side && rear)g.ScaleTransform(.86f,.86f);
   var ear=rear?"bababc":"f6f0e5";
   var lining=rear?"8d939f":north?"d8d2cb":"d78f89";
   using(var outline=new GraphicsPath()){
     if(variant==0){
       outline.AddBezier(-7,1,1,-29,13,-27,26,-9);
       outline.AddBezier(26,-9,36,6,40,18,53,29);
       outline.AddBezier(53,29,25,33,23,11,10,-3);
       outline.AddLine(10,-3,6,7);
     }else if(variant==1){
       outline.AddBezier(-7,1,0,-12,5,-30,29,-36);
       outline.AddBezier(29,-36,43,-39,37,-25,27,-14);
       outline.AddBezier(27,-14,19,-5,13,3,6,7);
     }else{
       outline.AddBezier(-7,1,6,-13,15,-38,30,-35);
       outline.AddBezier(30,-35,40,-30,39,4,36,14);
       outline.AddBezier(36,14,25,14,19,-3,20,-13);
       outline.AddLine(20,-13,6,7);
     }
     outline.CloseFigure();
     using(var b=B(ear))g.FillPath(b,outline);
     using(var pen=P(ink,3.8f))g.DrawPath(pen,outline);
   }
   if(variant==0){
     F(lining,0,1,-4,9,-14,18,-13,30,4,23,0,11,-8,6,0);
     L(20,-6,32,12,"dfd8d2",2);
   }else if(variant==1){
     using(var pen=P(lining,6))g.DrawBezier(pen,4,-2,10,-10,16,-19,27,-28);
     if(!north&&!rear)L(30,-29,32,-31,hi,2);
   }else{
     F(lining,0,0,-3,13,-22,23,-30,29,-26,20,-21,6,-2);
     L(21,-14,29,-21,ink,2.4f);
   }
   End("Rabbielike/Ear/RBEar"+(left?"L":"R")+(rear?"B":"A")+(variant==0?"":variant.ToString())+"_"+direction);
 }
 static void Gear(){
    foreach(bool left in new[]{true,false})for(int v=0;v<3;v++){
       Ear(left,v,"south",false);Ear(left,v,"north",false);
       Ear(left,v,left?"west":"east",false);Ear(left,v,left?"east":"west",true);
    }
    for(int i=0;i<4;i++){Bench(false,i);Bench(true,i);}
    foreach(var d in new[]{"","east","south","north"}){Helmet(true,d);Helmet(false,d);}
    foreach(var k in new[]{"AR","DMR","MG","HG","SG","PDW","CH","AT"}){Gun(k,false);if(k!="PDW"&&k!="CH"&&k!="AT")Gun(k,true);}
 }

 public static void Build(string folder){
   dir=folder;Gear();Plant(false);Plant(true);Items();
   for(int i=1;i<=12;i++)foreach(var d in new[]{"south","north","east"})Face(i,d);
 }
}

