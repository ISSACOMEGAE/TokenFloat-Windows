using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Drawing;

namespace TokenFloat {
internal static class Checks {
    static int checks;
    static void Assert(bool ok,string label) {
        if(!ok)throw new Exception("FAIL "+label);
        Console.WriteLine("PASS "+label);checks++;
    }
    static DateTime now=DateTime.UtcNow.AddSeconds(-12);
    static string Stamp(int seconds){return now.AddSeconds(seconds).ToString("o");}
    static string C(int dt,string type,string body) {
        return ("{'type':'"+type+"','timestamp':'"+Stamp(dt)+"','payload':{"+body+"}}\n").Replace('\'','"');
    }
    static string A(int dt,int n){return ("{'type':'assistant','timestamp':'"+Stamp(dt)+"','message':{'model':'Claude','id':'msg','usage':{'input_tokens':24,'cache_creation_input_tokens':1,'cache_read_input_tokens':15,'output_tokens':"+n+"}}}\n").Replace('\'','"');}
    static string P(int dt,string id,int count) {
        return C(dt,"token_usage_record","'response_id':'"+id+"','thread_id':'s','turn_id':'t','model':'GPT','usage':{'output_tokens':40,'total_tokens':"+count+"}");
    }
    static void Main() {
        Bootstrap.Setup();
        string folder=Path.Combine(Path.GetTempPath(),"Float-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try { Run(folder);Console.WriteLine("Passed "+checks+" checks"); }
        finally {Directory.Delete(folder,true);}
    }
    static void Run(string home) {
        var options=new Options();
        options.Paths[0]=home+Path.DirectorySeparatorChar;
        Assert(options.Roots()[0]==Path.GetFullPath(home),"Windows startup directory normalization");
        foreach(string dir in new[]{"sessions","archived_sessions","projects","antigravity/conversations","antigravity-ide/conversations"})
            Directory.CreateDirectory(Path.Combine(home,dir));
        string a=Path.Combine(home,"sessions","rollout.jsonl"),b=Path.Combine(home,"projects","cl.jsonl");
        string db=Path.Combine(home,"history.sqlite");
        string[] roots={home,home,home};
        string old=C(1,"event_msg","'type':'token_count','info':{'total_token_usage':{'total_tokens':202,'output_tokens':11},'last_token_usage':{'total_tokens':83,'output_tokens':11}}");
        string header=C(0,"session_meta","'id':'s'")+C(0,"event_msg","'type':'task_started','turn_id':'t'");
        File.WriteAllText(a,header+old+old);
        File.WriteAllText(b,"{\"type\":\"user\",\"timestamp\":\""+Stamp(0)+"\"}\n"+A(1,3)+A(3,30));
        File.WriteAllText(Path.Combine(home,"session_index.jsonl"),"{\"id\":\"s\",\"thread_name\":\"统计测试\"}\n");
        string ag=Path.Combine(home,"antigravity","conversations","conversation.db");
        // Protobuf timestamps for 2023, 9+24+7+10 tokens, 2 seconds of generation.
        using(var d=new Db(ag,true)) {
            d.Run("create table steps (idx int,step_type int,status int,metadata blob)");
            d.Run("insert into steps values(1,15,3,x'32060880E2CFAA063A060882E2CFAA064A08100918182007280A')");
        }
        File.Copy(ag,Path.Combine(home,"antigravity-ide","conversations","conversation.db"));
        string fixture=File.Exists("tests/archive.jsonl.zst")?"tests/archive.jsonl.zst":"TokenFloat/tests/archive.jsonl.zst";
        File.Copy(fixture,Path.Combine(home,"archived_sessions","file.jsonl.zst"));
        using(var scan=new Scanner(roots,new Ledger(db))) {
            Func<Snapshot> read=()=>scan.Poll(false,x=>{},()=>false);
            Snapshot s=read();
            Assert(s.Sources[0].Errors==0,"Codex and Zstandard read");
            Assert(s.History(0).Values.Sum()==83+37,"legacy snapshot bounded by last + compressed");
            Assert(s.Sources[0].Rows[0].Title=="统计测试","session title");
            Assert(s.History(1).Values.Sum()==70,"Claude cache and repeated blocks");
            Assert(s.History(2).Values.Sum()==50,"Antigravity protobuf, SQLite + App/IDE dedup");
            Assert(Math.Abs(s.Sources[1].Speed-10)<.1,"Claude current speed");
            string piece=P(4,"r",127);
            File.AppendAllText(a,piece.Substring(0,12));
            Assert(read().History(0).Values.Sum()==120,"partial line");
            File.AppendAllText(a,piece.Substring(12)+piece+old);
            s=read();
            Assert(s.History(0).Values.Sum()==164,"modern supersedes legacy + replay");
            File.AppendAllText(a,P(6,"r2",80));
            s=read();
            Assert(Math.Abs(s.Sources[0].Speed-20)<.1,"Codex new batch speed");
            Assert(Math.Abs(s.Speed-30)<.1,"combined live");
            File.Copy(a,Path.Combine(home,"archived_sessions","duplicate.jsonl"));
            Assert(read().History(0).Values.Sum()==244,"archive dedup");
            File.AppendAllText(a,C(7,"event_msg","'type':'task_complete','turn_id':'t'"));
            Assert(read().Sources[0].Rows[0].Done,"turn complete");
            Assert(scan.Poll(true,x=>{},()=>false).History(-1).Values.Sum()==364,"forced rescan");
        }
        File.Delete(a);File.Delete(b);
        using(var scan=new Scanner(roots,new Ledger(db)))
            Assert(scan.Poll(false,x=>{},()=>false).History(-1).Values.Sum()==364,"history survives restart + deleted logs");
        using(var ledger=new Ledger(db)){
            var src=ledger.Hash("midnight");
            ledger.Record(src,"A",DateTime.Today.AddDays(-1).AddMinutes(-1).ToUniversalTime(),10);
            ledger.Record(src,"A",DateTime.Today.AddDays(-1).ToUniversalTime(),40);
            Assert(ledger.Read(src)[DateTime.Today.AddDays(-2)]==40,"midnight first day / max usage");
        }
        var o=new Options{Chinese=true};
        Assert(o.Count(35223)=="3.52万" && o.Count(100000000)=="1亿","Chinese units");
        Assert(Options.Speed(-1)=="–" && Options.Speed(.3,true)=="<1","speed formatting");
        using(var ledger=new Ledger(db)){
            string src=ledger.Hash("edge");
            var tr=new Transcript(ledger,0,src,"file.jsonl");
            tr.Consume(C(0,"session_meta","'id':'s','subagent_history_start_ordinal':8"));
            tr.Consume(P(1,"skip",888).Replace("{\"type\":","{\"ordinal\":4,\"type\":"));
            tr.Consume(P(2,"other",888).Replace("\"thread_id\":\"s\"","\"thread_id\":\"other\""));
            Assert(ledger.Read(src).Count==0,"no inherited or mismatched owner");
            tr.Consume(C(0,"event_msg","'type':'task_started','turn_id':'t'"));
            long ms=(long)(now.AddSeconds(2)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds;
            tr.Consume(C(3,"event_msg","'type':'item_completed','started_at_ms':"+ms+",'item':{'type':'agent_message'}"));
            tr.Consume(P(4,"a",100));
            Assert(Math.Abs(tr.Display(now.AddSeconds(5)).Rate-20)<.02,"Codex time to first output excluded");
            Assert(tr.Display(now.AddSeconds(25)).Rate==-1,"20s timeout");
            tr.Consume(C(6,"event_msg","'type':'task_complete','turn_id':'t'"));
            Assert(tr.Display(now.AddSeconds(127))==null,"finished row expires");
            tr.Consume("{\"type\":\"token_usage_record\",bad}");
            Assert(tr.Invalid==1 && ledger.Read(src).Values.Sum()==100,"malformed event isolated");
        }
        string childHome=Path.Combine(home,"children");
        string logs=Path.Combine(childHome,"sessions");Directory.CreateDirectory(logs);
        File.WriteAllText(Path.Combine(logs,"parent.jsonl"),header+P(2,"main",60));
        File.WriteAllText(Path.Combine(logs,"child.jsonl"),C(0,"session_meta","'id':'child','parent_thread_id':'s'")+
            C(0,"event_msg","'type':'task_started','turn_id':'t'")+P(4,"child",70).Replace("\"thread_id\":\"s\"","\"thread_id\":\"child\""));
        using(var scan=new Scanner(new[]{childHome,null,null},new Ledger(db))) {
            var s=scan.Poll(false,x=>{},()=>false);
            Assert(s.Sources[0].Rows.Count==1 && Math.Abs(s.Speed-30)<.01,"group active workers under main conversation");
            Assert(s.History(-1).Values.Sum()==130 && !s.Sources[1].On,"independent source directories and disabled providers");
        }
        string lastHome=Path.Combine(home,"tail");
        Directory.CreateDirectory(Path.Combine(lastHome,"sessions"));
        File.WriteAllText(Path.Combine(lastHome,"sessions","tail.jsonl"),header+P(2,"last",123).TrimEnd((char[])null)+"   ");
        using(var scan=new Scanner(new[]{lastHome,null,null},new Ledger(db))) {
            var snap=scan.Poll(false,x=>{},()=>false);
            Assert(snap.Sources[0].Errors==0 && snap.History(0).Values.Sum()==123,"last record without LF and trailing spaces");
        }
        Visual.Test();
    }
}
}
