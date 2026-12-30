using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Diagnostics;
using ZstdSharp;

namespace TokenFloat {
internal sealed class Scanner : IDisposable {
    sealed class Entry {
        internal string Rev;internal long Size;
        internal Transcript Log;
        internal bool Bad;
        internal DateTime Retry;
    }
    sealed class Item {
        internal int Provider;internal string Path,Key,Rev; internal long Size;internal bool Packed;internal DateTime Changed;
    }
    readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
    readonly Ledger db;
    readonly string[] roots,src=new string[3];
    readonly byte[] buffer=new byte[128*1024];
    readonly Dictionary<string,string> titles=new Dictionary<string,string>();
    DateTime indexUpdated, titleRefresh;
    readonly Feed[] feeds={new Feed(),new Feed(),new Feed()};
    internal Scanner(string[] paths,Ledger ledger) {
        roots=paths;db=ledger;
        for(int i=0;i<3;i++) if(roots[i]!=null) {
            src[i]=db.Hash(i+"|"+roots[i].ToUpperInvariant());
            feeds[i].On=true;feeds[i].Days=db.Read(src[i]);
        }
    }
    static IEnumerable<string> Folders(string home,int i) {
        string leaf=Path.GetFileName(home);
        string[] names=i==0?new[]{"sessions","archived_sessions"}:i==1?new[]{"projects"}:
            new[]{"conversations","antigravity/conversations","antigravity-ide/conversations"};
        if(names.Contains(leaf,StringComparer.OrdinalIgnoreCase)) {yield return home;yield break;}
        foreach(string name in names)yield return Path.Combine(home,name);
    }
    void Gather(List<Item> items,string dir,int i,int depth) {
        try {
            if(depth>16 || !Directory.Exists(dir) || (new DirectoryInfo(dir).Attributes&FileAttributes.ReparsePoint)!=0)return;
            feeds[i].Found=true;
            foreach(FileSystemInfo fs in new DirectoryInfo(dir).EnumerateFileSystemInfos()) {
                if((fs.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                if(fs is DirectoryInfo){if(i!=2)Gather(items,fs.FullName,i,depth+1);continue;}
                var f=(FileInfo)fs;bool packed=i==0 && f.Name.EndsWith(".jsonl.zst",StringComparison.OrdinalIgnoreCase);
                if(!packed && !String.Equals(f.Extension,i==2?".db":".jsonl",StringComparison.OrdinalIgnoreCase))continue;
                DateTime modified=f.LastWriteTimeUtc;
                string rev=f.Length+":"+modified.Ticks;
                if(i==2) {
                    var wal=new FileInfo(f.FullName+"-wal");
                    if(wal.Exists){rev+=":"+wal.Length+":"+wal.LastWriteTimeUtc.Ticks;if(wal.LastWriteTimeUtc>modified)modified=wal.LastWriteTimeUtc;}
                }
                items.Add(new Item {Path=f.FullName,Provider=i,Size=f.Length,Changed=modified,Packed=packed,
                    Rev=rev,Key=src[i]+"|"+f.FullName});
                feeds[i].Files++;
            }
        } catch(IOException) {feeds[i].Errors++;} catch(UnauthorizedAccessException){feeds[i].Errors++;}
    }
    // Advance only to a complete newline. An unfinished JSON record will be retried on append.
    void Read(Stream stream,Transcript tr,long limit,bool packed) {
        const int max=8*1024*1024;
        using(var line=new MemoryStream(8192)) {
            bool skip=false;
            long pos=tr.Offset;
            while(pos<limit) {
                int len=stream.Read(buffer,0,(int)Math.Min(buffer.Length,limit-pos));if(len==0)break;
                int from=0;
                while(from<len) {
                    int e=Array.IndexOf(buffer,(byte)10,from,len-from);
                    int count=(e<0?len:e)-from;
                    if(!skip && line.Length+count>max){skip=true;tr.Invalid++;}
                    if(e<0 || line.Length>0) {
                        if(!skip)line.Write(buffer,from,count);
                        if(e<0)break;
                        if(!skip)tr.Consume(Encoding.UTF8.GetString(line.GetBuffer(),0,(int)line.Length));
                    } else if(!skip && count>0) tr.Consume(Encoding.UTF8.GetString(buffer,from,count));
                    from=e+1; tr.Offset=pos+from;
                    line.SetLength(0);skip=false;
                }
                pos+=len;
            }
            if(packed && pos>=limit) throw new InvalidDataException("归档解压超出限制");
            if(!skip && line.Length>0) {
                // JSONL writers normally include LF. Accept a valid final object in a closed file.
                string tail=Encoding.UTF8.GetString(line.GetBuffer(),0,(int)line.Length).TrimEnd((char[])null);
                if(tail.EndsWith("}",StringComparison.Ordinal)) {
                    try {Transcript.Parse(tail);tr.Consume(tail);tr.Offset=pos;}
                    catch(Newtonsoft.Json.JsonException){if(packed)tr.Invalid++;}
                } else if(packed)tr.Invalid++;
            }
        }
    }
    void Update(Item item,bool force) {
        Entry prior;
        entries.TryGetValue(item.Key,out prior);
        if(prior!=null && prior.Rev==item.Rev && !force && prior.Retry>DateTime.UtcNow){if(prior.Bad)feeds[item.Provider].Errors++;return;}
        if(!force && prior==null && (item.Packed || item.Changed<DateTime.UtcNow.AddMinutes(-21)) && db.Known(item.Key,item.Rev)) {
            entries[item.Key]=new Entry { Rev=item.Rev,Size=item.Size,Retry=DateTime.MaxValue };return;
        }
        bool append=!force && item.Provider!=2 && !item.Packed && prior!=null && prior.Log!=null && item.Size>prior.Size;
        Transcript tr=append?prior.Log:new Transcript(db,item.Provider,src[item.Provider],item.Path);
        db.Transaction(delegate {
            if(item.Provider==2)Antigravity.Scan(item.Path,tr,db);
            else using(var file=new FileStream(item.Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan)) {
                if(item.Packed) {
                    using(var unzip=new DecompressionStream(file)) Read(unzip,tr,4L*1024*1024*1024,true);
                } else {
                    file.Position=tr.Offset;
                    Read(file,tr,item.Size,false);
                }
            }
            if(tr.Invalid==0)db.Finish(item.Key,item.Rev);
        });
        entries[item.Key]=new Entry{Log=item.Packed?null:tr,Rev=item.Rev,Size=item.Size,Bad=tr.Invalid>0,Retry=DateTime.MaxValue};
        if(tr.Invalid>0)feeds[item.Provider].Errors++;
        dirty[item.Provider]=true;
    }
    void Titles() {
        if(roots[0]==null || DateTime.UtcNow<titleRefresh)return;
        titleRefresh=DateTime.UtcNow.AddSeconds(10);
        try {
            var fi=new FileInfo(Path.Combine(roots[0],"session_index.jsonl"));
            if(fi.Exists && fi.LastWriteTimeUtc!=indexUpdated){
                using(var file=new FileStream(fi.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var r=new StreamReader(file)){
                    string line;
                    while((line=r.ReadLine())!=null){
                        try {var obj=Transcript.Parse(line);string id=(string)obj["id"];
                            if(id!=null)titles[id]=Transcript.Clean((string)obj["thread_name"]);
                        } catch(Exception){}
                    }
                }
                indexUpdated=fi.LastWriteTimeUtc;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        try {
            string path=Path.Combine(roots[0],"state_5.sqlite");
            if(File.Exists(path))using(var db2=new Db(path)) {
                Action read=delegate {string title=Transcript.Clean(db2.Str(1));if(title.Length>0)titles[db2.Str(0)]=title;};
                try { db2.Run("SELECT id,COALESCE(NULLIF(name,''),title) FROM threads ORDER BY updated_at DESC LIMIT 120",read); }
                catch(IOException){db2.Run("SELECT id,title FROM threads ORDER BY updated_at DESC LIMIT 120",read);}
            }
        } catch(IOException){}
    }
    readonly bool[] dirty=new bool[3];
    static string Root(string id,Dictionary<string,string> parents) {
        string key;
        for(int depth=0;depth<20 && parents.TryGetValue(id,out key);depth++) {
            if(id==key)break;
            id=key;
        }
        return id;
    }
    static List<Row> Combine(Dictionary<string,Row> sessions,Dictionary<string,string> parents) {
        var result=new List<Row>();
        foreach(var group in sessions.Values.GroupBy(row=>Root(row.Key,parents))) {
            Row root;
            sessions.TryGetValue(group.Key,out root);
            Row latest=group.OrderByDescending(row=>row.Last).First();
            bool done=root!=null ? root.Done : group.All(row=>row.Done);
            double speed=done ? (root??latest).Rate : Feed.Sum(group.Where(r=>!r.Done)
                .GroupBy(r=>r.Response??r.Key).Select(g=>g.OrderByDescending(r=>r.Last).First()),false);
            result.Add(new Row{Key=group.Key,Title=(root??latest).Title,Last=latest.Last,
                Output=group.Max(row=>row.Output),Model=root!=null && root.Model!=""?root.Model:latest.Model,
                Done=done,Rate=speed});
        }
        return result.OrderBy(x=>x.Done).ThenByDescending(x=>x.Last).ToList();
    }
    Snapshot Build(string status) {
        var s=new Snapshot{Busy=status!="",Status=status};
        var now=DateTime.UtcNow;
        for(int i=0;i<3;i++){
            var f=feeds[i];
            if(dirty[i]){f.Days=db.Read(src[i]);dirty[i]=false;}
            var result=new Feed {On=f.On,Found=f.Found,Files=f.Files,Errors=f.Errors,Days=f.Days};
            s.Sources[i]=result;
            var sessions=new Dictionary<string,Row>();
            var parents=new Dictionary<string,string>();
            foreach(var en in entries.Values) {
                Transcript tr=en.Log;if(tr==null || tr.Provider!=i)continue;
                if(!String.IsNullOrEmpty(tr.Parent))parents[tr.Id]=tr.Parent;
                var row=tr.Display(now);if(row==null)continue;
                string name;
                if(i==0 && titles.TryGetValue(tr.Id,out name) && name.Length>0)row.Title=name;
                Row old;
                if(!sessions.TryGetValue(row.Key,out old) || old.Last<row.Last ||
                   (old.Last==row.Last && row.Rate>old.Rate))sessions[row.Key]=row;
            }
            result.Rows=Combine(sessions,parents);
        }
        if(!s.Busy && s.Sources.Any(x=>x.Errors>0))s.Status="部分日志未计入";
        return s;
    }
    internal Snapshot Poll(bool force,Action<Snapshot> report,Func<bool> cancel) {
        var items=new List<Item>();
        for(int i=0;i<3;i++){
            feeds[i].Found=false;feeds[i].Errors=feeds[i].Files=0;
            if(roots[i]!=null)foreach(string dir in Folders(roots[i],i))Gather(items,dir,i,0);
        }
        var keys=new HashSet<string>(items.Select(it=>it.Key),StringComparer.OrdinalIgnoreCase);
        foreach(string k in entries.Keys.Where(k=>!keys.Contains(k)).ToList())entries.Remove(k);
        Titles();
        int done=0;var watch=Stopwatch.StartNew();
        foreach(var item in items.OrderByDescending(it=>it.Changed)) {
            if(cancel())return null;
            try { Update(item,force); }
            catch(Exception ex) {
                if(ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is OutOfMemoryException)throw;
                entries[item.Key]=new Entry {Rev=item.Rev,Bad=true,Retry=DateTime.UtcNow.AddSeconds(item.Provider==2?3:60)};
                feeds[item.Provider].Errors++;
            }
            done++;
            if(watch.ElapsedMilliseconds>500 && done<items.Count){report(Build("统计中 "+done+"/"+items.Count));watch.Restart();}
        }
        return Build("");
    }
    public void Dispose(){db.Dispose();}
}

internal sealed class Watcher : IDisposable {
    internal volatile Snapshot State=new Snapshot{Busy=true,Status="正在读取日志"};
    volatile string[] requested;
    volatile bool quit;
    int generation,force;
    readonly AutoResetEvent signal=new AutoResetEvent(false);
    readonly Thread worker;
    internal Watcher(Options o) {
        requested=o.Roots();
        worker=new Thread(Run){IsBackground=true,Name="Token Float - local logs"};
        worker.Start();
    }
    internal void Restart(Options o,bool rescan) {
        requested=o.Roots();if(rescan)Interlocked.Exchange(ref force,1);
        Interlocked.Increment(ref generation);State=new Snapshot{Busy=true,Status="重新扫描中"};signal.Set();
    }
    void Run() {
        while(!quit){
            int version=Volatile.Read(ref generation);
            try {
                Directory.CreateDirectory(Options.Folder);
                using(var scanner=new Scanner(requested,new Ledger(Path.Combine(Options.Folder,"history.sqlite")))){
                    Func<bool> stop=()=>quit || version!=Volatile.Read(ref generation);
                    while(!stop()){
                        Snapshot snap=scanner.Poll(Interlocked.Exchange(ref force,0)==1,x=>{if(!stop())State=x;},stop);
                        if(stop())break;
                        State=snap;
                        signal.WaitOne(1100);
                    }
                }
            } catch(Exception ex) {
                State=new Snapshot{Status=(ex is DllNotFoundException || ex is EntryPointNotFoundException)?
                    "系统缺少 SQLite 组件":"用量数据库不可用"};
                signal.WaitOne(5000);
            }
        }
    }
    public void Dispose(){quit=true;signal.Set();if(worker.Join(800))signal.Dispose();}
}
}
