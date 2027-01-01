using System;
public static partial class BioControls
{
    static void Child(){
        Disc(0xe4b481,64,47,19);Dot(Ink,58,47,2.4f);Dot(Ink,70,47,2.4f);
        Arc(Umber,2,64,50,5,50,80);
        Inlay(Mint,36,55,64,67,92,55,81,91,64,101,47,91);
        Fill(0xd9fff2,40,59,80,89,61,66);L(0x206d81,3,49,86,87,61);
    }
    static void Pollution(){
        Inlay(Lime,24,80,40,67,57,76,80,66,103,79,63,101);
        Inlay(0x387c5d,24,67,43,48,66,51,83,43,103,64,65,84);
        Dot(Lime,41,59,5);Dot(Lime,60,65,3);Dot(Lime,79,58,8);
        Speck(Bone,61,37,14);Speck(Mint,42,37,7);
    }
    static void Camera(){
        Brackets(Mint);
        Wire(Mint,4,36,63,92,63);
    }
    static void Shield(int c){
        Inlay(c,64,21,99,36,97,68,84,89,64,105,44,89,31,68,29,36);
        Inlay(Dark,64,34,88,43,85,67,64,90,43,67,40,43);
    }
    static void Cell(){
        Inlay(Steel,45,33,54,33,54,22,74,22,74,33,83,33,88,37,88,94,83,100,45,100,40,94,40,37);
        Fill(Black,47,41,81,41,81,92,47,92);
        for(int y=70;y<=84;y+=13) L(Green,7,53,y,75,y);
        Place(66,51,.7f,0,()=>Bolt(Gold));
    }
    static void Adopt(){
        Make("Designators/Adopt","Принять\nмладенца",Mint,()=>{
            Inlay(Bone,19,57,64,21,109,57,88,58,64,41,40,58);
            Place(64,72,.79f,0,Child);
        });
    }
    static void Actions(){
        Icon("EjectContentFromAtomizer","Выгрузить\nотходы",Lime,()=>{
            Inlay(Lime,38,51,75,47,88,60,85,89,40,88);
            L(Black,5,50,57,68,74);L(Black,5,67,57,50,74);
            LoadCargo();Place(77,42,.61f,-90,()=>Arrow(Gold));
        });
        Icon("InsertPersonSubcoreScanner","Поместить\nв анализатор",Mint,()=>{
            Place(58,62,.76f,0,()=>Hum(Steel));Camera();Upload(Gold);
        });
        Icon("MechRechargeSettings","Настройки\nзарядки",Sky,()=>{
            Gear(Steel);Place(64,64,.85f,0,()=>Bolt(Gold));
        },true);
        Icon("PollutionClearArea","Очистить\nзагрязнение",Lime,Pollution);
        Icon("PollutionClearAreaOff","Отменить\nочистку",Blood,()=>{
            Pollution(); Wire(Red,9,36,94,92,33);L(Bone,2,35,91,88,33);
        });
        Icon("Rituals/GiveBirth","Роды",Pink,()=>{
            Place(64,66,1.05f,0,Child); Speck(Gold,32,43,10);Speck(Bone,90,29,9);
        });
        Icon("SelectAllMechs","Выбрать всех\nмеханоидов",Sky,()=>{
            Brackets(Mint);Place(64,57,.83f,0,()=>Bot(Sky));
            foreach(int x in new[]{50,64,78})Disc(Mint,x,90,4);
        });
        Icon("SelectOverseer","Выбрать\nоператора",Gold,()=>{
            Brackets(Bone);Place(64,65,.8f,0,()=>Hum(Gold));
            Wire(Ink,5,48,49,80,49);L(Mint,5,51,49,77,49);Dot(Mint,48,53,5);
        });
        Icon("SubcoreScannerStart","Запустить\nанализатор",Mint,()=>{
            Camera(); Inlay(Mint,52,40,87,63,52,86);
        });
        Icon("SummonMechThreat","Вызвать\nмеханоидов",Red,()=>{
            Inlay(Red,65,20,109,94,19,94);Fill(0x442438,64,34,96,86,32,86);
            Place(64,68,.65f,0,()=>Bot(Red));Speck(Bone,64,35,10);
        });
        Icon("WorkMode/Escort","Сопровождение",Gold,()=>{
            Shield(Gold); Place(64,58,.51f,0,()=>Hum(Bone));
        },true);
        Icon("WorkMode/Recharge","Подзарядка",Lime,Cell,true);
        Icon("WorkMode/SelfShutdown","Спящий режим",Sky,()=>{
            Arc(Ink,17,64,67,32,-53,286);Arc(Sky,11,64,67,32,-53,286);
            Wire(Bone,11,64,25,64,62);
        },true);
        Icon("WorkMode/Work","Работа",Steel,()=>{
            Place(64,64,.95f,0,()=>Gear(Steel)); Tool(Gold);
        },true);
    }
}
