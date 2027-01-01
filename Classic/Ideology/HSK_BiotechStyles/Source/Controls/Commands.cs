using System;
public static partial class BioControls
{
    static void Dawn(int c){
        for(int i=0;i<7;i++)Ray(c,5,64,70,i*30+180,31,40);
        Disc(c,64,70,21);Fill(Black,20,71,108,71,108,94,20,94);
        Wire(Bone,5,29,71,99,71);L(c,4,43,83,85,83);L(c,3,56,94,72,94);
    }
    static void LoadCargo(){
        Inlay(0x697f99,29,53,43,53,43,80,85,80,85,53,99,53,99,88,92,95,36,95,29,88);
        L(Bone,3,45,87,55,87);Dot(Mint,85,87,3);
    }
    static void Upload(int c){
        Place(86,44,.64f,90,()=>Arrow(c));
    }
    static void Swarm(bool spiked){
        foreach(var p in P(64,39,42,82,86,82)){
            if(spiked)Burst(Sun,p.X,p.Y,24,7,-90,.52f);
            Place(p.X,p.Y,.49f,0,()=>Bot(spiked?Red:Sky));
            if(!spiked)L(Bone,3,p.X-11,p.Y+18,p.X+11,p.Y+18);
        }
    }
    static void Radio(int c){
        for(int i=0;i<2;i++){
            Arc(Ink,11,64,62,24+i*15,140,80);
            Arc(Ink,11,64,62,24+i*15,-40,80);
            Arc(c,6,64,62,24+i*15,140,80);
            Arc(c,6,64,62,24+i*15,-40,80);
        }
        Inlay(Steel,52,98,62,61,66,61,76,98);Disc(c,64,62,10);
    }
    static void Commands(){
        Cmd("AutoLoadGenepack","Автозагрузка\nгенпакетов",Green,()=>{
            Inlay(Mint,43,31,58,27,84,38,72,68,34,61);
            Wire(Dark,4,50,43,71,50);Wire(Dark,4,47,51,68,58);
            LoadCargo();Place(89,52,.59f,90,()=>Arrow(Green));
        });
        Cmd("AutoRepair","Авторемонт",Sun,()=>{
            Arc(Sun,6,64,63,34,184,80);Arc(Sun,6,64,63,34,4,80);
            Inlay(Gold,55,18,73,28,55,39);Inlay(Gold,73,88,54,98,73,109);Tool(Bone);
        });
        Cmd("BandNodeTuning","Настройка\nканального узла",Sky,()=>Radio(Sky));
        Cmd("DeathrestAutoWake","Пробуждение\nпосле смертосна",Blood,()=>{
            Dawn(Blood); Inlay(Blood,50,44,64,20,78,44,75,56,64,61,53,56);
            Arc(Bone,3,64,47,9,130,62);
        });
        Cmd("EjectAll","Выгрузить всё",Gold,()=>{
            LoadCargo();foreach(int i in new[]{47,68})Place(64,i,.83f,-90,()=>Arrow(Gold));
        });
        Cmd("Fertilize","Оплодотворение",Pink,()=>{
            Place(77,59,.76f,0,Nucleus);
            Curve(Sky,6,24,92,49,94,25,60,55,67);
            Disc(Bone,49,67,8);Speck(Gold,62,40,11);
        });
        Cmd("ImplantEmbryo","Имплантация\nэмбриона",Pink,()=>{
            Place(47,61,.87f,0,()=>Hum(Bone));
            Place(75,77,.63f,0,Nucleus);Upload(Pink);
        });
        Cmd("ImplantGenes","Внедрить гены",Green,()=>{
            Place(41,58,.75f,0,()=>Hum(Bone));
            Place(74,76,.73f,16,()=>Helix(Green,Mint));Place(89,39,.48f,90,()=>Arrow(Gold));
        });
        Cmd("InsertEmbryo","Поместить\nэмбрион",Pink,()=>{
            Place(66,50,.72f,0,Nucleus);LoadCargo();
        });
        Cmd("InsertPawn","Поместить\nперсонажа",Sky,()=>{
            Place(65,49,.73f,0,()=>Hum(Sky));LoadCargo();
        });
        Cmd("MechControlGroup","Группа мехов",Sky,()=>{
            Place(42,44,.53f,0,()=>Bot(Sky));Place(86,44,.53f,0,()=>Bot(Sky));Place(64,78,.86f,0,()=>Bot(Gold));
        });
        Cmd("RecombineGenes","Рекомбинация\nгенов",Mint,()=>{
            Helix(Green,Mint);Speck(Bone,85,46,12);Speck(Bone,37,77,8);
        });
        Cmd("ReleaseMinimechs","Выпустить\nмини-мехов",Mint,()=>Swarm(false));
        Cmd("ReleaseWarUrchins","Выпустить\nдронов-пчёл",Sun,()=>Swarm(true));
        Cmd("RemoteRepair","Удалённый\nремонт",Mint,()=>{
            Place(58,70,.85f,0,()=>Tool(Mint));
            Arc(Sky,5,50,53,14,169,112);Arc(Bone,5,50,53,24,185,82);Speck(Bone,82,79,14);
        });
        Cmd("ShieldMech","Щит меха",Mint,()=>{
            Inlay(Mint,64,22,101,36,98,70,87,87,64,105,41,87,30,70,27,36);
            Fill(0x143346,64,32,93,42,88,70,64,94,40,70,35,42);
            Place(64,61,.65f,0,()=>Bot(Sky));Speck(White,91,36,9);
        });
        Cmd("ToggleTurret","Переключить\nтурель",Red,()=>{
            Inlay(Steel,34,76,39,67,86,67,94,76,102,94,26,94);
            Wire(Bone,12,65,56,98,33);Wire(Dark,4,91,31,99,42);
            Disc(Steel,56,56,23);Disc(Red,56,56,11);L(Ink,5,45,86,73,86);
        });
        Cmd("ViewGenes","Просмотр\nгенов",Mint,()=>{
            Place(52,52,.73f,0,()=>Helix(Bone,Mint));
            Wire(Gold,12,73,73,96,96);Arc(Ink,11,52,52,31);Arc(Sky,6,52,52,31);
        },true);
        Cmd("Wake","Пробудить",Gold,()=>Dawn(Gold));
    }
}

