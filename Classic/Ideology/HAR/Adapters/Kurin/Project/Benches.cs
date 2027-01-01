using System;
using System.Drawing;
using System.Drawing.Drawing2D;
public static partial class KurinWorkshop {
 static void Emblem(int faction){
  Start(128);
  const string ink="151A1B",ivory="FFFEF6";
  if(faction==1){
   Line(ink,23,48,171,203,60); Line(ivory,13,48,171,203,60);
   Line(ink,23,208,171,53,60); Line(ivory,13,208,171,53,60);
  }else if(faction==2){
   using var rim=new Pen(C(ink),26);g.DrawArc(rim,24,21,208,208,12,156);
   using var light=new Pen(C(ivory),13);g.DrawArc(light,24,21,208,208,12,156);
  }
  Poly(ivory,"D6DDDC",9,44,29,106,65,150,65,212,29,197,105,215,128,128,210,41,128,59,105);
  foreach(bool left in new[]{true,false}){
   var s=g.Save();
   if(!left){g.TranslateTransform(256,0);g.ScaleTransform(-1,1);}
   Poly(ink,ink,0,62,54,94,77,73,93);
   Poly(ink,ink,0,53,125,108,136,127,178,94,151);
   g.Restore(s);
  }
  Poly(ink,ink,1,113,179,143,179,128,197);
  if(faction==1){Poly(ink,ink,0,128,78,143,95,128,126,113,95);}
  if(faction==0){Line(ink,8,105,91,151,91);Line(ink,8,128,76,128,110);}
  End(new[]{"Colony","Foxes","Republic"}[faction]);
 }
 static void Bench(bool motor,int rotation){
  Start(512);
  g.TranslateTransform(128,128);
  g.RotateTransform(rotation*90);
  g.TranslateTransform(-128,-128);
  if(motor){g.TranslateTransform(-64,-64);g.ScaleTransform(1.5f,1.5f);}
  int l=motor?47:6,r=256-l;
  string frame=motor?"6F8587":"865B3C",dark=motor?"334043":"493527";
  // Iron apron and side brackets
  Box(l+4,134,r-l-8,34,frame,dark,2);
  foreach(var x in new[]{l+2,r-12})Box(x,115,10,57,frame,dark,1.8f);
  Box(l,82,r-l,69,motor?"ABC0C0":"BC8C60",motor?"6D8086":"8A5E40",2.5f);
  Box(l,148,r-l,7,frame,dark);
  var rand=new Random(412);
  for(int j=0;j<4;j++){
   int y=84+j*16;
   Line(dark,.8f,l+1,y,r-1,y);
   Line(motor?"CBD2CC":"D7A477",.6f,l+2,y+2,r-2,y+2);
   if(!motor)for(int i=0;i<30;i++){
    int x=rand.Next(l+3,r-21),t=rand.Next(y+3,y+15);
    Line(i%3==0?"946242":"B37D54",.48f,x,t,x+rand.Next(5,20),t-.3f);
   }
  }
  foreach(int x in new[]{l+4,r-4})foreach(int y in new[]{87,144})Dot(x-1,y-1,2.1f,2.1f,"313338");
  // Indigo cut cloth with a rust-red selvedge and an embroidered fox
  Poly("557980","314250",1.3f,81,94,145,92,155,146,153,158,124,165,89,158,85,148);
  Line("141920",1,87,148,153,148);
  Line("AE6748",3.5f,87,143,116,146,151,142);
  Line("E2BC83",.7f,87,140,116,143,151,139);
  Poly("DDA66A","9F4F39",1,107,124,116,128,123,128,132,124,128,133,120,139,112,134);
  // Cut pattern and shears
  g.TranslateTransform(l+8,104);
  g.RotateTransform(-9);
  Poly("E2D6AE","AD946E",1.4f,0,0,12,0,17,5,23,5,29,0,33,1,31,34,1,34,0,22,6,16);
  Line("76634E",.8f,6,31,28,31,29,9);
  Line("232322",3,6,3,14,16,30,26);
  Line("232322",3,3,10,14,16,32,18);
  Line("E3E6E0",1.2f,14,16,29,25);Line("CDD3D0",1.2f,14,16,31,18);
  foreach(var i in new[]{0,1}){Dot(1-i*3,8*i,8,8,"363230");Dot(3-i*3,2+8*i,4,4,"AF6B41");}
  g.RotateTransform(9);
  g.TranslateTransform(-l-8,-104);
  // Sewing machine, bobbin wheel, foot and needle
  Box(91,98,57,25,"657171","272C2C",1.9f);
  Box(116,109,26,10,"BCC1B7","656B65");
  Box(132,105,2,10,"303339","858382",.7f);
  Box(127,114,10,2,"D7D1BF","79756A",.7f);
  Box(94,89,19,28,"4E5551","202421",1.8f);
  Box(88,86,8,23,"75797A","232527",1.8f);
  Line("B3B09B",1,90,90,90,104);
  Box(98,83,43,23,motor?"5F8788":"4A4D49",motor?"2C4E53":"212628",2);
  Line("AFAE9F",1.4f,100,86,139,86);
  Line("D39952",1.3f,100,101,138,101);
  foreach(int x in new[]{104,113}){Dot(x,77,7,13,"151717");Dot(x+1,78,5,11,x==104?"D99169":"E6DDBA");}
  if(motor){Dot(132,90,5,5,"B3EAC8");Box(158,90,41,43,"87969A","425A62",2);Box(162,94,33,25,"435157","7B8B8C");
   for(int i=0;i<6;i++) Line("26343A",1.25f,167,98+i*3,191,98+i*3);
   Dot(187,124,5,5,"87C798");
  }else{
   Box(166,88,68,31,"926443","51352A",2);
   for(int i=0;i<6;i++){
    Box(169+i*10,93,9,20,"B3A58F","64533E",1);
    Box(170+i*10,96,7,14,new[]{"F8D297","D5915B","B75A43","F0D8B1","94AF9E","5D8899"}[i],"4B4D48",.6f);
   }
   Poly("CED3BF","576A70",1.2f,173,123,229,129,230,143,174,139);
   Line("DDD2B7",1,178,132,218,136);
  }
  Box(85,154,65,15,frame,dark);
  Box(108,158,21,7,"99A29B","323434",1);
  End((motor?"Electric_":"Manual_")+new[]{"south","west","north","east"}[rotation]);
 }
}
