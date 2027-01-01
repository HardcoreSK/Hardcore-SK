public static partial class BiotechInteriors
{
    static void Screw(float x,float y,float r=1.5f){
        Fill(Oval(x,y,r,r),0xe8e5d9,0x434044,.7f,0,50);
        Line(0x28272a,.55f,x-r*.48f,y+r*.42f,x+r*.48f,y-r*.42f);
    }
    static void Toys(){
        const string pre=K+"BabyDecoration/BabyDecoration";
        // Rocking horse made of a carved block, dowels and curved runners.
        Begin(64,64);
        Bez(Ink,7,9,47,19,57,45,57,55,47);
        Bez(147,3,9,47,19,57,45,57,55,47);
        Bez(226,.95f,9,46,19,56,45,56,55,46);
        Fill(Poly(13,27,6,24,3,28,5,39,9,33,16,34),149,54,1.9f);
        foreach(int s in new[]{-1,1}) At(31,0,s,1,0,()=>{
            Fill(Poly(13,31,18,48,13,51,5,34),219,98,1.7f);
            Fill(Poly(11,46,17,44,19,48,12,51),103,47,1.3f);
        });
        Fill(Round(11,25,34,14,7),241,111,2.1f);
        Fill(Poly(36,28,33,20,39,22,36,14,41,16,41,10,49,15,43,33),167,41,2);
        Fill(Poly(37,34,39,21,45,15,45,8,50,13,55,16,60,25,56,30,47,26,44,35),231,143,1.9f);
        Line(228,1.3f,40,25,42,20,46,17);
        Line(74,1.5f,56,20,50,27,42,24);
        Fill(Oval(49,18,1.55f,1.7f),Ink);Fill(Oval(56,25,.9f,.9f),Ink);
        Fill(Round(21,24,15,9,3),139,47,1.4f);
        Line(204,1,24,27,33,27);Screw(29,31,1.1f);
        Save(pre+"A");
        // Chunky push bus, slatted back and four rubber tyres.
        Begin(64,64);
        Fill(Round(6,22,52,22,5),202,71,2.4f);
        Fill(Poly(7,27,9,14,14,12,46,12,55,18,58,31,49,35,7,35),239,143,2.1f);
        Fill(Poly(46,15,54,20,56,28,49,28),126,43,1.4f);
        for(int i=0;i<3;i++){
            int x=11+i*12;
            Fill(Round(x,18,9,10,2),51,124,1.35f);
            Line(182,.86f,x+2,24,x+6,20);
        }
        Line(248,1.2f,14,14,44,14);Line(202,1.1f,24,38,33,38);Line(55,1,13,31,43,31);
        Fill(Round(52,34,6,5,1.5f),245,164,1.5f);
        foreach(int x in new[]{16,44}){
            Fill(Oval(x,43,8,8),73,30,2); Fill(Oval(x,43,4.6f,4.6f),209,101,1.3f); Screw(x,43,1.8f);
        }
        Save(pre+"B");
        // A little eight-note piano.
        Begin(64,64);
        Fill(Round(4,17,56,32,5),155,55,2.5f);
        Fill(Round(4,14,56,29,5),239,109,2.1f);
        Fill(Round(7,25,50,18,2),44,26,1.3f);
        for(int i=0;i<8;i++)Fill(Round(8+6*i,26,6,15,1),243,167,.84f);
        foreach(int x in new[]{14,20,32,38,44})Fill(Round(x-1.6f,26,3.2f,9,1),81,17,1);
        for(int j=0;j<4;j++)Line(68,1,25,17+j*1.6f,39,17+j*1.6f);
        foreach(int x in new[]{12,51}){
            Fill(Oval(x,20,3.5f,3.5f),203,81,1);
            Line(46,1,x,20,x+1.5f,18);
        }
        Save(pre+"C");
        // Stacking rings with alternating light and smoked finishes.
        Begin(64,64);
        for(int i=0;i<5;i++){
            int r=23-3*i,y=42-6*i;
            int a=i%2==0?230:165,b=i%2==0?91:48;
            Fill(Oval(32,y,r,r*.7f),a,b,2);
            Fill(Oval(32,y-4,r,r*.64f),a,b,1.4f,0,61);
            Bez(a,1,32-r*.7f,y,32-r*.55f,y+4,32+r*.5f,y+4,32+r*.7f,y);
        }
        Fill(Oval(32,14,7,5),120,42,1.4f);
        Fill(Oval(32,11,5,5),239,119,1.7f);
        Fill(Oval(30,9,1.45f,1),251);
        Save(pre+"D");
        // An old rotary phone.
        Begin(64,64);
        Fill(Round(9,24,46,29,4),142,51,2.2f);
        Fill(Poly(10,44,14,19,50,19,54,44,50,48,14,48),235,145,2);
        Fill(Oval(32,33,13,11.5f),66,113,1.8f);
        Fill(Oval(32,33,6,5.5f),226,143,1.2f);
        for(int i=0;i<9;i++)At(32,33,1,.87f,i*35+5,()=>Fill(Oval(0,9.3f,1.95f,2),214,131,1));
        foreach(int x in new[]{12,52}) Fill(Round(x-6,13,12,14,4),91,39,2.2f);
        Fill(Round(6,10,52,10,4),156,59,2);
        Line(196,1.2f,10,13,53,13);Line(43,1.4f,18,13,18,19);Line(43,1.4f,46,13,46,19);
        Save(pre+"E");
    }
    static void ToyBox(){
        Begin(64,64,true);
        Fill(Round(4,5,56,55,3),167,73,2.3f,255);
        Fill(Round(4,3,56,46,3),243,136,2,255);
        Fill(Round(9,8,46,36,2),0x241e1b,0x62402d,1.8f);
        // Stuff only tints the walls. The bear, ball and blocks keep their pigments.
        At(38,21,1,1,15,()=>{
            foreach(int x in new[]{-7,7})Fill(Oval(x,-7,4,4),0xe0b17c,0x784321,1.4f);
            Fill(Oval(0,0,10,10),0xf0cd88,0x99512e,1.5f);
            Fill(Oval(0,4,5,4),0xffedb1,0xcea065,1);
            foreach(int x in new[]{-4,4}) Fill(Oval(x,-1,1.45f,1.7f),Ink);
            Fill(Oval(0,2,1.8f,1.2f),Ink);
        });
        At(19,17,1,1,-17,()=>{
            Fill(Round(-6,-6,12,12,1),0xffdc64,0xcf7439,1.4f);
            Fill(Poly(0,-4,4,3,-4,3),0x973b28);
        });
        Fill(Oval(20,33,10.6f,10.6f),0x65cfce,0x136475,1.6f);
        Bez(0xe9cb85,4,23,24,14,29,16,37,12,38);
        Fill(Oval(23,29,1.8f,1.4f),0xd3ffff);
        foreach(int i in new[]{1,0}) At(36+i*11,36,1,1,13-25*i,()=>{
            Fill(Round(-6,-6,12,12,1),i==0?0xeb9470:0xa7bef6,i==0?0xb33e29:0x436195,1.3f);
            Ring(0xffdf9a,1.4f,0,0,3,3);
        });
        Fill(Round(4,43,56,13,2),210,116,1.6f,255);
        Line(249,1.1f,7,45,57,45);
        foreach(int x in new[]{11,53}){
            Fill(Round(x-3,42,6,15,1),0xac9375,0x56493a,1.24f);Screw(x,48);
        }
        Fill(Round(24,46,16,6,2),49,105,1.4f); Line(222,.95f,26,52,38,52);
        Save(K+"ToyBox","_m");
    }
}
