using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class ReviewDialog : Form
    {
        readonly List<ReviewSection> operations=new List<ReviewSection>();
        internal ReviewDialog(Catalog catalog,ReviewedWrite review)
        {
            UI.Style(this,"Review inventory changes",790,560);
            MinimumSize=new Size(570,380);
            var layout=UI.Stack();layout.AutoScroll=false;Controls.Add(layout);
            var title=UI.Label("Review changes");title.Font=UI.Title;layout.Row(title);
            layout.Row(UI.Label(review.Profile+" · "+review.Operations.Length+" staged operations"));
            if(review.Operations.Length>1){
                var options=UI.Bar();
                options.Controls.Add(UI.Button("Expand all",()=>SetAll(true)));
                options.Controls.Add(UI.Button("Collapse all",()=>SetAll(false)));
                layout.Row(options);
            }
            var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill,AccessibleName="Staged operations",TabStop=true,BackColor=WorkshopTheme.Surface};
            var list=new TableLayoutPanel{ColumnCount=1,AutoSize=true,Dock=DockStyle.Top,Padding=new Padding(6),BackColor=WorkshopTheme.Surface};
            scroll.Controls.Add(list);layout.Row(scroll,true);
            foreach(var change in review.Operations){
                var op=change;
                var item=op.After??op.Before;
                int rarity=(int?)item["Rarity"]??-1;
                var diff=op.Kind==ChangeKind.Edit?new ItemComparison(catalog,op.Before,op.After):null;
                var slots=op.Kind==ChangeKind.Remove?op.BeforeSlots:op.AfterSlots;
                string heading=op.Kind+" · "+(slots.Count>1&&op.Before==null?slots.Count+" × ":"")+catalog.Name(item)+" · "+PlayerText.Rarity(rarity)+" · Tier "+((int)item["TierIndex"]+1);
                string summary=Locations(slots)+(diff==null?"":" | "+diff.Added+" added · "+diff.Removed+" removed · "+diff.Updated+" updated"+
                    (diff.Properties.Count==0?"":" · item properties"));
                var section=new ReviewSection(heading,summary,()=>Details(catalog,op,diff,review.Document));
                operations.Add(section);list.Row(section);
            }
            var warning=UI.Label("Close the game and wait for Steam to finish syncing. A verified backup is created before writing "+review.Profile+". New items go into free slots.");
            warning.ForeColor=UI.Pine;
            layout.SizeChanged+=(s,e)=>warning.MaximumSize=new Size(Math.Max(300,layout.ClientSize.Width-43),0);
            warning.MaximumSize=new Size(Math.Max(300,ClientSize.Width-43),0);layout.Row(warning);
            var actions=UI.Bar();var keep=UI.Button("Keep editing",()=>DialogResult=DialogResult.Cancel);
            actions.Controls.Add(keep);actions.Controls.Add(UI.Button("Back up & apply",()=>DialogResult=DialogResult.OK,true));
            CancelButton=keep;layout.Row(actions);
        }
        void SetAll(bool expanded)
        {
            var parent=operations[0].Parent;parent.SuspendLayout();
            try{foreach(var section in operations)section.Expanded=expanded;}
            finally{parent.ResumeLayout(true);}
        }

        static string Locations(IEnumerable<ItemSlot> slots)
        {
            var places=slots.GroupBy(s=>s.Container)
                .Select(g=>g.First().Name+" · "+(g.Count()==1?"slot ":"slots ")+string.Join(", ",g.Select(s=>s.Index+1)));
            return string.Join(" | ",places);
        }

        static Control Details(Catalog db,ItemChange change,ItemComparison diff,SaveDocument doc)
        {
            if(diff==null)return ExpandableItem(db,change.After??change.Before);
            var section=UI.Stack();section.Dock=DockStyle.Top;section.AutoSize=true;section.AutoScroll=false;section.Padding=new Padding(7);
            var changes=new ItemView("Before and after modifier values");
            FitText(changes);
            var lines=ComparisonLines(db,change.Before,change.After,diff).ToList();
            if(!change.BeforeSlots.SequenceEqual(change.AfterSlots))
                lines.Insert(0,(Locations(change.BeforeSlots)+" → "+Locations(change.AfterSlots),UI.Ink,false));
            changes.ShowLines(lines);section.Row(changes);
            string totals=doc.LoadoutSummary(db,change);
            if(totals.Length>0) section.Row(new ReviewSection("Affected loadout totals","",()=>ReadOnlyDetails(totals.Trim())));
            section.Row(new ReviewSection("Show complete resulting item","",()=>ExpandableItem(db,change.After)));
            return section;
        }

        internal static IEnumerable<(string,Color,bool)> ComparisonLines(Catalog db,JObject before,JObject after,ItemComparison diff)
        {
            foreach(string line in diff.Properties)yield return (line,UI.Pine,false);
            foreach(string kind in new[]{"Added","Removed","Updated"}){
                var entries=diff.Modifiers.Where(change=>kind==(change.Before==null?"Added":change.After==null?"Removed":"Updated")).ToArray();
                if(entries.Length==0)continue;
                yield return (kind+" · "+entries.Length,kind=="Removed"?WorkshopTheme.Error:UI.Pine,true);
                foreach(var entry in entries){
                    var left=entry.Before==null?null:PlayerText.Modifier(db,entry.Before,(int)before["TierIndex"]);
                    var right=entry.After==null?null:PlayerText.Modifier(db,entry.After,(int)after["TierIndex"]);
                    if(left==null || right==null){
                        var part=left??right;
                        if(part.Special)yield return (part.Name+"  ·  "+part.Classification,UI.Pine,true);
                        foreach(var line in part.Lines)yield return (line,UI.Ink,false);
                    }else{
                        yield return (right.Name,UI.Ink,true);
                        bool visiblyDifferent=false;
                        int length=Math.Max(left.Lines.Length,right.Lines.Length);
                        for(int i=0;i<length;i++){
                            var from=i<left.Lines.Length?left.Lines[i]:"Unavailable";
                            var to=i<right.Lines.Length?right.Lines[i]:"Unavailable";
                            if(from==to)continue;
                            var split=from.IndexOf(": ",StringComparison.Ordinal);
                            if(split>=0 && to.StartsWith(from.Substring(0,split+2),StringComparison.Ordinal))to=to.Substring(split+2);
                            yield return (from+" → "+to,UI.Ink,false);visiblyDifferent=true;
                        }
                        if((bool?)entry.Before["Enhanced"]!=(bool?)entry.After["Enhanced"])
                            yield return ("Enhanced: "+((bool?)entry.Before["Enhanced"]==true?"On":"Off")+" → "+((bool?)entry.After["Enhanced"]==true?"On":"Off"),UI.Ink,false);
                        if(!visiblyDifferent && (int?)entry.Before["Levels"]!=(int?)entry.After["Levels"])
                            yield return ("Stored level: "+entry.Before["Levels"]+" → "+entry.After["Levels"],WorkshopTheme.Secondary,false);
                        if(!JToken.DeepEquals(Extra(entry.Before),Extra(entry.After)))
                            yield return ("Other stored modifier details changed.",WorkshopTheme.Secondary,false);
                    }
                }
            }
            if(diff.Modifiers.Count==0&&diff.Properties.Count==0)yield return ("No modifier or item property changes.",WorkshopTheme.Secondary,false);
        }
        static JObject Extra(JToken entry)=>new JObject(((JObject)entry).Properties()
            .Where(p=>p.Name!="Code"&&p.Name!="Levels"&&p.Name!="Enhanced").Select(p=>p.DeepClone()));

        static ItemView ReadOnlyDetails(string text)
        {
            var view=new ItemView("Loadout totals");FitText(view);
            view.ShowLines(new[]{(text,UI.Ink,false)});return view;
        }
        static ItemView ExpandableItem(Catalog catalog,JObject item)
        {
            var view=new ItemView("Item bonuses and effects");FitText(view);view.ShowItem(catalog,item);return view;
        }
        static void FitText(ItemView view)
        {
            view.Dock=DockStyle.Top;view.ScrollBars=RichTextBoxScrollBars.None;view.Height=90;
            view.ContentsResized+=(s,e)=>view.Height=Math.Max(25,e.NewRectangle.Height+8);
        }
    }

    internal sealed class ReviewSection : TableLayoutPanel
    {
        readonly Button toggle;
        readonly string heading;
        readonly Func<Control> build;
        Control details;
        bool expanded;
        internal ReviewSection(string heading,string summary,Func<Control> details)
        {
            this.heading=heading;build=details;
            Dock=DockStyle.Top;ColumnCount=1;AutoSize=true;Margin=new Padding(0,0,0,6);
            toggle=UI.Button("▸ "+heading,()=>Expanded=!Expanded);
            toggle.Dock=DockStyle.Top;toggle.TextAlign=ContentAlignment.MiddleLeft;this.Row(toggle);
            if(summary.Length>0){
                var label=UI.Label(summary);label.ForeColor=WorkshopTheme.Secondary;this.Row(label);
                SizeChanged+=(s,e)=>label.MaximumSize=new Size(Math.Max(200,ClientSize.Width-20),0);
            }
            toggle.AccessibleName="Expand "+heading;
        }
        internal bool Expanded
        {
            get=>expanded;
            set{
                if(expanded==value)return;
                if(value && details==null){details=build();this.Row(details);}
                expanded=value;details.Visible=value;
                toggle.Text=(value?"▾ ":"▸ ")+heading;
                toggle.AccessibleName=(value?"Collapse ":"Expand ")+heading;
            }
        }
    }
}

