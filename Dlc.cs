using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

internal sealed partial class Store {
    // Read the file-to-chunk table, without decompressing world data.
    readonly HashSet<string> bulkIds=new HashSet<string>();
    public Dictionary<string,string> Maps(){
        for(int i=0;i<n;i++){
            if(t[144+i*12+11]==2 && Get(144+n*12+10*i+5,5,true)==2793472)
                bulkIds.Add(BitConverter.ToString(t,144+i*12,11).Replace("-","").ToLowerInvariant()+"01");
        }
        var result=new Dictionary<string,string>();
        int p=checked(start+blocks*12+U(36)*U(40)),end=checked(p+U(48));
        Bytes.Check(p>0 && end<=t.Length);
        if(p==end)return result;
        p=checked(p+4+U(p));
        p=checked(p+4+16*U(p));
        int count=U(p),table=p+4;p=checked(table+12*count);
        int names=U(p);p+=4;
        var targets=new Dictionary<int,string>();
        for(int i=0;i<names;i++){
            int len=U(p);p+=4;int bytes=checked(len>0?len:-len*2);
            Bytes.Check(bytes>0 && p+bytes<=end);
            if(len>7 && len<256 && t[p+len-2]=='t'){
                string s=Encoding.UTF8.GetString(t,p,len-1);
                if(s.EndsWith(".uasset",StringComparison.OrdinalIgnoreCase))targets[i]=s;
            }
            p+=bytes;
        }
        for(int i=0;i<count;i++){
            string name;int row=table+12*i;
            if(!targets.TryGetValue(U(row),out name))continue;
            int index=U(row+8);
            if(index>=0 && index<n && t[144+12*index+11]==1){
                long len=Get(144+n*12+10*index+5,5,true);
                if(len>=24000)continue;
                if(!Regex.IsMatch(name,@"^(Mini_?MapData|MapData)_",RegexOptions.IgnoreCase) && (len<3500 || len>16384))continue;
                string id=BitConverter.ToString(t,144+12*index,12).Replace("-","").ToLowerInvariant();
                if(HasBulk(id) || Regex.IsMatch(name,@"^(Mini_?MapData|MapData)_",RegexOptions.IgnoreCase))result[id]=name;
            }
        }
        return result;
    }
    public bool HasBulk(string id){return bulkIds.Contains(id);}
}

internal static partial class Cook {
    static bool Same(byte[] data,int start,string hex){return data.Skip(start).Take(hex.Length/2).SequenceEqual(Bytes.Hex(hex));}
    static string PathOf(byte[] b){
        Bytes.Check(b.Length>=128 && Bytes.Int(b,60)==4 && Same(b,108,"00040007") && Encoding.ASCII.GetString(b,116,11)=="NonePF_DXT1");
        int n=b[112]*256+b[113],len=b[114]*256+b[115];
        Bytes.Check(n>0 && len>6 && len<512 && 127+n+len<Bytes.Int(b,24)-392);
        var name=Encoding.ASCII.GetString(b,127,n);
        var path=Encoding.ASCII.GetString(b,127+n,len);
        Bytes.Check(Regex.IsMatch(path,@"^/Game/[A-Za-z0-9_/.-]+$") && !path.Contains("..") && path.EndsWith("/"+name,StringComparison.Ordinal));
        return "ShooterGame/Content/"+path.Substring(6)+".uasset";
    }
    // Only accept the same cooked Texture2D schema as the tested Steam build.
    static void Validate(byte[] b,byte[] bulk){
        int h=Bytes.Int(b,4),imports=Bytes.Int(b,24),exp=Bytes.Int(b,32);
        Bytes.Check(b.Length<16384 && h>=600 && h<=b.Length-3000 && imports==h-136 && exp==imports+24 &&
          Bytes.Int(b,0)==0 && Bytes.Int(b,8)==3 && Bytes.Int(b,16)==unchecked((int)0x80002200) &&
          Bytes.Int(b,28)==imports && Bytes.Int(b,36)==exp+72 && BitConverter.ToInt64(b,imports-392)==384 &&
          Same(b,imports,"6ffad196a7bc935b22097cdcd3ceac51d0f6b1c84ad3fa6b") &&
          BitConverter.ToInt64(b,exp)==0 && BitConverter.ToInt64(b,exp+8)==b.Length-h && bulk.Length==2793472);
        int f=Encoding.ASCII.GetString(b,h,130).IndexOf("PF_DXT1",StringComparison.Ordinal);
        Bytes.Check((f==103 && Same(b,h,"040401020703") && b[h+38]==16) || (f==93 && Same(b,h,"04040903")));
        int a=h+f,dim=Bytes.Int(b,a-16);
        Bytes.Check((dim==4096 || dim==8192) && Bytes.Int(b,a-12)==dim && Bytes.Int(b,a-8)==1 && Bytes.Int(b,a-4)==8 &&
            Bytes.Int(b,a+8)==(dim==8192?2:1) && Bytes.Int(b,a+12)==12 &&
            Bytes.Int(b,h+(f==103?6:4))==dim && Bytes.Int(b,h+(f==103?10:8))==dim &&
            BitConverter.ToInt64(b,a-40)==b.Length-a+32 && Same(b,a-60,"0500050001000000010000000100000000000000"));
        int p=a+16,external=0;
        for(int i=0;i<12;i++){
            int m=imports-384+i*32,d=2048>>i,size=Math.Max(8,d*d/2);
            Bytes.Check(Bytes.Int(b,p)==i && BitConverter.ToInt64(b,m+8)==-1 && BitConverter.ToInt64(b,m+16)==size &&
                BitConverter.ToInt64(b,m+24)==(i<5?0x10501:72) && BitConverter.ToInt64(b,m)==(i<5?external:p+4-h));
            p+=4;if(i<5)external+=size;else p+=size;
            Bytes.Check(Bytes.Int(b,p)==d && Bytes.Int(b,p+4)==d && Bytes.Int(b,p+8)==1);p+=12;
        }
        Bytes.Check(p==b.Length-12 && b.Skip(p).All(x=>x==0) && external==bulk.Length);
    }
    internal static string[] Other(string pak){
        return Directory.GetFiles(pak,"pakchunk*-Windows.utoc")
            .Where(s=>Regex.IsMatch(Path.GetFileName(s),@"^pakchunk[0-9]+-Windows\.utoc$",RegexOptions.IgnoreCase) &&
                !Regex.IsMatch(Path.GetFileName(s),@"^pakchunk(0|7)-",RegexOptions.IgnoreCase))
            .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    }
    internal static byte[][] Generate(string pak,int count,Action<string> status,out int total,out string note){
        var chunks=new SortedDictionary<string,byte[]>(StringComparer.Ordinal);
        var paths=new Dictionary<string,string>();var extra=new List<string>();var skipped=new List<string>();
        using(var decoder=new Decoder())
        using(var core=new Store(pak,0))
        using(var rag=count==6?new Store(pak,7):null){
            foreach(string line in Encoding.ASCII.GetString(Bytes.Asset("chunks.txt")).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                var x=line.Split(' ');var id=x[0];var store=id==Rag?rag:core;
                if(store==null)continue;
                status("正在生成底图    "+(chunks.Count+1)+" / "+count);
                var b=store.Read(id,decoder,x[1]);var bulk=store.Read(id.Substring(0,22)+"02",decoder,x[2]);
                Validate(b,bulk);var result=Inline(b,bulk);
                Bytes.Check(Bytes.Hash(result)==x[3]);chunks.Add(id,result);paths.Add(id,PathOf(b));
            }
            foreach(var file in Other(pak)){
                string label=Path.GetFileNameWithoutExtension(file).Split('-')[0];
                status("正在扫描 DLC    "+label);
                try{
                    using(var store=new Store(file)){
                        var candidates=store.Maps();
                        var data=candidates.Where(kv=>Regex.IsMatch(kv.Value,@"^(Mini_?MapData|MapData)_",RegexOptions.IgnoreCase))
                            .Select(kv=>Encoding.ASCII.GetString(store.Read(kv.Key,decoder,null))).ToArray();
                        foreach(var pair in candidates){
                            var id=pair.Key;
                            if(chunks.ContainsKey(id) || !store.HasBulk(id))continue;
                            string shortName=Path.GetFileNameWithoutExtension(pair.Value);
                            if(!data.Any(x=>x.Contains("/"+shortName))){
                                if(shortName.Replace("_","").IndexOf("minimap",StringComparison.OrdinalIgnoreCase)>=0)skipped.Add(pair.Value);
                                continue;
                            }
                            try {
                                var b=store.Read(id,decoder,null);var path=PathOf(b);
                                var refName="/Game/"+path.Substring("ShooterGame/Content/".Length,path.Length-"ShooterGame/Content/".Length-7);
                                if(!data.Any(x=>Regex.IsMatch(x,Regex.Escape(refName)+@"(?![A-Za-z0-9_])")) || !path.EndsWith("/"+pair.Value,StringComparison.Ordinal) ||
                                   paths.ContainsValue(path) || chunks.Count>=24){skipped.Add(pair.Value);continue;}
                                var bulk=store.Read(id.Substring(0,22)+"02",decoder,null);
                                Validate(b,bulk);
                                var result=Inline(b,bulk);
                                chunks.Add(id,result);paths.Add(id,path);extra.Add(Path.GetFileNameWithoutExtension(path));
                            }catch(InvalidDataException){skipped.Add(pair.Value);}
                        }
                    }
                }catch(Exception e){
                    if(!(e is IOException || e is InvalidDataException || e is ArgumentException || e is OverflowException || e is IndexOutOfRangeException))throw;
                    skipped.Add(label);
                }
            }
        }
        total=chunks.Count;
        note=(extra.Count==0?"":" 另含 "+string.Join("、",extra)+"。")+(skipped.Count==0?"":" 已跳过未验证资源 "+string.Join("、",skipped.Distinct())+"。");
        status("正在封包并校验 "+total+" 张底图");
        var output=new IoIndex().Pack(chunks,paths);
        if(total==count){
            Bytes.Check(Bytes.Hash(output[0])==UcasHash(count));
            Bytes.Check(output[1].SequenceEqual(Bytes.Asset("index"+count)));
        }
        return output;
    }
}
