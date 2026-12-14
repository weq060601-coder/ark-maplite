using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;

// BLAKE3's unkeyed hash, truncated to the 20 bytes used by FIoHash.
internal static class IoHash {
    static readonly uint[] iv={0x6A09E667,0xBB67AE85,0x3C6EF372,0xA54FF53A,0x510E527F,0x9B05688C,0x1F83D9AB,0x5BE0CD19};
    static readonly int[] perm={2,6,3,10,7,0,4,13,1,11,12,5,9,14,15,8};
    static uint Rot(uint x,int n){return (x>>n)|(x<<(32-n));}
    static void Mix(uint[] v,int a,int b,int c,int d,uint x,uint y){
        unchecked {
            v[a]+=v[b]+x;v[d]=Rot(v[d]^v[a],16);v[c]+=v[d];v[b]=Rot(v[b]^v[c],12);
            v[a]+=v[b]+y;v[d]=Rot(v[d]^v[a],8);v[c]+=v[d];v[b]=Rot(v[b]^v[c],7);
        }
    }
    static uint[] Compress(uint[] chain,uint[] m,int chunk,int size,int flags){
        uint[] v=new uint[16],tmp=new uint[16];Array.Copy(chain,v,8);Array.Copy(iv,0,v,8,4);
        v[12]=(uint)chunk;v[14]=(uint)size;v[15]=(uint)flags;
        for(int r=0;r<7;r++){
            for(int i=0;i<4;i++) Mix(v,i,4+i,8+i,12+i,m[2*i],m[2*i+1]);
            for(int i=0;i<4;i++) Mix(v,i,4+(i+1)%4,8+(i+2)%4,12+(i+3)%4,m[8+2*i],m[9+2*i]);
            for(int i=0;i<16;i++)tmp[i]=m[perm[i]];
            var z=tmp;tmp=m;m=z;
        }
        for(int i=0;i<8;i++)v[i]^=v[i+8];
        return v;
    }
    static uint[] Node(byte[] data,int pos,int n,bool root){
        int flag=root?8:0;
        if(n<=1024){
            uint[] cv=iv;
            for(int i=0;i<n;i+=64){
                var m=new uint[16];int size=Math.Min(64,n-i);
                Buffer.BlockCopy(data,pos+i,m,0,size);
                cv=Compress(cv,m,pos/1024,size,flag*(i+size==n?1:0)|(i==0?1:0)|(i+size==n?2:0));
            }
            return cv;
        }
        int split=1024;while(split*2<n)split*=2;
        var block=Node(data,pos,split,false);
        Array.Copy(Node(data,pos+split,n-split,false),0,block,8,8);
        return Compress(iv,block,0,64,flag|4);
    }
    public static byte[] Digest(byte[] data){
        var bytes=new byte[20];Buffer.BlockCopy(Node(data,0,data.Length,true),0,bytes,0,20);return bytes;
    }
}

internal sealed class IoIndex {
    const string Header="6a4e66371e907f8e00000006";
    List<string> names=new List<string>();
    List<int[]> dirs=new List<int[]>{new[]{-1,-1,-1,-1}},files=new List<int[]>();
    int Name(string s){if(!names.Contains(s))names.Add(s);return names.IndexOf(s);}
    void Add(string path,int index){
        string[] parts=path.Split('/');int parent=0;
        for(int k=0;k<parts.Length-1;k++){
            int name=Name(parts[k]),prev=parent,edge=1;
            int child=dirs[parent][edge];
            while(child>=0 && dirs[child][0]!=name){prev=child;edge=2;child=dirs[prev][edge];}
            if(child<0){child=dirs.Count;dirs[prev][edge]=child;dirs.Add(new[]{name,-1,-1,-1});}
            parent=child;
        }
        if(dirs[parent][3]<0)dirs[parent][3]=files.Count;
        else {int f=dirs[parent][3];while(files[f][1]!=-1)f=files[f][1];files[f][1]=files.Count;}
        files.Add(new[]{Name(parts.Last()),-1,index});
    }
    static void Str(BinaryWriter w,string s){var b=Encoding.UTF8.GetBytes(s);w.Write(b.Length+1);w.Write(b);w.Write((byte)0);}
    byte[] DirectoryIndex(){
        using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
            Str(w,"../../../");w.Write(dirs.Count);foreach(var d in dirs)foreach(int n in d)w.Write(n);
            w.Write(files.Count);foreach(var f in files)foreach(int n in f)w.Write(n);
            w.Write(names.Count);foreach(var s in names)Str(w,s);return ms.ToArray();
        }
    }
    static void Number(BinaryWriter w,long n,int size,bool big){
        for(int i=0;i<size;i++)w.Write((byte)(n>>(8*(big?size-1-i:i))));
    }
    static byte[] Head(IEnumerable<string> ids){
        var idList=ids.Select(x=>BitConverter.ToUInt64(Bytes.Hex(x),0)).OrderBy(x=>x).ToArray();
        using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
            w.Write(Bytes.Asset("head5"),0,16);w.Write(idList.Length);foreach(var i in idList)w.Write(i);
            w.Write(16*idList.Length);w.Write(new byte[16*idList.Length+20]);w.Write(60L+24*idList.Length);w.Write(4L);w.Write(0);return ms.ToArray();
        }
    }
    public byte[][] Pack(SortedDictionary<string,byte[]> chunks,Dictionary<string,string> paths){
        chunks[Header]=Head(paths.Keys);
        int index=0,blocks=0;
        foreach(var kv in chunks){
            if(kv.Key!=Header) Add(paths[kv.Key],index);
            blocks+=(kv.Value.Length+65535)/65536;index++;
        }
        var dir=DirectoryIndex();
        using(var data=new MemoryStream())using(var toc=new MemoryStream())using(var w=new BinaryWriter(toc)){
            w.Write(Bytes.Asset("index5"),0,144);
            toc.Position=24;w.Write(chunks.Count);w.Write(blocks);toc.Position=48;w.Write(dir.Length);toc.Position=144;
            foreach(string id in chunks.Keys)w.Write(Bytes.Hex(id));
            long virt=0;
            foreach(byte[] b in chunks.Values){
                Number(w,virt,5,true);Number(w,b.Length,5,true);virt+=((b.Length+65535)/65536)*65536;
            }
            foreach(byte[] b in chunks.Values){
                for(int i=0;i<b.Length;i+=65536){
                    int n=Math.Min(65536,b.Length-i);
                    Number(w,data.Position,5,false);Number(w,n,3,false);Number(w,n,3,false);w.Write((byte)0);
                    data.Write(b,i,n);
                }
            }
            w.Write(dir);
            foreach(byte[] b in chunks.Values){w.Write(IoHash.Digest(b));w.Write(0);}
            return new[]{data.ToArray(),toc.ToArray(),Bytes.Asset("empty.pak")};
        }
    }
}
