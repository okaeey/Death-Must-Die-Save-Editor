using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class ItemSlot : IEquatable<ItemSlot>
    {
        internal readonly int Container, Index;
        internal readonly string Name;
        internal ItemSlot(int container,int index,string name){Container=container;Index=index;Name=name;}
        public bool Equals(ItemSlot other)=>other!=null&&other.Container==Container&&other.Index==Index;
        public override bool Equals(object other)=>Equals(other as ItemSlot);
        public override int GetHashCode()=>Container*397^Index;
        public override string ToString()=>Name+" · slot "+(Index+1);
    }

    internal enum ChangeKind { Insert, Duplicate, Edit, Remove }
    internal sealed class ItemChange
    {
        internal readonly ChangeKind Kind;
        internal readonly JObject Before, After;
        internal readonly List<ItemSlot> BeforeSlots, AfterSlots;
        internal readonly ulong Id;
        internal ItemChange(ChangeKind kind,ulong id,JObject before,JObject after,IEnumerable<ItemSlot> oldSlots,IEnumerable<ItemSlot> newSlots)
        {
            Kind=kind;Id=id;Before=before==null?null:Data.Copy(before);After=after==null?null:Data.Copy(after);
            BeforeSlots=oldSlots.ToList();AfterSlots=newSlots.ToList();
        }
        internal bool SameAddition(ItemChange other)
        {
            if((Kind!=ChangeKind.Insert&&Kind!=ChangeKind.Duplicate)||Kind!=other.Kind||AfterSlots.Count==0||
                other.AfterSlots.Count!=1||AfterSlots[0].Container!=other.AfterSlots[0].Container)return false;
            if((bool?)After["IsUnique"]==true || (bool?)other.After["IsUnique"]==true)return JToken.DeepEquals(After,other.After);
            return JToken.DeepEquals(new JObject(After.Properties().Where(p=>p.Name!="Code").Select(p=>p.DeepClone())),
                new JObject(other.After.Properties().Where(p=>p.Name!="Code").Select(p=>p.DeepClone())));
        }
    }

    internal sealed class ReviewedWrite
    {
        internal readonly SaveDocument Document;
        internal readonly string Profile;
        internal readonly byte[] Bytes;
        internal readonly ItemChange[] Operations;
        internal ReviewedWrite(SaveDocument document,string profile)
        {
            Document=document;Profile=profile;Operations=document.StagedChanges.ToArray();
            Data.Require(Operations.Length>0,"There are no staged changes.");
            Bytes=document.Encode();
        }
        internal void Verify(SaveDocument document,string profile)
        {
            Data.Require(ReferenceEquals(Document,document)&&Profile==profile&&Bytes.SequenceEqual(document.Encode()),
                "The staged changes or active profile changed. Review them again before applying.");
        }
    }

    internal sealed class ModifierChange
    {
        internal readonly JToken Before,After;
        internal ModifierChange(JToken before,JToken after){Before=before;After=after;}
    }

    internal sealed class ItemComparison
    {
        internal readonly List<ModifierChange> Modifiers=new List<ModifierChange>();
        internal readonly List<string> Properties=new List<string>();
        internal int Added=>Modifiers.Count(c=>c.Before==null);
        internal int Removed=>Modifiers.Count(c=>c.After==null);
        internal int Updated=>Modifiers.Count-Added-Removed;
        internal ItemComparison(Catalog catalog,JObject before,JObject after)
        {
            CompareProperty("Item base","SubtypeCode",x=>catalog.Bases.TryGetValue((string)x,out var b)?b.PickerLabel:(string)x,before,after);
            CompareProperty("Rarity","Rarity",x=>PlayerText.Rarity((int)x),before,after);
            CompareProperty("Tier","TierIndex",x=>((int)x+1).ToString(),before,after);
            var opening=Data.Array(before,"Affixes");
            var final=Data.Array(after,"Affixes");
            var pairs=Enumerable.Repeat(-1,opening.Count).ToArray();
            var matched=new bool[final.Count];
            foreach(bool exact in new[]{true,false}){
                for(int i=0;i<opening.Count;i++){
                    if(pairs[i]>=0)continue;
                    for(int j=0;j<final.Count;j++){
                        if(matched[j] || (string)opening[i]["Code"]!=(string)final[j]["Code"] ||
                            exact&&!JToken.DeepEquals(opening[i],final[j]))continue;
                        pairs[i]=j;matched[j]=true;break;
                    }
                }
            }
            int t0=(int)before["TierIndex"],t1=(int)after["TierIndex"];
            for(int i=0;i<opening.Count;i++){
                int j=pairs[i];
                if(j<0){Modifiers.Add(new ModifierChange(opening[i],null));continue;}
                if(!JToken.DeepEquals(opening[i],final[j]) ||
                    t0!=t1&&!PlayerText.Modifier(catalog,opening[i],t0).Lines.SequenceEqual(PlayerText.Modifier(catalog,final[j],t1).Lines))
                    Modifiers.Add(new ModifierChange(opening[i],final[j]));
            }
            for(int j=0;j<final.Count;j++)if(!matched[j])Modifiers.Add(new ModifierChange(null,final[j]));
            var matchedOrder=pairs.Where(j=>j>=0).ToArray();
            if(!matchedOrder.SequenceEqual(matchedOrder.OrderBy(j=>j)))Properties.Add("Modifier order changed");
        }
        void CompareProperty(string label,string key,Func<JToken,string> format,JObject before,JObject after)
        {
            if(!JToken.DeepEquals(before[key],after[key]))Properties.Add(label+" · "+format(before[key])+" → "+format(after[key]));
        }
    }
}

