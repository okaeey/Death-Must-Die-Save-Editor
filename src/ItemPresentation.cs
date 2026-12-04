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
        internal string RecoveredDescription, RecoveredKind;
        internal bool NoAttachedAbility;
        internal bool IsDuplicateEntry;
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
                var matches=Inline.Matches(Text);
                name=Inline.Replace(Text,m=>{
                    if(matches.Count>1 && m.Index>0){
                        var f=m.Groups[2].Value.Split('|');
                        int abIdx=int.Parse(m.Groups[1].Value,Culture);
                        var p=Parts.FirstOrDefault(x=>x.Ability==abIdx && x.Id==f[0]);
                        if(p!=null && p.Growth==0 && f.Length>=2){
                            float v=p.Base*(float)Factor(f);
                            return Signed(v,f[1],f.Contains("s"))+(f.Contains("%")?"%":"");
                        }
                    }
                    return "";
                });
                name=Regex.Replace(name,@"\s+"," ").Trim();
                int aside=name.IndexOf(" (",StringComparison.Ordinal);if(aside>0)name=name.Substring(0,aside);
            }
            Source=string.IsNullOrWhiteSpace(name)?"Definition name; gameplay description may be incomplete.":"English name or wording from the installed game.";
            if(!string.IsNullOrWhiteSpace(name))st.Name=name;
            WordingUnverified=string.IsNullOrWhiteSpace(Text) || Text=="Text" ||
                (Text.Length>=8 && Text.Count(char.IsLetter)*4<Text.Length);
            if(WordingUnverified)Source="The installed English description is absent, a placeholder, or unreadable.";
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
            NoAttachedAbility=string.IsNullOrEmpty(st.Ability) && Parts.Count==0;
            IsDuplicateEntry=st.Code=="msrarm-" || st.Code=="msp" || st.Code=="TheEagler";
            Recover(st);
            if(st.Simple && st.Step<0)st.Name+=" (reduction)";
            PolishNames(st);
            Search=string.Join(" ",new[]{st.Name,legacy,st.Code,Prefix,Suffix,NoAttachedAbility?null:Text,RecoveredDescription,st.Group,st.Policy.Family,
                IsDuplicateEntry?"duplicate legacy":"",
                st.Code=="h"?"maximum health hit points life":st.Code=="e"?"dodge avoidance":"",
                st.Code=="TheCode"?"enemy life health reduction":st.Code=="LeatherBelt1"?"attack damage":st.Code=="LeatherBelt2"?"maximum life health":"",
                st.Code=="msrarm"||st.Code=="msrarm-"?"mythic master upgrade rarity":st.Code=="CrescentAmulet"?"dash sickle":"",
                st.IsRarityRoll?"blessings rarity chance":""});
        }
        void PolishNames(Stat st)
        {
            switch(st.Code){
                case "BlackPearl": st.Name="Darkness (Black Pearl)";break;
                case "Sloth1": st.Name="Sloth: No Shard Pull";break;
                case "Sloth2": st.Name="Sloth: No Skill Slots";break;
                case "Sloth3": st.Name="Sloth: Stacking Damage";break;
                case "msrarm": st.Name="Blessing Upgrades to Master";break;
                case "msrarm-": st.Name="Blessing Upgrades to Master (duplicate)";break;
                case "thr%_e": st.Name="Shorter Enemy Barriers";break;
                case "-thr%_e": st.Name="Shorter Enemy Barriers (major)";break;
                case "thr%_e-": st.Name="Longer Enemy Barriers (penalty)";break;
                case "LeatherBelt1": st.Name="Strength (Attack Damage)";break;
                case "LeatherBelt2": st.Name="Stamina (Maximum Life)";break;
                case "cnt": st.Name="Projectiles Count (all skills)";break;
                case "sv%": st.Name="Skill Projectile Velocity";break;
                case "dsum%": st.Name="Summon Damage (unique · 1.4%/lvl)";break;
                case "msp": st.Name="Movement Speed (legacy)";break;
                case "dchg": st.Name="Dash Charges & Recharge Speed";break;
                case "dchg-": st.Name="Dash Charges & Recharge Speed (inverted)";break;
                case "drng%": st.Name="Dash Distance";break;
                case "drng%-": st.Name="Dash Distance (reduction)";break;
                case "v%": st.Name="Projectile Velocity";break;
                case "v%-": st.Name="Projectile Velocity (reduction)";break;
            }
        }
        void Recover(Stat st)
        {
            if(NoAttachedAbility){
                Source="Confirmed no-op in build 21650210: empty ability list and no active gameplay hook in Death.dll.";
                return;
            }
            switch(st.Code){
                case "enemhp%": RecoveredDescription="Raises enemy maximum Life while this modifier is active.";st.Name="Enemy Health";break;
                case "enemhp%-": RecoveredDescription="Lowers enemy maximum Life while this modifier is active.";st.Name="Enemy Health (reduction)";break;
                case "TheCode": RecoveredDescription="Lowers enemy maximum Life while this modifier is active.";st.Name="The Code";break;
                case "sumcnt-": RecoveredDescription="Lowers the active summon limit for skills that use it.";st.Name="Summon Limit (reduction)";break;
                case "s%": RecoveredDescription="Increases weapon attack speed and the rate at which cooldowns recover.";st.Name="Attack Speed & Faster Cooldowns";break;
                case "BookOfTheDead": RecoveredDescription="Summons allied skeletons when gained. Fallen skeletons can respawn. The damage, attack time, and area below apply to the skeletons' attacks.";RecoveredKind="Summon";break;
                case "ColorlessRainbow": RecoveredDescription="Turns the game view grayscale while the effect is active, including outside a run.";RecoveredKind="Visual effect";break;
                case "TheEagler": RecoveredDescription="Deals extra damage to minibosses and bosses.";RecoveredKind="Conditional bonus";break;
                case "TheEightColorStaff": RecoveredDescription="When an eligible Strike fires, it has a chance to fire again. The repeat cannot trigger another repeat through this effect.";RecoveredKind="Strike effect";break;
                case "TheGoldenBow": RecoveredDescription="Increases your maximum Life while the modifier is active.";RecoveredKind="Passive bonus";break;
                case "TrojanHorse": RecoveredDescription="After a delay, deals 1,000 damage to you (ignores Evasion, Armor, and Shields). Does not grant +500% global damage.";RecoveredKind="Triggered effect";break;
            }
            if(RecoveredDescription!=null){
                if(RecoveredKind==null)RecoveredKind="Passive bonus";
                WordingUnverified=false;
                Source="Original explanation derived from this build's definition and the native handler. Shown numbers are the item parameters before applicable run modifiers.";
            }
        }

        internal decimal DisplayFactor(Stat st)
        {
            if(st.Ability=="god_weight")return 100m;
            if(st.Code=="dslot" || st.Code=="dslot-")return 1m;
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
            var lines=new List<string>(RenderEffects(stat,levels,tier));
            foreach(var note in AdvisoryNotes(stat,levels,tier))lines.Add(note.text);
            return string.Join(Environment.NewLine,lines);
        }
        internal string[] RenderEffects(Stat stat,int levels,int tier)
        {
            if(hieroglyphCharge!=null){
                float value=Parts.Single(p=>p.Id=="st1").At(levels,stat.Divisor[tier]);
                return new[]{"+"+Math.Floor(value).ToString("0",Culture)+" "+hieroglyphCharge};
            }
            if(fixedMasterOffer){
                float points=Parts.Single(p=>p.Id=="val").At(levels,stat.Divisor[tier])*100;
                return new[]{"+"+points.ToString("0.##",Culture)+" percentage points to the Master roll"};
            }
            if(NoAttachedAbility)
                return new[]{"No gameplay effect in build 21650210 (no standalone ability or code hook). Other properties of its original item may still apply."};
            if(RecoveredDescription!=null)
                return stat.Special || stat.Code=="ColorlessRainbow"
                    ? new[]{RecoveredDescription}.Concat(RecoveredValues(stat,levels,tier)).ToArray()
                    : RecoveredValues(stat,levels,tier).ToArray();
            float PartValue(string id,int ability=0)=>Parts.First(p=>p.Ability==ability && p.Id==id).At(levels,stat.Divisor[tier]);
            string Pct(float value)=>Signed(value*100,"0.##",true)+"%";
            switch(stat.Code){
                case "thr%_e": case "thr%_e-": case "-thr%_e":
                    return new[]{Pct(PartValue("per"))+" Enemy Barrier Length"};
                case "wtim": case "wtim-":
                    return new[]{Pct(PartValue("st1"))+" Time Offers"};
                case "dslot": case "dslot-":
                    return new[]{Signed((float)Math.Floor(PartValue("st1")),"0",true)+" Dash Slots"};
                case "LeatherBelt1":{
                    float per=PartValue("per");
                    return new[]{Signed(per*100,"0.####",true)+" Strength ("+Pct(per)+" Attack Damage)"};
                }
                case "LeatherBelt2":{
                    float hp=PartValue("val");
                    return new[]{Signed(hp*0.1f,"0.####",true)+" Stamina ("+Signed(hp,"0.##",true)+" Maximum Life)"};
                }
                case "sv%":
                    return new[]{Pct(PartValue("per"))+" Skill Projectile Velocity (Dash, Strike, Cast, Power)"};
                case "drng%": case "drng%-":
                    return new[]{Pct(PartValue("per",0))+" Dash Distance, "+Pct(PartValue("per",1))+" Dash Speed"};
                case "v%": case "v%-":
                    return new[]{Pct(PartValue("per",0))+" Projectile Velocity, "+Pct(PartValue("per",1))+" Tick Interval Speed"};
                case "Sloth1":
                    return new[]{"You can't pull experience shards. Also removes shard-magnet shrine and stone buffs on gain."};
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
            if(stat.Code=="JadeRabbit")lines.Add("Disables your primary Attack.");
            if(stat.Code=="CrescentAmulet")lines.Add("Actual trigger: On Dash (not attack hits).");
            if(stat.Special)foreach(var p in Parts.Where(p=>!string.IsNullOrEmpty(p.Pattern))){
                float v=p.At(levels,stat.Divisor[tier]);if(v==0)continue;
                var parameter=Regex.Replace(p.Pattern,@"\{([^{}]+)\}",m=>ParameterText(m.Groups[1].Value,p,levels,stat.Divisor[tier]));
                lines.Add(parameter);
            }
            AppendVerifiedParameters(stat,levels,tier,lines);
            if(WordingUnverified)lines.Insert(0,"The installed data does not explain how this effect behaves.");
            else if(lines.Count==0 || missing)lines.Add(stat.Simple?stat.Effect(levels,tier):"Gameplay wording unavailable. See modifier details.");
            return lines.ToArray();
        }
        void AppendVerifiedParameters(Stat stat,int levels,int tier,List<string> lines)
        {
            double div=stat.Divisor[tier];
            float Val(string id,int ability=0)=>Parts.First(p=>p.Ability==ability && p.Id==id).At(levels,div);
            string Sec(float v)=>v.ToString("0.##",Culture)+" sec.";
            switch(stat.Code){
                case "ssum4":
                    lines.Add("Skeleton Attack Area: "+FormatParameter("val100",Val("are",1)));break;
                case "TerracottaAmulet":
                    lines.Add("Attack Area: "+FormatParameter("val100",Val("are",1)));break;
                case "AuraOfDarkness1":
                    lines.Add("Interval: "+Sec(Val("int")));break;
                case "CrystalBall":
                    lines.Add("Higher-Tier Location Weight (Tier 2): "+Signed(Val("per",1)*100,"0.##",true)+"%");break;
                case "DiabolicII":
                    lines.Add("Burning Max-Life Damage: "+Signed(Val("per",1)*100,"0.##",true)+"%");break;
                case "MermaidTear":
                    lines.Add("Dash Speed: "+Signed(Val("per",1)*100,"0.##",true)+"%");break;
                case "Shepherd":
                    lines.Add("Movement Speed Duration: "+Sec(Val("dur",1)));break;
                case "SnowswatchSnowman":
                    lines.Add("Self-Freeze Cooldown: "+Sec(Val("col",1)));
                    lines.Add("Self-Freeze Duration: "+Sec(Val("dur",1)));break;
                case "DestructionGreaves":{
                    var pow=Parts.FirstOrDefault(p=>p.Ability==0 && p.Id=="pow");
                    if(pow!=null)lines.Add("Damage: "+ParameterText("val1",pow,levels,div));
                    break;
                }
                case "Godrage":{
                    int nth=Math.Max(1,(int)Math.Floor(Val("nth")));
                    lines.Add("Trigger Frequency: Every "+nth+(nth==3?"rd":"th")+" attack hit");break;
                }
                case "Qareen":
                    lines.Add("Cooldown: "+Sec(Val("col")));break;
                case "TheWhiteWizard":
                    lines.Add("Missiles: "+Math.Floor(Val("cnt")).ToString("0",Culture));break;
                case "TheTomes":
                    lines.Add("Respawn Cooldown: "+Sec(Val("col")));break;
            }
        }
        internal IEnumerable<(string title,string text,bool attachToHeader)> AdvisoryNotes(Stat stat,int levels,int tier)
        {
            if(hieroglyphCharge!=null){yield return ("Ancient Hieroglyph",GenerationNote,false);yield break;}
            if(fixedMasterOffer){
                yield return ("Master Offers (fixed)","Stacks with other Master Offers bonuses. Extra levels leave this contribution fixed. "+GenerationNote,false);
                yield break;
            }
            if(stat.Code=="sumcnt-"){
                yield return ("Summon limit","The size of each summon burst is a separate input.",true);
                yield break;
            }
            if(stat.Code=="TheEightColorStaff"){
                float chance=Parts.Single(p=>p.Ability==0 && p.Id=="cha").At(levels,stat.Divisor[tier]);
                if(chance>1)yield return ("Repeat chance","The repeat roll succeeds for eligible Strikes at this value.",false);
                yield break;
            }
            if(stat.Code=="e")yield return ("Evasion and dodge chance",(100*NumericPolicy.Dodge(stat.Component(levels,tier))).ToString("0.##",Culture)+"% dodge from this amount alone.",false);
            if(stat.IsRarityRoll && !WordingUnverified)
                yield return (stat.Target=="prl"?"Legend Offers":"Offer rarity roll",
                    stat.Target=="prl"?"Percentage points added to the Legend roll. Legend Offers can replace an eligible Master offer."
                    :"Percentage points added to this rarity roll. Locked offers take priority.",false);
            if(stat.Ability=="god_weight" && stat.Code!="Pathfinder-")
                yield return ("God offer weight","Adjusts this god's relative selection weight (base weight is 100% per unlocked god). Values of -100% or lower drop the god's weight to zero.",stat.Special);
            switch(stat.Code){
                case "cnt":
                    yield return ("Global projectile count","Adds to projectile count across all skill groups (Attacks, Strikes, Casts, Powers, Dashes, and Summons) before the game truncates the total to a whole count. Only skills that use projectile count spawn extra projectiles.",false);
                    break;
                case "acnt":
                case "ccnt":
                case "dcnt":
                case "pcnt":
                    yield return ("Projectile count","Adds to the projectile count of the matching skill group before the game truncates the total to a whole count. Only skills that use this count spawn extra projectiles.",false);
                    break;
                case "sumcnt":
                    yield return ("Summon limit","Raises the summon limit for skills that use this stat. The size of each summon burst is a separate input.",false);
                    break;
                case "as%":
                    yield return ("Attack speed","Weapon attack interval uses its base time divided by effective attack speed. Animation and scheduling can affect the actual attacks per second.",false);
                    break;
                case "debl%":
                case "debl%-":
                case "adebl%":
                case "sdebl%":
                case "deal%":
                case "deal%-":
                case "adeal%":
                case "sdeal%":
                    yield return ("50% life condition","The condition includes targets at exactly 50% life.",false);
                    break;
                case "TheQuest":
                    yield return ("80% life condition","The condition includes targets at exactly 80% life.",false);
                    break;
                case "deu%":
                case "deu%-":
                case "adeu%":
                case "sdeu%":
                    yield return ("Full life condition","The game checks whether the target is at full life when the hit is calculated.",false);
                    break;
                case "soga1":
                    yield return ("Dark Revenge","Checks when an enemy starts an attack. Chance and damage shown here are the ability's inputs before run modifiers.",true);
                    break;
                case "TheCode":
                    yield return ("The Code","Lowers enemy maximum Life directly (unaffected by enemy resistance). Original in-game joke text: "+Text,false);
                    break;
                case "msrarm":
                    yield return ("Master blessing upgrades","Unlocks Master-rarity blessing upgrades during a run. Extra levels do not change this toggle.",false);
                    break;
                case "msrarm-":
                    yield return ("Duplicate entry","This is a duplicate entry in the game's data table that works identically to Blessing Upgrades to Master. Extra levels do not change this toggle.",false);
                    break;
                case "TheEagler":
                    yield return ("Duplicate entry","Duplicate entry in the game's data table \u2014 identical in gameplay to The Anqa.",true);
                    break;
                case "thr%_e":
                case "thr%_e-":
                case "-thr%_e":
                    yield return ("Enemy Barrier length","Adjusts how much damage it takes to break an enemy's posture/Barrier (scaled by each enemy's resistance). Negative values shorten enemy Barriers so they stagger sooner; positive values make Barriers longer.",false);
                    break;
                case "LeatherBelt1":
                    yield return ("Strength (Attack Damage)","Real combat stat: each +1 Strength adds +1% Attack Damage. Originally from the Leather Belt unique.",false);
                    break;
                case "LeatherBelt2":
                    yield return ("Stamina (Maximum Life)","Real combat stat: each +1 Stamina adds +10 Maximum Life. Originally from the Leather Belt unique.",false);
                    break;
                case "Sloth1":
                    yield return ("Sloth: No Shard Pull","Reduces Pull Area by -9,999 and immediately removes shard-magnet buffs from shrines and magnet stones whenever you pick them up.",true);
                    break;
                case "Pathfinder-":
                    yield return ("Pathfinder","Applies four penalties at once: -999 Rerolls, -999 Banishes, -999 Alterations, and -100% Fates offer weight.",true);
                    break;
                case "sv%":
                    yield return ("Skill Projectile Velocity","Scales projectile velocity for Dash, Strike, Cast, and Power skills (excludes primary Weapon Attacks and Summons).",false);
                    break;
                case "drng%":
                case "drng%-":
                    yield return ("Dash Distance & Speed","Adjusts both Dash Distance and Dash animation speed (at half the opposite rate) so dash pacing scales with distance.",false);
                    break;
                case "v%":
                case "v%-":
                    yield return ("Velocity & Interval Speed","Scales both Projectile Velocity and Tick Interval Speed (at 40% strength), making periodic damage and healing effects tick faster (or slower when negative).",false);
                    break;
                case "CrystalBall":
                    yield return ("Location rarity weights","Increases the chance to find rarer map locations: +10% per level for Tier 1 locations and +3% per level for Tier 2 locations.",true);
                    break;
                case "PowerPlayer":
                    yield return ("Conversion breakdown","Damage converts from both Attack and Strike at 90%. Critical Chance, Attack Speed (to Power Cooldown Speed), Count, and Area convert from Attack only at 100%.",true);
                    break;
                case "SnowswatchCandyCane":
                    yield return ("Cosmetic weapon tint","Also applies the Serenity cosmetic weapon color tint while equipped.",true);
                    break;
                case "SnowswatchSnowman":
                    yield return ("Snowman mechanics","Grants +98% Damage Reduction (not Armor) on a 30 sec cooldown while self-Freeze runs on a separate fixed 60 sec cooldown for 6 sec. Levels 1\u201312 (up to 30 sec duration) stay non-overlapping; Level 13+ can overlap to 196% DR and turn incoming hits into healing.",true);
                    break;
                case "TheCaterpillar":
                    yield return ("Cocoon mechanics","In this game version (0.8.8a), the -300% Movement Speed penalty omits the 8-hit counter (it triggers on the first hit with a 20 sec cooldown), and your primary Attack is not actually disabled.",true);
                    break;
                case "CrescentAmulet":
                    yield return ("Trigger discrepancy","In this game version (0.8.8a), Sickles actually fire when you dash rather than on attack hits.",true);
                    break;
                case "TheTomes":
                    yield return ("The Tomes","Summons orbiting Tomes that circle you, damage enemies on contact, and respawn after a 1 sec cooldown.",true);
                    break;
                case "TrojanHorse":
                    yield return ("Trojan","Original in-game description text: "+Text,true);
                    break;
                case "BloodReign":
                    yield return ("Rain of Blood mechanics","In this game version (0.8.8a), this effect triggers on Strike activations (10% chance, 1 sec cooldown) and heals flat Life rather than a percentage of damage dealt.",true);
                    break;
                case "TheBlindWood":
                    yield return ("Permanent stacks","Applies permanent stacks to enemies (stack limit increased by +9,999).",true);
                    break;
                case "SoftTowel":
                    yield return ("Not attacking delay","Activates after 0.2 sec without attacking.",true);
                    break;
                case "Bro":
                    yield return ("Bro (Master Offers)","Adds flat percentage points (+2% per level for each equipped Common item) directly to your Master Offers chance. Master rolls saturate cleanly at 100%; extra points above 100% only offset penalties.",true);
                    break;
                case "AmuletOfThePariah":
                    yield return ("Damage reduction cliff","Adds flat Damage Reduction that stacks additively with Armor reduction. The game does not cap total Damage Reduction at 100%, so pushing total reduction (including Armor) above 100% turns incoming hits into healing.",true);
                    break;
                case "Sandsword":
                    yield return ("Game version note","In this game version (0.8.8a), this effect deals 0 damage despite its tooltip readout due to a game data mismatch.",true);
                    break;
                case "TheForgiver":
                    yield return ("Game version scaling","In this game version (0.8.8a), the applied debuff always adds a fixed +60% incoming damage. Higher levels change the tooltip number without increasing the actual +60% bonus.",true);
                    break;
                case "sop2":
                    yield return ("Looter gold range","Level 1 always drops 500 gold. Level 2 and above drop a random amount between 502 and 500\u00d7level gold.",true);
                    break;
                case "WintersEmbrace":
                    yield return ("Frozen duration","Multiplies how long enemies stay Frozen before enemy status resistances are applied.",true);
                    break;
            }
        }
        IEnumerable<string> RecoveredValues(Stat stat,int level,int tier)
        {
            float Value(string id,int ability=0)=>Parts.Single(p=>p.Ability==ability && p.Id==id).At(level,stat.Divisor[tier]);
            string Percent(float value)=>Signed(value*100,"0.##",true)+"%";
            switch(stat.Code){
                case "enemhp%": case "enemhp%-": case "TheCode":
                    yield return Percent(Value("per"))+" Enemy Life";break;
                case "sumcnt-":
                    yield return Signed(Value("val"),"0.##",true)+" Summon Limit";break;
                case "s%":
                    yield return Percent(Value("per"))+" Attack Speed, "+Percent(Value("per",1))+" Cooldown Speed";break;
                case "TheEagler":
                    yield return "Damage against minibosses and bosses: "+Percent(Value("per"));break;
                case "TheGoldenBow":
                    yield return "Maximum Life: "+Percent(Value("per"));break;
                case "TheEightColorStaff":
                    float chance=Value("cha");
                    yield return "Repeat chance: "+Signed(chance*100,"0.##",false)+"%";
                    break;
                case "BookOfTheDead":
                    foreach(var p in Parts.Where(p=>!string.IsNullOrEmpty(p.Pattern)))
                        yield return Regex.Replace(p.Pattern,@"{([^{}]+)}",m=>ParameterText(m.Groups[1].Value,p,level,stat.Divisor[tier]));
                    yield return "Skeleton Attack Area: "+FormatParameter("val100",Value("are",1));
                    break;
                case "TrojanHorse":
                    yield return "Delay: "+Value("col").ToString("0.##",Culture)+" sec.";
                    yield return "Self Damage: 1,000";
                    break;
            }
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
            string unit=stat.IsRarityRoll || stat.Ability=="god_weight"?"%":stat.Percent?"%":stat.Weight?"weight":stat.Code=="e"?"raw evasion":"";
            var whole=new[]{"reroll","banish","skip","revivals","boon_slot"}.Contains(stat.Ability);
            if(whole){
                unit=stat.Code=="JadeLlama"?"Attack Slots":stat.Name;
                if(unit.EndsWith(" (reduction)",StringComparison.Ordinal))unit=unit.Substring(0,unit.Length-" (reduction)".Length);
            }
            string label=stat.Special && stat.Parameter=="cha"?"Desired chance":stat.Special && stat.Ability=="heal_self_flat"?"Desired healing":"Desired bonus";
            return new ModifierBonus(label,unit,stat.Special?"This targets one parameter. All resulting effects are shown below.":"",whole,
                (decimal)stat.Amount*factor/divisor,(decimal)stat.Step*factor/divisor);
        }
        internal decimal Amount(int level)=>start+(level-1)*step;
        internal int Precision=>Math.Abs(step)>0m && Math.Abs(step)<0.01m?3:2;
        internal string Format(int level)=>Format(Amount(level));
        internal static string Format(decimal value)=>value.ToString("0.############################",CultureInfo.InvariantCulture);
        internal string FormatClean(int level,bool thousands=false)=>FormatClean(Amount(level),Precision,thousands);
        internal string FormatClean(decimal value,bool thousands=false)=>FormatClean(value,Precision,thousands);
        internal static string FormatClean(decimal value,int decimals,bool thousands=false)
        {
            decimal rounded=decimal.Round(value,decimals,MidpointRounding.AwayFromZero);
            if(rounded==0m)rounded=0m;
            string frac=decimals>0?"."+new string('#',decimals):"";
            return rounded.ToString((thousands?"#,##0":"0")+frac,CultureInfo.InvariantCulture);
        }
        internal int LevelFor(decimal requested,Stat stat,int tier,int maximum,bool atLeast)
        {
            Data.Require(!Whole || requested==decimal.Truncate(requested),"Enter a whole number for this modifier.");
            decimal ideal=1+(requested-start)/step;
            decimal nearestInt=decimal.Round(ideal,0,MidpointRounding.AwayFromZero);
            if(Math.Abs(ideal-nearestInt)<=0.000000000001m)ideal=nearestInt;
            if(!Whole && maximum>=1){
                decimal eps=Precision>=3?0.0005m:0.005m;
                if(requested==decimal.Round(start,Precision,MidpointRounding.AwayFromZero) && Math.Abs(requested-start)<=eps)
                    ideal=1m;
                else{
                    decimal maxAmount=Amount(maximum);
                    if(requested==decimal.Round(maxAmount,Precision,MidpointRounding.AwayFromZero) && Math.Abs(requested-maxAmount)<=eps)
                        ideal=maximum;
                }
            }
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
