using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;

namespace TokenFloat {
internal sealed partial class Face {
    static readonly string[] Tabs={"常规","数据来源","用量统计","关于"};
    void Settings() {
        Box(0,0,145,h,0,Soft);
        Bolt(17,19);
        Text("Token",60,15,80,24,14,White,true);Text("悬浮球",60,37,80,18,11,Muted);
        for(int i=0;i<4;i++){
            float y=82+i*43;
            if(Tab==i || Hover=="tab"+i)Box(10,y,124,36,8,Tab==i?0x2F4644:0x30343B);
            int c=Tab==i?Mint:0xC0C7D0;
            float cx=32,cy=y+18;
            if(i==0){
                for(int j=-1;j<=1;j++){Line(cx-7,cy+j*5,cx+7,cy+j*5,c,1.2f);Box(cx+(j==0?2:-5),cy+j*5-2,4,4,2,c);}
            } else if(i==1){
                Box(cx-7,cy-6,14,12,2,Soft,c);
                Line(cx-4,cy-2,cx+4,cy-2,c);Line(cx-4,cy+2,cx+1,cy+2,c);
            } else if(i==2){
                for(int j=0;j<3;j++)Box(cx-7+j*5,cy-j*3,3,6+j*3,1,c);
            } else {Box(cx-7,cy-7,14,14,7,Soft,c);Text("i",cx-5,cy-9,10,17,11,c,true,1,true);}
            Text(Tabs[i],51,y,79,35,13,c,Tab==i);Add("tab"+i,10,y,124,36);
        }
        Text("Windows  ·  1.0.1",18,h-43,116,22,11,Muted);
        Text(Tabs[Tab],170,17,w-190,33,20,White,true);
        if(Message!="" || S.Status!="")Text(Message!=""?Message:S.Status,280,19,w-305,28,11,0xF2C581,false,2,false,true);
        if(Tab==0)General();
        if(Tab==1)Paths();
        if(Tab==2)History();
        if(Tab==3)About();
    }
    void Toggle(string tag,bool on,float x,float y) {
        Box(x,y,36,20,10,on?0x549F8E:0x525965,Hover==tag?White:-1);
        Box(x+(on?18:2),y+2,16,16,8,White);
        Add(tag,x-8,y-6,52,32);
    }
    void General() {
        float x=170,c=w-x-24;
        Box(x,67,c,203,12,Card);
        string[] labels={"显示位置","猫咪动画","登录时启动","用量数字"};
        for(int i=0;i<4;i++){
            Text(labels[i],x+16,67+i*51,145,50,13);
            if(i<3)Line(x+16,117+i*51,w-40,117+i*51,0x363A40);
        }
        for(int i=0;i<3;i++)Button("place"+i,new[]{"悬浮球","系统托盘","两处同时"}[i],w-283+i*82,78,78,28,O.Placement==i,12);
        Toggle("cat",O.Cat,w-77,133);Toggle("startup",Startup,w-77,184);
        Button("full","完整数字",w-208,230,82,27,!O.Chinese,12);Button("unit","中文单位",w-122,230,82,27,O.Chinese,12);
        Text("展开面板显示",x,285,c,27,13,White,true);
        Box(x,319,c,138,12,Card);
        for(int i=0;i<3;i++){
            float y=319+46*i;
            Dot(x+17,y+23,i,7);Text(Options.Names[i],x+34,y,c-120,46,13,O.Enabled[i]?White:Muted);
            if(O.Enabled[i])Toggle("show"+i,O.Shown[i],w-77,y+13);
            else Text("来源已停用",w-134,y,92,46,11,Muted,false,2);
            if(i<2)Line(x+16,y+46,w-40,y+46,0x363A40);
        }
        Text("隐藏某一项后，总速率和今日累计仍包含该来源。",x,465,c,24,11,Muted);
    }
    void Paths() {
        float x=170,c=w-x-24;
        Text("选择工具的主目录或会话目录。关闭来源后，程序会停止读取对应日志。",x,52,c,21,11,Muted,false,0,false,true);
        for(int i=0;i<3;i++){
            float y=86+i*119;Feed f=S.Sources[i];
            Box(x,y,c,108,11,Card);
            Dot(x+16,y+22,i,7);Text(Options.Names[i],x+31,y+6,146,30,14,White,true);
            Toggle("on"+i,O.Enabled[i],w-77,y+13);
            string path=O.Home(i);
            Text(path,x+16,y+38,c-32,23,11.5f,0xCBD3DE);
            Add("pick"+i,x+12,y+38,c-24,23,path);
            string status=!O.Enabled[i]?"已停用":S.Busy?"统计中…":!f.Found?"未找到会话目录":
                f.Files+" 个文件"+(f.Errors>0?"  ·  "+f.Errors+" 个未完整读取":"");
            Text(status,x+16,y+67,c-187,27,11,f.Errors>0?0xE7B678:f.Found?Mint:Muted);
            Button("reset"+i,"恢复默认",w-192,y+67,70,26);
            Button("pick"+i,"选择目录",w-116,y+67,76,26);
        }
        Button("scan","重新扫描",w-126,452,102,31,true,12);
        Text("统计保存在本机，重复扫描会自动去重。",x,454,c-108,26,11,Muted);
    }
    void About() {
        float x=170,c=w-x-24;
        Box(x,67,c,122,12,Card);
        g.DrawIcon(art.Icon,new Rectangle((int)x+24,111,32,32));
        Text("Token 悬浮球",x+78,87,c-100,37,22,White,true);
        Text("Windows 版  1.0.1",x+79,123,c-100,24,13,Mint);
        Text("移植自 sixiaohanle/token-float  v0.8.1",x+79,146,c-90,23,11,Muted);
        string[] heads={"使用方法","统计口径","隐私与许可"};
        string[] body={"单击悬浮球展开，拖动可移位。右键打开快捷菜单。","速率仅计算输出，今日用量包含输入和输出。日志更新可能有延迟。","仅读取本机日志，无需密钥。原项目和移植版均采用 MIT 许可。"};
        for(int i=0;i<3;i++){
            Text(heads[i],x,212+i*72,c,22,13,White,true);
            Text(body[i],x,238+i*72,c,21,11.5f,Muted,false,0,false,true);
        }
        Text("本机数据目录",x,437,c,22,13,White,true);
        Text(Options.Folder,x,462,c,23,11,Muted,false,0,false,true);
        Add("local",x,461,c,25,Options.Folder);
    }
    static readonly int[] levels={0x353538,0x233E59,0x265478,0x286C98,0x2C84B8,0x339BD4,0x40AFE8,0x59BDF2,0x74CBFA,0x91D8FF,0xB4E5FF};
    internal const int Cols=26;
    internal int Oldest;
    static DateTime Monday(DateTime d) {return d.AddDays(-((int)d.DayOfWeek+6)%7);}
    void History(){
        float x=170,c=w-x-24;
        float seg=(c-12)/4;
        for(int i=-1;i<3;i++)Button("filter"+(i+1),i<0?"总共":Options.Names[i],x+(seg+4)*(i+1),59,seg,27,Filter==i,11.5f);
        var data=S.History(Filter);var today=DateTime.Today;
        long total=data.Values.Sum();
        Text(O.Count(total)+" token",x,93,c*.6f,34,21,White,true,0,false,true);
        Text(data.Count+" 个记录日",x+c*.6f,98,c*.4f,25,11,Muted,false,2);
        Box(x,136,c,227,12,Card);
        for(int i=0;i<3;i++)Button("mode"+i,new[]{"每日","每周","累计"}[i],x+13+i*53,147,48,24,Mode==i);
        Arrow("back",w-96,147,-1);Arrow("next",w-63,147,1);
        Oldest=data.Count==0?0:Math.Max(0,(Monday(today)-Monday(data.Keys.First())).Days/7-Cols+1);
        WeeksAgo=Math.Max(0,Math.Min(WeeksAgo,Oldest));
        var first=Monday(today).AddDays(-7*(Cols-1+WeeksAgo));
        var end=first.AddDays(7*Cols-1);if(end>today)end=today;
        string range=first.ToString("yyyy.MM.dd")+" – "+end.ToString("yyyy.MM.dd");
        Text(range,x+171,147,c-250,24,10,Muted,false,2,true,true);
        float sx=x+45,sy=203,dx=(c-59)/Cols,dy=16;
        if(Mode!=1)for(int d=0;d<7;d+=2)Text(new[]{"一","三","五","日"}[d/2],x+13,sy-2+dy*d,21,16,10,Muted,false,1);
        long peak=1;long running=data.Where(e=>e.Key<first).Sum(e=>e.Value);
        var daily=new long[Cols*7];var week=new long[Cols];
        for(int k=0;k<daily.Length;k++){
            long n;data.TryGetValue(first.AddDays(k),out n);running+=n;
            daily[k]=Mode==2?running:n;week[k/7]+=n;
            peak=Math.Max(peak,Mode==1?week[k/7]:daily[k]);
        }
        string caption=data.Count==0?"暂无记录，请检查数据来源":Mode==1?"悬停查看每周用量":"悬停查看用量，滚轮切换日期";
        long value=-1;float lastLabel=-100;
        for(int j=0;j<Cols;j++){
            DateTime start=first.AddDays(j*7);float left=sx+j*dx;
            if((j==0 || start.Day<=7) && left-lastLabel>32 && j<Cols-1){
                Text(start.Month+"月",left,177,39,20,10,Muted);lastLabel=left;
            }
            for(int d=0;d<(Mode==1?1:7);d++){
                DateTime day=start.AddDays(d);if(day>today)continue;
                long n=Mode==1?week[j]:daily[j*7+d];
                int level=n==0?0:Math.Max(1,(int)Math.Ceiling(Math.Sqrt((double)n/peak)*10));
                string tag="cell"+(j*7+d);
                float y=sy+d*dy,height=13;
                if(Mode==1){
                    Box(left,y,dx-3,109,3,0x32353B);
                    height=n==0?2:Math.Max(4,109*(float)n/peak);y+=109-height;
                }
                Box(left,y,dx-3,height,2.5f,levels[level],Hover==tag?White:-1);
                Add(tag,left,Mode==1?sy:y,dx,Mode==1?109:dy);
                if(Hover==tag) {
                    value=n;
                    caption=Mode==1?day.ToString("yyyy.MM.dd")+" – "+(day.AddDays(6)>today?today:day.AddDays(6)).ToString("MM.dd"):
                        (Mode==2?"截至 ":"")+day.ToString("yyyy.MM.dd");
                }
            }
        }
        Text(caption,x+15,322,c-193,29,11,Muted);
        if(value>=0)Text(O.Count(value)+" token",w-223,322,183,29,12,White,true,2,false,true);
        else {
            Text("少",w-195,322,20,29,10,Muted);
            for(int i=0;i<11;i++)Box(w-175+i*11,332,9,9,2,levels[i]);
            Text("多",w-51,322,18,29,10,Muted);
        }
        float top=377,visible=h-top-13;
        MaxScroll=Math.Max(0,data.Count*32-(int)visible);Scroll=Math.Min(Scroll,MaxScroll);
        if(data.Count==0) {
            Text("首次扫描完成后，这里会显示每日记录。",x,top+4,c,30,12,Muted);
            Button("paths","数据来源",x,top+46,94,28,true);return;
        }
        var back=g.Save();g.SetClip(new RectangleF(x,top,c,visible));float py=top-Scroll;
        foreach(var kv in data.Reverse()){
            if(py>h-10)break;
            if(py+32>top){
                Text(kv.Key.ToString("yyyy-MM-dd"),x+4,py,142,30,12,Muted,false,0,true);
                Text(O.Count(kv.Value)+" token",x+145,py,c-160,30,12,White,true,2,false,true);
                Line(x+4,py+31,x+c-13,py+31,0x2B3036);
            }
            py+=32;
        }
        g.Restore(back);Scrollbar(w-27,top,visible);
    }
}
}
