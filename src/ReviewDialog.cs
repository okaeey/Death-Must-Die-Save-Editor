using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class ReviewDialog : Form
    {
        readonly List<ReviewSection> operations=new List<ReviewSection>();
        static string OperationLabel(ChangeKind kind)=>kind==ChangeKind.Insert?"Add":kind==ChangeKind.Remove?"Delete":kind.ToString();
        internal ReviewDialog(Catalog catalog,ReviewedWrite review)
        {
            UI.Style(this,"Review changes",790,640);
            MinimumSize=UI.ClampMinimum(570,380);
            var layout=UI.Stack();layout.AutoScroll=false;Controls.Add(layout);
            var title=UI.Label("Review changes");title.Font=UI.Title;layout.Row(title);
            layout.Row(UI.Label(review.Profile+" · "+review.TotalOperations+(review.TotalOperations==1?" pending change":" pending changes")));
            if(review.TotalOperations>1){
                var options=UI.Bar();
                options.Controls.Add(UI.Button("Expand all",()=>SetAll(true)));
                options.Controls.Add(UI.Button("Collapse all",()=>SetAll(false)));
                layout.Row(options);
            }
            var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill,AccessibleName="Pending changes",TabStop=true,BackColor=WorkshopTheme.Surface};
            var list=new TableLayoutPanel{ColumnCount=1,AutoSize=true,Dock=DockStyle.Top,Padding=new Padding(6),BackColor=WorkshopTheme.Surface};
            scroll.Controls.Add(list);layout.Row(scroll,true);
            if(review.Gold!=null){
                var g=review.Gold;
                string heading="Gold · "+g.Before.ToString("N0",CultureInfo.InvariantCulture)+" → "+g.After.ToString("N0",CultureInfo.InvariantCulture);
                string delta=(g.Delta>=0?"+":"")+g.Delta.ToString("N0",CultureInfo.InvariantCulture)+" gold";
                bool exp=g.After>SaveDocument.GoldDefaultMax;
                string summary=delta+(exp?" · Experimental gold cap":"");
                var section=new ReviewSection(heading,summary,()=>GoldDetails(g));
                operations.Add(section);list.Row(section);
            }
            if(review.Achievements.Length>0){
                var achs=review.Achievements;
                int unlocked=achs.Count(a=>a.AfterUnlocked);
                int locked=achs.Length-unlocked;
                var headParts=new List<string>{"Achievements"};
                if(unlocked>0)headParts.Add(unlocked+" unlocked");
                if(locked>0)headParts.Add(locked+" locked");
                int removedTrophies=achs.Count(a=>a.RemovesTrophy);
                string summary=achs.Length+(achs.Length==1?" achievement changed":" achievements changed")+
                    (removedTrophies>0?" · removes "+removedTrophies+(removedTrophies==1?" linked Lobby trophy":" linked Lobby trophies"):"");
                var section=new ReviewSection(string.Join(" · ",headParts),summary,()=>AchievementDetails(achs));
                operations.Add(section);list.Row(section);
            }
            foreach(var change in review.Operations){
                var op=change;
                var item=op.After??op.Before;
                int rarity=(int?)item["Rarity"]??-1;
                var diff=op.Kind==ChangeKind.Edit?new ItemComparison(catalog,op.Before,op.After):null;
                var slots=op.Kind==ChangeKind.Remove?op.BeforeSlots:op.AfterSlots;
                string heading=OperationLabel(op.Kind)+" · "+(slots.Count>1&&op.Before==null?slots.Count+" × ":"")+catalog.Name(item)+" · "+PlayerText.Rarity(rarity)+" · Tier "+((int)item["TierIndex"]+1);
                string summary=Locations(review.Document,slots)+(diff==null?"":" | "+diff.Added+" added · "+diff.Removed+" removed · "+diff.Updated+" updated"+
                    (diff.Properties.Count==0?"":" · item properties"));
                var section=new ReviewSection(heading,summary,()=>Details(catalog,op,diff,review.Document));
                operations.Add(section);list.Row(section);
            }
            if(operations.Count==1)operations[0].Expanded=true;
            Label steamNotice=null;
            if(review.Achievements.Length>0){
                int unlocked=review.Achievements.Count(a=>a.AfterUnlocked);
                int locked=review.Achievements.Length-unlocked;
                string steamText=unlocked>0 && locked>0
                    ?"Steam sync notice: Unlocked achievements will automatically sync and unlock on Steam the next time you load this save while connected to Steam. Locked achievements only update this local save and will not remove achievements already unlocked on Steam."
                    :unlocked>0
                        ?"Steam sync notice: Unlocked achievements will automatically sync and unlock on Steam the next time you load this save while connected to Steam."
                        :"Steam sync notice: Locking achievements only updates this local save (resetting score progress to 0 and removing linked Lobby trophies). It will not remove achievements already unlocked on Steam.";
                var noticeBox=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,BackColor=WorkshopTheme.Surface,Padding=new Padding(10,8,10,8),Margin=new Padding(4,4,4,4)};
                noticeBox.Paint+=(s,e)=>{using(var pen=new Pen(WorkshopTheme.Edge))e.Graphics.DrawRectangle(pen,0,0,noticeBox.Width-1,noticeBox.Height-1);};
                steamNotice=UI.Label(steamText);
                steamNotice.ForeColor=UI.Pine;
                steamNotice.BackColor=WorkshopTheme.Surface;
                steamNotice.Margin=Padding.Empty;
                steamNotice.MaximumSize=new Size(Math.Max(300,ClientSize.Width-64),0);
                noticeBox.Row(steamNotice);
                layout.Row(noticeBox);
            }
            var warning=UI.Label("Close the game and wait for Steam Cloud to finish syncing. A verified backup is created before writing "+review.Profile+".");
            warning.ForeColor=UI.Pine;
            layout.SizeChanged+=(s,e)=>{
                int maxW=Math.Max(300,layout.ClientSize.Width-43);
                warning.MaximumSize=new Size(maxW,0);
                if(steamNotice!=null)steamNotice.MaximumSize=new Size(Math.Max(300,layout.ClientSize.Width-64),0);
            };
            warning.MaximumSize=new Size(Math.Max(300,ClientSize.Width-43),0);layout.Row(warning);
            var actions=UI.Bar();
            var apply=UI.Button("Back up & save",()=>DialogResult=DialogResult.OK,true);
            var keep=UI.Button("Keep editing",()=>DialogResult=DialogResult.Cancel);
            actions.Controls.Add(apply);actions.Controls.Add(keep);
            CancelButton=keep;layout.Row(actions);
        }
        static ItemView GoldDetails(GoldChange gold)
        {
            var view=new ItemView("Gold change details");FitText(view);
            var lines=new List<(string,Color,bool)>{
                ("Saved gold: "+gold.Before.ToString("N0",CultureInfo.InvariantCulture),WorkshopTheme.Secondary,false),
                ("New gold: "+gold.After.ToString("N0",CultureInfo.InvariantCulture),UI.Ink,true),
                ("Change: "+(gold.Delta>=0?"+":"")+gold.Delta.ToString("N0",CultureInfo.InvariantCulture)+" gold",gold.Delta>=0?WorkshopTheme.Success:WorkshopTheme.Error,false)
            };
            if(gold.After>SaveDocument.GoldDefaultMax)
                lines.Add(("Uses experimental gold limit (standard cap: "+SaveDocument.GoldDefaultMax.ToString("N0",CultureInfo.InvariantCulture)+"; experimental cap: "+SaveDocument.GoldExperimentalMax.ToString("N0",CultureInfo.InvariantCulture)+").",UI.Pine,false));
            view.ShowLines(lines);
            return view;
        }
        static ItemView AchievementDetails(AchievementChange[] changes)
        {
            var view=new ItemView("Achievement change details");FitText(view);
            var lines=new List<(string,Color,bool)>();
            foreach(var change in changes){
                var def=change.Achievement;
                lines.Add((def.Name+"  ·  "+def.CategoryLabel,change.AfterUnlocked?WorkshopTheme.Success:WorkshopTheme.Error,true));
                string transition=(change.BeforeUnlocked?"Unlocked":"Locked")+" → "+(change.AfterUnlocked?"Unlocked":"Locked");
                if(def.IsScoreBased){
                    transition+="  (progress "+change.BeforeScore.ToString("N0",CultureInfo.InvariantCulture)+" → "+
                        change.AfterScore.ToString("N0",CultureInfo.InvariantCulture)+" / "+def.ScoreMaxValue.ToString("N0",CultureInfo.InvariantCulture)+")";
                }
                lines.Add((transition,UI.Ink,false));
                if(change.RemovesTrophy)
                    lines.Add(("Lobby trophy cleanup: removes "+def.TrophyName+" from local unlocks and progression.",UI.Pine,false));
                else if(change.AfterUnlocked && def.HasTrophy)
                    lines.Add(("Linked Lobby trophy ("+def.TrophyName+") unlocks automatically when the game loads this save.",WorkshopTheme.Secondary,false));
            }
            view.ShowLines(lines);
            return view;
        }
        void SetAll(bool expanded)
        {
            var parent=operations[0].Parent;parent.SuspendLayout();
            try{foreach(var section in operations)section.Expanded=expanded;}
            finally{parent.ResumeLayout(true);}
        }

        static string Locations(SaveDocument doc,IEnumerable<ItemSlot> slots)
        {
            var places=slots.GroupBy(s=>s.Container)
                .Select(g=>{
                    var first=g.First();
                    string label=doc!=null && first.Container>=0 && first.Container<doc.Containers.Count
                        ? doc.Containers[first.Container].Label
                        : first.Name;
                    return label+" · "+(g.Count()==1?"slot ":"slots ")+string.Join(", ",g.Select(s=>s.Index+1));
                });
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
                lines.Insert(0,(Locations(doc,change.BeforeSlots)+" → "+Locations(doc,change.AfterSlots),UI.Ink,false));
            changes.ShowLines(lines);section.Row(changes);
            string totals=doc.LoadoutSummary(db,change);
            if(totals.Length>0) section.Row(new ReviewSection("Affected loadout totals","",()=>ReadOnlyDetails(totals.Trim())));
            section.Row(new ReviewSection("Show complete resulting item","",()=>ExpandableItem(db,change.After)));
            return section;
        }

        internal static IEnumerable<(string,Color,bool)> ComparisonLines(Catalog db,JObject before,JObject after,ItemComparison diff)
        {
            foreach(string line in diff.Properties)yield return ("~ "+line,UI.Pine,false);
            foreach(string kind in new[]{"Added","Updated","Removed"}){
                var entries=diff.Modifiers.Where(change=>kind==(change.Before==null?"Added":change.After==null?"Removed":"Updated")).ToArray();
                if(entries.Length==0)continue;
                Color sectionColor=kind=="Added"?WorkshopTheme.Success:kind=="Removed"?WorkshopTheme.Error:UI.Pine;
                yield return (kind+" · "+entries.Length,sectionColor,true);
                foreach(var entry in entries){
                    var left=entry.Before==null?null:PlayerText.Modifier(db,entry.Before,(int)before["TierIndex"]);
                    var right=entry.After==null?null:PlayerText.Modifier(db,entry.After,(int)after["TierIndex"]);
                    if(left==null || right==null){
                        var part=left??right;
                        if(part.Special){
                            yield return ("\u2022 "+part.Name+"  ·  "+part.Classification,sectionColor,true);
                            foreach(var line in part.Lines)yield return ("  "+line,sectionColor,false);
                        }else{
                            foreach(var line in part.Lines)yield return ("\u2022 "+line,sectionColor,false);
                        }
                    }else{
                        yield return ("~ "+right.Name,UI.Pine,true);
                        bool visiblyDifferent=false;
                        int length=Math.Max(left.Lines.Length,right.Lines.Length);
                        for(int i=0;i<length;i++){
                            var from=i<left.Lines.Length?left.Lines[i]:"Unavailable";
                            var to=i<right.Lines.Length?right.Lines[i]:"Unavailable";
                            if(from==to)continue;
                            var split=from.IndexOf(": ",StringComparison.Ordinal);
                            if(split>=0 && to.StartsWith(from.Substring(0,split+2),StringComparison.Ordinal))to=to.Substring(split+2);
                            yield return ("~ "+from+" → "+to,UI.Pine,false);visiblyDifferent=true;
                        }
                        if((bool?)entry.Before["Enhanced"]!=(bool?)entry.After["Enhanced"])
                            yield return ("~ Enhanced: "+((bool?)entry.Before["Enhanced"]==true?"On":"Off")+" → "+((bool?)entry.After["Enhanced"]==true?"On":"Off"),UI.Pine,false);
                        if(!visiblyDifferent && (int?)entry.Before["Levels"]!=(int?)entry.After["Levels"])
                            yield return ("~ Stored level: "+entry.Before["Levels"]+" → "+entry.After["Levels"],UI.Pine,false);
                        if(!JToken.DeepEquals(Extra(entry.Before),Extra(entry.After)))
                            yield return ("~ Other stored modifier details changed.",WorkshopTheme.Secondary,false);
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
            view.Dock=DockStyle.Top;view.ScrollBars=RichTextBoxScrollBars.None;view.Font=UI.Body;view.Height=40;
            int requested=0, lastWidth=-1;
            void SyncHeight(){
                int border=view.IsHandleCreated?Math.Max(2,view.Height-view.ClientSize.Height):2;
                int byPos=0;
                if(view.IsHandleCreated && view.TextLength>0){
                    string trimmed=view.Text.TrimEnd('\r','\n');
                    int idx=Math.Max(0,trimmed.Length-1);
                    Point pt=view.GetPositionFromCharIndex(idx);
                    byPos=pt.Y+view.Font.Height+border+14;
                }
                int byReq=requested>0?requested+border+14:0;
                int target=Math.Max(28,Math.Max(byReq,byPos));
                if(view.Height!=target)view.Height=target;
            }
            view.ContentsResized+=(s,e)=>{requested=e.NewRectangle.Height;SyncHeight();};
            view.HandleCreated+=(s,e)=>SyncHeight();
            view.SizeChanged+=(s,e)=>{
                if(view.Width==lastWidth)return;
                lastWidth=view.Width;
                SyncHeight();
            };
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

