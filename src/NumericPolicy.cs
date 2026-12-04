using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    // Component ceilings are test envelopes in the game's native unit. They are not crash thresholds.
    internal sealed class RangePolicy
    {
        internal readonly string Family, Reason;
        internal readonly double Extended, Experimental;
        RangePolicy(string family,double extended,double experimental,string reason)
        { Family=family; Extended=extended; Experimental=experimental; Reason=reason; }

        internal static RangePolicy For(Stat s)
        {
            if(s.FixedComponents)return new RangePolicy("Fixed parameters",0,0,"All ability parameters have zero growth. Extra levels change the item's price. Default endpoints and price-limited experimental endpoints are checked in Unity.");
            if(s.SpecialScaleKind!=null){
                switch(s.SpecialScaleKind){
                    case "pure_damage":
                        return new RangePolicy("Special damage",500000,5000000,"Only base damage (min/max power) scales with level while counts, areas, speeds, intervals, and cooldowns remain fixed. Default caps max base damage at 500,000; experimental extends to 5,000,000 (staying below the game tooltip's 1E+07 scientific-notation threshold and within exact binary32 precision and price bounds).");
                    case "summon_pool":
                        return new RangePolicy("Summon stats",500000,5000000,"Only summon maximum Life and base attack damage scale with level while summon count, cooldown, speed, and area remain fixed. Default caps the largest growing base component at 500,000; experimental extends to 5,000,000.");
                    case "world_weight":
                        return new RangePolicy("World weight",200,2000,"Adds positive multiplicative location-rarity weights (Tier 1 and Tier 2) via StatRules.ApplyModifier into ChunkGenerator's weighted set. Default caps Tier 1 modifier at +20,000%; experimental extends to +200,000%.");
                    case "burn_damage":
                        return new RangePolicy("Special damage",5000,50000,"Scales Burning damage and Burning max-Life damage percentage (clamped to [0,1] by DamageRules.CalculateLifeLossStatAgainst) while Burning application remains fixed. Default caps Burning power at +500,000%; experimental extends to +5,000,000%.");
                    case "damage_mult":
                        return new RangePolicy("Special damage",1000,10000,"Scales both outgoing damage and incoming damage multiplier via positive additive passes (1 + mod). Default caps outgoing damage at +100,000% (+33,333% incoming); experimental extends to +1,000,000%.");
                    case "madness_speed":
                        return new RangePolicy("Action frequency",5,40,"Scales both Attack Damage and Attack Speed while not in form. Default caps Attack Speed at +500% (1,250 levels) to match action-frequency limits; experimental extends to +4,000% (10,000 levels) with positive StatRules.ScaleTime denominators.");
                    case "dash_distance_special":
                        return new RangePolicy("Movement",5,400,"Scales Dash Distance upward and Dash animation speed downward via positive multiplicative passes (1/(1+0.5*lvl)). Default caps Dash Distance at +500% (5 levels) to avoid multi-second dash locks; experimental extends to +40,000% (400 levels).");
                    case "snowglobe_speed":
                        return new RangePolicy("Action frequency",5,100,"Scales Cast Damage, Cooldown Speed, Area, and Duration while Exalted. Default caps at +500% (50 levels) to match action-frequency bounds; experimental extends to +10,000% (1,000 levels).");
                    case "damage_reduction_cliff":
                        return new RangePolicy("Damage reduction",1,190,"DamageEx.WithDamageReduction multiplies incoming damage by (1 - reduction) without clamping. Default stops at Level 1 (95% DR) because Level 2+ exceeds 100% DR and inverts incoming hits into healing; experimental extends to 200 levels (+100,000 Armor) with finite loader/price verification.");
                    case "caterpillar_armor":
                        return new RangePolicy("Armor",1000000,5000000,"Effect_StatChange reads only flat Armor (+2,000/level) on ability 1; ability 2 uses pass=perc with fixed -300% Movement Speed and ignores its val column. Default caps Armor at 1,000,000 (500 levels); experimental extends to 5,000,000 (2,500 levels).");
                    case "death_adder_kill":
                        return new RangePolicy("On-event chance",1,10,"Scales instant-kill chances on Strike hits against Minions, Elites, and Bosses. Default caps Minion kill chance at 100% (100 levels) so AbilityTrigger.LoopProbabilityStat stays single-activation; experimental extends to 1,000 levels (10% Elite, 1% Boss) where excess Minion chance queues repeated callbacks.");
                    case "summon_cap":
                        return new RangePolicy("Summon cap",96,1920,"Scales Cast-triggered Skeleton summon chance and maximum active Skeleton count (+12/level). Default caps at 8 levels (40% chance, 96 max Skeletons, within vanilla Terracotta Amulet's 100 cap); experimental extends to 160 levels (1,920 max Skeletons) where sustained entity load is unmeasured.");
                    case "flying_carpet":
                        return new RangePolicy("Movement",4,170,"Scales Movement Speed (+100%/level) and buff duration (+3 sec/level) on a fixed 20 sec cooldown. Default caps at 4 levels (+400% speed, 12 sec) so buffs stay non-overlapping and match movement bounds; experimental extends to 170 levels.");
                    case "shepherd":
                        return new RangePolicy("Movement",4,250,"Scales non-stacking Shepherd Attack Speed buff duration (+10 sec/level) and level-up Movement Speed (+10%/level for fixed 6 sec). Default caps Movement Speed at +400% (40 levels); experimental extends to 250 levels.");
                    case "fire_trails":
                        return new RangePolicy("Fire trails",3,10,"Scales Fire Trail trigger chance (+20%/level via LoopProbabilityStat) and travel range (+2.4/level) with fixed count (3). Default caps at 15 levels (300% chance, 36 range); experimental extends to 50 levels (1,000% chance, 120 range).");
                    case "boon_slot_special":
                        return new RangePolicy("Boon slots",10,100,"Adds +1 Dash Slot per level (resizing BoonManager's slot array) while removing Attack, Strike, Cast, Power, and Summon slots (-999/level, clamped to 0). Default caps at 10 levels (+10 Dash Slots); experimental extends to 100 levels to prevent oversized slot-array UI allocation.");
                    case "dash_charges":
                        return new RangePolicy("Dash charges",10,50,"Adds +1 Dash Charge per level while Dash Recharge Speed penalty (-30%) stays fixed. Defense.UpdateChargeCount and GUI_DashCharges allocate one timer and HUD icon per charge; default caps at +10 charges, experimental extends to +50.");
                    case "dash_distance_dual":
                        return new RangePolicy("Movement",4,12,"Scales Dash Distance and opposite-sign half-rate Dash animation speed via multiplicative passes (strictly positive denominator for negative values). Default caps Distance change at 400%; experimental extends to 1,200%.");
                    case "dual_speed":
                        return new RangePolicy("Action frequency",5,20,"Scales both Weapon Attack Speed (+0.2%/level) and global Cooldown Speed (+0.3%/level). Default caps Cooldown Speed at +500% (1,666 levels); experimental extends to +2,000% (6,666 levels).");
                    case "velocity_interval":
                        return new RangePolicy("Action frequency",5,20,"Scales both global Projectile Velocity (±10%/level) and Tick Interval Speed (±4%/level) via multiplicative passes. Default caps Interval Speed change at 500%; experimental extends to 2,000%.");
                    case "bro_master_rarity":
                        return new RangePolicy("Rarity roll",50,500,"Ability_GlobalStatChangePerItemWithRarity adds flat percentage points (+2%/level per equipped Common item) directly to GlobalStatId.Probability_Master, the same additive pool as Master Offers. RewardGenerator.RandomRarity saturates cleanly at 100% and excess points only offset penalties. Default caps at +5,000% per Common item (2,500 levels); experimental extends to +50,000% (25,000 levels).");
                    case "boon_damage":
                        return new RangePolicy("Conditional damage",1000,10000,"Ability_BoonStatChange adds positive multiplicative Damage (pow mult) to matching blessings. Default caps at +100,000%; experimental extends to +1,000,000%.");
                    case "global_dps":
                        return new RangePolicy("Special damage",500000,5000000,"Ability_GlobalDamagePerSec ticks once per integer second and deals flat EffectValue (val) damage to active enemies (below the 1E+07 tooltip notation threshold). Default caps at 500,000; experimental extends to 5,000,000. Note: in build 21650210, Sandsword populates per instead of val so its handler deals 0 damage.");
                    case "god_limit":
                        return new RangePolicy("God limit",10000,100000,"Ability_GodLimit adds Floor(st1) (+100/level) to IRewardsSystem.GodLimit (base 3). Level 1 already allows all gods in the game; default caps at 100 levels (+10,000); experimental extends to 1,000 levels (+100,000).");
                    case "malady_area":
                        return new RangePolicy("Geometry",64,256,"Ability_Malady spreads Burning on enemy death within Area (3.2 units/level, displayed as 320/level). Default caps at 20 levels (Area 6,400); experimental extends to 80 levels (Area 25,600).");
                    case "monster_curse":
                        return new RangePolicy("Monster curse",100,1000,"Ability_MonsterStatMultiplier applies multiplicative modifiers through StatRules.ApplyModifier (val / (1 - mod) for negative values, staying strictly positive, and ClampedStats [0,1] for HitStunDmgThreshold). Default caps at ±10,000%; experimental extends to ±100,000%.");
                    case "multi_strike":
                        return new RangePolicy("On-event chance",1.02,10.02,"Ability_MultiStrike rolls RngEx.RollChance(cha) with a fixed extra-attack cap (st1 = 2), saturating cleanly at 100% without loop explosion. Default reaches 100% (34 levels); experimental extends to 1,000% (334 levels).");
                    case "pariah_dr_cliff":
                        return new RangePolicy("Damage reduction",1,40,"DamageEx.WithDamageReduction multiplies incoming damage by (1 - total DR) without clamping, after adding Armor DR. Default caps at Level 10 (100% DR alone; positive Armor can still push total DR above 100% and invert hits into healing); experimental extends to 400 levels.");
                    case "snowman_dr_cliff":
                        return new RangePolicy("Damage reduction",30,500,"Effect_StatChange adds +98% Damage Reduction for 2.5 sec/level on a fixed 30 sec cooldown. Default caps at Level 12 (30 sec) so triggers never overlap; Level 13+ allows overlapping triggers to stack 196% DR and invert incoming hits into healing. Experimental extends to 200 levels (500 sec).");
                    case "well_heal":
                        return new RangePolicy("Healing",1000,10000,"Scales Instant_Heal well healing via WellLifegainMultiplier (positive additive multiplier). Default caps at +100,000% (333 levels); experimental extends to +1,000,000% (3,333 levels).");
                    case "crit_damage":
                        return new RangePolicy("Critical modifier",100,1000,"Adds flat Critical Damage (StatId.CritChanceDamage) via Ability_StatChange. Default caps at +10,000% (6,666 levels); experimental extends to +100,000% (66,666 levels).");
                    case "status_resist":
                        return new RangePolicy("Status resistance",1.05,10.05,"Adds flat StatusDodgeChance (stadod), checked via RngEx.RollChance on negative statuses and saturating cleanly at 100%. Default reaches 100%; experimental extends to 1,000% to offset penalties.");
                    case "serpent_length":
                        return new RangePolicy("Summon cap",10,100,"Adds flat segment count (cnt) to Aegir's Sea Serpent summon. Default caps at +10 segments; experimental extends to +100 segments.");
                    case "frozen_duration":
                        return new RangePolicy("Duration",25,250,"Multiplies Frozen status duration via St.frozen dur (mult) without spawning extra entities. Default caps at +2,500% (250 levels); experimental extends to +25,000% (2,500 levels).");
                    case "next_attack_damage":
                        return new RangePolicy("Conditional damage",1000,10000,"Ability_StatChangeUntilAttack scales only the Attack Damage multiplier (st1) until the next attack or fixed duration expires; Attack Speed (st2) and cooldown stay fixed. Default caps at +100,000%; experimental extends to +1,000,000%.");
                    case "damage_transfer":
                        return new RangePolicy("Stat transfer",100,1000,"Ability_StatTransfer copies a percentage (st1) of source damage modifiers using GetPassValueWithoutTransfers, preventing cyclic feedback loops. Default caps at 10,000% transfer; experimental extends to 100,000%.");
                    case "speed_transfer":
                        return new RangePolicy("Stat transfer",8,80,"Ability_StatTransfer copies a percentage (st1, +80%/level) of Cooldown Speed to Weapon Attack Speed via GetPassValueWithoutTransfers (cycle-free). Default caps at 10 levels (800% transfer); experimental extends to 100 levels (8,000%).");
                    case "trigger_repeat":
                        return new RangePolicy("On-event chance",1,10,"Ability_TriggerRepeat enforces an anti-recursion guard (ev.IsRepeat) and rolls RngEx.RollChance(cha), saturating cleanly at 100% (100 levels). Default caps at 100%; experimental extends to 1,000% where excess points offset penalties.");
                    case "bonus_per_stack":
                        return new RangePolicy("Conditional damage",100,1000,"Ability_BonusDamagePerStatusStack multiplies stack count by per (+5%/level per stack) on Strike hits against enemies carrying TheBlindWood. Default caps at +10,000% per stack (2,000 levels); experimental extends to +100,000% per stack (20,000 levels).");
                    case "buff_duration":
                        return new RangePolicy("Duration",300,3600,"Effect_ApplyStatus (custom_dur) passes dur to a self-buff status that refreshes rather than spawning extra entities. Default caps at 300 sec; experimental extends to 3,600 sec.");
                    case "forgiver_status":
                        return new RangePolicy("Status application",6,60,"Effect_ApplyStatus applies the permanent TheForgiver debuff (+60% incoming damage from the Statuses table). In build 21650210, st1 scales the tooltip readout without changing the applied debuff's fixed +60% modifier. Default caps at 10 levels; experimental extends to 100 levels.");
                    case "status_stack_count":
                        return new RangePolicy("Entity or hit count",10,100,"Loops Floor(cnt) times per trigger creating status instances. Default caps at 10 stacks per trigger; experimental extends to 100 stacks.");
                    case "triggered_chance":
                        return new RangePolicy("On-event chance",1,10,"Scales event trigger chance (cha) via AbilityTrigger.LoopProbabilityStat. Default caps at 100% (single activation per event); experimental extends to 1,000% (up to 10 queued activations per event).");
                    case "looter_gold":
                        return new RangePolicy("Resource reward",50000,500000,"Effect_DropGold rolls RunRng.GetNext(Floor(st1), Floor(st2) + 1) with st1=500/level and fixed st2=500. Level 1 drops 500 gold; Level 2+ drops random gold in [502, 500\u00d7level] without throwing or going negative. Default caps at 100 levels (up to 50,000 gold); experimental extends to 1,000 levels (up to 500,000 gold).");
                    case "triggered_heal_flat":
                        return new RangePolicy("Triggered healing",25000,250000,"Effect_HealEntity heals flat Life (val) on matching Strike triggers and clamps at maximum Life. Default caps at 25,000 Life; experimental extends to 250,000 Life.");
                    case "triggered_heal_pct":
                        return new RangePolicy("Triggered healing",12,120,"Effect_HealEntity heals a percentage of maximum Life (per, +12%/level) when entering a form; LifeGain clamps cleanly at maximum Life. Default caps at 100 levels (1,200% max Life); experimental extends to 1,000 levels (12,000% max Life).");
                    case "projectile_burst":
                        return new RangePolicy("Entity or hit count",10,100,"Spawns Floor(cnt) projectiles per trigger on a fixed cooldown. Default caps at 10 projectiles; experimental extends to 100 projectiles.");
                    case "spawn_burst":
                        return new RangePolicy("Entity or hit count",36,360,"Spawns Floor(cnt) projectile or meteor entities per proc (4/level for Hookah, 9/level for Godrage). Default caps at 36 entities per proc (9 levels for Hookah, 4 levels for Godrage); experimental extends to 360 entities per proc (90 / 40 levels).");
                    case "triggered_regen":
                        return new RangePolicy("Healing",5000,50000,"Effect_StatChange adds flat Life Regeneration (+0.5/level) for 3 sec on a 6 sec cooldown when taking damage (non-overlapping). Default caps at +5,000/sec (10,000 levels); experimental extends to +50,000/sec (100,000 levels).");
                    case "triggered_evasion":
                        return new RangePolicy("Raw evasion",1000000,5000000,"Effect_StatChange adds temporary flat Evasion entering the asymptotic dodge curve. Default caps at 1,000,000 raw Evasion; experimental extends to 5,000,000 (staying below the game tooltip's 1E+07 scientific-notation threshold).");
                    case "triggered_health":
                        return new RangePolicy("Health",100000,1000000,"Effect_StatChange adds flat Maximum Life per trigger. Default caps at +100,000 Life per trigger; experimental extends to +1,000,000.");
                    case "triggered_pull":
                        return new RangePolicy("Geometry",200,1000,"Effect_StatChange adds permanent flat Pull Area (+0.1 units/level, displayed as +10) on gold pickup. Default caps at +200 units per pickup (2,000 levels); experimental extends to +1,000 (10,000 levels).");
                    case "triggered_movement":
                        return new RangePolicy("Movement",8,32,"Effect_StatChange adds flat Movement Speed (+0.01/level, displayed as +1) for 60 sec on Summon. Default caps at +8 per stack (800 levels); experimental extends to +32 (3,200 levels).");
                    case "triggered_summon_cap":
                        return new RangePolicy("Summon cap",10,100,"Effect_StatChange adds permanent Maximum Summon Count (+1/level) every 180 Casts. Default caps at +10 cap per trigger; experimental extends to +100.");
                    case "triggered_damage":
                        return new RangePolicy("Damage",100,1000,"Effect_StatChange adds positive multiplicative Damage (pow mult) per trigger. Default caps at +10,000% per trigger; experimental extends to +100,000%.");
                    case "triggered_damage_penalty":
                        return new RangePolicy("Damage",10,100,"Effect_StatChange applies negative multiplicative Damage (pow mult) through StatRules.ApplyModifier (val / (1 - mod)), staying strictly positive even below -100%. Default caps at -1,000% per trigger; experimental extends to -10,000%.");
                    case "leather_damage":
                        return new RangePolicy("Damage",1000,10000,"Adds positive multiplicative Attack Damage (P.Weapon pow mult, +1%/level). Default caps at +100,000%; experimental extends to +1,000,000%.");
                    case "leather_health":
                        return new RangePolicy("Health",500000,5000000,"Adds flat Maximum Life (P hp base, +10/level). Default caps at +500,000 Life; experimental extends to +5,000,000.");
                    case "hieroglyph_charge":
                        return new RangePolicy("Offer charges",10000,100000,"Ability_FudgeStat adds Floor(st1) to the corresponding charge maximum; FudgeStats.Get clamps remaining charges to [0, Int32.MaxValue].");
                }
            }
            if(s.AuthoredOnly) return new RangePolicy("Scripted ability",0,0,"Available levels are 1, installed same-tier template and slot examples, and individually tested levels. Context, triggers and secondary parameters may change with levels.");
            if(s.Ability=="apply_status" && s.ReviewedSpecial) return new RangePolicy("Status application",1,3,"Only the event chance grows. Duration, stacks and counts stay fixed in the ability data. Secondary effects and luck depend on the run.");
            if(s.Code=="e" || s.Code=="e-") return new RangePolicy("Raw evasion",1000000,10000000,"The dodge curve has a positive denominator for positive raw totals. Negative totals give zero. The endpoints were exercised in the game.");
            if(!s.Simple || s.Step==0) return new RangePolicy("Compound or fixed",0,0,"The first component alone does not establish the complete effect. The reviewed envelope covers tier table budgets and observed authored template levels.");
            if(s.IsRarityRoll) return new RangePolicy("Rarity roll",50,500,"Ordered Bernoulli rolls saturate at one. Extra points can offset penalties. A Legend roll requires an eligible Master menu.");
            if(s.Code=="miuniq%" || s.Code=="miuniq%-") return new RangePolicy("Unique drop input",50,500,"The loot generator clamps its final unique chance to [0,1]. This component changes the global input. Other loot rules and subtype eligibility still apply.");
            if(s.Ability=="gstatm_base" && s.Target.StartsWith("p") && new[]{"pcomm","prare","pepic","pmyth","pimmo"}.Contains(s.Target))return new RangePolicy("Loot rarity modifier",50,500,"LootGenerator applies the modifier to a rarity weight, then uses the resulting weighted set. This is not an absolute drop chance.");
            if(s.Ability=="boon_slot") return new RangePolicy("Boon slots",10,100,"BoonManager.ModifySlots resizes each SkillSlot array cleanly across all 6 slot types (Attack, Dash, Strike, Cast, Power, Summon) and clamps negative totals at 0. Default caps at 10 slots; experimental extends to 100 slots to keep slot-icon UI allocation bounded.");
            if(s.Ability=="gstatm_base") return new RangePolicy("Selection weight",50,500,"Flat contribution to a global used by the selection system. WeighedRandomSet skips non-positive weights cleanly and falls back to uniform selection when total weight is zero.");
            if(s.Ability=="god_weight") return new RangePolicy("God draw weight",50,500,"A flat addition to one god's weight changes selection among eligible gods. WeighedRandomSet skips non-positive weights cleanly.");
            if(s.Ability=="reroll" || s.Ability=="banish" || s.Ability=="skip") return new RangePolicy("Offer charges",10000,100000,"The handler adds a rounded integer maximum and FudgeStats.Get clamps remaining charges to [0, Int32.MaxValue].");
            if(s.Ability=="revivals") return new RangePolicy("Revivals",1000,10000,"The integer maximum is consumed on a death event and FudgeStats.Get clamps remaining revivals to [0, Int32.MaxValue].");
            if(s.Ability=="dmg_vs") return new RangePolicy("Conditional damage",1000,10000,"A component on a damage event with matching conditions entering StatRules.ApplyModifier (strictly positive even for negative values).");
            if(s.Step<0 && !(s.Ability=="sc" && (s.Pass=="mult" || new[]{"arm","pul","xpg","cnt","mcnt","bnc","pnc"}.Contains(s.Target)))) return new RangePolicy("Reduction",0,0,"A negative contribution can push an unclamped stat (such as maximum Life, flat Heal, Movement Speed, or Knockback) below zero. Tested authored levels are available.");
            if(s.Ability=="heal_self_flat") return s.Parameter=="cha" ? new RangePolicy("On-event chance",2,10,"A chance to heal on a matching event. Trigger density and final healing also depend on the run.") : new RangePolicy("Triggered healing",50000,500000,"Flat healing per matching event; Health.Heal clamps cleanly at maximum Life.");
            switch(s.Target){
                case "arm": return new RangePolicy("Armor",s.Parameter=="val"?500000:1000,s.Parameter=="val"?5000000:10000,"Armor enters a diminishing-return calculation (positive asymptote <100%; negative scales incoming damage cleanly without division by zero).");
                case "eva": return new RangePolicy("Evasion scaling",1000,10000,"Scales accumulated evasion before the asymptotic dodge curve. Other equipment changes the resulting chance.");
                case "hp": return new RangePolicy("Health",s.Parameter=="val"?500000:1000,s.Parameter=="val"?5000000:10000,"Health is a numeric pool. Maximum health and transfers can depend on the rest of the build.");
                case "hpr": case "hpg": return new RangePolicy("Healing",s.Parameter=="val"?5000:1000,s.Parameter=="val"?50000:10000,"Regen or healing modifies a scalar; Health.Heal clamps cleanly at maximum Life.");
                case "pow": return new RangePolicy("Damage",1000,10000,"Item damage modifiers feed StatRules.ApplyModifier in the hit calculation (strictly positive even for negative multipliers).");
                case "cch": return new RangePolicy("Critical modifier",100,1000,"Scales critical chance (saturating cleanly at 100% in RngEx.RollChance) or critical damage multiplier.");
                case "mcnt": return new RangePolicy("Entity or hit count",50,500,"Adds to active summon capacity (StatId.MaxCount). Default caps at 50 (well within vanilla Terracotta Amulet's 100 cap); experimental extends to 500.");
                case "cnt": case "bnc": case "pnc": return new RangePolicy("Entity or hit count",20,100,"Extra projectiles, bounces or pierces enter GetFloor with strictly positive DamageRules count divisors. Default caps at 20; experimental extends to 100.");
                case "cspd": case "spd": case "rcs": return new RangePolicy("Action frequency",5,20,"Shorter intervals increase events per second via StatRules.ScaleTime with strictly positive denominators. Default caps at +500%; experimental extends to +2,000%.");
                case "mvm": return new RangePolicy("Movement",s.Parameter=="val"?8:4,s.Parameter=="val"?32:12,"Large displacement can skip collisions or exceed the camera's tracking rate. These scalar test points do not certify map traversal.");
                case "dur": return new RangePolicy("Duration",10,50,"Longer lifetimes can increase simultaneous entities. Default caps at +1,000%; experimental extends to +5,000%.");
                case "rng": case "are": case "pul": case "ang": case "kbk": case "vlc": return new RangePolicy("Geometry",s.Target=="pul"?200:10,s.Target=="pul"?1000:50,"Spatial queries, pull radius (clamped >=0.15), knockback, spread or projectile velocity multipliers.");
                case "cha": return new RangePolicy("Luck",25,100,"Luck scales drop and proc chances through StatRules.ApplyModifiers. Default caps at +2,500%; experimental extends to +10,000%.");
                case "xpg": case "xpm": return new RangePolicy("Experience",50,500,"Experience accumulation is clamped non-negative and level-ups are strictly bounded by _maxLevel in Behaviour_XpTracker.GainRawXp.");
                case "gdm": case "pdr": return new RangePolicy("Resource reward",50,500,"Gold drops skip non-positive values and pickup drop rate saturates cleanly at 100% (at most one drop per kill).");
                default: return new RangePolicy("Unresolved consumer",0,0,"Additional consumers have no established downstream envelope. Authored equipment levels are supported.");
            }
        }
    }

    internal static class NumericPolicy
    {
        internal const long MaxRepositoryPrice=2000000000L;
        static readonly float[,] PriceScale={
            {1,2.5f,6,10.5f,14,28},{1.4f,4.65f,10.7f,18,21,42},{2,6.2f,14.6f,30.6f,40,62},
            {2.8f,12.3f,30.4f,50.9f,64,88},{3.8f,15.4f,38.2f,55.2f,72,104}};
        internal static int PriceBound(int tier,int rarity,int cost,double goldPerPoint)
        {
            int low=0,high=int.MaxValue/cost;
            while(low<high){
                int mid=(int)(((long)low+high+1)/2);
                int points=mid*cost;
                float gold=(float)points*(float)goldPerPoint;
                if(Fits(tier,rarity,points,gold))low=mid;else high=mid-1;
            }
            return low;
        }
        static float Final(int tier,int rarity,long value,float gold)
        {
            float m=PriceScale[tier,rarity];
            float goldPart=(float)Math.Round(gold,MidpointRounding.ToEven)*(1f+0.04f*m);
            return goldPart+(float)value*m;
        }
        // A sequence of n binary32 additions has relative error at most n*u/(1-n*u).
        // Bound both evaluation paths plus the final rounded gold input. This accounts for Mono/JIT intermediate precision.
        static bool Fits(int t,int r,long v,float g,int count=1)
        {
            double nu=(2d*count+12)/16777216d;
            double factor=1+nu/(1-nu);
            return g>=0 && g*factor<2147483648d && (Final(t,r,v,g)*factor+1+0.04*PriceScale[t,r])<2147483648d;
        }
        internal static int Price(int tier,int rarity,long value,float gold,int count=1)
        {
            Data.Require(value>=0 && value<=int.MaxValue,"Summed levels × tier costs exceed the game's signed 32-bit item value.");
            Data.Require(gold>=0 && gold<2147483648f,"Accumulated gold cannot be rounded to the game's signed 32-bit price.");
            float total=Final(tier,rarity,value,gold);
            Data.Require(total>=0 && Fits(tier,rarity,value,gold,count),"At this tier and rarity the sale-price calculation reaches the signed 32-bit rounding boundary or its floating-point uncertainty interval. Reduce one affix or choose another rarity.");
            return (int)Math.Round(total,MidpointRounding.ToEven);
        }
        internal static long CalculateItemPrice(Catalog db,JObject item)
        {
            if(db==null || item==null)return 0;
            int tier,rarity;
            JArray affixes;
            if(item["IsUnique"]?.Type==JTokenType.Boolean && (bool)item["IsUnique"] &&
                item["SubtypeCode"]?.Type==JTokenType.String && db.Bases.TryGetValue((string)item["SubtypeCode"],out var uniqueBase) && uniqueBase.Unique){
                tier=uniqueBase.Tier;rarity=uniqueBase.Rarity;affixes=uniqueBase.Fixed;
            }else{
                if(item["TierIndex"]?.Type!=JTokenType.Integer || item["Rarity"]?.Type!=JTokenType.Integer || !(item["Affixes"] is JArray arr))return 0;
                long rawTier,rawRarity;
                try{rawTier=(long)item["TierIndex"];rawRarity=(long)item["Rarity"];}
                catch(OverflowException){return 0;}
                if(rawTier<0 || rawTier>=5 || rawRarity<0 || rawRarity>=6)return 0;
                tier=(int)rawTier;rarity=(int)rawRarity;affixes=arr;
            }
            long value=0;float gold=0;
            foreach(var entry in affixes){
                if(!(entry is JObject eo) || eo["Code"]?.Type!=JTokenType.String || eo["Levels"]?.Type!=JTokenType.Integer)continue;
                if(!db.Stats.TryGetValue((string)eo["Code"],out var stat))continue;
                long levels;
                try{levels=(long)eo["Levels"];}
                catch(OverflowException){continue;}
                if(levels<=0)continue;
                long points=levels*stat.Cost[tier];
                value+=points;
                gold+=(float)points*(float)stat.Gold;
            }
            float total=Final(tier,rarity,value,gold);
            if(float.IsNaN(total) || float.IsInfinity(total) || total<=0)return 0;
            return (long)Math.Round((double)total,MidpointRounding.ToEven);
        }
        internal static double Dodge(double raw)
        {
            if(raw<=0)return 0;
            float x=0.0033f*(float)raw;
            return x/(1f+x);
        }
        internal static int AtLeastDodge(Stat stat,double percent,int tier,int maxLevel=0)
        {
            Data.Require(stat.Code=="e" && percent>0 && percent<100,"Enter a dodge target between 0 and 100 percent. Positive raw evasion approaches 100 percent asymptotically.");
            int expMax=stat.Limit(tier,true);
            int high=maxLevel>0?Math.Min(maxLevel,expMax):expMax;
            Data.Require(high>=1,"That dodge target exceeds the active editor limit.");
            double maxPct=100*Dodge(stat.Component(high,tier));
            double displayedMax=double.Parse(maxPct.ToString("0.####",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);
            if(Math.Abs(percent-displayedMax)<=1e-12)return high;
            if(maxLevel==0){
                int defMax=stat.Limit(tier,false);
                double defPct=100*Dodge(stat.Component(defMax,tier));
                double displayedDef=double.Parse(defPct.ToString("0.####",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);
                if(Math.Abs(percent-displayedDef)<=1e-12)return defMax;
            }
            double minPct=100*Dodge(stat.Component(1,tier));
            double displayedMin=double.Parse(minPct.ToString("0.####",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);
            if(Math.Abs(percent-displayedMin)<=1e-12)return 1;
            Data.Require(maxPct>=percent,maxLevel>0?"That dodge target exceeds the active editor limit.":"This chance needs more raw evasion than the largest tested experimental item.");
            int low=1;
            while(low<high){
                int mid=low+(high-low)/2;
                if(100*Dodge(stat.Component(mid,tier))>=percent)high=mid;else low=mid+1;
            }
            return low;
        }
    }
}
