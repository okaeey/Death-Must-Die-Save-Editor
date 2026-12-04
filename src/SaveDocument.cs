using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class Container
    {
        internal string Name,CharacterCode,DisplayName;
        internal JArray Slots;
        internal bool Writable,Equipment;
        internal int Stash=-1;
        internal int Free=>Slots.Count(s=>(bool)s["IsEmpty"]);
        internal string Label=>string.IsNullOrEmpty(DisplayName)?Name:DisplayName;
        public override string ToString()=>Label+(Writable?"  ·  "+Free+" free":"");
    }
    internal sealed class SaveDocument
    {
        internal const int MaxFile=32*1024*1024;
        internal const int GoldMin=0, GoldDefaultMax=9999999, GoldExperimentalMax=999999999;
        internal static int GoldMax(Catalog db)=>db!=null && db.AllowExperimental?GoldExperimentalMax:GoldDefaultMax;
        internal readonly byte[] Original;
        internal readonly JObject Root,Profile;
        readonly int profileIndex;
        readonly bool bom;
        internal readonly Dictionary<ulong,JObject> Entries=new Dictionary<ulong,JObject>();
        internal readonly List<Container> Containers=new List<Container>();
        readonly HashSet<string> baseCompletedAchievements=new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string,int> baseAchievementScores=new Dictionary<string,int>(StringComparer.Ordinal);
        readonly Dictionary<string,(AchievementDef Def,bool Unlock)> stagedAchievements=new Dictionary<string,(AchievementDef,bool)>(StringComparer.Ordinal);
        SaveDocument opening;
        readonly HashSet<ulong> duplicates=new HashSet<ulong>();
        IReadOnlyList<ItemChange> staged;
        bool changed;
        SaveDocument Opening=>opening??(opening=new SaveDocument(Original));
        internal IReadOnlyList<ItemChange> StagedChanges=>!changed?Array.Empty<ItemChange>():staged??(staged=CompareStaged());
        internal int Gold=>Profile["Gold"]!=null?Data.Integer(Profile,"Gold"):0;
        internal int OpeningGold=>Opening.Gold;
        internal bool GoldChanged=>!JToken.DeepEquals(Profile["Gold"],Opening.Profile["Gold"]);
        internal GoldChange StagedGold=>GoldChanged?new GoldChange(OpeningGold,Gold):null;
        internal int StagedAchievementCount=>stagedAchievements.Count;
        internal IReadOnlyList<AchievementChange> StagedAchievements=>stagedAchievements.Count==0
            ?Array.Empty<AchievementChange>()
            :stagedAchievements.Values
                .OrderBy(x=>x.Def.Category=="General"?0:1)
                .ThenBy(x=>x.Def.CategoryLabel,StringComparer.OrdinalIgnoreCase)
                .ThenBy(x=>x.Def.Name,StringComparer.OrdinalIgnoreCase)
                .Select(x=>new AchievementChange(x.Def,OpeningAchievementUnlocked(x.Def),x.Unlock,OpeningAchievementScore(x.Def),GetAchievementScore(x.Def),!x.Unlock && x.Def.HasTrophy))
                .ToArray();
        internal int TotalStagedOperations=>StagedChanges.Count+(GoldChanged?1:0)+(stagedAchievements.Count>0?1:0);
        internal bool HasStagedChanges=>TotalStagedOperations>0;
        void MarkChanged(){changed=true;staged=null;}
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
                string charCode=Data.String(hero,"CharacterCode");
                var charData=Data.Object(Data.String(hero,"Json")); var states=Data.Array(charData,"LoadoutStates");
                for(int i=0;i<states.Count;i++)
                    Add(charCode+" · Loadout "+(i+1),states[i],false,-1,true,charCode);
                Add(charCode+" · Legacy equipment",charData["EquipmentState"],false,-1,true,charCode);
            }
            LoadBaseAchievements();
        }
        void LoadBaseAchievements()
        {
            var raw=Profile["AchievementsJson"];
            if(raw==null || raw.Type==JTokenType.Null)return;
            Data.Require(raw.Type==JTokenType.String,"Unsupported AchievementsJson format.");
            string text=(string)raw;
            if(string.IsNullOrWhiteSpace(text))return;
            var obj=Data.Object(text);
            if(obj["CompletedAchievements"] is JArray completed){
                foreach(var entry in completed)if(entry.Type==JTokenType.String)baseCompletedAchievements.Add((string)entry);
            }
            if(obj["Scores"] is JArray scores){
                foreach(var entry in scores){
                    if(!(entry is JObject pair) || pair["Value1"]?.Type!=JTokenType.String)continue;
                    baseAchievementScores[(string)pair["Value1"]]=Data.Integer(pair,"Value2");
                }
            }
        }
        static void ValidateGoldValue(Catalog db,int value)
        {
            Data.Require(value>=GoldMin,"Gold cannot be negative.");
            int max=GoldMax(db);
            Data.Require(value<=max,"Gold exceeds the "+(db!=null && db.AllowExperimental?"experimental":"standard")+" limit of "+
                max.ToString("N0",CultureInfo.InvariantCulture)+"."+
                (db!=null && !db.AllowExperimental && value<=GoldExperimentalMax
                    ?" Enable Allow experimental values to raise the limit to "+GoldExperimentalMax.ToString("N0",CultureInfo.InvariantCulture)+"."
                    :""));
        }
        internal void SetGold(Catalog db,int value)
        {
            if(value==OpeningGold){RevertGold();return;}
            ValidateGoldValue(db,value);
            Profile["Gold"]=value;
            MarkChanged();
        }
        internal void RevertGold()
        {
            if(Opening.Profile["Gold"]!=null)Profile["Gold"]=Opening.Profile["Gold"].DeepClone();
            else Profile.Remove("Gold");
            MarkChanged();
        }
        internal int OpeningAchievementScore(AchievementDef def)=>def!=null && def.IsScoreBased && baseAchievementScores.TryGetValue(def.ScoreId,out int v)?v:0;
        internal bool OpeningAchievementUnlocked(AchievementDef def)
        {
            if(def==null)return false;
            return def.IsScoreBased?OpeningAchievementScore(def)>=def.ScoreMaxValue:baseCompletedAchievements.Contains(def.Id);
        }
        internal bool IsAchievementUnlocked(AchievementDef def)
        {
            if(def==null)return false;
            return stagedAchievements.TryGetValue(def.Id,out var staged)?staged.Unlock:OpeningAchievementUnlocked(def);
        }
        internal int GetAchievementScore(AchievementDef def)
        {
            if(def==null || !def.IsScoreBased)return 0;
            int openingScore=OpeningAchievementScore(def);
            if(!stagedAchievements.TryGetValue(def.Id,out var staged))return openingScore;
            return staged.Unlock?Math.Max(openingScore,def.ScoreMaxValue):0;
        }
        internal bool IsAchievementChanged(AchievementDef def)=>def!=null && stagedAchievements.ContainsKey(def.Id);
        internal int UnlockedAchievementCount(Catalog db)=>db==null?0:db.Achievements.Count(IsAchievementUnlocked);
        internal void SetAchievement(AchievementDef def,bool unlock)
        {
            Data.Require(def!=null,"Achievement definition is missing.");
            if(unlock==OpeningAchievementUnlocked(def))stagedAchievements.Remove(def.Id);
            else stagedAchievements[def.Id]=(def,unlock);
            MarkChanged();
        }
        internal void RevertAchievements()
        {
            if(stagedAchievements.Count==0)return;
            stagedAchievements.Clear();
            MarkChanged();
        }
        void Grid(string name,JToken grid,bool writable,int stash=-1)
        {
            int w=Data.Integer(grid,"Width"),h=Data.Integer(grid,"Height");
            Data.Require(w>=0 && h>=0 && (long)w*h==Data.Array(grid,"ItemSlots").Count,"Invalid grid dimensions: "+name);
            Add(name,grid,writable,stash,false);
        }
        void Add(string name,JToken state,bool writable,int stash,bool equipment,string characterCode=null)
        {
            Data.Require(Data.Array(state,"Items").Count==0,"Legacy inline items require a different save adapter.");
            var slots=Data.Array(state,"ItemSlots");
            foreach(var slot in slots){
                bool empty=Data.Flag(slot,"IsEmpty");ulong id=Data.Id(slot["Id"]);
                Data.Require(empty?id==0:Entries.ContainsKey(id),"Broken slot reference in "+name+".");
            }
            if(slots.Count>0) Containers.Add(new Container{Name=name,CharacterCode=characterCode,Slots=slots,Writable=writable,Stash=stash,Equipment=equipment});
        }
        internal JObject At(Container c,int index)=>Data.Flag(c.Slots[index],"IsEmpty")?null:Entries[Data.Id(c.Slots[index]["Id"])];
        internal long RepositoryPrice(Catalog db)
        {
            long total=0;
            foreach(var item in Entries.Values){
                long price=NumericPolicy.CalculateItemPrice(db,item);
                if(price>0)total=total>long.MaxValue-price?long.MaxValue:total+price;
            }
            return total;
        }
        void ValidateRepositoryPrice(Catalog db,long projectedTotal)
        {
            if(projectedTotal<=NumericPolicy.MaxRepositoryPrice)return;
            long openingTotal=Opening.RepositoryPrice(db);
            Data.Require(projectedTotal<=openingTotal,
                "The combined gold value of all items in this save ("+projectedTotal.ToString("N0",CultureInfo.InvariantCulture)+
                ") exceeds the game's safe limit of "+NumericPolicy.MaxRepositoryPrice.ToString("N0",CultureInfo.InvariantCulture)+
                " and could cause Death Must Die to crash when loading your profile. Reduce modifier levels or remove high-value items.");
        }
        internal void Insert(Catalog db,Container dest,JObject item,int count,bool duplicate=false)
        {
            Data.Require(Containers.Contains(dest)&&dest.Writable,"Choose a backpack or stash page.");
            Rules.Validate(db,item);
            Data.Require(count>0 && count<=dest.Free,"The selected destination has "+dest.Free+" free slots. Choose another page or a smaller quantity.");
            Data.Require(LastId<=ulong.MaxValue-(ulong)count,"The repository has exhausted its ID space.");
            long itemPrice=NumericPolicy.CalculateItemPrice(db,item);
            long currentTotal=RepositoryPrice(db);
            long projected=itemPrice>0 && count>(long.MaxValue-currentTotal)/itemPrice?long.MaxValue:currentTotal+itemPrice*count;
            ValidateRepositoryPrice(db,projected);
            var targets=dest.Slots.Where(x=>(bool)x["IsEmpty"]).Take(count).ToArray();
            foreach(var slot in targets){
                var copy=Data.Copy(item); if(!(bool)copy["IsUnique"]) copy["Code"]=Guid.NewGuid().ToString();
                copy["WasOwnedByPlayer"]=true;
                ulong id=checked(LastId+1); Profile["PlayerRepoState"]["LastId"]["_value"]=id;
                RepoEntries.Add(new JObject{["Id"]=Data.IdObject(id),["Item"]=copy});
                Entries.Add(id,copy);slot["IsEmpty"]=false;slot["Id"]["_value"]=id;
                if(duplicate)duplicates.Add(id);
            }
            if(dest.Stash>=0)dirtyStashes.Add(dest.Stash);
            MarkChanged();
        }
        internal void Edit(Catalog db,ulong id,JObject updated)
        {
            Rules.Validate(db,updated);var original=Entries[id];
            Data.Require(!(bool)original["IsUnique"],"Unique items use a fixed game template.");
            var copy=Data.Copy(original); // Only the three editable fields cross this boundary.
            foreach(string k in new[]{"Rarity","TierIndex","Affixes"}) copy[k]=updated[k].DeepClone();
            Rules.Validate(db,copy);
            if(JToken.DeepEquals(copy,original))return;
            long oldPrice=NumericPolicy.CalculateItemPrice(db,original);
            long newPrice=NumericPolicy.CalculateItemPrice(db,copy);
            long baseTotal=Math.Max(0,RepositoryPrice(db)-oldPrice);
            long projected=newPrice>0 && baseTotal>long.MaxValue-newPrice?long.MaxValue:baseTotal+newPrice;
            ValidateRepositoryPrice(db,projected);
            var affected=Containers.Where(c=>c.Slots.Any(s=>!Data.Flag(s,"IsEmpty") && Data.Id(s["Id"])==id)).ToList();
            EquipmentTotals(db,id,copy,affected);
            original.Replace(copy);Entries[id]=copy;MarkChanged();
        }
        internal void Revert(ulong id)
        {
            var baseline=Opening;
            Data.Require(baseline.Entries.TryGetValue(id,out var prior),"This is a newly staged item. Use Delete to remove it.");
            var current=Entries[id];if(JToken.DeepEquals(current,prior))return;
            var restored=Data.Copy(prior);current.Replace(restored);Entries[id]=restored;MarkChanged();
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
            duplicates.Remove(id);MarkChanged();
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
        Dictionary<ulong,List<ItemSlot>> SlotMap()
        {
            var slots=new Dictionary<ulong,List<ItemSlot>>();
            for(int c=0;c<Containers.Count;c++){
                var container=Containers[c];
                for(int i=0;i<container.Slots.Count;i++){
                    var slot=container.Slots[i];if(Data.Flag(slot,"IsEmpty"))continue;
                    ulong id=Data.Id(slot["Id"]);
                    if(!slots.TryGetValue(id,out var list))slots.Add(id,list=new List<ItemSlot>());
                    list.Add(new ItemSlot(c,i,container.Name));
                }
            }
            return slots;
        }
        IReadOnlyList<ItemChange> CompareStaged()
        {
            var old=Opening.SlotMap();var current=SlotMap();
            var edits=new List<ItemChange>();var additions=new List<ItemChange>();
            var empty=new List<ItemSlot>();
            foreach(var id in Opening.Entries.Keys.Concat(Entries.Keys).Distinct()){
                Opening.Entries.TryGetValue(id,out var before);Entries.TryGetValue(id,out var after);
                var from=old.TryGetValue(id,out var a)?a:empty;
                var to=current.TryGetValue(id,out var b)?b:empty;
                if(JToken.DeepEquals(before,after) && from.SequenceEqual(to))continue;
                if(before==null){
                    Data.Require(to.Count==1,"A staged insertion must have one assigned slot.");
                    var insertion=new ItemChange(duplicates.Contains(id)?ChangeKind.Duplicate:ChangeKind.Insert,id,null,after,from,to);
                    var group=additions.FirstOrDefault(operation=>operation.SameAddition(insertion));
                    if(group==null)additions.Add(insertion);else group.AfterSlots.Add(to[0]);
                }else edits.Add(new ItemChange(after==null?ChangeKind.Remove:ChangeKind.Edit,id,before,after,from,to));
            }
            return edits.Concat(additions).ToArray();
        }
        internal string LoadoutSummary(Catalog db,ItemChange change)
        {
            if(change.Kind!=ChangeKind.Edit)return "";
            return EquipmentTotals(db,change.Id,change.After,change.AfterSlots.Select(s=>Containers[s.Container]).Distinct().ToList());
        }
        internal void ValidateStaged(Catalog catalog)
        {
            var before=Opening;
            bool itemAddedOrEdited=false;
            foreach(var entry in Entries){
                if(!before.Entries.TryGetValue(entry.Key,out var old) || !JToken.DeepEquals(entry.Value,old)){
                    Rules.Validate(catalog,entry.Value);
                    itemAddedOrEdited=true;
                }
            }
            if(itemAddedOrEdited)ValidateRepositoryPrice(catalog,RepositoryPrice(catalog));
            if(GoldChanged)ValidateGoldValue(catalog,Gold);
            foreach(var id in stagedAchievements.Keys)
                Data.Require(catalog.AchievementsById.ContainsKey(id),"Unknown achievement: "+id);
        }
        static void RemoveStringSetValues(JObject progression,string field,HashSet<string> remove)
        {
            if(!(progression[field] is JObject set) || !(set["_values"] is JArray values))return;
            for(int i=values.Count-1;i>=0;i--)
                if(values[i].Type==JTokenType.String && remove.Contains((string)values[i]))values.RemoveAt(i);
        }
        void ApplyStagedAchievements(JObject profile)
        {
            if(stagedAchievements.Count==0)return;
            var rawAch=Opening.Profile["AchievementsJson"];
            var achOrig=rawAch!=null && rawAch.Type==JTokenType.String && !string.IsNullOrWhiteSpace((string)rawAch)
                ?Data.Object((string)rawAch):null;
            var ach=achOrig!=null?Data.Copy(achOrig):new JObject();
            var completed=ach["CompletedAchievements"] as JArray;
            if(completed==null)ach["CompletedAchievements"]=completed=new JArray();
            var scores=ach["Scores"] as JArray;
            if(scores==null)ach["Scores"]=scores=new JArray();
            if(ach["TrackerState"]==null || ach["TrackerState"].Type==JTokenType.Null)
                ach["TrackerState"]=new JObject{["keys"]=new JArray(),["values"]=new JArray()};
            foreach(var item in stagedAchievements.Values){
                var def=item.Def;
                if(def.IsScoreBased){
                    int target=item.Unlock?Math.Max(OpeningAchievementScore(def),def.ScoreMaxValue):0;
                    JObject existing=null;
                    for(int i=0;i<scores.Count;i++){
                        if(scores[i] is JObject o && o["Value1"]?.Type==JTokenType.String && (string)o["Value1"]==def.ScoreId){
                            if(existing==null){existing=o;existing["Value2"]=target;}
                            else{scores.RemoveAt(i);i--;}
                        }
                    }
                    if(existing==null)scores.Add(new JObject{["Value1"]=def.ScoreId,["Value2"]=target});
                }else if(item.Unlock){
                    if(!completed.Any(t=>t.Type==JTokenType.String && (string)t==def.Id))completed.Add(def.Id);
                }else{
                    for(int i=completed.Count-1;i>=0;i--)
                        if(completed[i].Type==JTokenType.String && (string)completed[i]==def.Id)completed.RemoveAt(i);
                }
            }
            if(achOrig==null || !JToken.DeepEquals(ach,achOrig))profile["AchievementsJson"]=Data.Json(ach);
            var revoked=stagedAchievements.Values.Where(x=>!x.Unlock).Select(x=>x.Def).ToArray();
            if(revoked.Length==0)return;
            var revokedIds=new HashSet<string>(revoked.Select(d=>d.Id),StringComparer.Ordinal);
            var revokedTrophies=new HashSet<string>(revoked.Where(d=>d.HasTrophy).Select(d=>d.TrophyId),StringComparer.Ordinal);
            var rawProg=Opening.Profile["ProgressionJson"];
            if(rawProg!=null && rawProg.Type==JTokenType.String && !string.IsNullOrWhiteSpace((string)rawProg)){
                var progOrig=Data.Object((string)rawProg);
                var prog=Data.Copy(progOrig);
                RemoveStringSetValues(prog,"_previouslyCompletedAchievements",revokedIds);
                if(revokedTrophies.Count>0){
                    RemoveStringSetValues(prog,"_unlockedObjects",revokedTrophies);
                    RemoveStringSetValues(prog,"_newUnlockedObjects",revokedTrophies);
                    RemoveStringSetValues(prog,"_seenNewIndicators",revokedTrophies);
                }
                if(!JToken.DeepEquals(prog,progOrig))profile["ProgressionJson"]=Data.Json(prog);
            }
            if(revokedTrophies.Count>0){
                var rawUnlocks=Opening.Profile["UnlocksJson"];
                if(rawUnlocks!=null && rawUnlocks.Type==JTokenType.String && !string.IsNullOrWhiteSpace((string)rawUnlocks)){
                    var unlocksOrig=Data.Object((string)rawUnlocks);
                    var unlocks=Data.Copy(unlocksOrig);
                    if(unlocks["Unlocked"] is JArray list){
                        for(int i=list.Count-1;i>=0;i--){
                            if(list[i] is JObject o && (string)o["_category"]=="Furniture" && revokedTrophies.Contains((string)o["_id"]??""))
                                list.RemoveAt(i);
                        }
                    }
                    if(!JToken.DeepEquals(unlocks,unlocksOrig))profile["UnlocksJson"]=Data.Json(unlocks);
                }
            }
        }

        internal byte[] Encode()
        {
            if(!HasStagedChanges)return (byte[])Original.Clone();
            var root=Data.Copy(Root);
            var profile=Data.Copy(Profile);
            foreach(int i in dirtyStashes){
                if(JToken.DeepEquals(stashes[i],Opening.stashes[i]))continue;
                var text=Data.Json(stashes[i]);profile["Stashes"]["StashJsons"][i]=text;
                if(i==0)profile["StashJson"]=text; // Profile.SaveState also emits the default chest mirror.
            }
            ApplyStagedAchievements(profile);
            root["serializedSaveData"]["values"][profileIndex]=Data.Json(profile);
            var plain=Data.Utf8.GetBytes((bom?"\uFEFF":"")+Data.Json(root));
            using(var mem=new MemoryStream()){
                using(var zip=new DeflateStream(mem,CompressionLevel.Optimal,true)) zip.Write(plain,0,plain.Length);
                var bytes=mem.ToArray(); var verified=new SaveDocument(bytes);
                Data.Require(JToken.DeepEquals(verified.Root,root),"Staged save failed readback verification.");
                return bytes;
            }
        }
    }
}
