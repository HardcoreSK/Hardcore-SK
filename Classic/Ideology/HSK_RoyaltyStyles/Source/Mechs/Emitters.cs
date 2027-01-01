public static partial class ImperialCluster
{
    // Raised dish, repeater and projecting antenna.
    static void Beacon(){
        Begin();
        Disc(32,34,29.5f,27.5f,0x6a6b60,0x282b2d,2.4f);
        Disc(32,30,29,26.5f,0xd7d8c6,0x666356,1.8f);
        Arc(32,30,27,25,175,132,0xf5ebca,1.1f);
        Disc(32,30,23,20,0x25272b,0x141619,1.6f);
        Disc(32,30,19,17,0x2d3331,0x737257,1.4f);
        for(int i=0;i<6;i++){
            int k=60*i;
            Arc(32,30,21,18,k+4,52,0xab9b51,1.4f);
            Arc(32,30,15,13,k+6,48,0xb7ad43,3.8f);
            Arc(32,30,15,13,k+7,46,0xffed85,1.7f);
            At(32,30,1,1,k,()=>{
                L(Ink,1.65f,-1,-25,-1,-21);L(0xc9c7bc,1,0,-24,0,-21);
            });
        }
        foreach(int s in new[]{-1,1}) At(32,0,s,1,0,()=>{
            Panel(0x9a9d94,0x2e3332,1.6f,19,25,25,21,29,26,29,34,24,39,19,36);
            Bolt(24,30,1.65f);
            L(0x242529,1.8f,9,52,16,48);L(0xdad7bd,.86f,9,51,15,47);
        });
        Disc(32,30,9,8,0x171b1c,0x57534d,1.2f);
        Disc(32,30,6,5.5f,0xd7c982,0x8c803b,.85f);
        Panel(0x999881,0x272829,1.7f,29,13,35,13,36,29,34,32,30,32,28,29);
        L(0xffe991,1.3f,30,17,30,27);
        Disc(32,14,5.4f,4.8f,0x918b70,Ink,1.35f);
        Disc(32,13,3.8f,3.2f,0xfffcca,0xdbc932,.88f);
        Disc(31,12,1,1,0xffffff,0xffffbf);
        Save("MechDropBeacon");
    }
    static void Clock(){
        Begin();
        // An armoured escapement with an open, segmented dial.
        Panel(0x63635d,0x27282b,2.2f,5,13,14,5,50,5,59,13,59,51,50,60,14,60,5,51);
        Panel(Light,Rim,1.6f,5,12,14,3,50,3,59,12,59,47,50,56,14,56,5,47);
        L(0xf7f1df,1.1f,7,17,7,13,15,5,47,5);
        for(int i=0;i<4;i++) At(32,30,1,1,90*i,()=>{
            L(Ink,2.5f,-7,-25,7,-25);
            L(0x757862,1,-5,-25,5,-25);
            Bolt(19,19);
        });
        Disc(32,30,24,24,0x767a70,0xbebca5,1.6f);
        Disc(32,30,21,21,0x1c2021,0x292c23,1.4f);
        for(int i=0;i<12;i++){
            int k=-90+i*30;
            Arc(32,30,17,17,k+4,22,i<8?0x517321:0x505045,4.6f);
            Arc(32,30,17,17,k+5,20,i<8?0xc1f961:0x787561,2.5f);
        }
        Disc(32,30,12,12,0x40473c,0x141718,1.3f);
        L(Ink,4.4f,32,21,32,30,39,35);
        L(0xd9ff9d,2,32,21,32,30,39,35);
        Disc(32,30,4.2f,4.2f,0xdaffa3,0x619c22,1.1f);
        Disc(31,29,1,1,0xffffff,0xdaffa3);
        L(Ink,1.4f,22,57,42,57);
        Save("ActivatorCountdown");
    }
    static void Scanner(){
        Begin();
        // Three directional receiver jaws around the ruby optical sensor.
        Panel(0x6b6b63,0x26282a,2.4f,3,37,9,21,21,10,43,10,55,21,61,37,57,48,42,58,22,58,7,48);
        Disc(32,32,23,21,0x77776c,0x2c2d2e,1.6f);
        Disc(32,32,19,17,0x17171a,0x3c2426,1.4f);
        for(int i=0;i<3;i++) At(32,32,1,1,120*i,()=>{
            Panel(0xafb3aa,0x4b4c49,1.7f, -13,-20,-9,-28,9,-28,13,-20,7,-12,-7,-12);
            L(0xece8d7,1,-11,-20,-8,-26,8,-26);
            L(0x232527,4.4f,-7,-20,7,-20);
            L(0xf6361a,2.1f,-6,-20,6,-20);
            L(0xffc28e,.65f,-5,-21,2,-21);
            Bolt(-7,-24,1); Bolt(7,-24,1);
            Arc(0,0,19,19,74,32,0x93968d,3);
            Arc(0,0,16,16,78,24,0xff5924,1.6f);
        });
        Disc(32,32,13.3f,12.4f,0xb2b3aa,0x26272b,1.75f);
        Disc(32,32,10.6f,10,0x2b1615,0xa12917,1.4f);
        Disc(32,32,8,7.5f,0x7d100e,0xff7339,.9f);
        Disc(32,32,5.3f,5.3f,0x520909,0xff1a09,.8f);
        Disc(32,32,2.6f,2.6f,0xffbf79,0xff7c51);
        Disc(29,28,1.7f,1.5f,0xfff4dd,0xff9776);
        Arc(32,32,7,6,34,72,0xffb05a,1.15f);
        Save("ActivatorProximity");
    }
}
