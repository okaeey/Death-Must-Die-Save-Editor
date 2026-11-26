using System;
using System.Linq;

namespace DeathWorkshop
{
    internal static class Calibration
    {
        // The table's slot budgets are in value points. MaxNormal converts to whole levels.
        // Additional synthetic fixtures are discrete for scripts and upper endpoints for scalar effects.
        internal static void Apply(Catalog catalog)
        {
            foreach(var s in catalog.Stats.Values){
                for(int t=0;t<5;t++)if(s.AuthoredOnly)
                    s.Observed[t].UnionWith(Enumerable.Range(0,10).Select(slot=>s.MaxNormal(t,slot)).Where(n=>n>0));
            }
            foreach(string code in new[]{"soh8","sod3","soc5","ssum3"})AddBudget(catalog,code,2,10);
            AddBudget(catalog,"soh6",2,5);
            foreach(string code in new[]{"sp11","sp7"})catalog.Stats[code].Observed[1].Add(6);
            foreach(string code in new[]{"as%","rng%","dchg","sslot"})AddBudget(catalog,code,2,10);
            foreach(string code in new[]{"ls","dcnt","pcnt","cu%"})AddBudget(catalog,code,2,5);
            foreach(string code in new[]{"pul","pxp","dcld%"})AddBudget(catalog,code,2,8);
            catalog.Stats["ccnt"].Observed[2].Add(10);
        }
        static void AddBudget(Catalog catalog,string code,int tier,int factor)
        {
            var stat=catalog.Stats[code];
            stat.Observed[tier].Add(checked(Math.Max(1,stat.Peak(tier))*factor));
        }
    }
}
