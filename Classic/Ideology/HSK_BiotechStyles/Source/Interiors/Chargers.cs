public static partial class BiotechInteriors
{
    // The waste bar is a live GenDraw overlay. Its XML preRotationOffset is
    // rotated in XY and mapped to XZ. These are empty sockets, not fill levels.
    static void Slot(float x,float y,float width){
        Fill(Round(x-width/2-2,y-7,width+4,14,2),0x6f6360,0x443637,1.3f);
        Fill(Round(x-width/2,y-5.7f,width,11.4f,1.1f),0x151416,0x272326,1.4f);
    }
    static void Plug(){
        Fill(Round(-21,-12,42,18,3),0x595b4a,0x232723,2);
        for(int i=0;i<5;i++){
            int x=-14+i*7;
            Fill(Round(x-3,-14,6,13,1.3f),0x8c845c,0x433e2f,1.25f);
            Line(0xd0b975,.84f,x-1,-12,x-1,-4);
        }
        Fill(Round(-23,-2,46,9,1),Rubber,Ink,1.5f);
        Line(0x9b8c5c,1.4f,-15,2,15,2);
    }
    static void Cell(float x,float y,bool heavy){
        At(x,y,1,1,0,()=>{
            int len=heavy?88:38;
            Fill(Round(-19,-len/2-4,38,len+8,11),0x181619,0x414045,2.1f);
            Fill(Round(-16,-len/2,32,len,11),0x9f4b39,0x4c2624,1.5f,0,12);
            Line(0xffad6e,2,-6,5-len/2,-6,len/2-6);
            for(int j=9;j<len-5;j+=10){
                int y=-len/2+j;
                Bez(Ink,7.4f,-17,y+2,-12,y-7,12,y-7,17,y+2);
                Bez(0x706d6b,5,-17,y+2,-12,y-7,12,y-7,17,y+2);
                Bez(0xc9c5b9,1.7f,-16,y,-10,y-7,11,y-7,16,y);
            }
            foreach(int s in new[]{-1,1})At(0,s*len/2,1,-s,0,()=>{
                Fill(Poly(-17,5,-10,-6,10,-6,17,5),0x96948f,0x514b49,1.5f);
                Line(Rubber,3.8f,-8,-1,8,-1);Line(0xff7946,1.4f,-7,-1,7,-1);
            });
        });
    }
    static void Charger(bool heavy){
        for(int i=0;i<3;i++){
            int w=heavy?256:192,h=heavy?192:88;
            Begin(i==1?h:w,i==1?w:h);
            At(i==1?h/2:w/2,i==1?w/2:h/2,1,1,90*i,()=>{
                int y=heavy?62:29;
                At(0,heavy?-y-6:-y-3,1,heavy?1:.7f,0,Plug);
                Fill(Round(-94,-y,188,2*y,5),0x906261,0x422f32,2.7f);
                Fill(Round(-89,-y+5,178,2*y-10,2),0x252327,0x514b4c,1.6f);
                Line(0xcd9382,1,-89,-y+2,89,-y+2);
                foreach(int s in new[]{-1,1})At(0,0,s,1,0,()=>{
                    Fill(Poly(78,-y+6,91,-y+6,91,y-7,78,y-7,72,y-16,72,-y+15),0x9d7770,0x4d3538,1.7f);
                    Screw(84,-y+12);Screw(84,y-13);
                    Fill(Round(27,-y+6,43,2*y-13,6),Shade,Rubber,1.6f);
                    Cell(49,0,heavy);
                    for(int t=0;t<(heavy?6:3);t++)Line(0x171719,1.8f,78,-7+t*4,85,-7+t*4);
                });
                Fill(Round(-25,-y+5,50,2*y-10,3),0x8c8182,0x575258,1.6f);
                if(heavy){
                    Fill(Round(-19,-15,38,31,5),0x242126,0x453633,1.6f);
                    Fill(Oval(0,0,13,12),0x96786e,0x503931,1.5f);
                    Fill(Poly(0,-9,6,-9,0,-1,6,-1,-5,9,-2,2,-7,2),0xffcf81,0xd66d37,.9f);
                    if(i==1)Grill(-13,-47,26,6);
                    else Grill(-13,24,26,7);
                    Slot(i==1?-2:0,i==0?-41:i==1?43:-25,34);
                }else{
                    Grill(-13,i==1?6:12,26,2);
                    Slot(i==1?-7:0,i==0?-2:i==1?0:2,i==1?36:41);
                }
            });
            Save(Pn+(heavy?"Standard":"Basic")+"Recharger_"+Faces[i],null,18);
        }
    }
}
