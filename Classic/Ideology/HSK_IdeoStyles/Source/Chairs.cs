public static partial class Atelier {
    // Carved owl with stepped wings and a polished stone beak.
    static void Owl(bool mask=false) {
        Poly(mask?0:16,-23,-7,-13,-5,-9,-8,0,-6,9,-8,13,-5,23,-7,21,3,14,4,9,7,5,6,0,10,-5,6,-9,7,-14,4,-21,3);
        if(mask)return;
        Poly(148,-21,-5,-12,-3,-9,-6,0,-4,9,-6,12,-3,21,-5,19,1,13,2,8,5,0,4,-8,5,-13,2,-19,1);
        for(int i=-1;i<=1;i+=2)Place(0,0,i,1,()=>{
            Line(232,1.3f,1,-3,9,-5,12,-2,20,-4);
            Line(60,1.4f,11,0,18,-1);
            Line(211,1,12,1.3f,17,.4f);
            Oval(39,6,0,4.6f,3.8f);Oval(205,6,-.4f,3,2.4f);Oval(22,6,0,1.45f,1.8f);
            Oval(250,6.6f,-.7f,.55f,.5f);
            Stud(18,0,1);
        });
        Poly(38,-5,0,0,-4,5,0,0,9);
        Cab(0,1,4.5f);
        Poly(196,-2,4,2,4,0,8);
    }
    static void Skull(){
        Poly(26,-9,-5,-6,-10,5,-10,9,-6,10,1,7,5,5,5,4,10,-4,10,-5,5,-8,4,-10,0);
        Oval(145,0,-2,8.5f,7.8f);Oval(219,-.6f,-3,7.8f,6.3f);Oval(249,-2,-6,4,1.6f);
        Poly(189,-7,0,7,0,6,4,4,4,3,8,-3,8,-4,4,-6,4);
        for(int i=-1;i<=1;i+=2)Place(0,0,i,1,()=>{
            Poly(38,1,-1,7,-3,7,1,5,3,2,2);
            Line(96,.8f,2,2,5,3,7,1);Line(42,.9f,1.7f,6,1.7f,9);
        });
        Poly(46,0,1,-1.7f,5,1.7f,5);
    }
    static void Chairs(){
        Style("Totemic_DiningChair",true);
        foreach(var dir in facings) foreach(bool m in new[]{false,true}){
            string suffix=dir+(m?"m":"");
            Begin("Totemic_DiningChair"+suffix,64,64,3);
            // The three HSK upholstery sprites and their colour channels are the seat component.
            Use("Furniture/Chairs/comfortablechair"+suffix);
            if(dir=="_east"){
                Poly(m?0:15,4,5,17,11,19,20,20,43,15,54,6,52,9,35,7,21);
                if(!m){
                    Poly(148,6,8,15,13,17,20,18,42,14,51,9,50,11,35,9,20);
                    Line(223,1.6f,6,9,11,23,12,37,9,49);
                    for(int j=0;j<3;j++){Line(48,2,11,24+6*j,14,28+6*j,17,25+6*j);Line(214,1,12,26+6*j,14,29+6*j,17,26+6*j);}
                    Cab(13,17,4);Stud(13,46,2);
                }
            }else{
                bool south=dir=="_south";
                Place(32,south?9:47,1.04f,south?1:-1,()=>Owl(m));
                for(int i=-1;i<=1;i+=2){
                    float x=32+i*19,y=south?19:37;
                    Oval(m?0:8,x,y,3.6f,4);
                    if(!m){Stud(x,y,2.4f);Line(196,1,x-1,y-2,x+1,y-2);}
                }
            }
            if(!m){
                int y=dir=="_north"?26:dir=="_south"?32:29;
                int x=dir=="_east"?36:32;
                // Stitched lozenge in the dyeable cushion.
                for(int j=0;j<4;j++)Place(x,y,.88f,.88f,()=>{
                    Line(63,1.4f,0,-13,13,0);Line(171,.85f,0,-12,12,0);
                    Line(83,1.2f,0,-9,9,0);
                },90*j);
            }
            End(!m);
        }
        foreach(string style in new[]{"Totemic","Morbid"}){
            Style(style+"_Stool",true);
            foreach(string dir in facings)foreach(bool m in new[]{false,true}){
                string suffix=dir+(m?"m":"");
                Begin(style+"_Stool"+suffix);
                Use(style=="Totemic"?"BuildingStyles/Totemic/Stool/TotemicStool"+suffix:"Furniture/Chairs/stool"+suffix);
                bool side=dir=="_east";
                Place(32,29,side?.81f:1,side?1:.8f,()=>{
                    if(style=="Totemic")Place(0,0,.79f,.99f,()=>Owl(m));
                    else {
                        Oval(m?0:18,0,0,14,14);
                        if(!m){Ring(162,0,0,12.7f,1.4f);Skull();}
                    }
                },side?90:dir=="_north"?180:0);
                End(!m);
            }
        }
    }
}
