using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class Stat
    {
        internal readonly ItemPresentation Display=new ItemPresentation();
        internal string Code,Name,Kind,Group,Ability,Pass,Target,Parameter,Description;
        internal bool Special,Simple,FixedRoll,FixedComponents,ReviewedSpecial;
        internal bool AuthoredOnly=>Special && !FixedComponents && !ReviewedSpecial;
        internal string SpecialScaleKind;
        internal int[] Cost, MaxValues;
        internal double[] Divisor;
        internal double Gold,Amount,Step,ScaleAmount,ScaleStep;
        internal readonly HashSet<int>[] Authored=Enumerable.Range(0,5).Select(t=>new HashSet<int>()).ToArray();
        internal readonly HashSet<int>[] Observed=Enumerable.Range(0,5).Select(t=>new HashSet<int>()).ToArray();
        internal IEnumerable<int> SupportedExamples(int t)=>Authored[t].Concat(Observed[t]);
        internal RangePolicy Policy;
        internal bool IsRarityRoll=>Ability=="gstatm_base" && (Target=="prr" || Target=="pre" || Target=="prm" || Target=="prl");
        internal bool Percent=>Parameter=="per" || Parameter=="cha" || IsRarityRoll || IsDropModifier;
        internal bool IsDropModifier=>Ability=="gstatm_base" && (Target=="puniq" || Target=="pcomm" || Target=="prare" || Target=="pepic" || Target=="pmyth" || Target=="pimmo");
        internal bool Weight=>Ability=="god_weight" || (Ability=="gstatm_base" && !IsRarityRoll && !IsDropModifier);
        internal int MaxNormal(int tier,int type)
        {
            int[] order={0,1,2,3,4,5,6,8,9,7};
            return type<10 ? MaxValues[tier*10+order[type]]/Cost[tier] : 0;
        }
        internal int Peak(int tier) => MaxValues.Skip(tier*10).Take(10).Max()/Cost[tier];
        internal int Limit(int tier,bool experimental=false)
        {
            int authored=SupportedExamples(tier).DefaultIfEmpty(1).Max();
            if(AuthoredOnly)return authored;
            if(FixedComponents && Special)return experimental?NumericPolicy.PriceBound(tier,0,Cost[tier],Gold):Math.Max(4096,authored);
            int covered=Math.Max(1,Math.Max(authored,Special?0:Peak(tier)));
            // The 1.0 Unity fixtures already exercised four times the tier budget for global damage.
            if(Code=="d%")covered=Math.Max(covered,4*Peak(tier));
            double bound=experimental?Policy.Experimental:Policy.Extended;
            double amt=Step!=0?Amount:ScaleAmount, step=Step!=0?Step:ScaleStep;
            if(bound<=0 || step==0)return covered;
            decimal candidate=1+(Convert.ToDecimal(bound)*Convert.ToDecimal(Divisor[tier])-Math.Abs(Convert.ToDecimal(amt)))/Math.Abs(Convert.ToDecimal(step));
            return Math.Max(covered,decimal.ToInt32(Math.Min(int.MaxValue,Math.Max(0,decimal.Floor(candidate)))));
        }
        internal string Limits(int t,int rarity=0)
        {
            if(AuthoredOnly)return "Reviewed levels: "+string.Join(", ",SupportedExamples(t).Concat(new[]{1}).Distinct().OrderBy(n=>n));
            int price=NumericPolicy.PriceBound(t,rarity,Cost[t],Gold);
            int regular=Math.Min(price,Limit(t)),advanced=Math.Min(price,Limit(t,true));
            return "Default 1–"+regular+" levels"+(advanced>regular?" · experimental to "+advanced:" · no additional experimental range");
        }
        internal int LevelsForEffect(string text,int tier,bool nearest=false)
        {
            Data.Require(Simple && Step!=0,"This effect has no invertible linear conversion. Use affix levels.");
            Data.Require(decimal.TryParse(text,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out decimal requested),"Enter a finite number using a decimal point.");
            decimal unit=Display.DisplayFactor(this);
            decimal exact=1m+(requested/unit*(decimal)Divisor[tier]-(decimal)Amount)/(decimal)Step;
            if(nearest && exact>=0.5m)exact=decimal.Round(exact,0,MidpointRounding.AwayFromZero);
            Data.Require(exact==decimal.Truncate(exact) && exact>=1 && exact<=int.MaxValue,"That amount cannot be represented by a positive whole number of affix levels.");
            return (int)exact;
        }
        internal double Component(int levels,int tier)=>(Amount+Step*(levels-1))/Divisor[tier];
        internal string Effect(int level,int tier)
        {
            if(!Simple) return FixedComponents?"Fixed ability parameters":"Scripted effect · see Details";
            double value=Component(level,tier);
            if(Code=="e")return value.ToString("0.####",CultureInfo.InvariantCulture)+" raw, "+(100*NumericPolicy.Dodge(value)).ToString("0.####",CultureInfo.InvariantCulture)+"% dodge alone";
            if(Percent)return (value*100).ToString("0.####",CultureInfo.InvariantCulture)+(IsRarityRoll?" pp":"%");
            return value.ToString("0.#####",CultureInfo.InvariantCulture)+" "+(Weight?"weight units":Pass=="base"?"flat":"units");
        }
        public override string ToString()=>Name;
    }
    internal sealed class BaseItem
    {
        internal string OrdinaryBase,ClassLabel,CharacterLabel,PickerLabel,EquipColumn,EquipSummary;
        internal string Code,Name,Character,Class,Icon="default",Drop="default";
        internal int Type,Rarity,Tier;
        internal bool Unique;
        internal string[] BaseStats;
        internal JArray Fixed = new JArray();
        public override string ToString()=>PickerLabel??Name;
    }
    internal sealed class Catalog
    {
        internal static readonly string[] Types={"Weapon","Head","Torso","Hands","Waist","Feet","Ring","Amulet","Relic","Jewel","Lore"};
        internal static readonly string[] Rarities={"Broken","Common","Rare","Epic","Mythic","Immortal"};
        static readonly string[] typeCodes={"weap","head","tors","hand","wais","feet","ring","amul","reli","jewl","lore"};
        static readonly string[] rarityCodes={"brok","comm","rare","epic","myth","immo"};
        internal readonly Dictionary<string,Stat> Stats=new Dictionary<string,Stat>(StringComparer.Ordinal);
        internal readonly Dictionary<string,BaseItem> Bases=new Dictionary<string,BaseItem>(StringComparer.Ordinal);
        internal readonly Dictionary<string,string[]> ClassCharacters=new Dictionary<string,string[]>(StringComparer.Ordinal);
        internal readonly Dictionary<string,string> CharacterNames=new Dictionary<string,string>(StringComparer.Ordinal);
        internal readonly Installation Install;
        internal bool AllowExperimental;
        internal Catalog(Installation install)
        {
            Install=install;
            byte[] b=File.ReadAllBytes(Path.Combine(install.Folder,"sharedassets0.assets"));
            // Per-ability level-growth flags in the fingerprinted TextAsset. Each group uses a five-column parameter tuple.
            int[] growthStarts={132,221,310,363,381,399,415,431};
            int[] growthCounts={14,14,8,1,1,1,1,1};
            int[] handlerCols={106,200,289,348,366,384,402,418};
            foreach(var r in Rows(b,"Items_AffixesBoons",2))
            {
                var stat=new Stat {Code=r[1],Name=r[2].Trim('"'),Group=r[3],Kind=r[5],Special=r[6]=="TRUE",Gold=Number(r[8]),FixedRoll=r[24]=="TRUE",
                    Cost=r.Skip(9).Take(5).Select(Int).ToArray(),Divisor=r.Skip(14).Take(5).Select(Number).ToArray(),
                    MaxValues=r.Skip(32).Take(50).Select(Int).ToArray(),Ability=r[106],Pass=r[108],Target=r[110],Parameter=r[130]};
                Data.Require(stat.Cost.All(x=>x>0)&&stat.Divisor.All(x=>x>0),"Invalid tier table: "+stat.Code);
                // Inspect only active ability slots (matching Parser.TryParseAffixAbility / ItemPresentation.Read) so empty-ability no-ops stay FixedComponents.
                var activeGrows=new List<int>();
                var growingValues=new List<(string id,double rate)>();
                for(int a=0;a<growthStarts.Length;a++){
                    if(string.IsNullOrWhiteSpace(r[handlerCols[a]]))continue;
                    var slotParams=new List<(string id,double val,double growth,int col)>();
                    for(int j=0;j<growthCounts[a];j++){
                        int p=growthStarts[a]+5*j;
                        if(r[p-3]=="0")break;
                        if(string.IsNullOrWhiteSpace(r[p-2]))continue;
                        double val=Number(r[p-1]);
                        double growth=r[p]=="1"?val:0;
                        if(r[p]=="1" && val!=0)activeGrows.Add(p);
                        slotParams.Add((r[p-2],val,growth,p));
                    }
                    var powIdx=slotParams.FindIndex(x=>x.id=="pow" && x.growth>0);
                    if(powIdx>=0){
                        double powG=slotParams[powIdx].growth;
                        for(int k=0;k<slotParams.Count;k++)
                            if(slotParams[k].id=="minpow" || slotParams[k].id=="maxpow")
                                slotParams[k]=(slotParams[k].id,slotParams[k].val,slotParams[k].val*powG,slotParams[k].col);
                        slotParams[powIdx]=(slotParams[powIdx].id,slotParams[powIdx].val,0,slotParams[powIdx].col);
                    }
                    foreach(var sp in slotParams)if(sp.growth!=0)growingValues.Add((sp.id,sp.growth));
                }
                var grows=activeGrows.ToArray();
                stat.FixedComponents=grows.Length==0;
                stat.Simple=r[106]=="sc" && r[107]=="pass" && (r[108]=="base"||r[108]=="mult") && (r[130]=="val"||r[130]=="per") && r[135]=="" && r[200]=="";
                if(!stat.Special && r[200]=="" && r[131]!="" && (r[132]=="0" || r[132]=="1")){
                    if((stat.Ability=="gstatm_base" && r[130]=="val") || (stat.Ability=="god_weight" && r[130]=="st1")){
                        stat.Simple=true;stat.Target=r[108];stat.Pass="flat";
                    }
                    if(new[]{"reroll","banish","skip","revivals","boon_slot"}.Contains(stat.Ability) && r[130]=="st1")
                        stat.Simple=true;
                    if(stat.Ability=="dmg_vs" && r[130]=="per" || stat.Ability=="heal_self_flat" && (r[130]=="cha" || r[130]=="val"))
                        stat.Simple=true;
                }
                if(stat.Simple){ stat.Amount=Number(r[131]); stat.Step=stat.Amount*Number(r[132]); }
                // Only expand a named effect when its growing parameter(s) belong to a reviewed handler.
                if(stat.Special && grows.Length==1 && grows[0]<=197 && Number(r[grows[0]-1])>0){
                    int i=grows[0];string param=r[i-2];
                    bool statusChance=stat.Ability=="apply_status" && param=="cha";
                    bool damage=stat.Ability=="dmg_vs" && param=="per";
                    bool heal=stat.Ability=="heal_self_flat" && param=="val";
                    bool scalar=stat.Ability=="sc" && (stat.Pass=="base" || stat.Pass=="mult") &&
                        (param=="val" || param=="per") && new[]{"pow","arm","eva","hp","hpr","hpg","cch"}.Contains(stat.Target);
                    if(statusChance || damage || heal || scalar){
                        stat.ReviewedSpecial=true;stat.Simple=true;stat.Parameter=param;
                        stat.Amount=stat.Step=Number(r[i-1]);
                    }
                }
                stat.Display.Read(r,growthStarts,growthCounts);
                if(!stat.Simple && growingValues.Count>=2){
                    ConfigureAuditedMultiParam(stat,growingValues);
                }
                stat.Policy=RangePolicy.For(stat);
                if(string.IsNullOrWhiteSpace(stat.Name))stat.Name=Words(stat.Code);
                Stats.Add(stat.Code,stat);
            }
            foreach(var r in Rows(b,"Items_Subtypes",1)){
                var item=Make(r,false);
                item.Rarity=Index(rarityCodes,r[6]);
                item.BaseStats=new[]{r[29],r[37],r[41]}.Where(Stats.ContainsKey).Distinct().ToArray();
                Bases.Add(item.Code,item);
            }
            foreach(var r in Rows(b,"Items_Uniques",1)){
                var item=Make(r,true);
                item.OrdinaryBase=r[70];item.Tier=Int(r[6])-1; item.Rarity=Index(rarityCodes,r[11]); item.Icon=r[94]; item.Drop=r[96];
                for(int i=25;i<=65;i+=4) if(r[i]!=""){
                    var stat=Stats[r[i]]; int value=Int(r[i+1]); int cost=stat.Cost[item.Tier];
                    Data.Require(value%cost==0,"Unique template levels could not be decoded: "+item.Code);
                    item.Fixed.Add(Affix(stat.Code,value/cost));
                    stat.Authored[item.Tier].Add(value/cost);
                }
                Bases.Add(item.Code+"_subtype",item);
            }
            Calibration.Apply(this);
            var local=new EnglishNames(install.Folder);
            var common=local.Table("Loc_ItemSubtypes");var uniques=local.Table("Loc_ItemUniques");
            foreach(var item in Bases.Values)if((item.Unique?uniques:common).TryGetValue(item.Code,out var localized))item.Name=Regex.Replace(localized,@"</?[^>]+>","");
            var descriptions=local.Table("Loc_ItemAffixes");
            var specials=local.Table("Loc_ItemSpecialAffixNames");var prefixes=local.Table("Loc_ItemPrefixes");var suffixes=local.Table("Loc_ItemSuffixes");var labels=local.Table("Loc_Stats");
            var classes=local.Table("Loc_ItemClasses");var characters=local.Table("Loc_CharacterNames");
            foreach(var pair in characters)CharacterNames[pair.Key]=ItemPresentation.Plain(pair.Value);
            LoadCharacterClasses(b,characters);
            foreach(var item in Bases.Values){
                if(classes.TryGetValue(item.Class,out var cls))item.ClassLabel=ItemPresentation.Plain(cls);
                if(characters.TryGetValue(item.Character,out var hero))item.CharacterLabel=ItemPresentation.Plain(hero);
                DescribeEquip(item);
            }
            foreach(var stat in Stats.Values){stat.Display.Describe(stat,descriptions,specials,prefixes,suffixes,labels);stat.Description=stat.Display.Text;}
            foreach(var group in Stats.Values.GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1).ToArray()){
                foreach(var st in group){
                    bool isPct=st.Percent || st.Display.Parts.Any(p=>p.Id=="per");
                    st.Name+=" · "+(st.Special?"special effect":st.IsRarityRoll?"offer bonus":isPct?"percentage":st.Weight?"weight":"flat");
                }
            }
            foreach(var group in Stats.Values.GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1).ToArray()){
                int sequence=0;foreach(var st in group.OrderBy(x=>x.Code,StringComparer.Ordinal))st.Name+=" · "+(++sequence);
            }
            foreach(var item in Bases.Values){
                string kind=(item.Unique?"Unique ":"")+Types[item.Type];
                item.PickerLabel=item.Name.Equals(kind,StringComparison.OrdinalIgnoreCase)?item.Name:item.Name+" · "+kind;
                if(!string.IsNullOrEmpty(item.CharacterLabel))item.PickerLabel+=" · "+item.CharacterLabel;
            }
            foreach(var group in Bases.Values.GroupBy(x=>x.PickerLabel).Where(g=>g.Count()>1).ToArray()){
                int sequence=0;foreach(var bitem in group.OrderBy(x=>x.Code,StringComparer.Ordinal))bitem.PickerLabel+=" · Variant "+(++sequence);
            }
        }
        static void ConfigureAuditedMultiParam(Stat stat,List<(string id,double rate)> growing)
        {
            bool pureDamage=stat.Special && growing.All(g=>(g.id=="minpow" || g.id=="maxpow") && g.rate>0);
            if(pureDamage){
                double maxRate=growing.Max(g=>g.rate);
                stat.ReviewedSpecial=true;
                stat.SpecialScaleKind="pure_damage";
                stat.ScaleAmount=stat.ScaleStep=maxRate;
                return;
            }
            switch(stat.Code){
                case "TerracottaAmulet":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="summon_pool";
                    stat.ScaleAmount=stat.ScaleStep=growing.Max(g=>Math.Abs(g.rate));return;
                case "CrystalBall":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="world_weight";
                    stat.ScaleAmount=stat.ScaleStep=growing.Max(g=>Math.Abs(g.rate));return;
                case "DiabolicII":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="burn_damage";
                    stat.ScaleAmount=stat.ScaleStep=growing.Max(g=>Math.Abs(g.rate));return;
                case "FallOfTheKing":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="damage_mult";
                    stat.ScaleAmount=stat.ScaleStep=growing.Max(g=>Math.Abs(g.rate));return;
                case "Madness":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="madness_speed";
                    stat.ScaleAmount=stat.ScaleStep=growing[1].rate;return;
                case "MermaidTear":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="dash_distance_special";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing[0].rate);return;
                case "SnowswatchSnowGlobe":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="snowglobe_speed";
                    stat.ScaleAmount=stat.ScaleStep=growing.Max(g=>Math.Abs(g.rate));return;
                case "Iceblock":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="damage_reduction_cliff";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing[0].rate);return;
                case "TheCaterpillar":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="caterpillar_armor";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing[0].rate);return;
                case "TheDeathAdder":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="death_adder_kill";
                    stat.ScaleAmount=stat.ScaleStep=growing.Max(g=>Math.Abs(g.rate));return;
                case "TheNecromancersAmulet":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="summon_cap";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing.First(g=>g.id=="mcnt").rate);return;
                case "FlyingCarpet":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="flying_carpet";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing.First(g=>g.id=="per").rate);return;
                case "Shepherd":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="shepherd";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing.First(g=>g.id=="per").rate);return;
                case "soh6":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="fire_trails";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing.First(g=>g.id=="cha").rate);return;
                case "JadeRabbit":
                    stat.ReviewedSpecial=true;stat.SpecialScaleKind="boon_slot_special";
                    stat.ScaleAmount=stat.ScaleStep=1;return;
                case "drng%":
                case "drng%-":
                    stat.SpecialScaleKind="dash_distance_dual";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing[0].rate);return;
                case "s%":
                    stat.SpecialScaleKind="dual_speed";
                    stat.ScaleAmount=stat.ScaleStep=growing.Max(g=>Math.Abs(g.rate));return;
                case "v%":
                case "v%-":
                    stat.SpecialScaleKind="velocity_interval";
                    stat.ScaleAmount=stat.ScaleStep=Math.Abs(growing[1].rate);return;
            }
        }
        static BaseItem Make(string[] r,bool unique) => new BaseItem {Code=r[1],Name=Words(r[1]),Class=r[3],Character=r[4],Type=Index(typeCodes,r[2]),Unique=unique};
        static int Index(string[] list,string value){int i=Array.IndexOf(list,value); Data.Require(i>=0,"Unknown game table code: "+value);return i;}
        static double Number(string s)=>s.Length==0?0:double.Parse(s,CultureInfo.InvariantCulture);
        static int Int(string s)=>s.Length==0?0:int.Parse(s,CultureInfo.InvariantCulture);
        internal static string Words(string s)
        {
            var parts=s.Split('_');
            if(parts.Length>1 && parts[0].Length==4 && char.IsDigit(parts.Last().FirstOrDefault()))
                return string.Join(" ",parts.Skip(1))+" · "+parts[0];
            return Regex.Replace(s.Replace('_',' '),@"(?<=[a-z])(?=[A-Z])"," ");
        }
        static IEnumerable<string[]> Rows(byte[] b,string name,int skip)
        {
            var lines=AssetLines(b,name);
            Data.Require(lines[skip-1].StartsWith("n/a;code;"),"Unexpected game table header: "+name);
            return lines.Skip(skip).Select(row=>row.Split(';')).Where(r=>r[0]=="" && r.Length>2 && r[1]!="").ToArray();
        }
        static string[] AssetLines(byte[] b,string name)
        {
            byte[] n=Encoding.ASCII.GetBytes(name);
            for(int p=0;p<b.Length-n.Length-8;p+=4)
            {
                if(BitConverter.ToInt32(b,p)!=n.Length || b[p+4]!=n[0]) continue;
                if(!n.SequenceEqual(b.Skip(p+4).Take(n.Length))) continue;
                int j=(p+4+n.Length+3)&~3, length=BitConverter.ToInt32(b,j);
                Data.Require(length>0 && length<=b.Length-j-4,"Invalid asset size.");
                return Data.Utf8.GetString(b,j+4,length).Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries);
            }
            throw new InvalidDataException("Game table missing: "+name);
        }
        // Matches Death.Data.Parsing.Parser.ParseCharacter / ParseAllItemClassesAndOffset on sharedassets0.assets.
        void LoadCharacterClasses(byte[] b,Dictionary<string,string> characters)
        {
            var lines=AssetLines(b,"Characters");
            Data.Require(lines.Length>1 && lines[0].StartsWith("n/a;code;"),"Unexpected game table header: Characters");
            var header=lines[0].Split(';');
            int start=Array.IndexOf(header,"Weapon");
            int end=start>=0?Array.IndexOf(header,"eol",start):-1;
            Data.Require(start>=0 && end>start,"Unexpected Characters class columns.");
            var map=new Dictionary<string,List<string>>(StringComparer.Ordinal);
            foreach(var row in lines.Skip(1).Select(x=>x.Split(';')).Where(r=>r[0]=="" && r.Length>end && r[1]!="")){
                string hero=characters.TryGetValue(row[1],out var loc)?ItemPresentation.Plain(loc):row[1];
                for(int i=start;i<end;i++){
                    if(header[i].StartsWith("#",StringComparison.Ordinal))continue;
                    string cls=row[i];
                    if(string.IsNullOrEmpty(cls) || cls=="none")continue;
                    if(!map.TryGetValue(cls,out var list))map[cls]=list=new List<string>();
                    if(!list.Contains(hero))list.Add(hero);
                }
            }
            foreach(var pair in map)ClassCharacters[pair.Key]=pair.Value.ToArray();
        }
        void DescribeEquip(BaseItem item)
        {
            bool hasClass=!string.IsNullOrEmpty(item.Class) && item.Class!="none";
            bool hasChar=!string.IsNullOrEmpty(item.Character) && item.Character!="none";
            if(item.Type==10){item.EquipColumn="None";item.EquipSummary="Not equippable (Lore)";return;}
            if(hasChar){
                string hero=item.CharacterLabel??item.Character;
                item.EquipColumn=hero;
                item.EquipSummary=hasClass?(item.ClassLabel??item.Class)+" · "+hero+" only":hero+" only";
                return;
            }
            if(hasClass){
                string cls=item.ClassLabel??item.Class;
                item.EquipColumn=cls;
                item.EquipSummary=ClassCharacters.TryGetValue(item.Class,out var heroes) && heroes.Length>0
                    ? cls+" ("+string.Join(", ",heroes)+")" : cls;
                return;
            }
            item.EquipColumn="All";item.EquipSummary="All characters";
        }
        internal string CharacterHeading(string code)
        {
            if(string.IsNullOrEmpty(code))return "";
            if(CharacterNames.TryGetValue(code,out var hero) && !string.IsNullOrWhiteSpace(hero) && !hero.Equals(code,StringComparison.OrdinalIgnoreCase))
                return code+" ("+hero+")";
            return code;
        }
        internal void LocalizeContainers(SaveDocument doc)
        {
            if(doc==null)return;
            foreach(var c in doc.Containers){
                if(string.IsNullOrEmpty(c.CharacterCode))continue;
                string prefix=c.CharacterCode+" · ";
                string heading=CharacterHeading(c.CharacterCode);
                c.DisplayName=c.Name.StartsWith(prefix,StringComparison.Ordinal)?heading+c.Name.Substring(c.CharacterCode.Length):c.Name;
            }
        }
        internal string EquipColumn(JObject item)=>Bases.TryGetValue((string)item["SubtypeCode"]??"",out var b)?b.EquipColumn:((int?)item["Type"]==10?"None":"All");
        internal string EquipSummary(JObject item)=>Bases.TryGetValue((string)item["SubtypeCode"]??"",out var b)?b.EquipSummary:((int?)item["Type"]==10?"Not equippable (Lore)":"All characters");
        internal static JObject Affix(string code,int levels,bool enhanced=false)=>new JObject {["Code"]=code,["Levels"]=levels,["Enhanced"]=enhanced};
        internal JObject Create(BaseItem b)
        {
            var aff=b.Unique?(JArray)b.Fixed.DeepClone():new JArray(b.BaseStats.Select(code=>Affix(code,1)));
            return new JObject {["Code"]=b.Unique?b.Code:Guid.NewGuid().ToString(),["Type"]=b.Type,["Rarity"]=b.Rarity,["TierIndex"]=b.Tier,
                ["IsUnique"]=b.Unique,["SubtypeCode"]=b.Code+(b.Unique?"_subtype":""),["IconVariant"]=b.Icon,["DropVariant"]=b.Drop,
                ["Affixes"]=aff,["WasOwnedByPlayer"]=true};
        }
        internal JObject EditableCopy(JObject unique)
        {
            var template=Bases[(string)unique["SubtypeCode"]];
            Data.Require(template.Unique && !string.IsNullOrEmpty(template.OrdinaryBase) && Bases.TryGetValue(template.OrdinaryBase,out _),"No ordinary base is listed for this unique.");
            var b=Bases[template.OrdinaryBase];Data.Require(b.Type==template.Type && !b.Unique,"The ordinary base is incompatible.");
            var copy=Create(b);copy["Rarity"]=template.Rarity;copy["TierIndex"]=template.Tier;copy["Affixes"]=template.Fixed.DeepClone();
            return copy;
        }
        internal string Name(JObject item)=>Bases.TryGetValue((string)item["SubtypeCode"],out var b)?b.Name:(string)item["SubtypeCode"];
    }
}
