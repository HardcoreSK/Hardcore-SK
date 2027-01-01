using System;
public static partial class VeilControls
{
    static void Ward(int c){
        Inlay(c,64,24,97,37,93,67,81,88,64,102,47,88,35,67,31,37);
        Fill(Soot,64,35,88,43,83,66,73,83,64,92,55,83,45,66,40,43);
    }
    static void Waves(int c){
        foreach(var a in new[]{-32,148}){
            Arc(c,4.8f,64,64,38,a,64);
            Arc(Pale,4.8f,64,64,48,a+12,40);
        }
    }
    static void Palm(){
        Inlay(0xa8c995,47,92,43,78,27,64,26,52,34,52,46,61,44,36,51,32,58,55,59,25,68,25,70,53,78,33,86,37,81,60,92,48,98,53,86,80,74,89,75,97,49,97);
        L(0x284649,3,51,67,62,69,67,77);
        Wire(Bone,4,36,93,93,93);
    }
    static void Rituals(){
        Rite("BloodRain","Кровавый\nдождь",Blood,()=>{
            Inlay(Pale,24,57,38,43,46,44,53,35,68,30,85,42,99,47,105,58,94,64,30,64);
            Place(64,78,.67f,0,()=>Drop(Blood));
            Place(39,70,.36f,10,()=>Drop(Red));Place(89,70,.36f,10,()=>Drop(Red));
        });
        Rite("Brainwipe","Зачистка\nпамяти",Silver,()=>{
            Inlay(Silver,43,85,43,72,30,71,41,46,58,33,79,36,90,54,78,81,80,94);
            Wire(Dark,4,48,56,53,56);
            int k=0;
            foreach(var p in P(65,49,78,49,72,62,86,62,83,75,99,54)){
                var c=k++<4?Soot:Silver;
                Fill(c,p.X-5,p.Y-5,p.X+5,p.Y-5,p.X+5,p.Y+5,p.X-5,p.Y+5);
            }
            Speck(Bone,91,67,9);
        });
        Rite("Chronophagy","Хронофагия",Gold,()=>{
            Inlay(Silver,39,34,89,34,84,51,70,64,84,77,89,94,39,94,44,77,58,64,44,51);
            Fill(Oxide,46,38,82,38,79,48,64,62,49,48);
            Fill(Gold,49,45,79,45,64,61);L(Gold,4,64,58,64,81);
            Fill(Amber,49,90,64,79,79,90);
            Wire(Gold,6,36,34,92,34);Wire(Gold,6,36,94,92,94);
            Speck(Bone,86,55,10);
        });
        Rite("ImbueDeathRefusal","Лекарство\nот смерти",Ether,()=>{
            Ward(Ether);Place(64,59,.55f,0,()=>Skull(Pale));
            Speck(White,81,82,12);
        });
        Rite("NeurosisPulse","Волна невроза",Blood,()=>{
            Waves(Blood);Place(64,64,.79f,0,()=>Eye(Pink));
            Inlay(Gold,79,23,48,68,63,68,53,101,83,60,66,60);
        });
        Rite("Philophagy","Филофагия",Gold,()=>{
            Place(64,72,.99f,0,()=>Volume(Bone));
            foreach(int x in new[]{36,73}){L(Umber,3,x,71,x+15,71);L(Umber,3,x,80,x+15,80);}
            Place(64,43,.67f,-90,()=>Arrow(Amber));Speck(Bone,92,41,9);
        });
        Rite("PleasurePulse","Волна\nудовольствия",Pink,()=>{
            Waves(Pink);Place(64,63,.85f,0,()=>Heart(Blood));
            Speck(Bone,79,43,8);
        });
        Rite("Psychophagy","Психофагия",Violet,()=>{
            Place(64,79,.78f,0,()=>Eye(Violet));
            Wire(Violet,4,46,62,58,48);Wire(Violet,4,82,62,70,48);
            Gem(Bone,64,42,18);Speck(White,64,42,9);
        });
        Rite("SkipAbduction","Похищение\nтелепортацией",Sky,()=>{
            Place(72,63,.96f,0,()=>Portal(Sky));
            Place(54,63,.79f,18,()=>Hum(Pale));
            Wire(Gold,4,23,65,41,65);L(Gold,4,31,75,43,75);
        });
        Rite("SummonAnimals","Привлечение\nживотных",Green,()=>{
            Inlay(Gold,39,82,53,63,64,60,75,63,89,82,85,93,64,89,43,93);
            foreach(var p in P(35,59,53,44,75,44,93,59))Disc(Bone,p.X,p.Y,8);
        });
        Rite("SummonFleshbeasts","Привлечение\nбиошматов",Pink,()=>{
            foreach(var p in P(64,44,46,64,82,64,64,82))Disc(Blood,p.X,p.Y,17);
            Disc(Pale,64,64,22);Dot(0x461327,64,64,15);
            Fill(Bone,51,55,58,54,58,64);Fill(Bone,66,52,77,56,70,64);
            Fill(Bone,60,76,68,76,65,66);Speck(Pink,89,46,8);
        });
        Rite("SummonPitGate","Хтонические\nврата",Amber,()=>{
            Inlay(Amber,18,60,36,54,45,38,64,46,84,35,92,54,110,60,82,84,64,99,46,84);
            Fill(0x330f1d,29,60,45,58,51,52,66,57,81,48,89,60,98,61,64,91);
            Place(64,60,.53f,0,Flame);
        });
        Rite("SummonShamblers","Призыв\nшамблеров",Green,()=>{
            Place(64,63,.92f,-9,Palm);
        });
        Rite("VoidProvocation","Воззвание\nк пустоте",Violet,()=>{
            Burst(Violet,64,64,46,8,0,.49f);
            Arc(Bone,5,64,64,30);Dot(Soot,64,64,26);
            Gem(Ether,64,64,18);Dot(Soot,64,64,6);
        });
    }
    static void Icons(){
        Mark("Icons/CorpseStockpileZone","Склад трупов",Amber,()=>{
            Lockplate();Brackets(Gold);Place(64,64,.80f,0,Coffin);
        });
        Mark("Icons/OpenCodex","Открыть\nкодекс",Violet,()=>{
            Lockplate();Volume(Bone);Place(64,64,.73f,0,()=>Eye(Violet));
        });
        // The small map and procedure symbols are standalone, avoiding a dark filled tile.
        Mark("Icons/SurgicalInspection","Хирургическая\nдиагностика",Ether,()=>{
            Place(51,51,.59f,0,Patch);Glass(Bone);
        },64);
        Mark("Icons/UndergroundEmergence","Выход из-под\nземли",Amber,()=>{
            Inlay(Bone,13,85,32,66,51,81,66,76,86,85,103,71,115,91,102,104,23,104);
            Place(64,48,.94f,-90,()=>Arrow(Amber));
        },64);
    }
}
