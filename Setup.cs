using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Text;

internal static class Setup {
    internal static string Fs(string s){return s;}
    internal const string Stem="ShooterGame-MapLite-Windows_P";
    internal const string Binary=@"ShooterGame\Binaries\Win64\ArkAscended.exe";
    internal const string Paks=@"ShooterGame\Content\Paks";
    internal const string Mods=@"ShooterGame\Binaries\Win64\ue4ss\Mods";
    internal static readonly string[] Ext={"ucas","utoc","pak","maplite"};
    internal static string GameDir(string path){
        if(string.IsNullOrWhiteSpace(path))throw new InvalidOperationException("请选择游戏安装目录。");
        string root=Path.GetFullPath(path);
        if(!File.Exists(Path.Combine(root,Binary)) || !Directory.Exists(Path.Combine(root,Paks)))
            throw new InvalidOperationException("请选择含有 ShooterGame 的 ARK Survival Ascended 游戏目录。");
        return root;
    }
    static void Guard(string root,bool removing){
        foreach(string process in new[]{"ArkAscended","ArkAscended_BE"})
            if(Process.GetProcessesByName(process).Length!=0)throw new InvalidOperationException("请完全退出方舟，再点一次。");
        var acf=Path.GetFullPath(Path.Combine(root,@"..\..\appmanifest_2399830.acf"));
        if(File.Exists(acf)){
            var text=File.ReadAllText(acf);
            if(!Regex.IsMatch(text,@"""appid""\s+""2399830""") || !Regex.IsMatch(text,@"""StateFlags""\s+""(?:4|6)"""))
                throw new InvalidOperationException("Steam 正在处理游戏文件，请在下载或校验完成后重试。");
            if(!removing && Regex.IsMatch(text,@"""StateFlags""\s+""6"""))throw new InvalidOperationException("请先在 Steam 完成游戏更新。");
        }
    }
    internal static string[] Dest(string root){return Ext.Select(x=>Path.Combine(root,Paks,Stem+"."+x)).ToArray();}
    static string[] Hashes(int count){return new[]{Cook.UcasHash(count),Bytes.Hash(Bytes.Asset("index"+count)),Bytes.Hash(Bytes.Asset("empty.pak")),null};}
    static string Digest(string path){
        var info=new FileInfo(path);
        if(info.Length>70000000 || (info.Attributes & FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("同名文件来源未知，已保留原文件。");
        return Bytes.Hash(File.ReadAllBytes(path));
    }
    static string[] Receipt(string path){
        if(!File.Exists(path))return null;
        var info=new FileInfo(path);
        if(info.Length>320 || (info.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("安装记录异常，已保留原文件。");
        var text=File.ReadAllText(path,Encoding.ASCII);
        if(!Regex.IsMatch(text,@"\AMapLite/2 ([6-9]|1[0-9]|2[0-4]) [a-f0-9]{64} [a-f0-9]{64}\z"))throw new InvalidDataException("安装记录无法识别，已保留原文件。");
        return text.Split(' ');
    }
    static string[] Inspect(string[] dest){
        var h5=Hashes(5);var h6=Hashes(6);var got=new string[4];var receipt=Receipt(dest[3]);
        if(receipt!=null)got[3]=Digest(dest[3]);
        for(int i=0;i<3;i++){
            if(Directory.Exists(dest[i]))throw new InvalidDataException("存在同名目录，已停止。");
            if(!File.Exists(dest[i]))continue;
            got[i]=Digest(dest[i]);
            if(got[i]!=h5[i] && got[i]!=h6[i] && !(receipt!=null && i<2 && got[i]==receipt[i+2]))
                throw new InvalidDataException("同名文件已修改，已保留原文件。请检查 "+Path.GetFileName(dest[i]));
        }
        return got;
    }
    internal static int Count(string root){
        var p=Path.Combine(root,Paks);
        int n=new[]{"utoc","ucas","pak"}.Count(x=>File.Exists(Path.Combine(p,"pakchunk7-Windows."+x)));
        if(n!=0 && n!=3)throw new InvalidDataException("仙境安装不完整，请先在 Steam 检查 DLC。");
        return n==3 ? 6:5;
    }
    internal static string State(string root) {
        var h=Inspect(Dest(root));int count=Count(root);
        if(h.All(x=>x!=null))return "已安装    ·    "+Receipt(Dest(root)[3])[1]+" 张底图";
        if(h.SequenceEqual(Hashes(count)))return "已安装    ·    "+count+" 张地图";
        if(h.Any(x=>x!=null))return "需要修复    ·    文件缺失或 DLC 变化";
        return "可安装    ·    "+count+" 张基础底图 + DLC 扫描";
    }
    static void Move(string a,string b,Stack<Action> undo){
        File.Move(a,b);undo.Push(delegate{File.Move(b,a);});
    }
    internal static string Apply(string root,bool remove,Action<string> status){
        using(var mutex=new Mutex(false,@"Local\ASA_MapLite_Installer_1")){
            try {if(!mutex.WaitOne(0))throw new IOException("另一个安装任务正在运行。");}catch(AbandonedMutexException){}
            try{return Change(GameDir(root),remove,status);}finally{mutex.ReleaseMutex();}
        }
    }
    const string LegacyHash="c77c795d4d668e928d1a75e055d527bb36f17d717dba61e25d7d570f098633bb";
    static bool KnownLegacy(string mod){
        if(!Directory.Exists(mod))return false;
        string scripts=Path.Combine(mod,"Scripts"),lua=Path.Combine(scripts,"main.lua");
        bool safe=Directory.Exists(scripts) && File.Exists(lua);
        if(safe)foreach(var dir in new[]{mod,scripts}){
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0){safe=false;break;}
            foreach(string f in Directory.GetFileSystemEntries(dir)){
                if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0){safe=false;break;}
                if(f==scripts || f==lua)continue;
                if((f!=Path.Combine(mod,"enabled.before-maplite") && f!=Path.Combine(mod,"enabled.txt")) ||
                   !File.Exists(f) || new FileInfo(f).Length!=0){safe=false;break;}
            }
        }
        if(!safe || Digest(lua)!=LegacyHash)throw new InvalidDataException("旧版地图插件含未知或修改过的文件，已保留。请先检查 ASAMapTexture 目录。");
        return true;
    }
    static void RemoveLegacy(string root,string mod,Stack<Action> undo){
        if(!KnownLegacy(mod))throw new IOException("旧插件目录已发生变化，请重试。");
        string folder=Path.Combine(root,"MapLite Backups");
        Directory.CreateDirectory(folder);
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("备份目录不能是链接。");
        string backup=Path.Combine(folder,"ASAMapTexture-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        Directory.Move(mod,backup);undo.Push(delegate{Directory.Move(backup,mod);});
    }
    static string Change(string root,bool remove,Action<string> status){
        Guard(root,remove);
        var pak=Path.Combine(root,Paks);var dest=Dest(root);
        var original=Inspect(dest);
        var mod=Path.Combine(root,Mods,"ASAMapTexture");
        bool legacy=!remove && KnownLegacy(mod);
        if(remove && original.All(x=>x==null))return "无需卸载，未找到本补丁。";
        int count=remove?0:Count(root);
        string[] wanted=new string[4];
        byte[][] payload=null;string note="";int total=0;
        if(!remove) {
            status("正在核对本地游戏资源");
            var built=Cook.Generate(pak,count,status,out total,out note);
            payload=new[]{built[0],built[1],built[2],null};
            if(total>count)payload[3]=Encoding.ASCII.GetBytes("MapLite/2 "+total+" "+Bytes.Hash(built[0])+" "+Bytes.Hash(built[1]));
            wanted=payload.Select(b=>b==null?null:Bytes.Hash(b)).ToArray();
            if(original.SequenceEqual(wanted) && !legacy)return "已校验 "+total+" 张底图，补丁完整，无需重装。"+note;
        }
        bool replace=!original.SequenceEqual(wanted);
        var undo=new Stack<Action>();
        var stage=Path.Combine(pak,".MapLite-"+Guid.NewGuid().ToString("N"));
        var files=new List<string>();
        bool cleanup=true;
        Directory.CreateDirectory(stage);
        try {
            status(remove?"正在撤下地图补丁":"正在校验并安装补丁");
            string[] tmp=new string[4];
            if(replace && !remove) for(int i=0;i<4;i++){
                if(payload[i]==null)continue;
                tmp[i]=Path.Combine(stage,"new"+i+".tmp");files.Add(tmp[i]);
                using(var f=new FileStream(tmp[i],FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    f.Write(payload[i],0,payload[i].Length); f.Flush(true);
                }
                Bytes.Check(Digest(tmp[i])==wanted[i]);
            }
            Guard(root,remove);
            Bytes.Check(Inspect(dest).SequenceEqual(original));
            if(legacy) RemoveLegacy(root,mod,undo);
            if(replace)foreach(int i in new[]{2,1,0,3})if(original[i]!=null){
                string prev=Path.Combine(stage,"prev"+i+".tmp");files.Add(prev);Move(dest[i],prev,undo);
            }
            if(replace && !remove)foreach(int i in new[]{3,0,1,2})if(tmp[i]!=null)Move(tmp[i],dest[i],undo);
            Bytes.Check(Inspect(dest).SequenceEqual(wanted));
        }catch(Exception cause){
            while(undo.Count>0)try{undo.Pop()();}catch{cleanup=false;}
            if(!cleanup)throw new IOException("回退未完成，请保留目录 "+stage+" 并暂缓启动游戏。",cause);
            throw;
        }finally{
            if(cleanup){
                foreach(var f in files)if(File.Exists(f))File.Delete(f);
                Directory.Delete(stage,false);
            }
        }
        return remove?"已卸载地图补丁，保留旧版备份。":"共 "+total+" 张底图。"+(legacy?"旧插件已卸载并保留在游戏目录的 MapLite Backups。":"正常启动方舟即可。")+note;
    }
}
