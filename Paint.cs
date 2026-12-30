using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace TokenFloat {
internal sealed class Art : IDisposable {
    readonly List<Stream> streams=new List<Stream>();
    internal readonly Bitmap Rest, Start, Run;
    internal readonly Icon Icon;
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    internal Art(){
        Rest=new Bitmap(Open("KittenRest.png"));Start=new Bitmap(Open("KittenStart60.png"));Run=new Bitmap(Open("KittenRun60.png"));
        Icon=new Icon(Open("Meter.ico"),32,32);
    }
    Stream Open(string key){var s=Bootstrap.Resource(key);streams.Add(s);return s;}
    internal Font Font(float px,bool bold,bool number) {
        string key=px+"-"+bold+"-"+number;
        Font f;
        if(!fonts.TryGetValue(key,out f)){
            bool win=Environment.OSVersion.Platform==PlatformID.Win32NT;
            string family=number?(win?"Consolas":"DejaVu Sans Mono"):(win?"Microsoft YaHei UI":"Noto Sans CJK SC");
            fonts[key]=f=new Font(family,px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        }
        return f;
    }
    public void Dispose(){
        foreach(var f in fonts.Values)f.Dispose(); Rest.Dispose();Start.Dispose();Run.Dispose();Icon.Dispose();
        foreach(var s in streams)s.Dispose();
    }
}

// The two 8 x 8 atlases and the rate/cadence curve match the macOS widget.
internal sealed class Motion {
    internal int Phase; // 0 resting, 1 rising, 2 running, 3 settling
    internal double Position;
    double speed;
    internal void Advance(double elapsed,double rate) {
        double target=rate<=0?0:Math.Min(2.45,.94+Math.Log(1+rate/16)*.48);
        if(Phase==0 && target>0){Phase=1;Position=0;speed=target;}
        if(Phase==0)return;
        if(Phase==2 && target>0)speed+=(target-speed)*(1-Math.Exp(-elapsed/.24));
        Position+=Math.Min(.12,elapsed)*speed/(Phase==2?1:.88);
        if(Position>=1){
            Position-=1;
            if(Phase==3){Phase=0;Position=0;}
            else Phase=target>0?2:3;
        }
    }
    internal void Draw(Graphics g,Art a,float x,float y) {
        var sheet=Phase==0?a.Rest:Phase==2?a.Run:a.Start;
        int index=Phase==0?0:Phase==2?(int)(Position*64)%64:(int)Math.Round(63*(Phase==3?1-Position:Position));
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.DrawImage(sheet,new RectangleF(x,y,38,27),new RectangleF(index%8*192,index/8*136,192,136),GraphicsUnit.Pixel);
        g.PixelOffsetMode=PixelOffsetMode.Default;
    }
}
internal class Hit {
    internal RectangleF Area;
    internal string Tag,Tip;
}
internal sealed partial class Face {
    internal const int Bg=0x191C21,Card=0x26292E,Soft=0x22252B,Edge=0x41464C,
        White=0xF2F5F7,Muted=0xA8AFBB,Mint=0x8ACAB8,Blue=0x58B5FF;
    static readonly int[] Dots={0x556DFF,0xED5F34,0x9E7DF2};
    internal readonly List<Hit> Hits=new List<Hit>();
    internal string Hover="";
    internal int Scroll,MaxScroll,Tab,Mode,Filter=-1,WeeksAgo;
    internal bool Startup;
    internal string Message="";
    internal Options O;
    internal Snapshot S=new Snapshot();
    internal Motion Cat=new Motion();
    readonly Art art;
    Graphics g;
    float w,h;
    internal Face(Art a,Options o) {art=a;O=o;}
    internal Hit At(float x,float y) {return Hits.LastOrDefault(a=>a.Area.Contains(x,y));}
    internal static Color Col(int color,int alpha=255){return Color.FromArgb(alpha,(color>>16)&255,(color>>8)&255,color&255);}
    internal static GraphicsPath Round(float x,float y,float width,float height,float radius) {
        var path=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(width,height));
        if(d<1){path.AddRectangle(new RectangleF(x,y,width,height));return path;}
        path.AddArc(x,y,d,d,180,90);path.AddArc(x+width-d,y,d,d,270,90);
        path.AddArc(x+width-d,y+height-d,d,d,0,90);path.AddArc(x,y+height-d,d,d,90,90);path.CloseFigure();return path;
    }
    void Box(float x,float y,float width,float height,float radius,int color,int edge=-1) {
        if(height<=0 || width<=0)return;
        using(var path=Round(x,y,width,height,radius))
        using(var fill=new SolidBrush(Col(color))) {
            g.FillPath(fill,path);
            if(edge>=0)using(var pen=new Pen(Col(edge),.8f))g.DrawPath(pen,path);
        }
    }
    void Line(float x,float y,float x2,float y2,int color,float thick=1) {
        using(var p=new Pen(Col(color),thick)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,x,y,x2,y2);}
    }
    void Text(string value,float x,float y,float width,float height,float size,int color=White,
              bool bold=false,int align=0,bool mono=false,bool fit=false) {
        if(String.IsNullOrEmpty(value)||width<=0)return;
        using(var brush=new SolidBrush(Col(color)))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic)) {
            fmt.LineAlignment=StringAlignment.Center;fmt.Alignment=(StringAlignment)align;
            fmt.Trimming=StringTrimming.EllipsisCharacter;fmt.FormatFlags|=StringFormatFlags.NoWrap;
            Font f=art.Font(size,bold,mono);
            if(fit){
                float measured=g.MeasureString(value,f,2000,fmt).Width;
                if(measured>width-1)f=art.Font(Math.Max(8,(float)Math.Floor(size*(width-1)/measured*2)/2),bold,mono);
            }
            g.DrawString(value,f,brush,new RectangleF(x,y,width,height),fmt);
        }
    }
    void Dot(float x,float y,int i,float d=6){using(var b=new SolidBrush(Col(Dots[i])))g.FillEllipse(b,x,y-d/2,d,d);}
    void Add(string tag,float x,float y,float width,float height,string tip=null){
        Hits.Add(new Hit{Tag=tag,Area=new RectangleF(x,y,width,height),Tip=tip});
    }
    void Button(string tag,string label,float x,float y,float width,float height=25,bool selected=false,float size=11) {
        Box(x,y,width,height,7,selected?0x284740:Hover==tag?0x434950:0x30343A,selected?0x396459:-1);
        Text(label,x+2,y-1,width-4,height,size,selected?Mint:0xE1E6EC,selected,1,false,true);
        Add(tag,x,y,width,height);
    }
    void Arrow(string tag,float x,float y,int direction) {
        Box(x,y,26,24,7,Hover==tag?0x454A50:0x30343A);
        float a=x+13,b=y+12;
        if(direction==0) {
            Line(a-4,b+1.5f,a,b-2,White,1.5f);Line(a,b-2,a+4,b+1.5f,White,1.5f);
        } else {
            Line(a-2*direction,b-4,a+2*direction,b,White,1.4f);Line(a+2*direction,b,a-2*direction,b+4,White,1.4f);
        }
        Add(tag,x,y,26,24);
    }
    void Bolt(float x,float y){
        Box(x,y,34,34,17,0x2B3838,0x415753);
        using(var b=new SolidBrush(Col(Mint)))g.FillPolygon(b,new PointF[]{
            new PointF(x+19,y+7),new PointF(x+10,y+19),new PointF(x+16,y+19),
            new PointF(x+14,y+27),new PointF(x+24,y+14),new PointF(x+18,y+14)});
    }
    internal void Paint(Graphics target,float width,float height,float scale,int view) {
        g=target;w=width;h=height;Hits.Clear();var state=g.Save();
        try {
            g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            if(view==2){g.Clear(Col(Bg));Settings();return;}
            Box(.5f,.5f,w-1,h-1,view==0?16:17,Bg,0x494D53);
            if(view==0) {
                if(O.Cat)Cat.Draw(g,art,8,2.5f);
                Text(Options.Speed(S.Speed,true),w-64,0,36,32,14,White,true,2,true,true);
                Text("T/s",w-25,2,18,32,9.5f,Muted,false,0,true);
                Add("expand",0,0,w,h,"今日累计 "+O.Count(S.Today)+" token    ·    单击展开，拖动移位");
            } else Expanded();
        } finally {g.Restore(state);g=null;}
    }
    void Expanded(){
        float pad=w<310?11:14,cw=w-pad*2;
        Bolt(pad,14);Text("Token 悬浮球",pad+44,11,cw-84,22,14,White,true);
        Text("实时用量",pad+44,31,cw-84,18,10,Muted);
        Arrow("shrink",w-pad-26,19,0);
        Box(pad,58,cw,111,12,Card);
        Text("总速率",pad+12,64,100,18,11,Muted,true);
        Text(Options.Speed(S.Speed),pad+11,80,76,33,26,White,true,0,true,true);
        Text("T/s",pad+94,86,27,30,11,Muted,false,0,true);
        var visible=Enumerable.Range(0,3).Where(i=>O.Enabled[i]&&O.Shown[i]).ToList();
        int live=visible.Sum(i=>S.Sources[i].Rows.Count(r=>!r.Done));
        string status=S.Status;
        if(status=="")status=!O.Enabled.Any(x=>x)?"未启用来源":visible.Count==0?"无显示来源":
            !visible.Any(i=>S.Sources[i].Found)?"未找到日志":live==0?"当前空闲":live+" 个活跃对话";
        Text(status,w-pad-131,88,119,24,10,S.Status!=""?0xF2C581:live>0?Mint:Muted,false,2,false,true);
        float col=(cw-24-4*(visible.Count-1))/Math.Max(1,visible.Count);
        for(int k=0;k<visible.Count;k++){
            int i=visible[k];float x=pad+12+k*(col+4);
            Box(x,117,col,44,7,0x32353B);Dot(x+6,129,i);
            Text(Options.Names[i],x+16,119,col-19,19,10,0xC2C7D0,false,0,false,true);
            Text(Options.Speed(S.Sources[i].Speed),x+6,136,col-33,22,14,White,true,0,true,true);
            Text("T/s",x+col-24,138,21,20,9,Muted,false,0,true);
        }
        if(visible.Count==0)Text("请在设置中选择数据来源",pad+12,118,cw-24,38,11,Muted);
        Box(pad,179,cw,34,10,Soft);
        Text("今日累计",pad+12,179,62,34,11,White,true);
        Text(S.Busy && S.Today==0?"…":O.Count(S.Today),pad+74,179,cw-119,34,14,White,true,2,true,true);
        Text("token",w-pad-39,180,33,34,9,Muted,false,0,true);
        Add("history",pad,179,cw,34,"查看所有已启用来源的用量");
        float top=220,low=h-44;
        var order=visible.OrderBy(i=>!S.Sources[i].Found?3:S.Sources[i].Rows.Any(r=>!r.Done)?0:1).ToList();
        int rowH=cw>=410?54:44;
        int total=order.Sum(i=>24+Math.Max(25,S.Sources[i].Rows.Count*rowH)+(i==2?16:0));
        MaxScroll=Math.Max(0,total-(int)(low-top));Scroll=Math.Min(Scroll,MaxScroll);
        var save=g.Save();g.SetClip(new RectangleF(pad,top,cw,low-top));float y=top-Scroll;
        foreach(int i in order) {
            Feed f=S.Sources[i];
            Dot(pad+3,y+10,i);
            Text(Options.Names[i],pad+15,y-1,98,21,12,White,true);
            Text("今日 "+O.Count(f.Today)+" token",pad+106,y,cw-114,20,10,Muted,false,2,false,true);
            y+=20;
            if(i==2){Text("每段生成结束后显示该段的平均输出速率",pad+4,y,cw-12,16,10,Muted);y+=16;}
            if(f.Rows.Count==0) {
                Text(!f.Found?"未找到日志，点击设置路径":f.Errors>0?"部分日志读取失败，点击查看":"当前没有可显示的对话",
                     pad+4,y,cw-10,23,10.5f,Muted);
                if((!f.Found || f.Errors>0) && y>=top && y+22<low) Add("paths",pad,y,cw,23);
                y+=25;
            }
            foreach(var r in f.Rows){
                if(y+rowH>=top && y<low) {
                    float rw=cw-(MaxScroll>0?7:0);
                    Box(pad,y,rw,rowH-4,8,0x25282E);
                    Dot(pad+9,y+(rowH-4)/2,i);
                    string note=(r.Done?"已结束":r.Output.Year>1?r.Output.ToLocalTime().ToString("HH:mm:ss"):"等待输出")+
                        (String.IsNullOrEmpty(r.Model)?"":" · "+r.Model);
                    Text(r.Title,pad+23,y+3,rw-115,rowH-26,12);
                    Text(note,pad+23,y+rowH-25,rw-115,17,9.5f,Muted);
                    if(r.Done)Text("平均",pad+rw-89,y,24,rowH-4,9,Muted);
                    Text(Options.Speed(r.Rate),pad+rw-66,y,39,rowH-4,12,White,true,2,true,true);
                    Text("T/s",pad+rw-23,y+1,20,rowH-4,9,Muted,false,0,true);
                    Add("row",pad,Math.Max(y,top),rw,Math.Min(low,y+rowH-4)-Math.Max(y,top),r.Title+"  ·  "+note);
                }
                y+=rowH;
            }
            y+=4;
        }
        g.Restore(save);
        Scrollbar(w-pad-3,top,low-top);
        Button("history","用量统计",w-pad-168,h-37,68,24);
        Button("settings","设置",w-pad-94,h-37,44,24);
        Button("quit","退出",w-pad-44,h-37,44,24);
        for(int d=0;d<=8;d+=4)Line(4+d,h-13,13,h-4-d,0x65696E,.85f);
        Add("resize",0,h-20,22,20);
    }
    void Scrollbar(float x,float top,float height) {
        if(MaxScroll<=0)return;
        float size=Math.Max(16,height*height/(height+MaxScroll));
        Box(x,top+(height-size)*Scroll/MaxScroll,3,size,1.5f,0x565D66);
    }
}
}
