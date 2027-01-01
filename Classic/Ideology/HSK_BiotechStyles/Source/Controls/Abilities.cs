using System;
public static partial class BioControls
{
    static void Flame(){
        Inlay(Red,62,103,43,98,29,79,31,53,45,65,56,47,50,21,76,38,83,56,95,41,98,74,89,92,76,102);
        Fill(Gold,51,100,39,81,53,85,69,55,78,79,90,68,83,91,75,99);
        Fill(Bone,55,98,65,76,72,99);
    }
    static void Cloud(int c){
        foreach(var p in P(39,70,53,51,74,50,88,68,64,75))Dot(Ink,p.X,p.Y,22);
        foreach(var p in P(39,70,53,51,74,50,88,68,64,75))Dot(c,p.X,p.Y,19);
        Shade(White,c,39,30,50,39);
        Arc(White,4,40,70,14,177,71);
    }
    static void Abilities(){
        Ability("AnimalWarcall","Призыв\nживотного",Gold,()=>{
            Inlay(Gold,39,82,53,63,64,60,75,63,89,82,85,93,64,89,43,93);
            foreach(var p in P(35,58,53,42,75,42,93,58)){
                Disc(Bone,p.X,p.Y,8);Fill(Bone,p.X-5,p.Y-6,p.X+5,p.Y-6,p.X,p.Y-16);
            }
            Arc(Sun,4,64,61,42,152,42);Arc(Sun,4,64,61,42,-14,42);
        });
        Ability("FireBurst","Выброс пламени",Red,()=>{
            Burst(Sun,64,63,46,12,0,.62f);Burst(Bone,64,63,41,12,0,.55f);
            Place(64,68,.8f,0,Flame);
        });
        Ability("FireSpew","Огненный плевок",Sun,()=>{
            Inlay(Red,20,68,72,48,54,38,92,37,106,52,101,77,85,88,52,89,66,79);
            Fill(Gold,26,68,83,54,74,49,94,49,98,66,87,77,59,68);
            Inlay(Bone,21,59,45,64,78,58,51,70,22,78);Speck(Bone,94,35,10);
        });
        Ability("Longjump","Длинный прыжок",Blood,()=>{
            Curve(Ink,15,27,84,38,27,72,18,92,58);Curve(Pink,10,27,84,38,27,72,18,92,58);
            Place(92,59,.63f,63,()=>Arrow(Bone));
            Wire(Steel,5,71,91,100,91);L(Bone,3,33,96,55,76);L(Pink,3,43,99,53,91);
        });
        Ability("MechFirefoamPop","Противопожарная\nпена",Mint,()=>{
            Place(64,80,.72f,0,Flame);
            foreach(var p in P(31,55,46,39,66,46,83,32,93,51,51,58))Disc(Mint,p.X,p.Y,10);
            Wire(Bone,6,25,79,44,90,103,61);
        });
        Ability("MechLongJump","Прыжок меха",Sky,()=>{
            Inlay(Sky,28,66,64,21,100,66,77,62,64,46,51,62);
            foreach(int x in new[]{47,64,81})Wire(Sun,6,x,82,x,x==64?105:95);
            Place(64,63,.83f,0,()=>Bot(Mint));
        });
        Ability("MechResurrection","Воскрешение\nмеха",Green,()=>{
            Place(58,62,.93f,0,()=>Bot(Green));Place(83,80,.78f,0,()=>Plus(Green));
            Speck(White,84,35,13);
        });
        Ability("MechSmokepop","Дымовая завеса",Steel,()=>{
            Cloud(Steel);Curve(Dark,7,30,73,55,46,84,82,89,57);Curve(Bone,4,46,80,61,65,81,91,98,71);
        });
        Ability("PiercingSpine","Костный шип",Blood,()=>{
            Arc(Red,6,77,51,24,0,360);Arc(Pink,3,77,51,31,120,246);
            Inlay(Bone,26,102,37,69,101,25,61,88,57,77);Fill(Blood,26,102,101,25,61,88,57,77);
            Speck(White,97,29,11);
        });
        Ability("Resurrect","Воскрешение",Blood,()=>{
            Inlay(Bone,63,86,32,76,19,44,54,56,63,66,76,56,109,44,96,76);
            Place(64,76,.8f,0,()=>Heart(Blood));Place(64,43,.62f,0,()=>Plus(Gold));
        });
    }
}

