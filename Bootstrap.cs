using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Token 悬浮球")]
[assembly: AssemblyProduct("Token Float for Windows")]
[assembly: AssemblyDescription("Local token usage meter • Windows port of sixiaohanle/token-float 0.8.1")]
[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace TokenFloat {
internal static class Bootstrap {
    internal static Stream Resource(string key) {
        return typeof(Bootstrap).Assembly.GetManifestResourceStream(key);
    }
    internal static void Setup() {
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs args) {
            string name=new AssemblyName(args.Name).Name;
            if(name.EndsWith(".resources",StringComparison.Ordinal))return null;
            foreach(var a in AppDomain.CurrentDomain.GetAssemblies())
                if(a.GetName().Name==name)return a;
            using(Stream stream=Resource("lib."+name+".dll")) {
                if(stream==null)return null;
                using(var r=new BinaryReader(stream))return Assembly.Load(r.ReadBytes((int)stream.Length));
            }
        };
    }
#if !CHECKS
    [STAThread] static void Main(){
        Setup();
        try {Start();}
        catch(Exception ex){MessageBox.Show("启动失败（1.0.1）\n"+ex.Message,"Token 悬浮球");}
    }
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    static void Start(){
        bool own;
        using(var guard=new Mutex(true,@"Local\TokenFloat_Win_18AB5D31",out own)) {
            if(!own){ MessageBox.Show("悬浮球已在运行，请查看桌面或任务栏托盘。","Token 悬浮球"); return; }
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var app=new Desktop())Application.Run(app);
            GC.KeepAlive(guard);
        }
    }
#endif
}
}
