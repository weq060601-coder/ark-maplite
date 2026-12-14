using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;

internal static class Bytes {
    public static byte[] Asset(string name) {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var b=new MemoryStream()) { s.CopyTo(b); return b.ToArray(); }
    }
    public static string Hash(byte[] b) { using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","").ToLowerInvariant(); }
    public static byte[] Hex(string s) { return Enumerable.Range(0,s.Length/2).Select(i=>Convert.ToByte(s.Substring(2*i,2),16)).ToArray(); }
    public static int Int(byte[] b,int p) {return BitConverter.ToInt32(b,p);}
    public static void Check(bool ok) { if(!ok) throw new InvalidDataException("游戏资源和已验证版本不匹配。请检查游戏更新或文件完整性，切勿强行安装。"); }
}

// Windows JSRT runs only our fixed decoder inside a local WebAssembly instance.
internal sealed class Decoder : IDisposable {
    const string Lib="chakra.dll";
    [DllImport(Lib)] static extern int JsCreateRuntime(uint options,IntPtr callback,out IntPtr result);
    [DllImport(Lib)] static extern int JsDisposeRuntime(IntPtr runtime);
    [DllImport(Lib)] static extern int JsCreateContext(IntPtr runtime,out IntPtr context);
    [DllImport(Lib)] static extern int JsSetCurrentContext(IntPtr context);
    [DllImport(Lib)] static extern int JsGetArrayBufferStorage(IntPtr obj,out IntPtr ptr,out uint size);
    [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int JsRunScript(string script,UIntPtr id,string source,out IntPtr result);
    [DllImport(Lib)] static extern int JsNumberToInt(IntPtr obj,out int result);
    IntPtr rt,ctx,mem;
    int src,dst;
    uint seq;
    [DllImport(Lib)] static extern int JsGetAndClearException(out IntPtr obj);
    [DllImport(Lib)] static extern int JsConvertValueToString(IntPtr obj,out IntPtr str);
    [DllImport(Lib)] static extern int JsStringToPointer(IntPtr str,out IntPtr p,out UIntPtr length);
    void Ok(int code) {
        if(code==0)return;
        IntPtr e,s,p;UIntPtr len;string detail="";
        if(code==196609 && JsGetAndClearException(out e)==0 && JsConvertValueToString(e,out s)==0 && JsStringToPointer(s,out p,out len)==0)
            detail=" "+Marshal.PtrToStringUni(p,(int)len);
        throw new InvalidOperationException("Windows 本地解码组件不可用，已停止安装。代码 "+code+detail);
    }
    IntPtr Run(string js) { IntPtr v;Ok(JsRunScript(js,new UIntPtr(++seq),"MapLite",out v));return v; }
    int Num(string expr){int n;Ok(JsNumberToInt(Run(expr),out n));return n;}
    public Decoder() {
        try {
            Ok(JsCreateRuntime(0,IntPtr.Zero,out rt));Ok(JsCreateContext(rt,out ctx));Ok(JsSetCurrentContext(ctx));
            var wasm=Bytes.Asset("scalar.wasm");
            uint size;IntPtr p;Ok(JsGetArrayBufferStorage(Run("var w=new Uint8Array("+wasm.Length+");w.buffer"),out p,out size));
            Bytes.Check(size==wasm.Length); Marshal.Copy(wasm,0,p,wasm.Length);
            var buf=Run("var api=new WebAssembly.Instance(new WebAssembly.Module(w),{}).exports;api.memory.buffer");
            Ok(JsGetArrayBufferStorage(buf,out mem,out size));
            src=Num("api.input()");dst=Num("api.output()");Bytes.Check(src>0 && dst>0 && src+65600<=size && dst+65600<=size);
        } catch { Dispose(); throw; }
    }
    public void Read(byte[] b, int raw, byte[] output,int offset) {
        uint z;Ok(JsGetArrayBufferStorage(Run("api.memory.buffer"),out mem,out z));Marshal.Copy(b,0,IntPtr.Add(mem,src),b.Length);
        Bytes.Check(Num("api.decode("+b.Length+","+raw+")")==raw);
        Ok(JsGetArrayBufferStorage(Run("api.memory.buffer"),out mem,out z));Marshal.Copy(IntPtr.Add(mem,dst),output,offset,raw);
    }
    public void Dispose(){if(rt!=IntPtr.Zero){JsSetCurrentContext(IntPtr.Zero);JsDisposeRuntime(rt);rt=IntPtr.Zero;}}
}

internal sealed partial class Store : IDisposable {
    byte[] t;
    int n,start,blocks;
    FileStream fs;
    int U(int i){return Bytes.Int(t,i);}
    long Get(int i,int len,bool big){
        long x=0;for(int j=0;j<len;j++) x=(x<<8)|t[i+(big?j:len-1-j)];return x;
    }
    public Store(string dir,int chunk):this(Path.Combine(dir,"pakchunk"+chunk+"-Windows.utoc")){}
    public Store(string file){
        var path=Path.ChangeExtension(file,null);
        Bytes.Check(new FileInfo(path+".utoc").Length<240000000);
        t=File.ReadAllBytes(path+".utoc");
        n=U(24); blocks=U(28);
        Bytes.Check(U(16)==8 && U(20)==144 && U(32)==12 && U(44)==65536 && U(52)==1 && (U(80)&2)==0 && n>0 && blocks>0);
        start=checked(144+n*22+4*(U(84)+U(96)));
        Bytes.Check(start>144 && start+12L*blocks<=t.Length);
        fs=File.OpenRead(path+".ucas");
    }
    public byte[] Read(string id, Decoder decoder,string expected) {
        byte[] key=Bytes.Hex(id);
        int i=0;
        for(;i<n;i++){
            int p=144+i*12;
            if(t[p]!=key[0])continue;
            int k=1;while(k<12 && t[p+k]==key[k])k++;
            if(k==12)break;
        }
        Bytes.Check(i<n);
        int entry=144+n*12+i*10;
        long pos=Get(entry,5,true),len=Get(entry+5,5,true);
        Bytes.Check(pos%65536==0 && len>0 && len<=2800000);
        var res=new byte[len];int cursor=0;
        using(var br=new BinaryReader(fs,Encoding.UTF8,true)) {
            for(long block=pos/65536;cursor<len;block++){
                Bytes.Check(block<blocks);
                int row=start+12*(int)block;
                fs.Position=Get(row,5,false);
                int bytes=(int)Get(row+5,3,false),raw=(int)Get(row+8,3,false);
                Bytes.Check(raw==Math.Min(65536,len-cursor) && bytes>0 && bytes<=65536);
                byte[] b=br.ReadBytes(bytes);
                Bytes.Check(b.Length==bytes);
                if(t[row+11]==0) {Bytes.Check(bytes==raw);Buffer.BlockCopy(b,0,res,cursor,raw);}
                else {Bytes.Check(t[row+11]==1);decoder.Read(b,raw,res,cursor);}
                cursor+=raw;
            }
        }
        if(expected!=null)Bytes.Check(Bytes.Hash(res)==expected);return res;
    }
    public void Dispose(){fs.Dispose();}
}

internal static partial class Cook {
    internal const string Rag="9ec6fa63d74bd98e00000001";
    // Rebuild inline bulk map from the original 12 BC1 mip levels. Never change pixels.
    static byte[] Inline(byte[] b,byte[] bulk) {
        int h=Bytes.Int(b,4),map=Bytes.Int(b,24)-384,exp=Bytes.Int(b,32);
        int f=Encoding.ASCII.GetString(b,h,130).IndexOf("PF_DXT1",StringComparison.Ordinal);
        Bytes.Check(f==103 || f==93);
        var dest=new byte[h+2796532];
        using(var w=new BinaryWriter(new MemoryStream(dest))){
            w.Write(b,0,h);w.Write(Bytes.Hex("040409021103"));w.Write(b,h+(f==103?6:4),24);
            w.Write((byte)16);w.Write(1);w.Write((byte)0);w.Write(b,h+f-60,20);w.Write((long)2796468);w.Write(b,h+f-32,48);
            int p=h+f+16;
            for(int i=0;i<12;i++){
                int dim=2048>>i, size=Math.Max(8,dim*dim/2);
                Bytes.Check(Bytes.Int(b,p)==i && Bytes.Int(b,map+i*32+16)==size);
                w.Write(i); p+=4;
                int off=(int)w.BaseStream.Position-h;
                if(i<5)w.Write(bulk,Bytes.Int(b,map+i*32),size);
                else {w.Write(b,p,size);p+=size;}
                w.Write(b,p,12);p+=12;
                long end=w.BaseStream.Position;
                w.BaseStream.Position=map+i*32;w.Write((long)off);w.Write(-1L);w.Write((long)size);w.Write(72);w.Write(0);
                w.BaseStream.Position=end;
            }
            Bytes.Check(p==b.Length-12);w.Write(b,p,12);
            Bytes.Check(w.BaseStream.Position==dest.Length);
            w.BaseStream.Position=exp+8;w.Write((long)dest.Length-h);
        }
        return dest;
    }
    public static string UcasHash(int count){return count==6?"d9c68f8a3f06cf1772705076e5a2ebb1b5d1d6894a54235864b6f4790a6ba281":"cc887a7c9421d0f8f8285d07b152f64603ed7927dcc307bce5d93b2c1c0bcb5a";}
}
