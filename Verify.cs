using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

class Verify {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateHardLink(string file,string source,IntPtr sec);
    static void Test(bool pass,string name){if(!pass)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
    static void Write(string path,string s){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,s,new UTF8Encoding(false));}
    static string Hash(string path){return Bytes.Hash(File.ReadAllBytes(path));}
    // Test only: non-installable directory fixture built in the isolated library.
    static void Fixture(string pak,bool compatible){
        const string id="111122223333444400000001",bulkId="111122223333444400000002",config="ff0011223344556600000001";
        var prefix=Path.Combine(pak,"pakchunk89-Windows.");
        var data=new System.Collections.Generic.SortedDictionary<string,byte[]>(StringComparer.Ordinal);
        string resource="Mods/TestArea/Custom_Assets/Map/T_ASA_TestArea_MiniMap_8k";
        var paths=new System.Collections.Generic.Dictionary<string,string>();
        paths[id]="ShooterGame/Content/"+resource+".uasset";
        paths[bulkId]="ShooterGame/Content/"+resource+".ubulk";
        paths[config]="ShooterGame/Content/Mods/TestArea/MinimapData_TEST.uasset";
        using(var store=new Store(pak,7))using(var decoder=new Decoder()){
            data[id]=store.Read(Cook.Rag,decoder,null);
            data[bulkId]=store.Read(Cook.Rag.Substring(0,22)+"02",decoder,null);
        }
        byte[] b=data[id];int h=Bytes.Int(b,4);var names=Encoding.ASCII.GetString(b,116,Bytes.Int(b,64));
        Buffer.BlockCopy(Encoding.ASCII.GetBytes(names.Replace("Ragnarok","TestArea")),0,b,116,names.Length);
        data[config]=Encoding.ASCII.GetBytes("/Game/"+resource+"\0");
        if(!compatible)b[h+103]=(byte)'X';
        var pack=new IoIndex().Pack(data,paths);
        for(int i=0;i<3;i++)File.WriteAllBytes(prefix+Setup.Ext[i],pack[i]);
    }
    [STAThread] public static int Main(string[] args){
        try{
            var game=SteamLocator.Find(null).Single();
            Console.WriteLine("Located "+game);
            var lib=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"check-"+Guid.NewGuid().ToString("N"),"测试 Steam Library");
            var steam=Path.Combine(lib,"steamapps");
            var root=Path.Combine(steam,"common","方舟 Test");
            var pak=Path.Combine(root,Setup.Paks);
            Directory.CreateDirectory(pak);
            var acf=Path.Combine(steam,"appmanifest_2399830.acf");
            var meta="\"appid\" \"2399830\"\r\n\"installdir\" \"方舟 Test\"\r\n\"StateFlags\" \"4\"";
            Write(acf,meta);Write(Path.Combine(root,Setup.Binary),"test");
            Test(SteamLocator.Find(lib).Single()==root,"Steam folders with spaces and Chinese");
            var active=Path.Combine(root,Setup.Mods,@"ASAMapTexture\enabled.txt");
            var old=Path.Combine(Path.GetDirectoryName(active),"enabled.before-maplite");
            var script=Path.Combine(root,Setup.Mods,@"ASAMapTexture\Scripts\main.lua");
            var save=Path.Combine(root,@"ShooterGame\Saved\SavedArksLocal\Ragnarok_WP\test.ark");
            Write(save,"unchanged");var saveHash=Hash(save);
            var weather=Path.Combine(root,Setup.Mods,@"ASAClearWeather\enabled.txt");Write(weather,"stay");
            var dest=Setup.Dest(root);
            Action<string> log=s=>{};
            Func<bool,string> apply=remove=>Setup.Apply(root,remove,log);
            try{
                foreach(var i in new[]{0,7}){
                    foreach(var ext in new[]{"pak","utoc","ucas"}){
                        string name="pakchunk"+i+"-Windows."+ext;
                        if(!CreateHardLink(Path.Combine(pak,name),Path.Combine(game,Setup.Paks,name),IntPtr.Zero))throw new IOException("Test needs same NTFS volume");
                    }
                    apply(false);
                    int n=i==0?5:6;
                    Test(Hash(dest[0])==Cook.UcasHash(n) && Setup.State(root).StartsWith("已安装"),n+" maps");
                    Test(apply(false).Contains("无需重装"),"idempotent install");
                }
                if(Setup.Dest(game).Take(3).All(File.Exists) && !File.Exists(Setup.Dest(game)[3]))Test(dest.Take(3).Select(Hash).SequenceEqual(Setup.Dest(game).Take(3).Select(Hash)),"exact playable build");
                Fixture(pak,false);var skipped=apply(false);
                Test(skipped.Contains("跳过") && Hash(dest[0])==Cook.UcasHash(6),"reject unsupported texture format");
                Fixture(pak,true);var seventh=apply(false);Console.WriteLine(seventh);
                Test(Setup.State(root).Contains("7 张") && File.Exists(dest[3]),"seven-map fixture");
                if(args.Length==1){
                    var target=Path.GetFullPath(args[0]);Directory.CreateDirectory(target);
                    foreach(var f in dest.Take(3))File.Copy(f,Path.Combine(target,Path.GetFileName(f)),false);
                }
                Test(apply(false).Contains("无需重装"),"seven-map repeat install");
                apply(true);Test(!dest.Any(File.Exists),"seven-map uninstall");
                foreach(var ext in new[]{"utoc","ucas","pak"})File.Delete(Path.Combine(pak,"pakchunk89-Windows."+ext));
                foreach(var ext in new[]{"utoc","ucas","pak"})
                    File.Move(Path.Combine(pak,"pakchunk7-Windows."+ext),Path.Combine(pak,"pakchunk87-Windows."+ext));
                var msg=apply(false);Console.WriteLine(msg);
                Test(File.Exists(dest[3]) && Hash(dest[0])==Cook.UcasHash(6) && Hash(dest[1])==Bytes.Hash(Bytes.Asset("index6")),"automatic DLC discovery on unlisted chunk");
                Test(apply(false).Contains("无需重装"),"extra pack idempotent");
                foreach(var ext in new[]{"utoc","ucas","pak"})File.Delete(Path.Combine(pak,"pakchunk87-Windows."+ext));
                apply(false);Test(!File.Exists(dest[3]) && Hash(dest[0])==Cook.UcasHash(5),"DLC removed");
                File.Delete(dest[1]);apply(false);Test(dest.Take(3).All(File.Exists),"repair missing index");
                apply(true);Test(dest.All(p=>!File.Exists(p)),"uninstall");
                Test(apply(true).Contains("无需卸载"),"repeat uninstall");
                Write(dest[2],"foreign");
                foreach(bool remove in new[]{false,true}){
                    bool blocked=false;try{apply(remove);}catch(InvalidDataException){blocked=true;}
                    Test(blocked && File.ReadAllText(dest[2])=="foreign","unknown file preserved");
                }
                File.Delete(dest[2]);Write(active,"");Write(script,"foreign");
                bool rejected=false;try{apply(false);}catch(InvalidDataException){rejected=true;}
                Test(rejected && File.Exists(active),"unrecognized old script preserved");
                var legacy=Path.Combine(game,Setup.Mods,@"ASAMapTexture\Scripts\main.lua");
                if(!File.Exists(legacy))legacy=Path.Combine(game,@"references\ASA-MapTexture-Mod\mod\main.lua");
                if(File.Exists(legacy)){
                    File.Copy(legacy,script,true);
                    var backups=Path.Combine(root,"MapLite Backups");
                    apply(false);Test(!Directory.Exists(Path.GetDirectoryName(active)) && Directory.GetDirectories(backups).Length==1 &&
                        Hash(Path.Combine(Directory.GetDirectories(backups)[0],@"Scripts\main.lua"))==Hash(legacy),"remove and preserve known active plugin");
                    Write(old,"");Directory.CreateDirectory(Path.GetDirectoryName(script));File.Copy(legacy,script,true);
                    File.Delete(dest[1]);bool rolled=false;
                    using(var held=File.OpenRead(dest[0])){try{apply(false);}catch(IOException){rolled=true;}}
                    Test(rolled && File.Exists(old) && File.Exists(script) && File.Exists(dest[2]),"legacy move rollback on patch failure");
                    apply(false);
                    Test(!Directory.Exists(Path.GetDirectoryName(active)) && Directory.GetDirectories(backups).Length==2,"migrate disabled legacy plugin");
                    bool locked=false;
                    using(var held=File.OpenRead(dest[0])){try{apply(true);}catch(IOException){locked=true;}}
                    Test(locked && dest.Take(3).All(File.Exists) && Setup.State(root).StartsWith("已安装"),"rollback on file lock");
                    apply(true);
                }
                Write(acf,meta.Replace("\"4\"","\"1026\""));
                bool guard=false;try{apply(false);}catch(InvalidOperationException){guard=true;}
                Test(guard && dest.All(f=>!File.Exists(f)),"Steam update blocked");
                Test(Hash(save)==saveHash && File.ReadAllText(weather)=="stay","save and weather untouched");
                Test(!Directory.GetDirectories(pak,".MapLite-*").Any(),"no staging directories left");
            }finally{
                foreach(var n in new[]{0,7,87,89})foreach(var ext in new[]{"pak","utoc","ucas"})
                    File.Delete(Path.Combine(pak,"pakchunk"+n+"-Windows."+ext));
            }
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var w=new Window(""))using(var bmp=new Bitmap(w.Width,w.Height)){
                w.Opacity=0;w.Show();Application.DoEvents();w.DrawToBitmap(bmp,new Rectangle(0,0,w.Width,w.Height));w.Close();
                bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview.png"));
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

