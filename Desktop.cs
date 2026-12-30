using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TokenFloat {
internal sealed class Desktop : ApplicationContext {
    internal readonly Options O=Options.Load();
    readonly Art art=new Art();
    readonly Watcher watch;
    readonly Bubble bubble;
    readonly NotifyIcon tray=new NotifyIcon();
    internal readonly ContextMenuStrip Menu=new ContextMenuStrip();
    readonly Timer timer=new Timer();
    Preferences prefs;
    bool warned,quitting;
    internal Desktop(){
        watch=new Watcher(O);
        bubble=new Bubble(this,art);
        bubble.FormClosed+=(s,e)=>{if(!quitting)ExitThread();};
        Menu.Items.Add("展开面板",null,(s,e)=>bubble.OpenPanel());
        Menu.Items.Add("用量统计",null,(s,e)=>Settings(2));
        Menu.Items.Add("设置",null,(s,e)=>Settings(0));
        Menu.Items.Add(new ToolStripSeparator());
        Menu.Items.Add("退出",null,(s,e)=>Quit());
        tray.Icon=art.Icon;tray.Text="Token 悬浮球";tray.ContextMenuStrip=Menu;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)bubble.OpenPanel();};
        Apply(false,false);
        timer.Tick+=Tick;timer.Interval=300;timer.Start();
    }
    Icon numbers;
    string previousRate;
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr hIcon);
    void UpdateTray(double rate) {
        string key=tray.Visible && rate>0 ? Options.Speed(rate,true) : "";
        if(previousRate==key)return;
        previousRate=key;
        Icon next=null;
        if(key!=""){
            using(var b=new Bitmap(32,32))
            using(var g=Graphics.FromImage(b))
            using(var fill=new SolidBrush(Face.Col(0x8ACAB8)))
            using(var ink=new SolidBrush(Face.Col(0x122126)))
            using(var path=Face.Round(0,0,32,32,7))
            using(var fmt=new StringFormat(StringFormat.GenericTypographic)) {
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.FillPath(fill,path);
                fmt.Alignment=fmt.LineAlignment=StringAlignment.Center;fmt.FormatFlags|=StringFormatFlags.NoWrap;
                g.DrawString(key,art.Font(key.Length<=2?24:key.Length==3?17:12,true,true),ink,new RectangleF(0,0,32,32),fmt);
                IntPtr native=b.GetHicon();
                try{using(var tmp=Icon.FromHandle(native))next=(Icon)tmp.Clone();}
                finally{DestroyIcon(native);}
            }
        }
        tray.Icon=next??art.Icon;
        if(numbers!=null)numbers.Dispose();
        numbers=next;
    }
    void Tick(object sender,EventArgs e){
        Snapshot s=watch.State;
        bool active=bubble.UpdateState(s);
        if(prefs!=null && !prefs.IsDisposed)prefs.UpdateState(s);
        UpdateTray(s.Speed);
        string tip=Options.Speed(s.Speed,true)+" T/s  ·  今日 "+O.Count(s.Today)+" token";
        if(tip!=tray.Text)tray.Text=tip;
        int ms=active?16:300;if(timer.Interval!=ms)timer.Interval=ms;
    }
    internal void Apply(bool restart,bool save=true) {
        if(restart)watch.Restart(O,false);
        tray.Visible=O.Placement!=0;
        bubble.Collapse();
        if(save)Save();
    }
    internal void Save(){
        try{O.Save();}
        catch(Exception){if(!warned){warned=true;MessageBox.Show("设置未能写入本地文件，本次更改只在退出前有效。","Token 悬浮球");}}
    }
    internal void Scan(){watch.Restart(O,true);}
    internal void Settings(int tab) {
        bubble.Collapse();
        if(prefs==null || prefs.IsDisposed)prefs=new Preferences(this,art);
        prefs.Go(tab);prefs.UpdateState(watch.State);
        prefs.Show();prefs.WindowState=FormWindowState.Normal;prefs.Activate();
    }
    internal void Quit(){
        quitting=true;timer.Stop();tray.Visible=false;
        if(prefs!=null)prefs.Close();bubble.Close();ExitThread();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            timer.Dispose();tray.Dispose();if(numbers!=null)numbers.Dispose();Menu.Dispose();bubble.Dispose();
            if(prefs!=null)prefs.Dispose();
            watch.Dispose();art.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal abstract class PaintWindow : Form {
    protected readonly Face face;
    protected readonly Desktop app;
    protected readonly Options opt;
    protected float scale;
    protected readonly ToolTip hint=new ToolTip{ShowAlways=true,InitialDelay=450,ReshowDelay=200};
    string tooltip;
    protected PaintWindow(Desktop app,Art art){
        this.app=app;opt=app.O;face=new Face(art,opt);
        Icon=art.Icon;Text="Token 悬浮球";AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        using(var screen=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Max(1,screen.DpiX/96f);
        BackColor=Face.Col(Face.Bg);
    }
    protected int Px(float n){return (int)Math.Round(n*scale);}
    protected Hit Target(Point p){return face.At(p.X/scale,p.Y/scale);}
    protected virtual void DrawNow(){Invalidate();}
    protected override void OnMouseMove(MouseEventArgs e){
        var hit=Target(e.Location);
        string tag=hit==null?"":hit.Tag;
        string tip=hit==null?"":hit.Tip??"";
        if(tooltip!=tip){tooltip=tip;hint.SetToolTip(this,tip);}
        Cursor=tag=="resize"?Cursors.SizeNESW:tag==""||tag=="row"||tag.StartsWith("cell")?Cursors.Default:Cursors.Hand;
        if(tag!=face.Hover){face.Hover=tag;DrawNow();}
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e){face.Hover="";DrawNow();base.OnMouseLeave(e);}
    protected override void OnMouseWheel(MouseEventArgs e){
        face.Scroll=Math.Max(0,Math.Min(face.MaxScroll,face.Scroll-Math.Sign(e.Delta)*52));
        face.Hover="";DrawNow();base.OnMouseWheel(e);
    }
    protected override void Dispose(bool disposing){if(disposing)hint.Dispose();base.Dispose(disposing);}
}

internal sealed class Bubble : PaintWindow {
    bool expanded,dragging,pressed,resizing,simple;
    Point origin,down;
    Rectangle initial;
    string pressedTag;
    readonly Stopwatch clock=Stopwatch.StartNew();
    double lastTime;
    int CompactW {get{return Px(opt.Cat?114:70);}}
    internal Bubble(Desktop app,Art art):base(app,art) {
        ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;TopMost=true;
        var r=Screen.PrimaryScreen.WorkingArea;
        origin=opt.X==int.MinValue?new Point(r.Right-Px(18)-CompactW,r.Top+Px(88)):new Point(opt.X,opt.Y);
        KeyPreview=true;
    }
    protected override CreateParams CreateParams {
        get {var p=base.CreateParams;p.ExStyle|=0x80;if(!simple)p.ExStyle|=0x80000;return p;}
    }
    protected override bool ShowWithoutActivation {get{return !expanded;}}
    static int Limit(int x,int lo,int hi){return Math.Max(lo,Math.Min(hi,x));}
    static Point Inside(Point p,Size size,Rectangle area) {
        return new Point(Limit(p.X,area.Left+4,area.Right-size.Width-4),Limit(p.Y,area.Top+4,area.Bottom-size.Height-4));
    }
    void Place(Rectangle rect) {
        Bounds=rect;
        if(!Visible)Show();
        DrawNow();
    }
    internal void Collapse() {
        expanded=false;pressed=dragging=resizing=false;
        if(opt.Placement==1){Hide();return;}
        var size=new Size(CompactW,Px(32));
        origin=Inside(origin,size,Screen.FromPoint(origin).WorkingArea);
        Place(new Rectangle(origin,size));
    }
    internal void OpenPanel(){
        if(expanded){Activate();return;}
        bool trayOnly=opt.Placement==1;
        var area=Screen.FromPoint(trayOnly?Cursor.Position:origin).WorkingArea;
        var size=new Size(Math.Min(area.Width-8,Px(opt.Width)),Math.Min(area.Height-8,Px(opt.Height)));
        var p=trayOnly?new Point(area.Right-size.Width-10,area.Bottom-size.Height-10):
            new Point(origin.X+CompactW-size.Width,origin.Y);
        expanded=true;face.Scroll=0;face.Hover="";hint.SetToolTip(this,"");
        Place(new Rectangle(Inside(p,size,area),size));Activate();
    }
    protected override void OnDeactivate(EventArgs e){
        base.OnDeactivate(e);
        if(expanded && !app.Menu.Visible && !IsDisposed && !Disposing)Collapse();
    }
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape)Collapse();base.OnKeyDown(e);}
    internal bool UpdateState(Snapshot s) {
        bool changed=s!=face.S;face.S=s;
        double now=clock.Elapsed.TotalSeconds,dt=now-lastTime;lastTime=now;
        bool animate=!expanded && Visible && opt.Cat && (s.Speed>0 || face.Cat.Phase!=0);
        if(animate)face.Cat.Advance(dt,s.Speed);
        if(animate || changed)DrawNow();
        return animate && face.Cat.Phase!=0;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){app.Menu.Show(this,e.Location);return;}
        if(e.Button!=MouseButtons.Left)return;
        var hit=Target(e.Location);pressedTag=hit==null?"":hit.Tag;
        down=Cursor.Position;initial=Bounds;pressed=true;dragging=false;resizing=pressedTag=="resize";Capture=true;
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if(!pressed){base.OnMouseMove(e);return;}
        var p=Cursor.Position;int dx=p.X-down.X,dy=p.Y-down.Y;
        if(!dragging && Math.Abs(dx)+Math.Abs(dy)<Px(4))return;
        if(expanded && !resizing && (down.Y-initial.Top>Px(53) || pressedTag!=""))return;
        dragging=true;
        if(resizing) {
            var a=Screen.FromRectangle(initial).WorkingArea;
            int w=Limit(initial.Width-dx,Px(280),Math.Min(Px(620),initial.Right-a.Left-4));
            int h=Limit(initial.Height+dy,Px(380),Math.Min(Px(760),a.Bottom-initial.Top-4));
            Bounds=new Rectangle(initial.Right-w,initial.Top,w,h);DrawNow();
        } else {
            Location=Inside(new Point(initial.X+dx,initial.Y+dy),Size,Screen.FromPoint(p).WorkingArea);
        }
    }
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture && Control.MouseButtons!=MouseButtons.None)pressed=false;base.OnMouseCaptureChanged(e);}
    protected override void OnMouseUp(MouseEventArgs e) {
        if(e.Button!=MouseButtons.Left || !pressed)return;
        pressed=false;Capture=false;
        if(dragging){
            if(resizing){
                opt.Width=Limit((int)Math.Round(Width/scale),280,620);
                opt.Height=Limit((int)Math.Round(Height/scale),380,760);
            } else {
                origin=expanded?new Point(Right-CompactW,Top):Location;
                opt.X=origin.X;opt.Y=origin.Y;
            }
            app.Save();return;
        }
        var hit=Target(e.Location);if(hit==null||hit.Tag!=pressedTag)return;
        switch(hit.Tag){
            case "expand":OpenPanel();break;
            case "shrink":Collapse();break;
            case "history":app.Settings(2);break;
            case "settings":app.Settings(0);break;
            case "paths":app.Settings(1);break;
            case "quit":app.Quit();break;
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        if(simple)face.Paint(e.Graphics,Width/scale,Height/scale,scale,expanded?1:0);
    }
    protected override void DrawNow(){
        if(!Visible || IsDisposed || !IsHandleCreated || Width<1 || Height<1)return;
        if(!simple) {
            using(var b=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb)) {
                using(var g=Graphics.FromImage(b))face.Paint(g,Width/scale,Height/scale,scale,expanded?1:0);
                if(Layer.ShowBitmap(Handle,Location,b))return;
            }
            simple=true;DoubleBuffered=true;RecreateHandle();
        }
        using(var shape=Face.Round(0,0,Width,Height,Px(expanded?17:16)))Region=new Region(shape);
        Invalidate();
    }
}

// Per-pixel alpha prevents a black halo on the curved edges.
internal static class Layer {
    [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend { public byte Op,Flags,Alpha,Format; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr target,ref Point where,
        ref Size size,IntPtr memory,ref Point start,int key,ref Blend blend,int flags);
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    internal static bool ShowBitmap(IntPtr h,Point position,Bitmap bitmap) {
        IntPtr mem=CreateCompatibleDC(IntPtr.Zero);
        IntPtr pixels=IntPtr.Zero,old=IntPtr.Zero;
        try {
            pixels=bitmap.GetHbitmap(Color.FromArgb(0));old=SelectObject(mem,pixels);
            Size size=bitmap.Size;Point start=Point.Empty;
            var blend=new Blend{Alpha=255,Format=1};
            return UpdateLayeredWindow(h,IntPtr.Zero,ref position,ref size,mem,ref start,0,ref blend,2);
        } finally {if(old!=IntPtr.Zero)SelectObject(mem,old);if(pixels!=IntPtr.Zero)DeleteObject(pixels);DeleteDC(mem);}
    }
}

internal sealed class Preferences : PaintWindow {
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run",NameKey="TokenFloatWin";
    internal Preferences(Desktop app,Art a):base(app,a){
        Text="Token 悬浮球 · 设置";
        DoubleBuffered=true;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
        scale=Math.Min(scale,Math.Min((screen.Width-36)/704f,(screen.Height-82)/512f));
        ClientSize=new Size(Px(704),Px(512));
        Location=new Point(screen.Left+(screen.Width-Width)/2,screen.Top+(screen.Height-Height)/2);
        try{using(var k=Registry.CurrentUser.OpenSubKey(Key))face.Startup=k!=null&&(string)k.GetValue(NameKey)=="\""+Application.ExecutablePath+"\"";}catch{}
        KeyPreview=true;
    }
    internal void UpdateState(Snapshot s){if(face.S!=s){face.S=s;Invalidate();}}
    internal void Go(int tab){face.Tab=tab;face.Scroll=0;face.Hover=face.Message="";Invalidate();}
    protected override void OnPaint(PaintEventArgs e){face.Paint(e.Graphics,704,512,scale,2);}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape)Close();base.OnKeyDown(e);}
    protected override void OnMouseWheel(MouseEventArgs e){
        if(face.Tab==2 && e.Y<Px(365)) {
            face.WeeksAgo+=Math.Sign(e.Delta)*4;Invalidate();
        } else base.OnMouseWheel(e);
    }
    void SetStartup() {
        try {using(var k=Registry.CurrentUser.CreateSubKey(Key)){
            if(face.Startup)k.DeleteValue(NameKey,false);
            else k.SetValue(NameKey,"\""+Application.ExecutablePath+"\"");
            face.Startup=!face.Startup;
        }} catch {face.Message="无法更改登录启动项";}
    }
    protected override void OnMouseClick(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        var hit=Target(e.Location);if(hit==null)return;
        string tag=hit.Tag;face.Message="";
        int i=tag[tag.Length-1]-'0';
        bool save=false,restart=false;
        if(tag.StartsWith("tab"))Go(i);
        else if(tag.StartsWith("place")){opt.Placement=i;save=true;}
        else if(tag.StartsWith("show")){opt.Shown[i]=!opt.Shown[i];save=true;}
        else if(tag.StartsWith("on")){opt.Enabled[i]=!opt.Enabled[i];save=restart=true;}
        else if(tag.StartsWith("pick")){
            using(var picker=new FolderBrowserDialog{Description="请选择 "+Options.Names[i]+" 的主目录或会话目录",ShowNewFolderButton=false}) {
                if(Directory.Exists(opt.Home(i)))picker.SelectedPath=opt.Home(i);
                if(picker.ShowDialog(this)==DialogResult.OK) {
                    if(picker.SelectedPath.Length<=3 || picker.SelectedPath.StartsWith(@"\\"))face.Message="请选择本机的具体目录";
                    else {opt.Paths[i]=picker.SelectedPath;opt.Enabled[i]=true;save=restart=true;}
                }
            }
        }
        else if(tag.StartsWith("reset")){opt.Paths[i]="";save=restart=true;}
        else if(tag.StartsWith("filter")){face.Filter=i-1;face.Scroll=face.WeeksAgo=0;}
        else if(tag.StartsWith("mode"))face.Mode=i;
        else switch(tag){
            case "cat":opt.Cat=!opt.Cat;save=true;break;
            case "unit":case "full":opt.Chinese=tag=="unit";save=true;break;
            case "startup":SetStartup();break;
            case "paths":Go(1);break;
            case "back":face.WeeksAgo+=13;break;
            case "next":face.WeeksAgo-=13;break;
            case "scan":app.Scan();break;
        }
        if(save)app.Apply(restart);
        Invalidate();
    }
}
}
