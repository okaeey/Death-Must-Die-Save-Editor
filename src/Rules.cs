using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal static class Rules
    {
        internal static List<string> Validate(Catalog db,JObject item)
        {
            string subtype=Data.String(item,"SubtypeCode");
            Data.Require(db.Bases.TryGetValue(subtype,out var b),"Unrecognized item base: "+subtype);
            int tier=Data.Integer(item,"TierIndex"), rarity=Data.Integer(item,"Rarity");
            Data.Require(tier>=0&&tier<5&&rarity>=0&&rarity<6,"Tier or rarity is outside the game's tables.");
            Data.Require(Data.Integer(item,"Type")==b.Type && Data.Flag(item,"IsUnique")==b.Unique,"Item type disagrees with the installed definition.");
            Data.Flag(item,"WasOwnedByPlayer");
            string code=Data.String(item,"Code");
            var a=Data.Array(item,"Affixes");
            if(b.Unique){
                Data.Require(code==b.Code && rarity==b.Rarity && tier==b.Tier && JToken.DeepEquals(a,b.Fixed),"The game recreates this unique from its installed template.");
            }else Data.Require(Guid.TryParseExact(code,"D",out _),"Invalid ordinary item GUID.");
            var warnings=new List<string>();
            Data.Require(a.Count<=db.Stats.Count,"There are "+db.Stats.Count+" distinct affix definitions in this installed build. Each code can be selected once.");
            var used=new HashSet<string>();
            bool extendedFrequency=false, extraHits=false;
            long value=0; float gold=0;
            foreach(var entry in a)
            {
                string k=Data.String(entry,"Code"); int n=Data.Integer(entry,"Levels"); Data.Flag(entry,"Enhanced");
                Data.Require(db.Stats.TryGetValue(k,out var s),"Unknown affix: "+k);
                Data.Require(used.Add(k),"Duplicate affix: "+s.Name);
                if(!b.Unique){
                    if(s.AuthoredOnly) {
                        Data.Require(n==1 || s.SupportedExamples(tier).Contains(n),s.Name+". "+s.Limits(tier)+". "+s.Policy.Reason);
                    }else {
                        int limit=s.Limit(tier,db.AllowExperimental);
                        Data.Require(n<=limit,s.Name+" exceeds the "+(db.AllowExperimental?"experimental":"default")+" evidence range of "+limit+" levels. "+s.Policy.Reason+
                            (!db.AllowExperimental && n<=s.Limit(tier,true)?" Enable Allow experimental values under Advanced modifier settings to use this amount.":""));
                        if(n>s.Limit(tier))warnings.Add(s.Name+" uses experimental levels ("+n+"). "+s.Policy.Reason);
                    }
                }
                Data.Require(n>=1,"Use one or more whole affix levels. Remove the affix for zero. Penalties use their own signed effect definitions.");
                extendedFrequency|=s.Policy.Family=="Action frequency" && n>Math.Max(1,s.Peak(tier));
                extraHits|=s.Policy.Family=="Entity or hit count" && (s.Step>0 || s.ScaleStep>0);
                long points=(long)n*s.Cost[tier];
                value+=points;
                gold+=(float)points*(float)s.Gold;
            }
            NumericPolicy.Price(tier,rarity,value,gold,a.Count);
            if(extendedFrequency && extraHits)warnings.Add("This item combines above-budget action frequency with additional projectiles, summons or hits. Their combined event rate depends on the skill. Sustained combat performance is unmeasured.");
            return warnings.Distinct().ToList();
        }
        internal static JObject Portable(Catalog db,JObject item)
        {
            Validate(db,item);
            return new JObject {["Format"]=1,["Build"]=Installation.Build,["Subtype"]=item["SubtypeCode"].DeepClone(),
                ["Tier"]=item["TierIndex"].DeepClone(),["Rarity"]=item["Rarity"].DeepClone(),["Affixes"]=item["Affixes"].DeepClone()};
        }
        internal static JObject Import(Catalog db,JObject preset)
        {
            Data.Require(Data.Integer(preset,"Format")==1 && Data.String(preset,"Build")==Installation.Build,"Preset version or game build is incompatible.");
            Data.Require(db.Bases.TryGetValue(Data.String(preset,"Subtype"),out var b),"Preset base is missing.");
            var item=db.Create(b);
            item["TierIndex"]=Data.Integer(preset,"Tier"); item["Rarity"]=Data.Integer(preset,"Rarity");
            item["Affixes"]=new JArray(Data.Array(preset,"Affixes").Select(a=>Catalog.Affix(Data.String(a,"Code"),Data.Integer(a,"Levels"),Data.Flag(a,"Enhanced"))));
            Validate(db,item); return item;
        }
    }
}
