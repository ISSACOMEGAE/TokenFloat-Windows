using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
namespace TokenFloat {
// Read only CortexStepMetadata. Do not fetch step_payload or conversation text.
internal static class Antigravity {
    sealed class Fields {
        readonly Dictionary<int,byte[]> bytes=new Dictionary<int,byte[]>();
        readonly Dictionary<int,long> numbers=new Dictionary<int,long>();
        internal byte[] Get(int tag) {byte[] b;return bytes.TryGetValue(tag,out b)?b:null;}
        internal long N(int tag){long n;return numbers.TryGetValue(tag,out n)?n:0;}
        static ulong Var(byte[] b,ref int p) {
            ulong n=0;
            for(int shift=0;shift<=63 && p<b.Length;shift+=7) {
                byte x=b[p++]; if(shift==63 && x>1)break;
                n|=(ulong)(x&127)<<shift;
                if(x<128)return n;
            }
            throw new InvalidDataException();
        }
        internal Fields(byte[] data) {
            if(data==null)return;
            int i=0;
            while(i<data.Length) {
                ulong raw=Var(data,ref i);int tag=(int)(raw>>3);
                switch(raw&7) {
                    case 0:long n=(long)Var(data,ref i);if(n>=0)numbers[tag]=n;break;
                    case 1:i+=8;break;
                    case 2:
                        ulong len=Var(data,ref i);if(len>(ulong)(data.Length-i))throw new InvalidDataException();
                        var b=new byte[(int)len]; Buffer.BlockCopy(data,i,b,0,b.Length);i+=b.Length;bytes[tag]=b;break;
                    case 5:i+=4;break;
                    default:throw new InvalidDataException();
                }
                if(i>data.Length)throw new InvalidDataException();
            }
        }
        internal DateTime Time(int tag) {
            var f=new Fields(Get(tag));long s=f.N(1),nano=f.N(2);
            if(s<1 || s>253402300799 || nano>=1000000000)return default(DateTime);
            return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddTicks(s*10000000+nano/100);
        }
    }
    internal static void Scan(string path,Transcript tr,Ledger db) {
        using(var source=new Db(path)) {
            source.Run("SELECT idx,step_type,status,metadata FROM steps WHERE idx>=0 AND step_type IN (15,23) "+
                "AND status IN (3,5,6,7,12) AND length(metadata) BETWEEN 1 AND 65536",delegate{
                try {
                    var fields=new Fields(source.Blob(3));
                    var u=new Fields(fields.Get(9));
                    var end=fields.Time(7);
                    var stamp=end;if(stamp.Year==1)stamp=fields.Time(8);if(stamp.Year==1)stamp=fields.Time(1);
                    long n=checked(u.N(2)+u.N(3)+u.N(4)+u.N(5));
                    db.Record(tr.Source,tr.Id+"|"+source.Num(0),stamp,n);
                    if(source.Num(1)!=15 || source.Num(2)!=3 || end<tr.Last || u.N(3)<=0)return;
                    DateTime start=fields.Time(6);if(start.Year==1 || end<=start)return;
                    tr.Last=tr.Output=tr.Sample=end;
                    tr.Weighted=u.N(3);tr.Seconds=(end-start).TotalSeconds;tr.Latest=tr.Weighted/tr.Seconds;
                    var model=new Fields(fields.Get(24));
                    foreach(int tag in new[]{20,8,12}) {
                        var data=model.Get(tag);
                        if(data!=null && data.Length>0 && data.Length<=256) {tr.Model=Transcript.Clean(Encoding.UTF8.GetString(data));break;}
                    }
                } catch(InvalidDataException){tr.Invalid++;} catch(OverflowException){tr.Invalid++;}
            });
        }
    }
}
}
