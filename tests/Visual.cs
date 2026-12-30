using System;
using System.Drawing;
using System.IO;

namespace TokenFloat {
internal class Visual {
    static void Render(Face face,string name,int w,int h,float scale,int view) {
        using(var b=new Bitmap((int)(w*scale),(int)(h*scale))) {
            using(var g=Graphics.FromImage(b))face.Paint(g,w,h,scale,view);
            b.Save(Path.Combine("preview",name+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    internal static void Test(){
        Directory.CreateDirectory("preview");
        using(var art=new Art()){
            var f=new Face(art,new Options());
            var s=f.S;
            string[] labels={"整理今天的创作素材","校对本周的英语练习","桌面小工具打包测试"};
            string[] models={"GPT-5","Claude Sonnet","Gemini"};
            double[] rates={63.5,24.2,0};
            int[] use={1243520,472198,86550};
            var rng=new Random(40);
            for(int i=0;i<3;i++){
                var part=s.Sources[i];
                part.Found=part.On=true;part.Files=12*(i+1);
                for(int j=240;j>0;j--)if(rng.NextDouble()>.25)part.Days[DateTime.Today.AddDays(-j)]=rng.Next(1,2900000);
                part.Days[DateTime.Today]=use[i];
                part.Rows.Add(new Row{Title=labels[i],Model=models[i],Output=DateTime.Today.AddHours(13).AddMinutes(9+i),Done=i==2,Rate=i==2?43.2:rates[i]});
            }
            Render(f,"rest",114,32,3,0);
            for(int i=0;i<45;i++)f.Cat.Advance(.016,s.Speed);
            if(f.Cat.Phase!=2)throw new Exception("run");
            Render(f,"running",114,32,3,0);
            for(int i=0;i<110;i++)f.Cat.Advance(.016,0);
            if(f.Cat.Phase!=0)throw new Exception("rest");
            f.O.Cat=false;Render(f,"tiny",70,32,2,0);f.O.Cat=true;
            Render(f,"panel",336,484,2,1);
            if(f.MaxScroll!=0)throw new Exception("default fit");
            if(f.At(290,458).Tag!="quit" || f.At(185,453).Tag!="history") throw new Exception("buttons");
            Render(f,"narrow",280,380,1.25f,1);
            Render(f,"wide",620,760,1,1);
            f.O.Chinese=true;
            for(int i=0;i<4;i++){f.Tab=i;Render(f,"tab"+i,704,512,1.5f,2);}
            f.Tab=2;
            for(int i=0;i<3;i++){f.Mode=i;f.Hover="cell112";Render(f,"history"+i,704,512,1,2);}
            using(var cover=new Bitmap(1728,900))
            using(var g=Graphics.FromImage(cover))
            using(var bg=new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0,0),new Point(1728,900),
                        Color.FromArgb(230,239,237),Color.FromArgb(202,217,229)))
            using(var title=new SolidBrush(Color.FromArgb(33,51,64)))
            using(var caption=new SolidBrush(Color.FromArgb(76,100,113))){
                g.FillRectangle(bg,0,0,1728,900);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString("Token 悬浮球",art.Font(36,true,false),title,50,42);
                g.DrawString("Windows 版    /    模拟数据",art.Font(19,false,false),caption,344,58);
                f.O.Chinese=false;
                var gs=g.Save();g.TranslateTransform(49,135);f.Paint(g,336,484,1.5f,1);g.Restore(gs);
                f.Cat.Phase=2;f.Cat.Position=.32;gs=g.Save();g.TranslateTransform(1499,39);f.Paint(g,114,32,1.5f,0);g.Restore(gs);
                f.Tab=2;f.Mode=0;f.Hover="";f.O.Chinese=true;
                using(var body=new Bitmap(1056,768))
                using(var canvas=Graphics.FromImage(body)){
                    f.Paint(canvas,704,512,1.5f,2);
                    g.DrawImageUnscaled(body,613,115);
                }
                cover.Save("preview/TokenFloat-Preview.png",System.Drawing.Imaging.ImageFormat.Png);
            }
            f.S=new Snapshot();Render(f,"empty",336,484,1.5f,1);
            Console.WriteLine("PASS visual rendering / targets / cat motion");
        }
    }
}
}