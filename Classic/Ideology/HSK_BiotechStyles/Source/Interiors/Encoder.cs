public static partial class BiotechInteriors
{
    static void Turbine(float x,float y){
        At(x,y,1,1,0,()=>{
            Fill(Round(-35,-29,70,58,8),0x6a6563,0x353639,1.7f);
            Fill(Oval(0,0,29,25),0x171719,0x272525,2);
            for(int j=0;j<7;j++)At(0,0,1,.84f,j*(360f/7),()=>{
                Fill(Poly(-4,-7,-13,-18,-11,-23,-2,-26,3,-23,4,-7),0xa7a39c,0x45494b,1.1f);
                Line(0xd0cdc6,.8f,-11,-18,-9,-22,-3,-24);
            });
            Fill(Oval(0,0,10,9),0xa6a4a0,0x454749,1.7f);
            Fill(Oval(0,0,6,5),0x2a2726,0x494647,1.1f);
            Screw(0,0,2.4f);
            foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1})Screw(s*29,t*23);
        });
    }
    static void Encoder(){
        for(int i=0;i<3;i++){
            int w=i==1?128:192,h=i==1?192:128;
            Begin(w,h);
            At(w/2,h/2,1,1,0,()=>{
                CaseBody(w,h);
                // The encoder's scanning projection has its own North/South/East
                // Mote, centred on the console rather than on the line of fans.
                if(i==1){
                    Turbine(24,-41);Turbine(24,41);
                    Fill(Round(-59,-79,45,158,3),0x827875,0x373738,1.5f);
                    Grill(-51,-71,26,4);Grill(-51,31,26,10);
                }else{
                    int y=i==0?25:-27;
                    Turbine(-38,y);Turbine(38,y);
                    foreach(int s in new[]{-1,1})At(0,0,s,1,0,()=>{
                        Fill(Round(38,-y-24,42,45,4),0x877979,0x434044,1.7f);
                        Grill(46,-y-17,25,6);
                        Line(Rubber,5,45,-y+13,72,-y+13);Line(0xe46548,1.8f,46,-y+13,60,-y+13);
                    });
                }
                float px=i==1?-36:0,py=i==0?-41:i==1?-15:21;
                At(px,py,1,1,i==1?90:0,()=>{
                    Fill(Round(-36,-20,72,i==1?45:48,4),0xbbb5b1,0x817772,2);
                    Fill(Round(-32,-16,64,33,3),0x241719,0x4c2323,1.8f);
                    for(int j=0;j<4;j++)Line(0x653431,1,-29,-10+j*7,29,-10+j*7);
                    for(int j=0;j<7;j++)Line(0x633435,.7f,-24+j*8,-13,-24+j*8,13);
                    Line(0xf17256,1.5f,-28,3,-14,3,-11,-4,-7,7,-4,-8,2,7,6,0,27,0);
                    Line(Ink,4,-27,21,25,21);Line(0xe34f3e,1.6f,-25,21,-18,21);
                    for(int x=0;x<5;x++)Line(Case,1.2f,2+x*5,21,4+x*5,21);
                    Screw(-31,21);Screw(30,21);
                });
            });
            Save(Pn+"SubcoreEncoder_"+Faces[i],null,18);
        }
    }
}
