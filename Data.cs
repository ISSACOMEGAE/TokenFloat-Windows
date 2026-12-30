using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Newtonsoft.Json;

namespace TokenFloat {
internal class Options {
    public bool Cat = true, Chinese = false;
    public int Placement = 2, X = int.MinValue, Y, Width = 336, Height = 484;
    public bool[] Enabled = {true,true,true}, Shown = {true,true,true};
    public string[] Paths = {"","",""};
    internal static readonly string[] Names = {"Codex","Claude Code","Antigravity"};
    internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TokenFloatWin");
    internal static readonly string FileName = Path.Combine(Folder,"settings.json");

    internal string Home(int i) {
        string path = Paths[i];
        if (String.IsNullOrWhiteSpace(path) && i<2)
            path = Environment.GetEnvironmentVariable(i==0 ? "CODEX_HOME" : "CLAUDE_CONFIG_DIR");
        if (String.IsNullOrWhiteSpace(path))
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                new[]{".codex",".claude",".gemini"}[i]);
        return Path.GetFullPath(path).TrimEnd(new char[] { Path.DirectorySeparatorChar });
    }
    internal string[] Roots() {
        var paths = new string[3];
        for(int i=0;i<3;i++) if(Enabled[i]) paths[i]=Home(i);
        return paths;
    }
    internal static Options Load() {
        try {
            var o = JsonConvert.DeserializeObject<Options>(File.ReadAllText(FileName));
            if(o != null && o.Paths.Length==3 && o.Enabled.Length==3 && o.Shown.Length==3 &&
                o.Placement>=0 && o.Placement<=2 && o.Width>=280 && o.Width<=620 && o.Height>=380 && o.Height<=760) {
                for(int i=0;i<3;i++) o.Home(i);
                return o;
            }
        } catch(Exception) { }
        return new Options();
    }
    internal void Save() {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FileName+".tmp",JsonConvert.SerializeObject(this,Formatting.Indented));
        if(File.Exists(FileName)) File.Replace(FileName+".tmp",FileName,null);
        else File.Move(FileName+".tmp",FileName);
    }
    internal string Count(long n) {
        if (Chinese && n>=10000) {
            string[] units={"亿","千万","百万","万"};
            double[] values={1e8,1e7,1e6,1e4};
            for(int i=0;i<4;i++) if(n>=values[i]) {
                double v=Math.Round(n/values[i],2,MidpointRounding.AwayFromZero);
                if(i>0 && v>=values[i-1]/values[i]) return "1"+units[i-1];
                return v.ToString("0.##",CultureInfo.InvariantCulture)+units[i];
            }
        }
        return n.ToString("N0",CultureInfo.InvariantCulture);
    }
    internal static string Speed(double v,bool tiny=false) {
        if(v<0 || Double.IsNaN(v) || Double.IsInfinity(v)) return "–";
        if(tiny && v>0 && v<1) return "<1";
        var ci=CultureInfo.InvariantCulture;
        if(v>=999500) return (v/1e6).ToString("0.#",ci)+"M";
        if(v>=999.5) return (v/1000).ToString(v>=10000?"0":"0.#",ci)+"K";
        return v.ToString(tiny?"0":"0.#",ci);
    }
}

internal sealed class Row {
    internal string Title, Model, Key, Response;
    internal DateTime Last, Output;
    internal bool Done;
    internal double Rate;
}
internal sealed class Feed {
    internal bool On, Found;
    internal int Files, Errors;
    internal List<Row> Rows = new List<Row>();
    internal SortedDictionary<DateTime,long> Days = new SortedDictionary<DateTime,long>();
    internal long Today { get { long n; return Days.TryGetValue(DateTime.Today,out n)?n:0; } }
    internal double Speed { get { return Sum(Rows,!Found); } }
    internal static double Sum(IEnumerable<Row> rows,bool unavailable) {
        bool waiting=false,any=false; double sum=0;
        foreach(var r in rows) if(!r.Done) {
            if(r.Rate>=0) { sum+=r.Rate; any=true; } else waiting=true;
        }
        return !any && (waiting || unavailable) ? -1 : sum;
    }
}
internal sealed class Snapshot {
    internal Feed[] Sources = {new Feed(),new Feed(),new Feed()};
    internal string Status="";
    internal bool Busy;
    internal long Today { get {return Sources.Sum(f=>f.Today);} }
    internal double Speed { get {return Feed.Sum(Sources.SelectMany(f=>f.Rows),!Sources.Any(f=>f.Found));} }
    internal SortedDictionary<DateTime,long> History(int provider) {
        var r=new SortedDictionary<DateTime,long>();
        for(int i=0;i<3;i++) if(provider<0 || provider==i)
            foreach(var pair in Sources[i].Days) {
                long n;r.TryGetValue(pair.Key,out n);r[pair.Key]=n+pair.Value;
            }
        return r;
    }
}

// Only our own ledger is opened read/write. External SQLite sources always use SQLITE_OPEN_READONLY.
internal sealed class Db : IDisposable {
    const string Lib="winsqlite3.dll";
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int size,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr stmt,int col);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern long sqlite3_column_int64(IntPtr stmt,int col);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_blob(IntPtr stmt,int col);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr stmt,int col);
    IntPtr db,st;
    internal Db(string file,bool own=false) {
        if(sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,own ? 6 : 1,IntPtr.Zero)!=0) {
            Dispose();throw new IOException("数据库无法打开");
        }
        sqlite3_busy_timeout(db,250);
    }
    internal long Num(int n) { return sqlite3_column_int64(st,n); }
    internal string Str(int n) { IntPtr p=sqlite3_column_text(st,n);if(p==IntPtr.Zero)return "";var b=new byte[sqlite3_column_bytes(st,n)]; Marshal.Copy(p,b,0,b.Length);return Encoding.UTF8.GetString(b); }
    internal byte[] Blob(int n) {
        IntPtr p=sqlite3_column_blob(st,n); int len=sqlite3_column_bytes(st,n);
        if(len<1 || len>65536 || p==IntPtr.Zero) return null;
        var b=new byte[len]; Marshal.Copy(p,b,0,len); return b;
    }
    internal void Run(string sql,Action read=null) {
        if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out st,IntPtr.Zero)!=0) throw new IOException("数据库结构不兼容");
        try {
            int rc;
            while((rc=sqlite3_step(st))==100) if(read!=null) read();
            if(rc!=101) throw new IOException("数据库忙或读写失败");
        } finally {sqlite3_finalize(st); st=IntPtr.Zero;}
    }
    public void Dispose(){ if(db!=IntPtr.Zero) sqlite3_close(db);db=IntPtr.Zero; }
}

internal sealed class Ledger : IDisposable {
    readonly Db db;
    readonly SHA256 sha=SHA256.Create();
    internal string Hash(string value) {
        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value)),0,16).Replace("-","");
    }
    internal Ledger(string path) {
        db=new Db(path,true);
        try {
            db.Run("CREATE TABLE IF NOT EXISTS usage (src TEXT, id TEXT, day INT, n INTEGER, turn TEXT, PRIMARY KEY(src,id)) WITHOUT ROWID");
            db.Run("CREATE TABLE IF NOT EXISTS covered (src TEXT, turn TEXT, PRIMARY KEY(src,turn)) WITHOUT ROWID");
            db.Run("CREATE TABLE IF NOT EXISTS scanned (file TEXT PRIMARY KEY, rev TEXT) WITHOUT ROWID");
        } catch {db.Dispose(); throw;}
    }
    internal void Transaction(Action work) {
        db.Run("BEGIN IMMEDIATE");
        try{work(); db.Run("COMMIT");} catch {db.Run("ROLLBACK");throw;}
    }
    // SQL text below interpolates only internal hex digests and validated integers.
    internal bool Known(string file, string rev) {
        bool found=false;
        db.Run("SELECT 1 FROM scanned WHERE file='"+Hash(file)+"' AND rev='"+Hash(rev)+"'",()=>found=true);
        return found;
    }
    internal void Finish(string file,string rev) {
        db.Run("INSERT OR REPLACE INTO scanned VALUES('"+Hash(file)+"','"+Hash(rev)+"')");
    }
    internal void Cover(string src,string turn) {
        db.Run("INSERT OR IGNORE INTO covered VALUES('"+src+"','"+Hash(turn)+"')");
    }
    internal void Record(string src,string key,DateTime time,long n,string legacy=null) {
        if(n<=0 || n>1000000000000L || time.Year<2000 || time>DateTime.UtcNow.AddMinutes(5))return;
        string id=Hash(key);
        string day=time.ToLocalTime().ToString("yyyyMMdd",CultureInfo.InvariantCulture);
        string group=legacy==null?"NULL":"'"+Hash(legacy)+"'";
        string where=" WHERE src='"+src+"' AND id='"+id+"'";
        db.Run("INSERT OR IGNORE INTO usage VALUES('"+src+"','"+id+"',"+day+","+n+","+group+")");
        db.Run("UPDATE usage SET n=max(n,"+n+"),day=min(day,"+day+")"+where+" AND (n<"+n+" OR day>"+day+")");
    }
    internal SortedDictionary<DateTime,long> Read(string src) {
        var r=new SortedDictionary<DateTime,long>();
        db.Run("SELECT day,sum(n) FROM usage u WHERE src='"+src+"' AND (turn IS NULL OR NOT EXISTS "+
            "(SELECT 1 FROM covered c WHERE c.src=u.src AND c.turn=u.turn)) GROUP BY day",delegate{
                DateTime d;
                if(DateTime.TryParseExact(db.Str(0),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d))
                    r[d]=db.Num(1);
            });
        return r;
    }
    public void Dispose(){db.Dispose();sha.Dispose();}
}
}
