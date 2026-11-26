using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class Container
    {
        internal string Name;
        internal JArray Slots;
        internal bool Writable,Equipment;
        internal int Stash=-1;
        internal int Free=>Slots.Count(s=>(bool)s["IsEmpty"]);
        public override string ToString()=>Name+(Writable?"  ·  "+Free+" free":"");
    }
    internal sealed class SaveDocument
    {
        internal const int MaxFile=32*1024*1024;
        internal readonly byte[] Original;
        internal readonly JObject Root,Profile;
        readonly int profileIndex;
        readonly bool bom;
        internal readonly Dictionary<ulong,JObject> Entries=new Dictionary<ulong,JObject>();
        internal readonly List<Container> Containers=new List<Container>();
        internal readonly List<string> Changes=new List<string>();
        readonly List<JObject> stashes=new List<JObject>();
        readonly HashSet<int> dirtyStashes=new HashSet<int>();
        internal JArray RepoEntries=>Data.Array(Profile["PlayerRepoState"],"Entries");
        internal ulong LastId=>Data.Id(Profile["PlayerRepoState"]["LastId"]);
        internal string Fingerprint=>Data.Hash(Original);
        internal static SaveDocument Open(string path)=>new SaveDocument(Data.LimitedRead(path,MaxFile));
        internal SaveDocument(byte[] bytes)
        {
            Original=bytes;
            Data.Require(bytes.Length>0 && bytes.Length<=MaxFile,"Unsupported compressed save size.");
            using(var input=new MemoryStream(bytes))
            using(var inflate=new DeflateStream(input,CompressionMode.Decompress))
            using(var plain=new MemoryStream()){
                byte[] buf=new byte[65536];int n;
                while((n=inflate.Read(buf,0,buf.Length))>0){Data.Require(plain.Length+n<=64*1024*1024,"Decompressed save exceeds the supported size.");plain.Write(buf,0,n);}
                var text=Data.Utf8.GetString(plain.ToArray());bom=text.StartsWith("\uFEFF",StringComparison.Ordinal);Root=Data.Object(bom?text.Substring(1):text);
            }
            Data.Require(Data.Integer(Root,"Version")==10 && !Data.Flag(Root,"IsAutosave"),"Only version 10 profile saves are supported.");
            var dict=Root["serializedSaveData"];var keys=Data.Array(dict,"keys");var vals=Data.Array(dict,"values");
            var indices=Enumerable.Range(0,keys.Count).Where(i=>(string)keys[i]=="Death.App.Profile+ProfileState, Death, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null").ToArray();
            Data.Require(keys.Count==vals.Count && indices.Length==1,"Profile state is missing or ambiguous.");
            profileIndex=indices[0];Profile=Data.Object((string)vals[profileIndex]);
            ulong last=LastId;
            foreach(var entry in RepoEntries){
                ulong id=Data.Id(entry["Id"]);
                Data.Require(id>0 && id<=last && !Entries.ContainsKey(id) && entry["Item"] is JObject,"Invalid or duplicated repository ID.");
                var item=(JObject)entry["Item"]; Data.Array(item,"Affixes");Data.String(item,"SubtypeCode"); Entries.Add(id,item);
            }
            Grid("Backpack",Profile["BackpackState"],true);
            var stashList=Data.Array(Profile["Stashes"],"StashJsons");
            Data.Require(stashList.Count<=4,"Unexpected stash count.");
            for(int i=0;i<stashList.Count;i++){
                if(stashList[i].Type==JTokenType.Null || (stashList[i].Type==JTokenType.String && (string)stashList[i]=="")){stashes.Add(null);continue;}
                var s=Data.Object((string)stashList[i]);stashes.Add(s);
                var pages=Data.Array(s,"Pages");Data.Require(pages.Count<=9,"Unexpected stash page count.");
                for(int j=0;j<pages.Count;j++) Grid("Chest "+(i+1)+" · Page "+(j+1),pages[j],true,i);
            }
            Grid("Library",Profile["LibraryState"],false);
            foreach(var hero in Data.Array(Profile,"InventoryData")){
                var charData=Data.Object(Data.String(hero,"Json")); var states=Data.Array(charData,"LoadoutStates");
                for(int i=0;i<states.Count;i++)
                    Add(Data.String(hero,"CharacterCode")+" · Loadout "+(i+1),states[i],false,-1,true);
                Add(Data.String(hero,"CharacterCode")+" · Legacy equipment",charData["EquipmentState"],false,-1,true);
            }
        }
        void Grid(string name,JToken grid,bool writable,int stash=-1)
        {
            int w=Data.Integer(grid,"Width"),h=Data.Integer(grid,"Height");
            Data.Require(w>=0 && h>=0 && (long)w*h==Data.Array(grid,"ItemSlots").Count,"Invalid grid dimensions: "+name);
            Add(name,grid,writable,stash,false);
        }
        void Add(string name,JToken state,bool writable,int stash,bool equipment)
        {
            Data.Require(Data.Array(state,"Items").Count==0,"Legacy inline items require a different save adapter.");
            var slots=Data.Array(state,"ItemSlots");
            foreach(var slot in slots){
                bool empty=Data.Flag(slot,"IsEmpty");ulong id=Data.Id(slot["Id"]);
                Data.Require(empty?id==0:Entries.ContainsKey(id),"Broken slot reference in "+name+".");
            }
            if(slots.Count>0) Containers.Add(new Container{Name=name,Slots=slots,Writable=writable,Stash=stash,Equipment=equipment});
        }
        internal JObject At(Container c,int index)=>Data.Flag(c.Slots[index],"IsEmpty")?null:Entries[Data.Id(c.Slots[index]["Id"])];
        internal void Insert(Catalog db,Container dest,JObject item,int count)
        {
            Data.Require(Containers.Contains(dest)&&dest.Writable,"Choose a backpack or stash page.");
            Rules.Validate(db,item);
            Data.Require(count>0 && count<=dest.Free,"The selected destination has "+dest.Free+" free slots. Choose another page or a smaller quantity.");
            Data.Require(LastId<=ulong.MaxValue-(ulong)count,"The repository has exhausted its ID space.");
            var targets=dest.Slots.Where(x=>(bool)x["IsEmpty"]).Take(count).ToArray();
            foreach(var slot in targets){
                var copy=Data.Copy(item); if(!(bool)copy["IsUnique"]) copy["Code"]=Guid.NewGuid().ToString();
                copy["WasOwnedByPlayer"]=true;
                ulong id=checked(LastId+1); Profile["PlayerRepoState"]["LastId"]["_value"]=id;
                RepoEntries.Add(new JObject{["Id"]=Data.IdObject(id),["Item"]=copy});
                Entries.Add(id,copy);slot["IsEmpty"]=false;slot["Id"]["_value"]=id;
            }
            if(dest.Stash>=0)dirtyStashes.Add(dest.Stash);
            Changes.Add("Add "+count+" × "+db.Name(item)+" to "+dest.Name+"   "+Summary(db,item));
        }
        internal void Edit(Catalog db,ulong id,JObject updated)
        {
            Rules.Validate(db,updated);var original=Entries[id];
            Data.Require(!(bool)original["IsUnique"],"Unique items use a fixed game template.");
            var copy=Data.Copy(original); // Only the three editable fields cross this boundary.
            foreach(string k in new[]{"Rarity","TierIndex","Affixes"}) copy[k]=updated[k].DeepClone();
            Rules.Validate(db,copy);
            if(JToken.DeepEquals(copy,original))return;
            var affected=Containers.Where(c=>c.Slots.Any(s=>!Data.Flag(s,"IsEmpty") && Data.Id(s["Id"])==id)).ToList();
            var locations=affected.Select(c=>c.Name);
            string totals=EquipmentTotals(db,id,copy,affected);
            Changes.Add("Edit "+db.Name(copy)+" (#"+id+") in "+string.Join(", ",locations)+"\r\n    Before "+Summary(db,original)+ "\r\n    After   "+Summary(db,copy)+totals);
            original.Replace(copy);Entries[id]=copy;
        }
        internal void Revert(ulong id)
        {
            var baseline=new SaveDocument(Original);
            Data.Require(baseline.Entries.TryGetValue(id,out var prior),"This is a newly staged item. Use Delete to remove it.");
            var current=Entries[id];if(JToken.DeepEquals(current,prior))return;
            var restored=Data.Copy(prior);current.Replace(restored);Entries[id]=restored;Changes.Add("Restore original properties of item #"+id);
        }
        internal void Delete(Catalog db,Container c,int slotIndex)
        {
            Data.Require(Containers.Contains(c)&&c.Writable,"Only backpack and stash items can be deleted.");
            var item=At(c,slotIndex); Data.Require(item!=null,"Slot is already empty.");
            var s=c.Slots[slotIndex];ulong id=Data.Id(s["Id"]);
            int refs=Containers.SelectMany(x=>x.Slots).Count(x=>!Data.Flag(x,"IsEmpty") && Data.Id(x["Id"])==id);
            Data.Require(refs==1,"This item is also referenced by a loadout or another container. Deletion is locked.");
            s["IsEmpty"]=true;s["Id"]["_value"]=0;
            RepoEntries.Single(e=>Data.Id(e["Id"])==id).Remove();Entries.Remove(id);
            if(c.Stash>=0)dirtyStashes.Add(c.Stash);
            Changes.Add("Delete "+db.Name(item)+" from "+c.Name+" (#"+id+")");
        }
        string EquipmentTotals(Catalog db,ulong id,JObject replacement,List<Container> affected)
        {
            var lines=new List<string>();
            foreach(var loadout in affected.Where(c=>c.Equipment)){
                var combined=new Dictionary<string,double>();
                foreach(var slot in loadout.Slots.Where(s=>!Data.Flag(s,"IsEmpty"))){
                    ulong reference=Data.Id(slot["Id"]);var item=reference==id?replacement:Entries[reference];int tier=Data.Integer(item,"TierIndex");
                    Data.Require(tier>=0 && tier<5,"A shared loadout contains an unsupported tier.");
                    foreach(var a in Data.Array(item,"Affixes")){
                        if(!db.Stats.TryGetValue(Data.String(a,"Code"),out var stat)||!stat.Simple)continue;
                        combined.TryGetValue(stat.Code,out var previous);
                        double total=previous+stat.Component(Data.Integer(a,"Levels"),tier);
                        Data.Require(!double.IsNaN(total)&&!double.IsInfinity(total)&&Math.Abs(total)<float.MaxValue,"Non-finite combined loadout component: "+stat.Name);
                        combined[stat.Code]=total;
                    }
                }
                var parts=Data.Array(replacement,"Affixes").Select(a=>(string)a["Code"]).Where(combined.ContainsKey).Select(k=>{
                    var st=db.Stats[k];return st.Name+" "+(combined[k]*(double)st.Display.DisplayFactor(st)).ToString("0.####")+(st.IsRarityRoll?" pp":st.Percent?"%":"");
                });
                lines.Add(loadout.Name+" • summed linear affix components: "+string.Join(", ",parts));
            }
            return lines.Count==0?"":"\r\n    "+string.Join("\r\n    ",lines);
        }
        static string Summary(Catalog db,JObject item)
        {
            return "Tier "+((int)item["TierIndex"]+1)+" "+Catalog.Rarities[(int)item["Rarity"]]+" • "+
                string.Join(", ",Data.Array(item,"Affixes").Select(a=>(db.Stats.TryGetValue((string)a["Code"],out var st)?st.Name:(string)a["Code"])+" "+a["Levels"]+((bool)a["Enhanced"]?" (enhanced)":"")));
        }
        internal void ValidateStaged(Catalog catalog)
        {
            var before=new SaveDocument(Original);
            foreach(var entry in Entries){
                if(!before.Entries.TryGetValue(entry.Key,out var old) || !JToken.DeepEquals(entry.Value,old))
                    Rules.Validate(catalog,entry.Value);
            }
        }

        internal byte[] Encode()
        {
            if(Changes.Count==0)return (byte[])Original.Clone();
            foreach(int i in dirtyStashes){
                var text=Data.Json(stashes[i]);Profile["Stashes"]["StashJsons"][i]=text;
                if(i==0)Profile["StashJson"]=text; // Profile.SaveState also emits the default chest mirror.
            }
            Root["serializedSaveData"]["values"][profileIndex]=Data.Json(Profile);
            var plain=Data.Utf8.GetBytes((bom?"\uFEFF":"")+Data.Json(Root));
            using(var mem=new MemoryStream()){
                using(var zip=new DeflateStream(mem,CompressionLevel.Optimal,true)) zip.Write(plain,0,plain.Length);
                var bytes=mem.ToArray(); var verified=new SaveDocument(bytes);
                Data.Require(JToken.DeepEquals(verified.Root,Root),"Staged save failed readback verification.");
                return bytes;
            }
        }
    }
}
