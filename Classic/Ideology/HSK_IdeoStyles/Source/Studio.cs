using System;
using System.IO;
using System.Xml.Linq;
public static partial class Atelier {
    static void Bracket(string st,float x,float y,float a){
        Place(x,y,1,1,()=>{
            Cut(29,-49,-7,98,15,2);
            Fade(229,104,-47,-5,94,11);
            Line(247,1,-46,-5,46,-5);
            Line(81,2,-44,3,44,3);
            foreach(int i in new[]{-41,-30,30,41})Stud(i,0,2.4f);
            switch(st){
                case "Morbid": Place(0,0,.92f,.92f,Skull);break;
                case "Totemic":Place(0,0,1.15f,.95f,()=>Owl());break;
                case "Animalist":Place(0,0,.6f,.6f,()=>Beast(0));break;
                case "Techist":
                    Line(42,5,-23,0,23,0);Line(212,2,-22,0,22,0);Cab(0,0,9,242);break;
            }
        },a);
    }
    static void Studio(){
        var roo=Path.GetFullPath(Path.Combine(core,"../../Roos Painting Expansion/Common/Textures/Things/Buildings"));
        // The painting is a supplied component. Keep the unaltered mask of each
        // face, including the rear of the easel. Decorate the support, not the art.
        foreach(string st in new[]{"Animalist","Morbid","Totemic","Techist"})
        foreach(string kind in new[]{"EaselPainting","PaintingModern","PaintingClassical"}){
            bool easel=kind=="EaselPainting";
            if(easel&&st=="Animalist"||kind=="PaintingClassical"&&st!="Animalist")continue;
            string id=st+"_"+kind;
            string target="Defs/ThingStyleDef[defName=\""+id+"\"]/graphicData/texPath";
            patch.Add(new XElement("Operation",new XAttribute("Class","PatchOperationConditional"),
                new XElement("xpath",target),
                new XElement("match",new XAttribute("Class","PatchOperationReplace"),
                    new XElement("xpath",target),new XElement("value",new XElement("texPath",prefix+id)))));
            string folder=Path.Combine(roo,easel?"RBPEasel":"RBPPaintings/"+kind.Substring(8),st);
            foreach(string src in Directory.GetFiles(folder,"*.png")){
                string n=Path.GetFileNameWithoutExtension(src);
                if(n.EndsWith("m",StringComparison.Ordinal))continue;
                Begin(easel?id:id+"/"+n,250,250,1);
                using(var asset=System.Drawing.Image.FromFile(src))g.DrawImage(asset,0,0,250,250);
                if(easel){
                    foreach(float x in new[]{99,158}){
                        int top=st=="Techist"?80:56;
                        Fade(230,110,x-5,top,10,137-top,true);Line(112,1,x-3,top+4,x-3,132);
                        Stud(x,top+12,2.8f);Stud(x,165,2.8f);
                    }
                    Line(228,2,125,39,125,134);
                    Place(127,145,.88f,.95f,()=>Bracket(st,0,0,0));
                }else if(n.EndsWith("_east",StringComparison.Ordinal)||n.EndsWith("_west",StringComparison.Ordinal)){
                    Bracket(st,129,160,n.EndsWith("_east",StringComparison.Ordinal)?-11:11);
                }else {
                    foreach(int x in new[]{92,161}){
                        Fade(222,133,x-6,165,12,33,true);Stud(x,173,2.6f);
                    }
                    Bracket(st,127,155,0);
                    if(n.EndsWith("_south",StringComparison.Ordinal)){
                        foreach(int x in new[]{84,171}){
                            Line(23,5,x,35,x,146);Line(211,2.2f,x,35,x,146);
                            Stud(x,37,2.5f);Stud(x,143,2.5f);
                        }
                        Line(188,2,84,34,171,34);
                    }
                }
                End(false);
                var mask=easel?"_m.png":"m.png";
                File.Copy(Path.Combine(folder,n+mask),Path.ChangeExtension(file,null)+mask,true);
            }
        }
    }
}
