using System;
public static partial class Atelier {
    static void Altar(string st,string name,int w,int h,string dir){
        string id=st+"_Altar"+name;
        if(dir!="_east")Style(id);
        Begin(id+dir,w,h);
        bool bone=st=="Morbid";
        float x=w*.5f,y=h*.5f;
        int r=bone?6:14;
        Cut(15,2,2,w-4,h-4,r);
        Cut(91,4,5,w-8,h-9,r);
        Rim(5,7,w-10,h-13,r-1,199,50,2);
        Cut(37,3,3,w-6,h-12,r);
        Cut(195,5,4,w-10,h-16,r);
        Rim(6,5,w-12,h-18,r,246,111,2.4f);
        Cut(102,10,9,w-20,h-26,r-1);
        Cut(174,12,11,w-24,h-30,r-2);
        if(bone){
            for(int j=0;j<w/11;j++){
                float a=rng.Next(12,w-12),b=rng.Next(14,h-21);
                Line(145,.8f,a-4,b-4,a,b,a+5,b+1);
            }
        }else{
            for(int j=15;j<w-15;j+=6)
                Line(145,.85f,j,19,j+2,y,j,h-24);
        }
        float k=Math.Min(w,h)/64f;
        for(int s=-1;s<=1;s+=2){
            for(int j=0;j<2;j++)Place(x,y-3,1,1,()=>{
                float wide=(j==0?w:h)*.5f,deep=(j==0?h:w)*.5f;
                for(float a=22;a<wide*2-15;a+=13){
                    if(bone) {
                        Line(66,2,a-wide,11-deep,a-wide+5,16-deep,a-wide+10,11-deep);
                        Line(224,1,a-wide,10-deep,a-wide+5,15-deep,a-wide+10,10-deep);
                    }else Cab(a-wide,13-deep,4,197);
                }
            },(s==1?0:180)+j*90);
            if(w>64||h>64){
                float a=w>=h?x+s*(x-26):x,b=h>w?y+s*(y-25):y-4;
                Oval(28,a,b,11,11);Ring(203,a,b,9,2);
                if(bone)Place(a,b,.72f,.72f,Skull);else Cab(a,b,8);
            }
        }
        Oval(47,x,y-4,17*k,17*k);Ring(231,x,y-4,16*k,1.8f);
        Place(x,y-4,.78f*k,.78f*k,()=>Symbol(st,bone?1:0));
        foreach(float a in new[]{11,w-11})foreach(float b in new[]{11,h-15}){
            Oval(38,a,b,6,6);Oval(194,a,b-1,4,4);Stud(a,b-1);
        }
        End();
    }
    static void Altars(){
        foreach(string st in new[]{"Morbid","Totemic"}){
            Altar(st,"Grand",192,192,"");
            foreach(bool e in new[]{false,true}){
                string d=e?"_east":"_south";
                Altar(st,"Small",64,64,d);
                Altar(st,"Medium",e?64:192,e?192:64,d);
                Altar(st,"Large",e?128:192,e?192:128,d);
            }
        }
    }
    static void Rug(int v){
        int light=0xe0c597;
        int ink=new[]{0x633f31,0x354b49,0x553237}[v];
        int fill=new[]{0xa35b3d,0x647972,0x8b4748}[v];
        for(int i=-88;i<=88;i+=3)Line(light,1.65f,i,-94,i,94);
        Rect(ink,-91,-88,182,176);
        Rect(light,-88,-84,176,168);Rect(ink,-84,-80,168,160);Rect(fill,-70,-66,140,132);
        for(int i=-72;i<=72;i+=12){
            foreach(int j in new[]{-1,1}){
                Cab(j*77,i,4,light);Cab(i,j*73,4,light);
            }
        }
        for(int i=0;i<4;i++)Place(0,0,1,1,()=>{
            for(int j=0;j<5;j++)Line(j%2==0?light:ink,2.4f,11,-61+5*j,61-5*j,-61+5*j,61-5*j,-11);
        },i*90);
        Star(4+v*2,60,31,ink);Star(4+v*2,52,26,light);Star(4+v*2,38,19,ink);Star(4+v*2,26,14,fill);
        Cab(0,0,10,light);
        for(int y=-86;y<=86;y+=2) {
            using var thread=new System.Drawing.Pen(System.Drawing.Color.FromArgb(50,30,18,14),.7f);
            g.DrawLine(thread,-90,y,90,y);
        }
    }
    static void Inset(string style,int v,bool broad){
        if(style=="Rustic"){Rug(v);return;}
        if(style=="Spikecore"){
            int n=6+v*2;
            Star(n,95,52,30);Star(n,89,48,171);
            for(int i=0;i<n;i++)Place(0,0,1,1,()=>{
                Poly(237,0,-89,-13,-47,0,-39);Poly(95,0,-89,13,-47,0,-39);Stud(0,-50,3);
            },360f*i/n);
        }else{
            Cut(46,-94,-94,188,188,6);
            Cut(183,-92,-92,184,184,6);
            Rim(-91,-91,182,182,6,230,81,3);
            if(style!="Morbid")Plank(-84,-84,168,168,broad?12:9);
            Rim(-84,-84,168,168,4,80,209,2);
            Rim(-65,-65,130,130,8,66,231,3);
            for(int i=0;i<4;i++)Place(0,0,1,1,()=>{
                Stud(-76,-76,4);
                for(int s=-2;s<=2;s++){
                    if(style=="Morbid")Place(s*27,-75,.79f,.79f,Skull);
                    if(style=="Totemic")Cab(s*27,-75,9,213);
                    if(style=="Animalist"){
                        Oval(73,s*27,-73,5,4);
                        for(int t=-1;t<=1;t++)Oval(75,s*27+t*4,-79+Math.Abs(t),1.6f,2);
                    }
                }
            },90*i);
        }
        if(style=="Morbid"&&v==2)for(int j=0;j<8;j++)Spike(0,0,j*45,63,18);
        bool round=v!=1;
        if(round){Oval(64,0,0,46,46);Ring(222,0,0,45,2);Ring(135,0,0,40,1.7f);}
        else{Cab(0,0,62,151);Cab(0,0,52,88);}
        Place(0,0,2.1f,2.1f,()=>Symbol(style,v));
    }
    static void Slabs(){
        foreach(string st in new[]{"Morbid","Totemic","Animalist","Spikecore","Rustic"})
        foreach(bool large in new[]{false,true}){
            string stem=st=="Rustic"?"RusticRug":st=="Spikecore"?"SpikecoreFloorStar":st+"Slab";
            string id=stem+(large?"_Broad":"_Medium");
            Style(id,false,false,true);
            int size=large?256:192;
            int n=st=="Totemic"||st=="Morbid"&&large?2:3;
            for(int i=0;i<n;i++){
                string suffix=st=="Morbid"&&!large?(i==0?"":i==1?"A":"B"):((char)('A'+i)).ToString();
                string group=(st=="Spikecore"?"SpikecoreStar":st=="Rustic"?"RusticRug":"Slab"+st)+(large?"Broad":"Medium");
                Begin(id+"/"+group+suffix,size,size,1);
                Place(size/2,size/2,size/192f,size/192f,()=>Inset(st,i,large));
                End();
            }
        }
    }
}
