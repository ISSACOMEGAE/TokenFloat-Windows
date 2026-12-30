using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TokenFloat {
internal sealed class Transcript {
    internal readonly int Provider;
    internal readonly string Source;
    internal string Id, Title="", Model="", Parent;
    internal long Offset;
    internal DateTime Last, Sample, Output;
    internal bool Finished;
    internal double Latest=-1, Weighted, Seconds;
    internal int Invalid;
    readonly Ledger ledger;
    string turn="", lastId;
    long first=-1, previous=-1, previousOut=-1;
    bool meta,modern,inherited;
    DateTime fork,begin,boundary,firstOutput,lastBatch,priorStart;
    double priorTokens,priorSeconds;
    readonly HashSet<string> seen=new HashSet<string>();
    readonly Dictionary<string,DateTime> requests=new Dictionary<string,DateTime>();
    internal Transcript(Ledger db,int provider,string source,string file) {
        Provider=provider; Source=source; ledger=db; Id=Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
        if(Id.EndsWith(".jsonl")) Id=Path.GetFileNameWithoutExtension(Id);
        Guid id;
        if(provider==0 && Id.Length>=36 && Guid.TryParse(Id.Substring(Id.Length-36),out id)) Id=id.ToString();
    }
    internal Row Display(DateTime now) {
        double age=(now-Last).TotalSeconds;
        bool fresh=(now-Sample).TotalSeconds<=20 && Sample<=now;
        bool done=Provider==2?!fresh:Finished;
        if(Last==default(DateTime) || age>(done?120:1200) || age< -5) return null;
        string name=Title;
        if(String.IsNullOrWhiteSpace(name)) name="对话 · "+Id.Substring(Math.Max(0,Id.Length-6));
        return new Row {Title=name, Model=Model, Key=Id, Response=lastId, Last=Last, Output=Output, Done=done,
            Rate=done ? (Seconds>0?Weighted/Seconds:-1) : (fresh?Latest:-1)};
    }
    static string S(JToken obj,string k) {
        var o=obj as JObject;
        var v=o==null?null:o[k]; return v!=null && v.Type==JTokenType.String ? (string)v : null;
    }
    static long N(JToken obj,string k,long fallback=-1) {
        var o=obj as JObject;
        var v=o==null?null:o[k];
        if(v==null || v.Type!=JTokenType.Integer) return fallback;
        long n;return long.TryParse(v.ToString(),out n) && n>=0 && n<1000000000000000L?n:fallback;
    }
    static long Total(JToken usage) {
        long total=N(usage,"total_tokens");
        if(total<0 && N(usage,"input_tokens")>=0 && N(usage,"output_tokens")>=0)
            total=N(usage,"input_tokens")+N(usage,"output_tokens");
        return total;
    }
    static long Change(long current,ref long previous,long batch) {
        if(current<0)return 0;
        long diff=previous<0 || current<previous ? Math.Max(0,batch) : current-previous;
        previous=current;return batch<0?diff:Math.Min(diff,batch);
    }
    void Begin(DateTime time,string id) {
        Last=begin=time; Finished=modern=false; turn=id??"";
        Sample=firstOutput=boundary=lastBatch=Output=default(DateTime);
        Latest=-1; Weighted=Seconds=priorTokens=priorSeconds=0; lastId=null;
        seen.Clear();requests.Clear();
    }
    internal static JObject Parse(string line) {
        using(var r=new JsonTextReader(new StringReader(line))) {
            r.DateParseHandling=DateParseHandling.None; r.MaxDepth=96;
            return JObject.Load(r);
        }
    }
    static readonly DateTime Epoch = new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
    static readonly string[] heads={"session_meta","token_usage_record","turn_context","token_count","task_started","turn_started",
        "task_complete","turn_completed","turn_aborted","item_completed","model_rerouted","thread_settings_applied","function_call_output","tool_call_output"};
    internal void Consume(string line) {
        if(String.IsNullOrWhiteSpace(line)) return;
        if(Provider==0) {
            bool hit=false;
            foreach(string h in heads) if(line.IndexOf(h,0,Math.Min(600,line.Length),StringComparison.Ordinal)>=0){hit=true;break;}
            if(!hit)return;
        }
        try {
            JObject o=Parse(line); string kind=S(o,"type");
            var p=o["payload"] as JObject;
            if(Provider==0 && p==null) return;
            if(Provider==0 && kind=="session_meta") {
                if(meta)return;
                meta=true;Id=S(p,"id")??Id;
                Parent=S(p,"parent_thread_id")??(string)p.SelectToken("source.subagent.thread_spawn.parent_thread_id");
                first=N(p,"subagent_history_start_ordinal",N(p,"forked_from_ordinal_exclusive"));
                if(first<0 && S(p,"forked_from_id")!=null)
                    DateTime.TryParse(S(o,"timestamp"),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal,out fork);
                string path=S(p,"cwd");
                if(!String.IsNullOrEmpty(path))Title=path.TrimEnd('\\','/').Split('\\','/').Last();
                return;
            }
            if(Provider==1 && kind=="custom-title"){Title=Clean(S(o,"customTitle"));return;}
            DateTime t;
            if(!DateTime.TryParse(S(o,"timestamp"),CultureInfo.InvariantCulture,
                 DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out t))return;
            if(Provider==0) Codex(o,p,kind,t);
            else Claude(o,kind,t);
        } catch(JsonException){Invalid++;} catch(InvalidCastException){Invalid++;}
          catch(FormatException){Invalid++;} catch(OverflowException){Invalid++;}
          catch(ArgumentException){Invalid++;} catch(InvalidOperationException){Invalid++;}
    }
    internal static string Clean(string name) {
        if(String.IsNullOrWhiteSpace(name))return "";
        return new string(name.Take(140).Select(c=>Char.IsControl(c)?' ':c).ToArray()).Trim();
    }
    void Codex(JObject o,JObject p,string kind,DateTime t) {
        long ord=N(o,"ordinal"); if(ord>=0 && ord<first) return;
        string name=S(p,"type");
        if(kind=="turn_context") {Model=S(p,"model")??Model;boundary=t;return;}
        if(kind=="response_item" && (name=="function_call_output" || name=="custom_tool_call_output")) {boundary=t;return;}
        if(kind=="model_rerouted" || name=="model_rerouted"){Model=S(p,"to_model")??S(p,"toModel")??Model;return;}
        if(kind=="event_msg") {
            if(name=="task_started" || name=="turn_started") {
                string id=S(p,"turn_id")??t.Ticks.ToString();
                if(!Finished && turn==id)return;
                inherited=fork!=default(DateTime) && N(p,"started_at")>=0 && N(p,"started_at")<Math.Floor((fork-Epoch).TotalSeconds);
                Begin(t,id); return;
            }
            if(name=="task_complete" || name=="turn_completed" || name=="turn_aborted") {
                if(turn!="" && S(p,"turn_id")!=null && S(p,"turn_id")!=turn)return;
                if(Last!=default(DateTime))Last=t;Finished=true;return;
            }
            if(name=="thread_settings_applied") { Model=S(p["thread_settings"],"model")??Model;return; }
            if(name=="item_completed") {
                string ty=(S(p["item"],"type")??"").ToLowerInvariant();
                if(ty!="reasoning" && ty!="agentmessage" && ty!="agent_message")return;
                long ms=N(p,"started_at_ms");
                if(ms>0 && ms<253402300799000L) {
                    DateTime start=Epoch.AddMilliseconds(ms);
                    if(start>=begin && start>=lastBatch && start<=t && (firstOutput==default(DateTime) || start<firstOutput)) firstOutput=start;
                }
                Output=t;return;
            }
        }
        long delta;
        string group=Id+"|"+turn;
        if(kind=="token_usage_record") {
            if(S(p,"thread_id")!=null && S(p,"thread_id")!=Id)return;
            JToken usage=p["usage"]; long tokens=Total(usage); if(tokens<0)return;
            string response=S(p,"response_id")??(t.Ticks+"|"+ord);
            string g=Id+"|"+(S(p,"turn_id")??turn);
            ledger.Cover(Source,g); if(g!=group)ledger.Cover(Source,group);
            ledger.Record(Source,"r|"+Id+"|"+response,t,tokens);
            Model=S(p,"model")??Model;
            if(!seen.Add(response))return;
            if(!modern){Weighted=Seconds=0;modern=true;}
            delta=N(usage,"output_tokens",0);
        } else if(kind=="event_msg" && name=="token_count") {
            var info=p["info"] as JObject;if(info==null)return;
            var all=info["total_token_usage"];var batch=info["last_token_usage"];
            long total=Total(all),count=Change(total,ref previous,Total(batch));
            delta=Change(N(all,"output_tokens"),ref previousOut,N(batch,"output_tokens"));
            if(inherited || modern)return;
            ledger.Record(Source,"l|"+Id+"|"+t.Ticks+"|"+total,t,count,group);
        } else return;
        if(delta<=0 || Finished)return;
        Output=Last=t;
        DateTime from=firstOutput!=default(DateTime)?firstOutput:
            (boundary!=default(DateTime) && (t-boundary).TotalSeconds>=1?boundary:
            (lastBatch!=default(DateTime)?lastBatch:begin));
        double seconds=(t-from).TotalSeconds;
        if(from!=default(DateTime) && seconds>0 && (firstOutput!=default(DateTime) || seconds>=.5)) {
            Sample=t;Latest=delta/Math.Max(.5,seconds);
            Weighted+=delta; Seconds+=Math.Max(.5,seconds);
        }
        lastBatch=t;firstOutput=boundary=default(DateTime);
    }
    void Claude(JObject o,string kind,DateTime t) {
        var m=o["message"] as JObject;
        string sid=S(o,"sessionId");
        if(Id.StartsWith("agent-")) {
            if(o["isSidechain"]!=null && o["isSidechain"].Type==JTokenType.Boolean && !(bool)o["isSidechain"])return;
            Parent=sid;
        } else if(sid!=null) {Guid guid;if(Guid.TryParse(Id,out guid) && !String.Equals(Id,sid,StringComparison.OrdinalIgnoreCase))return;}
        if(kind=="user" && (string)o["isMeta"]!="True") {
            if((S(m,"content")??"").StartsWith("[Request interrupted by user")) {Finished=true;Last=t;return;}
            var parts=m==null?null:m["content"] as JArray;
            if(o["sourceToolAssistantUUID"]==null && (parts==null || !parts.Any(x=>S(x,"type")=="tool_result"))) Begin(t,"");
            boundary=Last=t;Finished=false;return;
        }
        if(kind=="api-request") {
            if(Finished)Begin(t,"");
            Last=boundary=t;Finished=false;
            string key=S(o,"id");if(requests.Count>=128)requests.Clear();
            if(key!=null)requests[key]=t;
            Model=S(o["params"],"model")??Model;return;
        }
        if(kind=="system") {
            string sub=S(o,"subtype");
            if(sub=="turn_duration" || sub=="interrupted" || sub=="cancelled" || sub=="canceled" ||
                (sub=="stop_hook_summary" && (string)o["preventedContinuation"]!="True")) {Finished=true;Last=t;}
            return;
        }
        if(kind!="assistant" || m==null || m["usage"]==null)return;
        var u=m["usage"];
        string id=S(m,"id")??S(o,"uuid");if(id==null)return;
        long output=N(u,"output_tokens",0);
        long total=N(u,"input_tokens",0)+output+N(u,"cache_creation_input_tokens",0)+N(u,"cache_read_input_tokens",0);
        ledger.Record(Source,id,t,total);
        if(t<begin || t<Last || total<=0)return;
        bool same=lastId==id;
        DateTime start;
        if(same)start=priorStart;
        else if(!requests.TryGetValue(S(o,"requestRef")??"",out start))start=boundary>Sample?boundary:Sample;
        double duration=(t-start).TotalSeconds;
        if(!same){priorSeconds=priorTokens=0;}
        if(output>0 && duration>=.25 && duration<=1200) {
            Weighted+=output-priorTokens;Seconds+=duration-priorSeconds;
            priorSeconds=duration;priorTokens=output;
            Sample=t;Latest=output/duration;
        }
        lastId=id;priorStart=start;Last=t;if(output>0)Output=t;
        Model=S(m,"model")??Model;
        string reason=S(m,"stop_reason");
        Finished=reason=="end_turn" || reason=="stop_sequence" || reason=="refusal" || reason=="max_tokens";
    }
}
}
