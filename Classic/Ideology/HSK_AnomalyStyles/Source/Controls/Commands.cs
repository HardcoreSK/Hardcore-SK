using System;
public static partial class VeilControls
{
    static void Brackets(int c){
        for(int i=0;i<4;i++) Place(64,64,1,i*90,()=>Wire(c,5,30,48,30,30,48,30));
    }
    static void Monolith(int c){
        Inlay(0x929eae,44,93,48,37,63,21,79,31,86,92,65,101);
        Fill(0x3f334e,63,42,78,32,84,91,65,98);
        Fill(0x252031,49,39,62,43,64,98,46,91);
        Gem(c,64,63,18);
        L(c,3,65,82,65,95); Speck(White,62,60,8);
    }
    static void Device(){
        Wire(Silver,7,30,49,30,83,44,98,84,98,98,83,98,49);
        L(Iron,3,33,63,33,82,48,95);
        Dot(Soot,46,97,5);Dot(Ether,46,97,2.4f);
    }
    static void Monster(){
        Inlay(0x947d8b,32,51,24,28,47,45,63,38,81,45,105,28,96,55,89,82,63,99,39,81);
        Fill(Soot,37,52,61,64,40,70);Fill(Soot,91,52,67,64,88,70);
        Dot(Blood,50,62,5);Dot(Blood,78,62,5);
        Inlay(Pale,51,73,71,79,78,72,78,91,69,84,55,82,50,91);
    }
    static void Volume(int c){
        Inlay(c,26,38,44,35,64,44,84,35,102,38,101,94,83,91,64,98,45,91,27,94);
        L(Oxide,4,64,46,64,93);
        L(White,2,34,41,46,40,59,45);
        L(White,2,69,45,84,40,97,41);
    }
    static void Glass(int c){
        Wire(Gold,12,68,72,98,98);Arc(Ink,12,51,52,30);Arc(c,7,51,52,30);
        Arc(White,3,51,52,25,196,64);
    }
    static void Coffin(){
        Inlay(Silver,37,44,50,27,78,27,91,44,82,99,46,99);
        Inlay(Oxide,44,47,52,34,76,34,84,47,76,92,52,92);
        Place(64,56,.50f,0,()=>Skull(Pale));
        L(Bone,3,58,81,70,81);
    }
    static void Commands(){
        Cmd("ActivateMonolithInitial","Пробудить\nмонолит",Gold,()=>{
            Monolith(Gold);Speck(Bone,82,38,15);
            Arc(Gold,4,65,60,36,139,92);
        });
        Cmd("ActivateMonolith","Усилить\nмонолит",Violet,()=>{
            Monolith(Violet);foreach(int i in new[]{0,180})Place(64,64,1,i,()=>{
                Inlay(Violet,22,57,38,37,38,85,31,75);
            });
            Halo(Violet,64,63,29,100);
        });
        Cmd("ActivateVoidNode","Прикоснуться\nк узлу",Blood,()=>{
            Burst(0x891633,64,64,43,8,0,.62f);Arc(Blood,5,64,64,31);
            Dot(Soot,64,64,25);Place(64,64,.66f,0,()=>Eye(Red));
            foreach(var p in P(64,27,64,101,27,64,101,64))Disc(Bone,p.X,p.Y,4);
        });
        Cmd("ActivateVoidStructure","Активировать\nструктуру",Violet,()=>{
            Inlay(Silver,22,91,29,43,52,25,45,75,83,75,76,25,99,43,106,91,85,101,43,101);
            Fill(Iron,25,90,44,75,84,75,103,90);
            Wire(Violet,5,39,87,89,87);Gem(Violet,64,52,23);Speck(Bone,60,47,8);
        });
        Cmd("Analyze","Анализировать",Ether,()=>{
            Gem(Blood,52,51,18);Glass(Ether);
            L(Bone,2,84,82,98,96);
        });
        Cmd("BioferriteUnloading","Разрешить\nвыгрузку",Sky,()=>{
            Device();Place(64,58,.81f,0,()=>Steel(Silver));
            Wire(Green,8,52,72,65,85,96,47);
        });
        Cmd("CancelPsychicRitual_Gizmo","Прервать\nпсиоритуал",Blood,()=>{
            Inlay(Violet,64,23,106,64,64,105,22,64);
            Fill(Soot,64,35,93,64,64,93,35,64);
            X();
        });
        Cmd("CaptureEntity","Захватить\nтварь",Amber,()=>{
            Place(64,66,.77f,0,Monster);Brackets(Gold);
        });
        Cmd("DeactivateGoldenCube","Отключить\nзолотой куб",Gold,()=>{
            Inlay(Gold,30,43,64,25,98,43,98,80,64,99,30,80);
            Fill(Bone,32,43,64,28,97,43,64,59);
            Fill(0xb87525,64,59,96,44,96,79,64,97);
            L(White,2,31,44,64,60,64,94);Slash();
        });
        Cmd("DecipherEtchings","Расшифровать\nзнаки",Ether,()=>{
            Inlay(0x708395,31,41,44,29,91,29,95,84,80,99,32,99);
            Wire(Ether,5,47,47,60,41,52,64,76,53,66,79,80,75);
            Speck(Bone,85,37,12);L(Pale,2,47,87,70,87);
        });
        Cmd("DestroyUnnaturalCorpse","Уничтожить\nмертвеца",Red,()=>{
            Place(50,62,.94f,-9,Coffin);Place(80,73,.72f,4,Flame);
        });
        Cmd("DisableObelisk","Отключить\nобелиск",Red,()=>{
            Place(64,62,1.05f,0,()=>Monolith(Silver));Slash();
        });
        Cmd("EjectBioferrite","Извлечь\nбиоферрит",Silver,()=>{
            Device();Place(64,71,.75f,0,()=>Steel(Silver));
            Place(64,46,.71f,-90,()=>Arrow(Gold));
        });
        Cmd("ForceOpenDoor","Вскрыть\nдверь",Gold,()=>{
            Inlay(Silver,27,31,55,31,55,96,27,96);
            Inlay(Silver,73,31,101,31,101,96,73,96);
            Place(45,64,.59f,180,()=>Arrow(Amber));Place(83,64,.59f,0,()=>Arrow(Amber));
        });
        Cmd("KillHeart","Уничтожить\nсердце",Blood,()=>{
            Heart(Blood);
            Inlay(Pale,39,91,60,55,82,35,93,46,70,70);
            Wire(Gold,6,72,30,98,56);Wire(Silver,7,85,41,99,27);
        });
        Cmd("RemoveFromPlatform","Снять с\nплатформы",Amber,()=>{
            Inlay(Silver,23,91,35,75,93,75,105,91,98,98,30,98);
            Wire(Amethyst,5,41,87,85,87);
            Place(64,50,.78f,-90,()=>Arrow(Amber));
        });
        Cmd("SelectControlledGhouls","Выбрать\nсвоих упырей",Ether,()=>{
            Brackets(Ether);Place(64,63,.74f,0,()=>Skull(Pale));
        });
        Cmd("SendNociosphere","Отправить\nноциосферу",Red,()=>{
            Disc(Silver,53,69,29);
            Arc(Black,7,52,69,21);Arc(Blood,5,52,69,21,52,235);
            Disc(Blood,53,69,10);
            Place(82,43,.66f,-45,()=>Arrow(Amber));
        });
        Cmd("SmashRevenantSpine","Разбить хребет\nревенанта",Blood,()=>{
            foreach(var p in P(55,33,48,49,68,77,64,94))
                Inlay(Pale,p.X-16,p.Y-6,p.X-3,p.Y-5,p.X+2,p.Y-10,p.X+5,p.Y-4,p.X+17,p.Y-5,p.X+8,p.Y+6,p.X-9,p.Y+6);
            Inlay(Amber,103,24,59,60,75,59,28,93,55,67,37,69);
        });
        Cmd("ToppleFillagePile","Опрокинуть\nкучу",Amber,()=>{
            Place(48,85,.42f,0,()=>Steel(Silver));Place(83,80,.48f,37,()=>Steel(Silver));
            Place(55,66,.45f,-8,()=>Steel(Pale));
            Arc(Amber,5,51,52,22,184,147);Place(75,47,.5f,57,()=>Arrow(Gold));
        });
        Cmd("TransferEntity","Переместить\nтварь",Ether,()=>{
            Place(53,53,.81f,0,Monster);Place(78,83,.77f,0,()=>Arrow(Ether));
        });
        Cmd("TriggerAbductorObelisk","Телепортация\nобелиском",Violet,()=>{
            Place(57,62,.92f,0,()=>Portal(Violet));
            Place(83,70,.69f,0,()=>Arrow(Gold));
        });
        Cmd("TriggerDuplicatorObelisk","Дублирование\nобелиском",Sky,()=>{
            Place(44,59,.74f,0,()=>Hum(Sky));Place(82,70,.74f,0,()=>Hum(Bone));
            Speck(Sky,76,34,9);
        });
        Cmd("TriggerMutatorObelisk","Мутация\nобелиском",Pink,()=>{
            Place(51,62,.84f,0,()=>Hum(Pale));
            Curve(Ink,15,66,91,105,64,62,54,94,42);Curve(Pink,10,66,91,105,64,62,54,94,42);
            Disc(Red,90,43,8);Speck(Pale,70,39,10);
        });
    }
}
