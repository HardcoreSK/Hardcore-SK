public static partial class Atelier {
    static void Collar(float x,float y,float w,float h){
        Cut(20,x-w/2,y,w,h,2);
        Fade(82,226,x-w/2+1,y+1,w*.38f,h-2,true);
        Fade(226,80,x-w*.12f,y+1,w*.62f-1,h-2,true);
        Line(220,1,x-w/2+2,y+1,x+w/2-2,y+1);
        Line(68,1,x-w/2+2,y+h-2,x+w/2-2,y+h-2);
    }
    static void Column(string st){
        string id=st+"_Column";Style(id);Begin(id,48,80,3);
        Oval(18,24,67,18,10);Oval(95,24,65,17,9);Oval(201,24,63,16,8);
        Collar(24,7,21,59);
        if(st=="Morbid"){
            for(int i=14;i<59;i+=7){
                Line(43,5,14,i,34,i+5);Line(171,3.8f,14,i,34,i+5);Line(225,1,14,i-1,31,i+3);
            }
            Place(24,34,1.25f,1.35f,Skull);
        }else if(st=="Spikecore"){
            for(int i=18;i<=56;i+=12){
                Collar(24,i-3,26,8);Spike(14,i,-90,13,4.6f);Spike(34,i,90,13,4.6f);Stud(24,i,2.7f);
            }
        }else if(st=="Totemic"){
            Collar(24,10,29,53);
            for(int i=18;i<63;i+=17)Place(24,i,.94f,.99f,()=>Owl());
        }else if(st=="Rustic"){
            for(int s=-1;s<=1;s+=2){
                Line(27,8,24+s*6,42,24+s*18,64);Line(163,5,24+s*6,42,24+s*18,64);
                Line(214,1,23+s*6,42,23+s*18,64);
                Line(85,1.5f,24+s*5,10,24+s*5,58);
            }
            Collar(24,40,25,7);Stud(24,43,2);
        }else{
            for(int s=-1;s<=1;s+=2){
                Line(34,3,24+s*7,11,24+s*7,26,24+s*3,31,24+s*3,56);
                Line(0x9be5e8,1.4f,24+s*7,13,24+s*7,26,24+s*3,31,24+s*3,49);
            }
            Cab(24,28,8);Collar(24,52,24,6);
        }
        Collar(24,59,28,8);Collar(24,6,30,7);
        Oval(23,24,7,17,6.6f);Oval(199,24,6.6f,15.3f,5.3f);Oval(138,24,7,12,4);Oval(184,24,8,11,3);
        End();
    }
    static void Lamp(string st,bool torch){
        var id=st+(torch?"_TorchLamp":"_StandingLamp");
        Style(id,false,torch);
        foreach(bool icon in new[]{false,true}){
            if(icon&&!torch)continue;
            Begin(id+(icon?"_MenuIcon":""));
            Oval(24,32,52,torch?10:14,6);Oval(torch?0x664532:132,32,50,torch?9:13,5);
            Oval(torch?0xb9844c:203,31,49,torch?7:11,3);
            if(torch){
                Line(19,9,32,50,32,22);Line(0x895638,6,32,50,32,22);Line(0xc89359,1.6f,30,49,30,24);
            }else Collar(32,23,10,28);
            if(st=="Spikecore"){
                for(int s=-1;s<=1;s+=2){Spike(32+s*6,40,s*126,15);Spike(32+s*10,26,s*30,14);}
                Collar(32,36,19,7);
            }else if(st=="Totemic") Place(32,35,.95f,1,()=>Owl());
            else if(st=="Morbid")Place(32,35,1.07f,1,Skull);
            else if(st=="Rustic"){
                for(int s=-1;s<=1;s+=2){Line(24,4,32+s*3,43,32+s*12,27);Line(0xaf7845,2,32+s*3,43,32+s*12,27);}
                Collar(32,39,14,6);
            }else{Collar(32,29,16,16);Cab(32,37,5,0xa9ffff);}
            if(torch){
                Poly(15,18,20,46,20,40,30,24,30);
                Poly(0xa56534,20,21,44,21,39,28,25,28);
                Oval(32,32,20,14,7);Oval(0x855937,32,19,12,5.5f);Oval(0x452a21,32,19,9,4);
                for(int i=-1;i<=1;i++)Line(0xc48247,2,31+i*5,16,33+i*5,21);
                if(icon){
                    Poly(0xff841b,32,23,24,19,25,10,29,14,34,1,35,13,39,9,40,17);
                    Poly(0xffee8d,32,22,28,17,33,10,36,18);
                }
            }else{
                int warm=st=="Techist"?0x8ddbef:st=="Morbid"?0xed9757:0xf2c36d;
                if(st=="Techist"){
                    Cut(21,13,7,38,22,6);Cut(125,15,9,34,18,5);Cut(warm,17,10,30,12,3);
                    Fade(0xffffff,warm,20,11,24,10);Line(45,2,16,16,48,16);
                    Stud(32,25,2);
                }else{
                    float top=st=="Rustic"?17:st=="Morbid"?6:12,bot=st=="Morbid"?14:10;
                    Poly(20,32-top,8,32+top,8,32+bot,28,32-bot,28);
                    Poly(warm,34-top,10,30+top,10,30+bot,26,34-bot,26);
                    Oval(0xfff8ca,31,17,6,8);Oval(0xfffee6,30,16,3,7);
                    Collar(32,6,top*2+2,5);Collar(32,25,bot*2+2,5);
                    if(st=="Rustic"||st=="Spikecore")for(int s=-1;s<=1;s+=2)Line(48,1.5f,32+s*7,10,32+s*5,25);
                }
            }
            End();
        }
    }
    static void Shelves(){
        foreach(bool small in new[]{false,true}){
            string id=small?"Techist_ShelfSmall":"Techist_Shelf";Style(id);
            foreach(string d in facings){
                bool side=d=="_east";int w=small?96:192,h=128;
                Begin(id+d,side?h:w,side?w:h);
                Place(side?h:0,0,1,1,()=>{
                    // Keep the 1.7 extra border of Graphic_Multi. Two bays are
                    // centered on the same cells as the HSK storage slots.
                    float x=small?14:29,b=small?68:134;
                    Cut(22,x,26,b,78,5);Cut(144,x+2,28,b-4,73,4);
                    Rim(x+3,29,b-6,70,4,229,66,2);
                    foreach(float center in small?new[]{48f}:new[]{64f,128f}){
                        Cut(72,center-29,34,58,56,7);Cut(177,center-27,36,54,52,6);
                        Fade(124,205,center-23,38,46,48);
                        for(int i=-16;i<=16;i+=8)Line(140,1,center+i,39,center+i,84);
                        Cab(center,63,12,135);Cab(center,63,6,0xaceaff);
                    }
                    float y=d=="_north"?32:92;
                    Cut(20,x+2,y-6,b-4,15,3);Fade(232,63,x+4,y-4,b-8,11);
                    Line(42,4,w/2-17,y,w/2+17,y);Line(0x83dcff,1.7f,w/2-16,y,w/2+16,y);
                    foreach(float q in small?new[]{x+4,x+b-4}:new[]{x+4,w/2f,x+b-4}){
                        Collar(q,y-14,10,25);Stud(q,y-5);
                        Collar(q,114-y,9,13);
                    }
                },side?90:0);
                End();
            }
        }
        Style("Techist_PlantPot",true);
        foreach(bool mask in new[]{false,true}){
            Begin("Techist_PlantPot"+(mask?"_m":""));
            if(mask){
                Rect(0xff0000,0,0,64,64);Oval(0,32,28,16,10);
                foreach(int i in new[]{13,30,47})Rect(0,i,39,4,7);
            }else{
                Oval(17,32,49,23,9);Oval(124,32,47,22,9);Oval(209,32,46,20,8);
                Cut(26,9,21,46,30,8);Collar(32,25,43,24);
                Oval(27,32,27,24,15);Oval(216,32,26,22,13);Oval(70,32,27,19,11);
                Oval(0x614534,32,28,16,10);
                for(int i=0;i<42;i++)Oval(i%2==0?0x8c6347:0x493427,32+rng.Next(-12,13),28+rng.Next(-5,6),1.25f,1);
                foreach(int i in new[]{13,30,47}){Rect(20,i-1,38,6,9);Rect(0x87e8ef,i,39,4,7);}
            }
            End(!mask);
        }
        Style("Techist_Autodoor",true,true);
        foreach(bool menu in new[]{false,true})foreach(bool mask in new[]{false,true}){
            if(menu&&mask)continue;
            Begin("Techist_Autodoor"+(menu?"_MenuIcon":mask?"_m":""),64,64,4);
            Use("Doors/AutoDoor/AutoDoor_"+(menu?"MenuIcon":mask?"Mover_m":"Mover"));
            foreach(int i in new[]{1,-1}){
                if(i<0&&!menu)continue;
                Place(i<0?64:0,0,i,1,()=>{
                    Cut(0,4,20,21,25,4);
                    if(!mask){
                        Cut(78,5,21,19,23,4);Rim(6,22,17,21,3,172,46,1);
                        Cab(14.5f,32,7.5f,0x75deec);
                        Line(0x8feefa,.86f,8,39,12,39,14,41,20,41);
                        Line(0x8feefa,.86f,10,24,16,24,19,27,22,27);
                    }
                });
            }
            End(!mask);
        }
    }
    static void Fixtures(){
        foreach(string st in styles){Column(st);Lamp(st,false);if(st!="Techist")Lamp(st,true);}
        Shelves();
    }
}
