using System;
public static partial class Atelier {
    static void Spike(float x,float y,float a,float l=11,float w=5){
        Place(x,y,1,1,()=>{
            Poly(17,-w,1,0,-l,w,1,w-1,4,1-w,4);
            Poly(204,1-w,0,0,2-l,0,2);
            Poly(113,0,2-l,w-1,0,0,2);
            Line(247,.8f,1-w,.2f,0,3-l);
            Line(59,1.3f,1-w,1.6f,w-1,1.6f);
        },a);
    }
    static void Plank(float x,float y,float w,float h,int n){
        float b=w/n;
        for(int i=0;i<n;i++){
            int tone=rng.Next(162,210);
            float a=x+b*i;
            Fade(tone,tone-40,a,y,b,h);
            Line(76,1.7f,a,y,a,y+h);Line(224,.9f,a+1,y,a+1,y+h);
            for(int j=0;j<h/4;j++){
                float l=a+2+(float)rng.NextDouble()*(b-4);
                float y0=y+(float)rng.NextDouble()*h,y1=Math.Min(y+h,y0+rng.Next(5,32));
                Line(tone+rng.Next(-53,9),.67f,l,y0,l+.9f,(y0+y1)/2,l,y1);
            }
            if(h>40 && i%3==0){
                float k=a+.48f*b,t=y+rng.Next(12,(int)h-11);
                Oval(203,k,t+1,2.4f,5);Oval(112,k,t,2.4f,5);Oval(151,k,t,1.6f,3.8f);Oval(83,k,t,.8f,2);
            }
        }
    }
    static void Inlay(float w,float h,string style){
        float a=w*.5f,b=h*.5f;
        void Frame(float pad,int dark,int light,float stroke=1.6f){
            Rim(pad,pad,w-2*pad,h-2*pad,4,dark,light,stroke);
            Rim(pad+1.6f,pad+1.6f,w-2*pad-3.2f,h-2*pad-3.2f,3,light,dark,1);
        }
        if(style=="Rustic"){
            Plank(5,5,w-10,h-10,Math.Max(3,(int)(w/15)));
            Frame(4,225,83);
            foreach(float y in new[]{10,h-17}){
                Rect(42,4,y,w-8,8);Fade(163,77,5,y+1,w-10,5.6f);
                Line(220,1,5,y+1,w-5,y+1);
                for(float x=10;x<w-6;x+=20)Stud(x,y+3.6f,1.75f);
            }
        }else if(style=="Techist"){
            Cut(54,4,4,w-8,h-8,11);Cut(166,6,6,w-12,h-12,9);
            Frame(9,65,215);
            for(int i=0;i<4;i++){
                float l=(i%2==0?w:h)*.5f-12;
                Place(a,b,1,1,()=>{
                    Line(67,2.4f,13,0,l-7,0,l,-7);
                    Line(224,.9f,13,1.4f,l-7,1.4f,l+1,-6);
                    Line(86,1.4f,13,5,l-9,5,l,14);
                    Stud(l-8,0,2);
                },i*90);
            }
            for(int i=0;i<6;i++)Place(a,b,1,1,()=>{
                Poly(31,0,0,-8,-13,8,-13);Poly(i%2==0?163:117,0,0,-6,-11,6,-11);
                Line(228,1,-6,-11,5,-11);
            },i*60);
            Cab(a,b,7,0x88f8fb);
        }else if(style=="Morbid"){
            Frame(6,63,246,2.6f);Frame(11,97,228);
            for(int sign=-1;sign<=1;sign+=2){
                Place(a,b,sign,1,()=>{
                    for(int i=-2;i<=2;i++){
                        float y=i*Math.Min(10,b/4);
                        Line(219,3,5,y+2,a-20,y*.66f+2,a-13,y*1.35f+2);
                        Line(94,2.3f,5,y,a-20,y*.66f,a-13,y*1.35f);
                    }
                });
            }
            Oval(63,a,b,15,17);Ring(222,a,b,15,1.6f,1.12f);
            Place(a,b,1.25f,1.3f,Skull);
        }else if(style=="Spikecore"){
            Frame(5,72,223);
            foreach(float y in new[]{b-10,b+10}){
                Rect(39,1,y-4,w-2,9);Fade(141,53,2,y-3,w-4,6);
                Line(186,.9f,2,y-3,w-2,y-3);
                Spike(3,y,-90);Spike(w-3,y,90);
            }
            for(int i=0;i<8;i++)Spike(a,b,i*45,Math.Min(26,a-5),8);
            Stud(a,b,6);
        }else{
            Frame(7,74,222);
            for(int i=0;i<2;i++){
                Place(a,b,1,1,()=>{
                    int count=(int)((w-20)/12);
                    for(float k=a-6*count+1;k<a+6*count-2;k+=12){
                        Line(74,2.2f,k-a,-b+6,k-a+5,-b+11,k-a+10,-b+6);
                        Line(211,1,k-a,-b+8,k-a+5,-b+13,k-a+10,-b+8);
                    }
                    Line(92,2,-a+10,-b+15,-a+10,b-15);
                    for(float y=-b+20;y<=b-16;y+=14)Cab(-a+10,y,4,184);
                },i*180);
            }
            Cab(a,b,Math.Min(a-9,Math.Min(b-10,30)),154);
            Place(a,b,Math.Min(1.48f,(a-6)/23),1.35f,()=>Owl());
        }
        foreach(float x in new[]{7,w-7})foreach(float y in new[]{7,h-7}){
            if(style=="Spikecore")Spike(x,y,y<b?0:180,15);
            else if(style=="Totemic")Cab(x,y,4.7f,211);
            else if(style=="Techist")Cab(x,y,4.6f,0x8efafa);
            else Stud(x,y,2.4f);
        }
    }
    static void Tables(){
        foreach(string st in styles)
        foreach(var size in new[]{(1,2,"1x2c","2x1"),(2,2,"2x2c","2x2"),(2,3,"2x4c","3x2"),(3,3,"3x3c","3x3"),(1,1,"1x1c","1x1"),(3,1,"1x3c","3x1")}){
            var (shortSide,longSide,name,baseName)=size;
            if((name=="1x1c"||name=="1x3c")&&st!="Totemic")continue;
            var id=st+"_Table"+name;
            Style(id);
            foreach(bool east in new[]{false,true}){
                if(east&&shortSide==longSide)continue;
                string dir=shortSide==longSide?"":east?"_east":"_north";
                int w=64*(east?longSide:shortSide),h=64*(east?shortSide:longSide);
                // HSK shortened the old 2x4 ThingDef to 2x3. Retain the inherited
                // 4x6 graphic canvas and place a 2x3 top at its centre.
                int pw=w+128+(east&&name=="2x4c"?64:0),ph=h+128+(!east&&name=="2x4c"?64:0);
                Begin(id+(name=="1x1c"?"":east?"_east":"_north"),pw,ph,1);
                int ox=(pw-w)/2,oy=(ph-h)/2;
                Use("Furniture/Tables/table"+baseName+dir,ox,oy,w,h);
                Place(ox+2,oy+1,1,1,()=>Inlay(w-4,h-9,st));
                End();
            }
        }
    }
}
