using System;
public static partial class VeilControls
{
    static void Claws(int col){
        for(int i=0;i<3;i++){
            int u=i*18;
            Inlay(col,21+u,88,31+u,55,50+u,31,42+u,61,31+u,85,19+u,98);
            Fill(Pale,24+u,89,37+u,54,30+u,80);
        }
    }
    static void Patch(){
        Inlay(Ether,54,32,74,32,74,54,96,54,96,74,74,74,74,96,54,96,54,74,32,74,32,54,54,54);
    }
    static void Flame(){
        Inlay(Red,62,103,43,98,29,79,31,53,45,65,56,47,50,21,76,38,83,56,95,41,98,74,89,92,76,102);
        Fill(Gold,51,100,39,81,53,85,69,55,78,79,90,68,83,91,75,99);
        Fill(Bone,55,98,65,76,72,99);
    }
    static void Steel(int c){
        Inlay(c,25,76,40,47,85,34,106,55,97,77,49,92);
        Fill(Blend(c,Dark,.28f),51,66,103,53,96,75,49,89);
        L(White,4,36,55,50,65,98,51);
        L(Soot,3,50,69,48,88);
    }
    static void Abilities(){
        Gift("Burner","Огненный заряд",Amber,()=>{
            Inlay(Red,39,61,69,42,60,30,87,33,104,51,105,66,85,84,86,71,55,76);
            Fill(Gold,47,62,86,43,84,52,96,48,89,68,57,68);
            Inlay(Bone,36,67,84,53,54,71);
            Inlay(Silver,23,80,40,59,57,74,41,97,28,92);
            Wire(Dark,4,32,77,42,85);
            L(Bone,3,66,85,75,80);L(Sun,3,50,38,59,41);
        });
        Gift("GhoulFrenzy","Буйство упыря",Blood,()=>{
            Halo(Blood,64,62,46,130);
            Burst(0x9e1d37,64,64,43,11,0,.58f);
            Place(68,62,.92f,-8,()=>Claws(Pale));
        });
        Gift("MetalbloodInjection","Доза железной\nкрови",Blood,()=>{
            Wire(Silver,4,28,100,58,66);
            Place(39,77,.53f,0,()=>Drop(Blood));
            Inlay(Silver,45,63,76,32,95,51,64,82);
            Fill(Blood,50,63,66,47,81,62,64,77);
            L(Pale,3,57,63,68,52);
            Wire(Silver,7,86,41,96,31);Wire(Pale,6,87,22,105,40);
            Wire(Bone,5,69,27,100,58);Wire(Iron,5,41,70,56,85);
        });
        Gift("ReleaseDeadlifeDust","Порошок\nмёртвой жизни",Green,()=>{
            foreach(var p in P(26,73,37,44,55,28,73,35,90,48,98,75,84,89,47,82)){
                Dot(Green,p.X,p.Y,4);Halo(Green,p.X,p.Y,10,180);
            }
            Place(63,60,.75f,0,()=>Skull(Green));
            Curve(Bone,5,33,94,55,102,77,94,92,78);
        });
        Gift("SelfResurrect","Воскресить\nсебя",Ether,()=>{
            Arc(Ether,7,64,64,35,12,270);
            Inlay(Ether,70,17,93,30,69,44);
            Place(63,66,.66f,0,()=>Hum(Pale));
            Place(89,79,.62f,0,Patch);
        });
        Gift("ShapeFlesh","Деформация\nплоти",Pink,()=>{
            // A twisting limb with a bud, distinct from the scar-healing cross.
            Curve(Ink,23,25,83,85,114,42,40,83,42);
            Curve(Pink,17,25,83,85,114,42,40,83,42);
            Curve(Red,7,24,87,88,116,43,42,83,46);
            Curve(Bone,7,57,69,27,66,35,42,42,34);
            Curve(Pink,7,55,78,89,86,96,66,89,51);
            Disc(Pale,86,40,11);Dot(Blood,86,40,6);Speck(Bone,46,35,10);
        });
        Gift("Slaughter","Псионическая\nбойня",Blood,()=>{
            Burst(Blood,64,64,46,10,14,.62f);
            Place(64,63,.86f,0,()=>Skull(Pale));
            Inlay(Blood,70,20,50,51,66,49,55,66,79,44,65,44);
        });
        Gift("TransmuteSteel","Трансмутация\nстали",Gold,()=>{
            Place(51,78,.75f,0,()=>Steel(Silver));
            Gem(Gold,78,45,23);Speck(Bone,93,70,10);Speck(Sky,46,41,12);
        });
        Gift("UnnaturalHealing","Неестественное\nзаживление",Ether,()=>{
            Place(64,64,1.12f,0,Patch);Place(64,64,.58f,0,()=>Eye(Blood));
            Speck(Bone,88,37,9);
        });
        Gift("VoidTerror","Устрашение\nпустотой",Violet,()=>{
            Burst(Violet,64,64,43,12,15,.61f);
            Place(64,60,.96f,0,()=>Eye(Blood));
            foreach(int x in new[]{46,64,82})Inlay(Pink,x-4,83,x+4,83,x,x==64?105:98);
        });
    }
}
