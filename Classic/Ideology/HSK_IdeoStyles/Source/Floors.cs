using System.Xml.Linq;
public static partial class Atelier {
    static void Hex(bool carpet){
        // Twenty-two staggered columns and nineteen rows. The first and last half hexes
        // meet the opposite edges of the terrain atlas.
        for(int i=-1;i<=22;i++)for(int j=-1;j<=19;j++)
            Place(1024f*i/22,1024f*j/19+1024f*(i&1)/38,16f/22,8f/19,()=>{
                int edge=carpet?121:67,face=carpet?184:169;
                Poly(edge,0,-64,21,-64,43,0,21,64,-21,64,-43,0,-21,-64);
                Poly(face,0,-61,19,-61,41,0,19,61,-19,61,-41,0,-19,-61);
                Line(carpet?196:215,1.9f,-40,0,-19,-60,18,-60);
                Line(carpet?157:114,1.9f,40,0,19,60,-19,60);
                if(carpet){
                    Line(138,3,-32,0,-16,-49,16,-49,32,0,16,49,-16,49,-32,0);
                    Cab(0,0,13,227);
                }else{
                    Cab(0,0,6,205);Line(135,2,0,-6,0,-37,14,-56);
                }
            });
    }
    static void Terrain(){
        foreach(string n in new[]{"HexTile","HexCarpet","SpikecoreTile","SpikecorePlates","TotemicBoards","TotemicTiles","MorbidTile","MorbidCarpet"}){
            string def=n.EndsWith("Carpet")?"TerrainTemplateDef":"TerrainDef";
            string id="Floor/"+n;
            patch.Add(new XElement("Operation",new XAttribute("Class","PatchOperationReplace"),
                new XElement("xpath","Defs/"+def+"[dominantStyleCategory]/texturePath[text()=\"Terrain/Surfaces/"+n+"\"]"),
                new XElement("value",new XElement("texturePath",prefix+id))));
            Begin(id,1024,1024,1);
            Rect(131,0,0,1024,1024);
            if(n.StartsWith("Hex"))Hex(n=="HexCarpet");
            int repeat=n=="TotemicBoards"?8:16;
            if(!n.StartsWith("Hex"))for(int i=0;i<repeat;i++)for(int j=0;j<repeat;j++){
                Place(i*1024/repeat,j*1024/repeat,8f/repeat,8f/repeat,()=>{
                    if(n=="TotemicBoards"){
                        Plank(0,0,128,128,4);Line(82,2,0,0,128,0);
                        for(int a=16;a<128;a+=32){
                            Stud(a,7,2);Stud(a,121,2);Cab(a,64,7,174);
                        }
                        return;
                    }
                    int tone=rng.Next(162,186);
                    Rect(tone,0,0,128,128);Rim(1,1,126,126,3,200,76,2);
                    if(n=="MorbidTile"||n=="MorbidCarpet"){
                        Rim(9,9,110,110,12,119,204,2);
                        Ring(135,64,64,39,3);Ring(201,64,64,36,2);
                        if(n=="MorbidCarpet"||((i+j)%2==0))Place(64,64,1.75f,1.75f,Skull);
                        else for(int b=0;b<4;b++)Place(64,64,1,1,()=>{
                            Line(125,3,0,-38,-12,-12,0,0,12,-12,0,-38);
                            Cab(0,-46,6,186);
                        },90*b);
                    }else if(n=="TotemicTiles"){
                        for(int b=0;b<4;b++)Place(64,64,1,1,()=>{
                            Line(107,4,-56,-56,0,-12,56,-56);Line(211,2,-56,-53,0,-9,56,-53);
                            Line(92,3,-28,-56,0,-33,28,-56);Cab(0,-50,8,186);
                        },b*90);
                        Cab(64,64,10,165);
                    }else{
                        bool plate=n=="SpikecorePlates";
                        Rim(7,7,114,114,13,116,203,2);
                        if(plate)for(int a=0;a<4;a++)Place(64,64,1,1,()=>{
                            for(int l=-20;l<=20;l+=10){
                                Line(93,4,l-7,-50,l+6,-37);Line(218,2,l-8,-48,l+5,-35);
                            }
                        },90*a);
                        Place(64,64,1,1,()=>{Star(8,plate?30:55,15,86);Star(8,plate?21:44,12,206);Stud(0,0,6);});
                        for(int a=0;a<4;a++)Stud(a%2==0?13:115,a<2?13:115,3);
                    }
                });
            }
            if(def=="TerrainTemplateDef"){
                using var thread=new System.Drawing.Pen(System.Drawing.Color.FromArgb(32,48,48,48),1);
                for(int y=0;y<1024;y+=3)g.DrawLine(thread,0,y,1024,y);
            }
            End();
        }
    }
}
