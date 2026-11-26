using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class Storage
    {
        internal readonly string Saves,Work,Backups;
        internal Storage(string saves,string work)
        {
            Saves=Path.GetFullPath(saves).TrimEnd('\\');
            Work=Path.GetFullPath(work).TrimEnd('\\');
            Data.Require(!Inside(Saves,Work) && !Inside(Work,Saves),"Workshop data must be separate from game saves.");
            Backups=Path.Combine(Work,"Backups");
        }
        static bool Inside(string parent,string path)=>path.Equals(parent,StringComparison.OrdinalIgnoreCase) || path.StartsWith(parent+"\\",StringComparison.OrdinalIgnoreCase);
        static void Regular(string path)
        {
            for(string current=Path.GetFullPath(path);current!=null;current=Path.GetDirectoryName(current)){
                try{
                    Data.Require((File.GetAttributes(current)&FileAttributes.ReparsePoint)==0,
                        "Linked folders and files are unsupported: "+current);
                }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
            }
        }
        internal static void CheckPresetPath(string file,params string[] protectedRoots)
        {
            string p=Path.GetFullPath(file);Regular(p);
            Data.Require(p.IndexOf(':',Path.GetPathRoot(p).Length)<0,"Choose an ordinary preset file.");
            Data.Require(Path.GetExtension(p).Equals(".dmditem",StringComparison.OrdinalIgnoreCase),"Save portable presets with the .dmditem extension.");
            Data.Require(!protectedRoots.Any(dir=>Inside(Path.GetFullPath(dir).TrimEnd('\\'),p)),"Choose a preset location outside the game, save and backup folders.");
        }
        internal static void WritePreset(string file,JObject preset,params string[] protectedRoots)
        {
            CheckPresetPath(file,protectedRoots);
            string path=Path.GetFullPath(file);
            string pending=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".pending");
            try{
                byte[] bytes=Data.Utf8.GetBytes(preset.ToString(Newtonsoft.Json.Formatting.Indented));
                using(var f=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    f.Write(bytes,0,bytes.Length);f.Flush(true);
                }
                CheckPresetPath(path,protectedRoots);
                if(File.Exists(path))File.Replace(pending,path,null);else File.Move(pending,path);
            }finally{if(File.Exists(pending))File.Delete(pending);}
        }
        internal string Slot(string name)
        {
            Data.Require(Regex.IsMatch(name,@"\ASlot_[0-9]+\.sav\z"),"Select an active slot file.");
            var p=Path.Combine(Saves,name);Regular(p);return p;
        }
        internal IEnumerable<string> Profiles()=>Directory.Exists(Saves)?Directory.GetFiles(Saves,"Slot_*.sav").Select(Path.GetFileName).Where(n=>Regex.IsMatch(n,@"\ASlot_[0-9]+\.sav\z")).OrderBy(n=>n):Enumerable.Empty<string>();
        static void Closed()
        {
            var processes=Process.GetProcessesByName("Death Must Die");
            try{Data.Require(processes.Length==0,"Close Death Must Die and wait for Steam Cloud to finish syncing before applying changes.");}
            finally{foreach(var p in processes)p.Dispose();}
        }
        static IEnumerable<string> Files(string dir)
        {
            Regular(dir);
            foreach(var f in Directory.EnumerateFiles(dir)){Regular(f);yield return f;}
            foreach(var sub in Directory.EnumerateDirectories(dir))foreach(var f in Files(sub))yield return f;
        }
        static string Relative(string root,string file)=>file.Substring(root.Length+1);
        static string SafeChild(string root,string relative)
        {
            Data.Require(!Path.IsPathRooted(relative) && !relative.Contains(":") && relative.Split('\\','/').All(p=>p!="" && p!="." && p!=".."),"Invalid backup entry.");
            string path=Path.GetFullPath(Path.Combine(root,relative));Data.Require(Inside(root,path),"Backup entry is outside its folder.");Regular(path);return path;
        }
        static Dictionary<string,string> Inventory(string root)=>Files(root).ToDictionary(f=>Relative(root,f),Data.FileHash,StringComparer.OrdinalIgnoreCase);
        static bool Same(Dictionary<string,string> a,Dictionary<string,string> b)=>a.Count==b.Count && a.All(x=>b.TryGetValue(x.Key,out var y) && y==x.Value);
        internal string Snapshot(string reason)
        {
            Closed();Regular(Saves);Regular(Backups);Data.Require(Profiles().Any() || Available().Any(),"No active save or existing recovery snapshot was found for this folder.");
            Directory.CreateDirectory(Backups);
            string id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
            string final=Path.Combine(Backups,id),payload=Path.Combine(final,"files");
            Directory.CreateDirectory(payload);
            var original=Inventory(Saves);
            long required=original.Keys.Sum(key=>new FileInfo(SafeChild(Saves,key)).Length);
            var drive=new DriveInfo(Path.GetPathRoot(Backups));
            Data.Require(drive.AvailableFreeSpace>=required,"There is insufficient free space for a complete backup. Free some space and try again.");
            foreach(var kv in original){
                string dst=SafeChild(payload,kv.Key);Directory.CreateDirectory(Path.GetDirectoryName(dst));File.Copy(SafeChild(Saves,kv.Key),dst);
            }
            Data.Require(Same(original,Inventory(payload)) && Same(original,Inventory(Saves)),"Save files changed during backup. No save was replaced.");
            var manifest=new JObject{["Format"]=1,["Folder"]=Saves,["Utc"]=DateTime.UtcNow.ToString("o"),["Purpose"]=reason,["Files"]=JObject.FromObject(original)};
            string pending=Path.Combine(final,"manifest.pending");
            File.WriteAllText(pending,Data.Json(manifest),Data.Utf8);
            Data.Require(JToken.DeepEquals(manifest,Data.Object(File.ReadAllText(pending))),"Backup manifest readback failed.");
            File.Move(pending,Path.Combine(final,"manifest.json"));return final;
        }
        static JObject ReadManifest(string folder)
        {
            string manifest=Path.Combine(folder,"manifest.json");Regular(manifest);
            return Data.Object(Data.Utf8.GetString(Data.LimitedRead(manifest,4*1024*1024)));
        }
        internal IEnumerable<string> Available()
        {
            if(!Directory.Exists(Backups))yield break;
            foreach(string path in Directory.GetDirectories(Backups).OrderByDescending(p=>p)){
                if(!File.Exists(Path.Combine(path,"manifest.json")))continue;
                JObject manifest;
                try{manifest=ReadManifest(path);}
                catch(IOException){continue;}
                catch(UnauthorizedAccessException){continue;}
                catch(Newtonsoft.Json.JsonException){continue;}
                if(string.Equals((string)manifest["Folder"],Saves,StringComparison.OrdinalIgnoreCase))yield return path;
            }
        }
        internal string Describe(string folder)
        {
            var m=ReadManifest(folder);return DateTimeOffset.Parse((string)m["Utc"]).LocalDateTime.ToString("G")+"  ·  "+(string)m["Purpose"];
        }
        internal void Commit(Catalog catalog,string name,SaveDocument doc,ReviewedWrite reviewed=null)
        {
            reviewed=reviewed??new ReviewedWrite(doc,name);
            reviewed.Verify(doc,name);
            string path=Slot(name);
            doc.ValidateStaged(catalog);
            Transaction(catalog.Install,path,doc.Fingerprint,()=>reviewed.Bytes,"Before editing "+name);
        }
        internal void Restore(Installation installation,string name,string folder)
        {
            string path=Slot(name);
            Data.Require(Available().Contains(folder,StringComparer.OrdinalIgnoreCase),"Choose a backup for this save directory.");
            var m=ReadManifest(folder);Data.Require(Data.Integer(m,"Format")==1,"Unsupported backup manifest.");
            var hashes=((JObject)m["Files"]).ToObject<Dictionary<string,string>>();
            var data=Path.Combine(folder,"files");
            Data.Require(hashes.ContainsKey(name) && Same(hashes,Inventory(data)),"Backup is incomplete or its checksum differs.");
            string expected=File.Exists(path)?Data.FileHash(path):null;
            Transaction(installation,path,expected,()=>{var bytes=Data.LimitedRead(SafeChild(data,name),SaveDocument.MaxFile);Data.Require(Data.Hash(bytes)==hashes[name],"Backup changed during restore.");return bytes;},"Before restoring "+name);
        }
        void Transaction(Installation installation,string path,string expected,Func<byte[]> prepare,string reason)
        {
            using(var mutex=new Mutex(false,@"Local\DeathWorkshop-"+Data.Hash(Data.Utf8.GetBytes(Saves.ToUpperInvariant())))){
                bool held=false;
                try {
                    try{held=mutex.WaitOne(0);}catch(AbandonedMutexException){held=true;}
                    Data.Require(held,"Another editor is applying a change.");
                    Closed();installation.Verify();Regular(path);
                    Action fresh=()=>Data.Require((File.Exists(path)?Data.FileHash(path):null)==expected,"The save changed on disk. Reload before editing.");
                    fresh();
                    Snapshot(reason);
                    byte[] bytes=prepare();new SaveDocument(bytes);
                    string hash=Data.Hash(bytes),temp=path+"."+Guid.NewGuid().ToString("N")+".pending",undo=temp+".previous";
                    try{
                        using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
                        Data.Require(Data.FileHash(temp)==hash,"Staging checksum failed.");SaveDocument.Open(temp);
                        Closed();fresh();
                        if(expected==null)File.Move(temp,path);else File.Replace(temp,path,undo);
                        try{
                            Data.Require(expected==null || Data.FileHash(undo)==expected,"Another program replaced the slot during commit.");
                            Data.Require(Data.FileHash(path)==hash,"Final verification failed.");SaveDocument.Open(path);
                        }catch{
                            if(File.Exists(undo) && File.Exists(path) && Data.FileHash(path)==hash)File.Replace(undo,path,null);
                            throw;
                        }
                        if(File.Exists(undo))File.Delete(undo);
                    }finally{if(File.Exists(temp))File.Delete(temp);}
                }finally{if(held)mutex.ReleaseMutex();}
            }
        }
    }
}
