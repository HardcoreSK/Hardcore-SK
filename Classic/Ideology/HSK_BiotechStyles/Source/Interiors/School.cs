public static partial class BiotechInteriors
{
    static void Board(bool back){
        Begin(128,128,true);
        foreach(int x in new[]{10,118}){
            Fill(Round(x-3,40,6,56,1),214,97,1.8f,255);
            Fill(Round(x-5,85,10,12,1),198,63,1.6f,255);
            Fill(Round(x-5,49,10,30,1),232,133,2,255);Screw(x,69);
        }
        Fill(Round(10,31,108,53,2),241,136,2,255);
        Line(254,1.3f,14,33,114,33);
        foreach(int x in new[]{14,114}){Screw(x,35,1.25f);Screw(x,80,1.3f);}
        if(back){
            for(int i=0;i<4;i++){
                int y=41+i*12;
                Line(88,.82f,12,y,116,y);Line(224,.87f,12,y+1,116,y+1);
            }
            foreach(int x in new[]{23,105}){
                Fill(Round(x-4,33,8,50,1),220,130,1.5f,255);
                Screw(x,42); Screw(x,74);
            }
            Fill(Poly(28,74,96,39,100,45,33,80),229,142,1.4f,255);
            Screw(34,75); Screw(94,44);
        }else{
            Fill(Round(16,37,96,41,1),0x212b2a,0x35423d,1.5f);
            // An elementary geometry lesson, in small freehand chalk strokes.
            const int chalk=0xd7daca;
            Line(chalk,1.25f,22,70,37,44,55,70,22,70);
            Line(0xe4c580,1,37,45,37,69,41,69,41,65,37,65);
            Line(chalk,.92f,28,55,32,58);Line(chalk,.9f,42,58,47,55);
            Bez(chalk,1.1f,47,69,47,66,48,64,50,64);
            Ring(chalk,1.23f,86,57,14,13.6f);
            Line(0x99d5c8,1,72,57,100,57,83,44,72,57);
            Line(0xdac186,1.33f,86,57,93,69);
            Fill(Oval(86,57,1.2f,1.2f),chalk);
            Line(chalk,.8f,57,49,65,49);Line(chalk,.8f,57,52,65,52);
            Line(0xbcc9bc,.85f,62,47,65,50,62,54);
            Line(chalk,.9f,21,75,46,75);
            Fill(Round(17,78,94,8,1),182,83,1.45f,255);
            Fill(Round(16,76,96,6,1),238,189,1.3f,255);
            Fill(Round(27,74,18,6,1.3f),0xc7ab73,0x67452b,1.3f);
            Line(chalk,2.1f,68,79,77,79);Line(0xffd685,1.9f,82,79,86,79);
        }
        Save(K+"Blackboard/Blackboard_"+(back?"north":"south"),"m",23);
    }
    static void SideBoard(){
        Begin(128,128,true);
        foreach(int y in new[]{8,118}){
            Fill(Round(45,y-4,32,9,1),208,103,1.8f,255);
            Fill(Poly(48,y+4,56,y-6,64,y-6,69,y+4),213,125,1.8f,255);
            Screw(56,y);
        }
        Fill(Round(55,2,13,123,2),217,127,2,255);
        Fill(Round(65,13,6,100,1),112,56,1.4f,255);
        Fill(Round(68,18,7,92,1),217,137,1.4f,255);
        Line(252,1.1f,57,5,57,117);
        Line(120,.8f,64,6,64,122);
        foreach(int y in new[]{7,119})Screw(61,y);
        foreach(int y in new[]{25,83})Fill(Round(70,y,3,13,1),0xd6c290,0x665238,.7f);
        Save(K+"Blackboard/Blackboard_east","m",22);
    }
    static void Desks(){
        string[] names={"south","east","north","west"};
        for(int i=0;i<4;i++){
            int width=i%2==0?256:192,height=i%2==0?192:256;
            Begin(width,height);
            void Top(float y,int high,int low){
                At(width/2,height/2-14+y,1,1,-90*i,()=>{
                    Fill(Poly(-63,-31,-54,-31,-54,-8,-51,-5,-11,-5,-8,-8,-8,-31,63,-31,63,31,-63,31),high,low,2);
                });
            }
            At(width/2,height/2+1,1,1,-90*i,()=>{
                foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1}){
                    int x=sx*59,y=sy*27;
                    Fill(Round(x-4,y-4,8,8,1),136,56,1.6f);
                }
            });
            Top(11,136,61); Top(5,190,103); Top(0,240,172);
            At(width/2,height/2-14,1,1,-90*i,()=>{
                Line(254,1.26f,-61,-28,-57,-28,-57,-8,-52,-2,-10,-2,-5,-7,-5,-28,60,-28);
                foreach(int y in new[]{-16,0,16}){
                    int a=y<0?-5:-61;
                    Line(143,.88f,a,y,61,y);Line(243,.68f,a,y+1,61,y+1);
                }
                Line(97,1.3f,-61,27,60,27);
                foreach(int x in new[]{-59,59})foreach(int y in new[]{-26,24})Screw(x,y,1.16f);
                // Open primer, ink lines, bookmark and one closed copy.
                At(28,-6,1,1,7,()=>{
                    Fill(Round(-21,-14,42,30,2),119,42,1.5f);
                    foreach(int s in new[]{-1,1}) At(0,0,s,1,0,()=>{
                        Fill(Poly(0,-11,5,-13,19,-13,19,12,6,12,0,14),250,207,1.2f);
                        for(int j=0;j<5;j++)Line(110,.85f,4,-8+j*4,15-(j%2)*2,-8+j*4);
                    });
                    Line(55,2.5f,4,8,4,17);
                });
                At(-22,12,1,1,-5,()=>{
                    Fill(Round(-13,-8,26,17,1),134,74,1.3f);
                    Line(234,1,-8,-7,-8,7);
                    Fill(Round(-3,-5,11,6,1),206,142,.9f);
                    Line(83,.7f,0,-2,5,-2);
                });
                Line(51,2.4f,2,-2,8,12);Line(223,.8f,2,-2,7,10);
                Fill(Round(19,16,30,6,2),56,116,1.3f);
                Line(214,1.36f,24,19,43,19);
            });
            Save(K+"LessonDesk/LessonDesk_"+names[i],null,21);
        }
    }
}
