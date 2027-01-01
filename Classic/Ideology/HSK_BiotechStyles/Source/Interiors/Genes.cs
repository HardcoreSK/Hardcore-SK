public static partial class BiotechInteriors
{
    const int Case=0xd4d3cd, Shade=0x75797c, Rubber=0x272d31, Aqua=0x63d9d8, Glow=0xc4f4ed;
    static readonly string[] Faces={"south","east","north"};
    static void Grill(float x,float y,float width,int n,int shade=0x282e31){
        for(int i=0;i<n;i++){
            float v=y+4*i;
            Line(0xc0c0b9,1.3f,x,v+1,x+width,v+1);
            Line(shade,1.8f,x,v,x+width,v);
        }
    }
    static void Handle(float x,float y,float scale=1){
        At(x,y,scale,scale,0,()=>{
            Line(Ink,7,-16,4,-13,-3,13,-3,16,4);
            Line(0x356064,4.6f,-16,4,-13,-3,13,-3,16,4);
            Line(0x7dc7c8,1.8f,-16,1,-13,-4,13,-4,15,0);
        });
    }
    static void CaseBody(int w,int h){
        float x=w*.5f-2,y=h*.5f-2;
        Fill(Poly(-x,-y+10,-x+10,-y,x-10,-y,x,-y+10,x,y-10,x-10,y,-x+10,y,-x,y-10),0x6a6f72,0x35373a,2.4f);
        Fill(Poly(-x,-y+10,-x+10,-y,x-10,-y,x,-y+10,x,y-18,x-10,y-8,-x+10,y-8,-x,y-18),Case,Shade,2.2f);
        Line(0xece9df,1.3f,-x+2,y-19,-x+2,-y+11,-x+11,-y+2,x-12,-y+2);
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}) Screw((x-10)*i,j*(y-14)-4,1.8f);
    }
    static void Helix(float x,float y,float s){
        At(x,y,s,s,0,()=>{
            for(int i=-12;i<=12;i+=3){
                float a=(float)System.Math.Cos(i*.23)*5;
                Line(0x388283,1,i,-a,i,a);
            }
            foreach(int k in new[]{-1,1})Bez(k<0?Glow:Aqua,1.4f,-14,5*k,-5,5*k,-6,-5*k,0,-5*k,6,-5*k,5,5*k,14,5*k);
        });
    }
    static void ConsolePanel(float x,float y){
        At(x,y,1,1,0,()=>{
            Fill(Round(-27,-17,54,34,4),0x7e8183,0x33373b,2);
            Fill(Round(-22,-14,44,19,2),0x0d2937,0x195066,1.8f);
            Helix(1,-5,1.1f);
            Line(Aqua,.7f,-19,-10,-15,-10);Line(Glow,.7f,15,1,19,1);
            Fill(Round(-22,7,44,7,1),Rubber,Ink,1.3f);
            for(int j=0;j<2;j++)for(int i=0;i<9;i++)
                Line(j==0?Case:Shade,1.55f,-19+i*4.4f,9+j*2.7f,-17+i*4.4f,9+j*2.7f);
            Screw(-24,-10,1.1f);Screw(24,-10,1.1f);
        });
    }
    static void Cultivator(){
        foreach(int i in new[]{0,1,2}){
            int w=i==1?128:192,h=i==1?192:128;
            Begin(w,h);
            At(w/2,h/2,1,1,-90*i,()=>{
                CaseBody(192,128);
                Fill(Round(-81,-44,162,82,6),0x252731,0x55595a,2);
                foreach(int s in new[]{-1,1})At(0,0,s,1,0,()=>{
                    foreach(int ty in new[]{-1,1}){
                        At(49,ty*46,1,-ty,0,()=>Handle(0,0));
                        Line(Rubber,1.1f,74,ty*48,70,ty*43,70,ty*34);
                    }
                    Line(Ink,7,66,-28,52,-28,40,-16);
                    Line(0x448083,4,66,-28,52,-28,40,-16);
                    Line(Aqua,1,66,-29,52,-29,40,-17);
                    Fill(Round(48,-18,25,48,3),0xbbc0be,0x57595b,1.6f);
                    Grill(53,-12,15,7);
                    Line(Rubber,4,53,21,68,21);Line(Aqua,1.7f,53,21,65,21);
                    Screw(86,-23);Screw(86,24);
                    for(int j=0;j<3;j++){
                        Fill(Round(31,-26+j*18,16,13,1.8f),0x5d6b6b,0x373f41,1.6f);
                        Line(0x8caba8,1,41,-24+j*18,45,-24+j*18);
                    }
                });
                Fill(Oval(0,0,51,43),0x686f6f,Rubber,2.3f);
                Fill(Oval(0,-2,44,38),0x1e363e,0x55939a,1.8f);
                Ring(0x92dbd8,1.6f,0,-2,40,34);
                Fill(Oval(0,-9,34,29),0x6c7878,0x16282d,2);
                // Hexagonal ceramic cover with an inset double helix.
                Fill(Poly(-29,-26,-17,-38,17,-38,29,-26,29,6,17,17,-17,17,-29,6),0xefeee5,0x8a9395,1.9f);
                Line(0xfaf8ef,1.2f,-27,-14,-27,-25,-16,-36,12,-36);
                Fill(Round(-22,-22,44,23,6),0x132730,0x2d4d56,1.8f);
                Helix(0,-10,1.24f);
                Line(0x484f51,1.6f,-11,10,11,10);
                foreach(int x in new[]{-17,17})Screw(x,8);
                ConsolePanel(0,44);
            });
            Save(M+"GeneAssembler/GeneAssembler_"+Faces[i],null,18);
        }
    }
    static void Bank(){
        for(int i=0;i<3;i++){
            int w=i==1?78:128,h=i==1?128:78;
            Begin(w,h);
            At(w/2,h/2,1,1,-90*i,()=>{
                CaseBody(128,74);
                Fill(Round(-51,-25,102,46,3),0x404547,0x161b1f,1.8f);
                foreach(int j in new[]{-1,1}){
                    At(0,j*26,1,-j,0,()=>Handle(0,0,1.2f));
                    Fill(Round(51*j-4,-19,8,35,2),Rubber,Shade,1.6f);
                    Line(Glow,1.2f,51*j,-13,51*j,-2);
                }
                // Independent recessed sterile drawers with translucent specimen windows.
                for(int r=0;r<2;r++)for(int c=0;c<4;c++){
                    int x=-44+c*22,y=-20+r*19;
                    Fill(Round(x,y,21,18,2),0xe2e1d9,0x787e81,1.5f);
                    Fill(Round(x+3,y+3,15,7,1.3f),0x16292e,0x38656b,1.2f);
                    Line(c==3?0x63aba2:Glow,1.5f,x+5,y+6,x+11,y+6);
                    Line(Rubber,2,x+6,y+14,x+15,y+14);
                }
            });
            Save(M+"Genebank/Genebank_"+Faces[i]);
        }
    }
    static void Processor(){
        Begin(128,128);
        At(64,64,1,1,0,()=>{
            CaseBody(128,128);
            foreach(int s in new[]{-1,1}) At(0,0,s,1,0,()=>{
                Grill(26,-51,12,4);Grill(26,32,12,4);
                Line(Rubber,6,58,-16,50,-16,40,-8,40,9,49,16,58,16);
                Line(0x477579,3,58,-16,50,-16,40,-8,40,9,49,16,58,16);
                Fill(Round(42,-11,19,22,2),0x536060,0x253538,1.7f);
                Line(Aqua,2.7f,55,-6,55,6);
                Line(Rubber,1.4f,46,22,46,40,42,45);
            });
            Fill(Oval(0,0,45,44),0x424e50,0x192325,2);
            Fill(Oval(0,-4,39,39),0x3e494a,0x647777,2);
            Ring(0x38aac1,4,0,-4,34,34);Ring(Glow,1,0,-4,35,35);
            for(int i=0;i<8;i++)At(0,-4,1,1,i*45,()=>{
                Fill(Poly(-8,-43,8,-43,6,-26,-6,-26),Case,Shade,1.6f);
                Screw(0,-38,1.7f);
            });
            Fill(Oval(0,-4,24,24),0xf1ede3,0x818b8d,2);
            Fill(Oval(0,-4,17,17),0x102e35,0x375355,2);
            At(0,-4,1,1,-45,()=>Helix(0,0,.96f));
            Grill(-14,45,28,2);
        });
        Save(M+"GeneProcessor");
    }
}
