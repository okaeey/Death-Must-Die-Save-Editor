using System;
using System.Linq;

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
            if(s.Special && s.FixedComponents)return new RangePolicy("Fixed parameters",0,0,"All ability parameters have zero growth. Extra levels change the item's price. Default endpoints and price-limited experimental endpoints are checked in Unity.");
            if(s.AuthoredOnly) return new RangePolicy("Scripted ability",0,0,"Available levels are 1, installed same-tier template and slot examples, and individually tested levels. Context, triggers and secondary parameters may change with levels.");
            if(s.Ability=="apply_status" && s.ReviewedSpecial) return new RangePolicy("Status application",1,3,"Only the event chance grows. Duration, stacks and counts stay fixed in the ability data. Secondary effects and luck depend on the run.");
            if(s.Code=="e" || s.Code=="e-") return new RangePolicy("Raw evasion",1000000,10000000,"The dodge curve has a positive denominator for positive raw totals. Negative totals give zero. The endpoints were exercised in the game.");
            if(!s.Simple || s.Step==0) return new RangePolicy("Compound or fixed",0,0,"The first component alone does not establish the complete effect. The reviewed envelope covers tier table budgets and observed authored template levels.");
            if(s.IsRarityRoll) return new RangePolicy("Rarity roll",10,100,"Ordered Bernoulli rolls saturate at one. Extra points can offset penalties. A Legend roll requires an eligible Master menu.");
            if(s.Code=="miuniq%" || s.Code=="miuniq%-") return new RangePolicy("Unique drop input",10,100,"The loot generator clamps its final unique chance to [0,1]. This component changes the global input. Other loot rules and subtype eligibility still apply.");
            if(s.Ability=="gstatm_base" && s.Target.StartsWith("p") && new[]{"pcomm","prare","pepic","pmyth","pimmo"}.Contains(s.Target))return new RangePolicy("Loot rarity modifier",10,100,"LootGenerator applies the modifier to a rarity weight, then uses the resulting weighted set. This is not an absolute drop chance.");
            if(s.Step<0 && !(s.Ability=="sc" && s.Pass=="mult")) return new RangePolicy("Reduction",0,0,"A negative contribution can affect a divisor, quantity or downstream multiplier. Tested authored levels are available; a wider downstream envelope is unresolved.");
            if(s.Ability=="gstatm_base") return new RangePolicy("Selection weight",10,100,"Flat contribution to a global used by the selection system. Relative weights depend on the other entries. Large values were checked for parameter and price arithmetic.");
            if(s.Ability=="god_weight") return new RangePolicy("God draw weight",10,100,"A flat addition to one god's weight changes selection among eligible gods.");
            if(s.Ability=="reroll" || s.Ability=="banish" || s.Ability=="skip") return new RangePolicy("Offer charges",10000,100000,"The handler adds a rounded integer maximum. Each charge is spent by an individual player action.");
            if(s.Ability=="revivals") return new RangePolicy("Revivals",100,1000,"The integer maximum is consumed on a death event. Repeated live death and revival cycles are unmeasured.");
            if(s.Ability=="boon_slot") return new RangePolicy("Boon slots",0,0,"BoonManager allocates a slot array with this count. Large arrays and their UI have no representative live performance measurement.");
            if(s.Ability=="heal_self_flat") return s.Parameter=="cha" ? new RangePolicy("On-event chance",2,10,"A chance to heal on a matching event. Trigger density and final healing also depend on the run.") : new RangePolicy("Triggered healing",10000,100000,"Flat healing per matching event. Downstream healing depends on health and other effects.");
            if(s.Ability=="dmg_vs") return new RangePolicy("Conditional damage",100,1000,"A component on a damage event with matching conditions. Final hit damage also depends on the attack and target.");
            switch(s.Target){
                case "arm": return new RangePolicy("Armor",s.Parameter=="val"?100000:100,s.Parameter=="val"?1000000:1000,"Armor enters a diminishing-return calculation. A percent modifier scales the existing armor pool.");
                case "eva": return new RangePolicy("Evasion scaling",100,1000,"Scales accumulated evasion before the dodge curve. Other equipment changes the resulting chance.");
                case "hp": return new RangePolicy("Health",s.Parameter=="val"?100000:100,s.Parameter=="val"?1000000:1000,"Health is a numeric pool. Maximum health and transfers can depend on the rest of the build.");
                case "hpr": case "hpg": return new RangePolicy("Healing",1000,10000,"Regen or healing modifies a scalar. Actual healing depends on other sources and missing health.");
                case "pow": return new RangePolicy("Damage",100,1000,"Item damage modifiers feed the hit calculation. Criticals, skill power, counts and target defenses change final damage.");
                case "cch": return new RangePolicy("Critical modifier",10,100,"This scales a critical stat. The effective chance and critical-to-damage mechanics depend on the source.");
                case "cnt": case "mcnt": case "bnc": case "pnc": return new RangePolicy("Entity or hit count",0,0,"Extra projectiles, summons, bounces or pierces multiply work per attack. Sustained allocation and frame time beyond authored loads are unmeasured.");
                case "cspd": case "spd": case "rcs": return new RangePolicy("Action frequency",3,8,"Shorter intervals increase events per second. No live frame-time threshold is established; these are bounded scalar test points.");
                case "mvm": return new RangePolicy("Movement",s.Parameter=="val"?8:4,s.Parameter=="val"?32:12,"Large displacement can skip collisions or exceed the camera's tracking rate. These scalar test points do not certify map traversal.");
                case "dur": return new RangePolicy("Duration",4,12,"Longer lifetimes can increase simultaneous entities. Live density depends on cast frequency.");
                case "rng": case "are": case "pul": case "ang": case "kbk": return new RangePolicy("Geometry",s.Target=="pul"?100:5,s.Target=="pul"?300:16,"Larger spatial queries, displacement or spread can change how many targets are processed.");
                case "cha": return new RangePolicy("Luck",5,20,"Luck can amplify repeated proc handlers. Actual event volume depends on equipped effects.");
                case "xpg": case "xpm": return new RangePolicy("Experience",5,20,"Experience accumulation may cause repeated level-ups and reward menus.");
                case "gdm": case "pdr": return new RangePolicy("Resource reward",5,20,"Gold and pickup modifiers have downstream counters or spawned pickups.");
                default: return new RangePolicy("Unresolved consumer",0,0,"Additional consumers have no established downstream envelope. Authored equipment levels are supported.");
            }
        }
    }

    internal static class NumericPolicy
    {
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
        internal static double Dodge(double raw)
        {
            if(raw<=0)return 0;
            float x=0.0033f*(float)raw;
            return x/(1f+x);
        }
        internal static int AtLeastDodge(Stat stat,double percent,int tier)
        {
            Data.Require(stat.Code=="e" && percent>0 && percent<100,"Enter a dodge target between 0 and 100 percent. Positive raw evasion approaches 100 percent asymptotically.");
            int low=1,high=stat.Limit(tier,true);
            Data.Require(100*Dodge(stat.Component(high,tier))>=percent,"This chance needs more raw evasion than the largest tested experimental item.");
            while(low<high){
                int mid=low+(high-low)/2;
                if(100*Dodge(stat.Component(mid,tier))>=percent)high=mid;else low=mid+1;
            }
            return low;
        }
    }
}
