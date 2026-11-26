using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DeathWorkshop
{
    internal sealed class EffectParameter
    {
        internal int Ability;
        internal string Id,LabelKey,Pattern;
        internal float Base,Growth,Scaling;
        internal float At(int level,double divisor)
        {
            float d=(float)divisor;
            return (float)(Base/d+(double)(Growth/d)*(level-1));
        }
    }
    internal sealed class ItemPresentation
    {
        static readonly CultureInfo Culture=CultureInfo.InvariantCulture;
        static readonly Regex Inline=new Regex(@"\{(\d+):stat\(([^()]+)\)\}");
        static readonly Regex Rich=new Regex(@"</?(?:color|b|i|size|nobr)(?:=[^>]*)?>",RegexOptions.IgnoreCase);
        internal readonly List<EffectParameter> Parts=new List<EffectParameter>();
        internal string Prefix,Suffix,Source,Search,Text,RawText;
        internal bool WordingUnverified;
        string hieroglyphCharge;
        bool fixedMasterOffer;
        internal string HieroglyphCharge=>hieroglyphCharge;
        internal bool ExcludedFromOrdinaryGeneration=>hieroglyphCharge!=null || fixedMasterOffer;
        internal string GenerationNote=>hieroglyphCharge!=null
            ?"Authored on the Common tier-2 Ancient Hieroglyph relic. Ordinary drops cannot roll this modifier."
            :fixedMasterOffer?"Authored on the Mythic tier-1 215 amulet. Ordinary drops cannot roll this modifier.":null;
        internal static string Plain(string s)=>Rich.Replace(s??"","").Trim();
        internal void Read(string[] row,int[] starts,int[] counts)
        {
            int[] handlers={106,200,289,348,366,384,402,418};
            int actual=-1;
            for(int a=0;a<starts.Length;a++){
                if(string.IsNullOrWhiteSpace(row[handlers[a]]))continue;
                actual++;
                for(int i=0;i<counts[a];i++){
                int p=starts[a]+i*5;
                if(row[p-3]=="0")break;
                if(string.IsNullOrEmpty(row[p-2]))continue;
                float value=Number(row[p-1]);
                if(row[p-2]=="rad")value=(float)Math.PI*value*value;
                Parts.Add(new EffectParameter{Ability=actual,Id=row[p-2],LabelKey=row[p-3],Base=value,Growth=value*Number(row[p]),Scaling=Number(row[p+1])});
                }
                var power=Parts.FirstOrDefault(p=>p.Ability==actual && p.Id=="pow");
                if(power!=null && power.Growth>0){
                    foreach(var endpoint in Parts.Where(p=>p.Ability==actual && (p.Id=="minpow" || p.Id=="maxpow")))endpoint.Growth=endpoint.Base*power.Growth;
                    power.Growth=0;
                }
            }
        }
        static float Number(string s)=>string.IsNullOrEmpty(s)?0:float.Parse(s,Culture);
        internal void Describe(Stat st,Dictionary<string,string> descriptions,Dictionary<string,string> names,
            Dictionary<string,string> prefixes,Dictionary<string,string> suffixes,Dictionary<string,string> labels)
        {
            string legacy=st.Name;
            descriptions.TryGetValue(st.Code,out RawText);Text=Plain(RawText);
            prefixes.TryGetValue(st.Code,out Prefix);suffixes.TryGetValue(st.Code,out Suffix);
            foreach(var p in Parts)if(labels.TryGetValue(p.LabelKey,out var label))p.Pattern=Plain(label);
            string name=null;
            if(st.Special && names.TryGetValue(st.Code,out var special))name=Plain(special);
            if(string.IsNullOrWhiteSpace(name) && Inline.IsMatch(Text)){
                name=Regex.Replace(Inline.Replace(Text,""),@"\s+"," ").Trim();
                int aside=name.IndexOf(" (",StringComparison.Ordinal);if(aside>0)name=name.Substring(0,aside);
            }
            Source=string.IsNullOrWhiteSpace(name)?"Definition name; gameplay description may be incomplete.":"English name or wording from the installed game.";
            if(!string.IsNullOrWhiteSpace(name))st.Name=name;
            WordingUnverified=string.IsNullOrWhiteSpace(Text) || Text=="Text" ||
                (Text.Length>=8 && Text.Count(char.IsLetter)*4<Text.Length);
            if(WordingUnverified){
                st.Name+=" · Unverified description";
                Source="The installed English description is absent, a placeholder, or unreadable. Game behavior is unverified for this entry.";
            }
            switch(st.Code){
                case "AncientHieroglyph1": hieroglyphCharge="Rerolls";break;
                case "AncientHieroglyph2": hieroglyphCharge="Banishes";break;
                case "AncientHieroglyph3": hieroglyphCharge="Alterations";break;
            }
            fixedMasterOffer=st.Code=="215";
            if(ExcludedFromOrdinaryGeneration){
                st.Name=hieroglyphCharge!=null?"Ancient Hieroglyph: "+hieroglyphCharge:"Master Offers (fixed · 215)";
                WordingUnverified=false;
                Source="Effect identified from the installed game handler. The original English description is incomplete.";
            }
            if(st.Simple && st.Step<0)st.Name+=" (reduction)";
            Search=string.Join(" ",new[]{st.Name,legacy,st.Code,Prefix,Suffix,Text,st.Group,st.Policy.Family,
                st.Code=="h"?"maximum health hit points life":st.Code=="e"?"dodge avoidance":"",st.IsRarityRoll?"blessings rarity chance":""});
        }
        internal decimal DisplayFactor(Stat st)
        {
            foreach(Match m in Inline.Matches(Text??"")){
                var fields=m.Groups[2].Value.Split('|');
                if(m.Groups[1].Value=="0" && fields[0]==st.Parameter)return Factor(fields);
            }
            return st.Percent?100m:1m;
        }
        static decimal Factor(string[] fields)
        {
            decimal factor=fields.Contains("%")?100m:1m;
            foreach(string x in fields.Where(s=>s.StartsWith("*",StringComparison.Ordinal)))factor*=decimal.Parse(x.Substring(1),Culture);
            return factor;
        }
        static string Signed(float value,string format,bool signed)
        {return (signed && value>=0?"+":"")+value.ToString(format,Culture);}
        internal string Render(Stat stat,int levels,int tier)
        {
            if(hieroglyphCharge!=null){
                float value=Parts.Single(p=>p.Id=="st1").At(levels,stat.Divisor[tier]);
                return "+"+Math.Floor(value).ToString("0",Culture)+" "+hieroglyphCharge+
                    Environment.NewLine+GenerationNote;
            }
            if(fixedMasterOffer){
                float points=Parts.Single(p=>p.Id=="val").At(levels,stat.Divisor[tier])*100;
                return "+"+points.ToString("0.##",Culture)+" percentage points to the Master roll"+
                    Environment.NewLine+"Stacks with other Master Offers bonuses. Extra levels leave this contribution fixed."+
                    Environment.NewLine+GenerationNote;
            }
            var lines=new List<string>();bool missing=false;
            var description=Inline.Replace(WordingUnverified?"":Text??"",m=>{
                var f=m.Groups[2].Value.Split('|');
                var p=Parts.FirstOrDefault(x=>x.Ability==int.Parse(m.Groups[1].Value,Culture)&&x.Id==f[0]);
                if(p==null || f.Length<2){missing=true;return "…";}
                float value=p.At(levels,stat.Divisor[tier])*(float)Factor(f);
                return Signed(value,f[1],f.Contains("s"))+(f.Contains("%")?"%":"");
            });
            if(description!="" && description!="Text")lines.Add(description);
            if(stat.Special)foreach(var p in Parts.Where(p=>!string.IsNullOrEmpty(p.Pattern))){
                float v=p.At(levels,stat.Divisor[tier]);if(v==0)continue;
                var parameter=Regex.Replace(p.Pattern,@"\{([^{}]+)\}",m=>ParameterText(m.Groups[1].Value,p,levels,stat.Divisor[tier]));
                lines.Add(parameter);
            }
            if(WordingUnverified)lines.Insert(0,"Gameplay description unverified. See modifier details for the installed definition.");
            else if(lines.Count==0 || missing)lines.Add(stat.Simple?stat.Effect(levels,tier):"Gameplay wording unavailable. See modifier details.");
            if(stat.Code=="e")lines.Add((100*NumericPolicy.Dodge(stat.Component(levels,tier))).ToString("0.##",Culture)+"% dodge from this amount alone.");
            if(stat.IsRarityRoll && !WordingUnverified)lines.Add(stat.Target=="prl"?"Percentage points added to the Legend roll. One eligible choice can replace a Master offer.":"Percentage points added to this rarity roll. Locked offers take priority.");
            switch(stat.Code){
                case "acnt":
                case "ccnt":
                case "dcnt":
                case "pcnt":
                    lines.Add("Adds to the projectile count of the matching skill group before the game truncates the total to a whole count. Only skills that use this count spawn extra projectiles.");
                    break;
                case "sumcnt":
                    lines.Add("Raises the summon limit for skills that use this stat. The size of each summon burst is a separate input.");
                    break;
                case "as%":
                    lines.Add("Weapon attack interval uses its base time divided by effective attack speed. Animation and scheduling can affect the actual attacks per second.");
                    break;
                case "debl%":
                case "debl%-":
                case "adebl%":
                case "sdebl%":
                case "deal%":
                case "deal%-":
                case "adeal%":
                case "sdeal%":
                    lines.Add("The condition includes targets at exactly 50% life.");
                    break;
                case "deu%":
                case "deu%-":
                case "adeu%":
                case "sdeu%":
                    lines.Add("The game checks whether the target is at full life when the hit is calculated.");
                    break;
                case "soga1":
                    lines.Add("Checks when an enemy starts an attack. Chance and damage shown here are the ability's inputs before run modifiers.");
                    break;
            }
            return string.Join(Environment.NewLine,lines);
        }
        internal string ParameterText(string format,EffectParameter part,int levels,double divisor)
        {
            if(part.Id!="pow" || format=="inv" || format=="neg")return FormatParameter(format,part.At(levels,divisor));
            var bounds=new[]{"minpow","maxpow"}.Select(id=>FormatParameter(format,Parts.FirstOrDefault(q=>q.Ability==part.Ability && q.Id==id)?.At(levels,divisor)??0)).ToArray();
            return bounds[0]==bounds[1]?bounds[0]:string.Join(" – ",bounds);
        }
        static string FormatParameter(string code,float value)
        {
            if(code=="neg"||code=="inv")return "";
            var match=Regex.Match(code,@"^(s?)(per|val)(\d+)(?:_(0+1))?$");
            if(!match.Success)return "(format unverified)";
            string number=match.Groups[3].Value;
            float multiplier=number.StartsWith("0")?1:Number(number);
            if(number=="05556")multiplier=1.8f;else if(number=="6066")multiplier=6.66f;
            string precision=match.Groups[4].Success?match.Groups[4].Value:number.StartsWith("0")&&number!="05556"?number:"1";
            int decimals=precision.Length-1;
            bool percent=match.Groups[2].Value=="per";
            float converted=value*multiplier*(percent?100:1);
            if(!percent && (number=="1" || number=="5" || number=="10" || number=="100") && !match.Groups[4].Success)converted=(float)Math.Floor(converted);
            return Signed(converted,decimals==0?"0":"0."+new string('#',decimals),match.Groups[1].Value=="s")+(percent?"%":"");
        }
    }
    internal sealed class ModifierBonus
    {
        internal readonly string Label,Unit,Explanation;
        internal readonly bool Whole;
        readonly decimal start,step;
        ModifierBonus(string label,string unit,string explanation,bool whole,decimal start,decimal step)
        {
            Label=label;Unit=unit;Explanation=explanation;Whole=whole;this.start=start;this.step=step;
        }
        internal static ModifierBonus For(Stat stat,int tier)
        {
            if(stat.Display.WordingUnverified)return null;
            decimal divisor=(decimal)stat.Divisor[tier];
            if(stat.Display.HieroglyphCharge!=null){
                var charge=stat.Display.Parts.SingleOrDefault(p=>p.Id=="st1");
                if(charge==null || charge.Base!=1 || charge.Growth!=1 || divisor!=1 ||
                    stat.Limit(tier,true)>16777216)return null;
                return new ModifierBonus("Desired bonus",stat.Display.HieroglyphCharge,"",true,1,1);
            }
            if(stat.Code=="soga1"){
                var low=stat.Display.Parts.SingleOrDefault(p=>p.Id=="minpow");
                var high=stat.Display.Parts.SingleOrDefault(p=>p.Id=="maxpow");
                if(low==null || high==null || low.Base!=high.Base || low.Growth<=0 || low.Growth!=high.Growth)return null;
                return new ModifierBonus("Desired strike damage","damage","Targets the base damage shown here. Activation chance is fixed across levels before run modifiers.",true,(decimal)low.Base/divisor,(decimal)low.Growth/divisor);
            }
            if(!stat.Simple || stat.Step==0)return null;
            decimal factor=stat.Display.DisplayFactor(stat);
            string unit=stat.IsRarityRoll?"percentage points":stat.Percent?"%":stat.Weight?"weight":stat.Code=="e"?"raw evasion":"";
            var whole=new[]{"reroll","banish","skip","revivals","boon_slot"}.Contains(stat.Ability);
            if(whole)unit=stat.Name;
            string label=stat.Special && stat.Parameter=="cha"?"Desired chance":stat.Special && stat.Ability=="heal_self_flat"?"Desired healing":"Desired bonus";
            return new ModifierBonus(label,unit,stat.Special?"This targets one parameter. All resulting effects are shown below.":"",whole,
                (decimal)stat.Amount*factor/divisor,(decimal)stat.Step*factor/divisor);
        }
        internal decimal Amount(int level)=>start+(level-1)*step;
        internal string Format(int level)=>Format(Amount(level));
        internal static string Format(decimal value)=>value.ToString("0.############################",CultureInfo.InvariantCulture);
        internal int LevelFor(decimal requested,Stat stat,int tier,int maximum,bool atLeast)
        {
            Data.Require(!Whole || requested==decimal.Truncate(requested),"Enter a whole number for this modifier.");
            decimal ideal=1+(requested-start)/step;
            Data.Require(ideal>=0.5m && ideal<=(decimal)maximum+0.5m,
                "That bonus is outside the active editor range. See the limits below.");
            int level=Math.Max(1,(int)(atLeast?decimal.Ceiling(ideal):decimal.Round(ideal,0,MidpointRounding.AwayFromZero)));
            if(stat.AuthoredOnly){
                var eligible=stat.SupportedExamples(tier).Concat(new[]{1}).Distinct().Where(n=>n<=maximum && (!atLeast || n>=ideal))
                    .OrderBy(n=>Math.Abs(n-ideal)).ThenBy(n=>n).ToArray();
                Data.Require(eligible.Length>0,"There is no supported level for that target.");
                level=eligible[0];
            }
            Data.Require(level<=maximum,"That bonus needs a level above the active editor range. See the limits below.");
            return level;
        }
    }
}
