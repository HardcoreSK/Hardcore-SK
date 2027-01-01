using System;
public static partial class Atelier {
    static void Star(int n,float r,float small,int color,float a=0) {
        float[] p=new float[n*4];
        for(int i=0;i<2*n;i++){
            double theta=Math.PI*((double)i/n+a/180);
            p[2*i]=(float)Math.Sin(theta)*(i%2==0?r:small);
            p[2*i+1]=-(float)Math.Cos(theta)*(i%2==0?r:small);
        }
        Poly(color,p);
    }
    static void Cross(int v){
        int l=v==1?11:16;
        if(v==1){Ring(26,0,0,11,4);Ring(194,0,0,11,2);}
        if(v==2){
            for(int i=0;i<4;i++)Place(0,-2,1,1,()=>{
                Oval(28,0,-12,4,4);Oval(194,0,-12,3,3);
            },i*90);
        }
        foreach(var c in new[]{24,199}){
            float w=c==24?7:4.5f;
            Line(c,w,0,-13,0,l);
            Line(c,w,-11,v==1?0:-4,11,v==1?0:-4);
        }
        Line(247,.9f,-1,-13,-1,l);Line(247,.9f,-11,v==1?-1:-5,11,v==1?-1:-5);
        Cab(0,v==1?0:-4,4.5f,145);
    }
    static void Lotus(int v){
        int n=v==0?5:v==1?7:9;
        for(int j=0;j<n;j++){
            int i=(j%2==0?1:-1)*((n-j)/2+(j%2==1?1:0));
            Place(0,9,1,1,()=>{
                Poly(25,0,-24,7,-13,6,-6,0,1,-6,-6,-7,-13);
                Poly(208,0,-21,5,-12,0,-2,-5,-12);
                Poly(122,0,-21,5,-12,0,-2);
                Line(242,.8f,-4,-12,0,-19);
            },i*145f/(n-1));
        }
        Collar(0,8,25,6);
    }
    static void Wheel(int n){
        Ring(24,0,0,12,6);Ring(197,0,0,12,3);Ring(242,0,0,13,.85f);
        for(int i=0;i<n;i++)Place(0,0,1,1,()=>{
            Line(37,3.8f,0,0,0,-16);Line(198,2,0,0,0,-16);
            Oval(35,0,-16,2,2);Oval(206,0,-16,1.3f,1.3f);
        },360f*i/n);
        Oval(39,0,0,5,5);Stud(0,0,3.7f);
    }
    static void Rosette(int v){
        int n=v==1?12:8;
        Star(n,18,11,21);Star(n,15.7f,9,214);Star(n,12,7,82,180f/n);
        for(int i=0;i<n;i++)Place(0,0,1,1,()=>{
            Poly(211,0,-11,2.4f,-6,0,-1,-2.4f,-6);
            Poly(153,0,-11,2.4f,-6,0,-1);
        },360f*i/n);
        Cab(0,0,4.7f,181);
    }
    static void Moon(){
        // Two arcs meet at the tips of a hammered crescent.
        Poly(24,8,-14,-2,-16,-11,-12,-16,-4,-15,6,-9,13,0,16,10,13,15,7,6,9,-2,6,-5,0,-3,-9);
        Poly(202,3,-13,-3,-14,-10,-10,-14,-3,-13,5,-8,11,0,14,9,11,4,10,-3,7,-7,0,-5,-9);
        Line(251,1,-3,-13,-10,-9,-13,-3,-12,4);
        Place(7,-3,1,1,()=>{Star(5,9,4,24);Star(5,6.2f,2.9f,226);},16);
    }
    static void Beast(int v){
        for(int s=-1;s<2;s+=2)Place(0,0,s,1,()=>{
            if(v==0){
                Line(25,4,4,-3,14,-10,13,-17);Line(25,4,9,-6,7,-14);Line(25,4,14,-10,18,-13);
                Line(211,2,4,-3,14,-10,13,-17);Line(206,2,9,-6,7,-14);Line(194,2,14,-10,18,-13);
            }else if(v==1){
                Ring(24,11,-4,6,6);Ring(181,11,-4,6,3.5f);Line(242,1,11,-10,15,-8);
            }else{
                Poly(27,3,-7,14,-17,12,0);
                Poly(197,6,-5,12,-13,10,-2);
            }
            Poly(32,0,-10,11,-5,13,3,8,4,4,14,0,15);
            Poly(s==1?145:190,0,-8,9,-4,11,1,7,2,3,12,0,12);
            Poly(41,2,-1,8,-3,6,1,3,2);
            Oval(242,4.5f,0,.9f,.8f);
        });
        Poly(227,0,-8,2,3,0,10,-2,3);
        Poly(27,-4,9,4,9,0,14);
    }
    static void Trident(){
        for(int i=-1;i<=1;i++){
            int length=i==0?13:8;
            Line(25,5,0,10,i*10,3,i*10,-length);
            Line(215,2.7f,0,10,i*10,3,i*10,-length);
            Spike(10*i,-length+2,0,8,4);
        }
        Collar(0,7,9,10);Cab(0,7,4,178);
    }
    static void Shrine(){
        for(int i=0;i<3;i++){
            float r=15-3*i,y=12-i*8;
            Cut(25,-r+4,y-8,2*r-8,9,1);
            Collar(0,y-6,2*r-11,6);
            Poly(20,-r-2,y-10,-r+6,y-9,0,y-15,r-6,y-9,r+2,y-10,r-2,y-4,-r+2,y-4);
            Line(219,2,-r+1,y-7,0,y-11,r-1,y-7);
        }
        Stud(0,-16,2);
    }
    static void Symbol(string st,int v){
        switch(st){
            case "Christian":Cross(v);break;
            case "Islamic":if(v==0)Moon();else Rosette(v);break;
            case "Hindu":if(v==1)Trident();else Lotus(v);break;
            case "Buddhist":if(v==1)Shrine();else Wheel(8);break;
            case "Animalist":Beast(v);break;
            case "Morbid":
                if(v!=1)for(int s=-1;s<=1;s+=2){
                    Line(19,5,-11,s*11,11,-s*11);Line(181,2.8f,-11,s*11,11,-s*11);
                    foreach(int k in new[]{-1,1}){Oval(24,12*k,-s*k*11,3,3);Oval(213,12*k,-s*k*11,2,2);}
                }
                Place(0,0,1.34f,1.34f,Skull);break;
            case "Totemic":
                Poly(16,-11,-14,0,-10,11,-14,10,7,0,17,-10,7);
                Poly(186,-9,-11,0,-8,9,-11,8,6,0,14,-8,6);
                if(v==1){for(int i=-1;i<=1;i+=2)Place(0,i*6,.68f,.78f,()=>Owl());}
                else {Cab(0,8,6);Place(0,-3,.82f,1,()=>Owl());}
                break;
            case "Spikecore":
                for(int i=0;i<6+2*v;i++)Spike(0,0,360f*i/(6+2*v),17,6);
                Stud(0,0,4);break;
        }
    }
    static void Monument(string st,int v,int size){
        // Stepped pedestals, free-standing finials and architectural niches.
        float w=18+3*size;
        Oval(20,0,20,w+2,7);Oval(107,0,19,w+1,6.6f);Oval(212,0,17,w,6);Oval(133,0,17,w-3,4);
        Collar(0,11,2*w-7,8);
        if(size>0){
            for(int s=-1;s<=1;s+=2)Place(0,0,s,1,()=>{
                Line(54,4,8,12,18,14);Line(211,2,8,12,18,14);Stud(16,16,1.25f);
                if(size==2){Collar(19,-6,7,20);Spike(19,-5,0,10,4);}
            });
        }
        if(v==0){
            Collar(0,-7,10,21);
            if(st=="Christian"||st=="Buddhist")for(int i=-1;i<=1;i+=2)Place(0,0,i,1,()=>{
                for(int j=0;j<4;j++) {
                    Line(24,5,4,3+j*3,14,-4+j*4,22-j*2,-16+j*6);
                    Line(185,3,4,3+j*3,14,-4+j*4,22-j*2,-16+j*6);
                }
            });
        }else if(v==1){
            Cut(21,-17,-14,34,29,4);
            Poly(23,-17,-10,-15,-18,0,-28,15,-18,17,-10);
            Poly(202,-15,12,-15,-12,-13,-17,0,-25,13,-17,15,-12,15,12);
            Poly(79,-12,11,-12,-13,0,-21,12,-13,12,11);
            Collar(0,9,35,6);
            for(int i=-1;i<=1;i+=2){Collar(14*i,-13,5,24);Stud(14*i,-13,2);}
        }else{
            for(int i=0;i<4;i++){
                if(st=="Buddhist"||st=="Hindu"){
                    float b=18-i*3;
                    Poly(25,-b,11-i*6,-b-4,4-i*6,0,-3-i*6,b+4,4-i*6,b,11-i*6);
                    Collar(0,5-i*6,b*2,5);
                }else Collar(0,8-i*6,32-i*5,7);
            }
            if(st=="Morbid"||st=="Totemic"||st=="Animalist"){
                for(int i=-1;i<=1;i+=2)Place(0,0,i,1,()=>{
                    Line(26,6,7,4,16,-4,19,-20);Line(179,3,7,4,16,-4,19,-20);
                    Spike(19,-19,0,9,3);
                });
            }
        }
        float k=v==0?1.13f:v==1?.72f:.88f;
        Place(0,v==0?-6:v==1?-5:-11,k,k,()=>Symbol(st,v));
        if(size==2)Cab(0,17,4,190);
    }
    static readonly string[] art={"Christian","Islamic","Buddhist","Hindu","Animalist","Morbid","Totemic"};
    static void Art(){
        foreach(string st in art){
            for(int j=0;j<3;j++){
                string id=st+"_Sculpture"+new[]{"Small","Large","Grand"}[j];
                Style(id);
                int page=new[]{64,192,256}[j];
                for(int v=0;v<3;v++){
                    Begin(id+"/"+id.Split('_')[1]+st+(char)('A'+v),page,page,j==0?2:1);
                    float k=new[]{1f,1.64f,3.15f}[j];
                    Place(page*.5f,page*.5f-(j==0?0:5),k,k,()=>Monument(st,v,j));
                    End();
                }
            }
            if(st=="Animalist")continue;
            for(int v=0;v<2;v++){
                string id=st+"_Ideogram"+(v==0?"A":"B");
                Style(id);Begin(id,192,192,1);
                Place(96,96,1,1,()=>{
                    int n=st=="Islamic"||st=="Buddhist"?8:st=="Hindu"?12:4;
                    if(v==0){
                        Ring(34,0,0,69,7);Ring(178,0,0,69,4);Ring(232,0,0,67,1);
                        Ring(136,0,0,61,1.6f);
                    }else for(int i=0;i<n;i++)Place(0,0,1,1,()=>{
                        float w=n==4?61:n==8?31:21;
                        Line(27,6,-w,-60,0,-79,w,-60);Line(184,3,-w,-60,0,-79,w,-60);
                    },360f*i/n);
                    for(int i=0;i<n;i++)Place(0,0,1,1,()=>{
                        Cab(0,v==0?-69:-79,9,209);Cab(0,v==0?-82:-91,3,153);
                    },360f*i/n);
                    Place(0,0,3,3,()=>Symbol(st,v));
                });
                End();
            }
        }
    }
}
