using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace DeathWorkshop
{
    internal sealed class ProfileDialog : Form
    {
        readonly Catalog db;
        readonly SaveDocument doc;
        readonly Func<IWin32Window,bool> confirmExperimental;
        readonly Action experimentalChanged;
        internal Func<IWin32Window,string,string,bool> ConfirmPrompt=UI.Confirm;
        readonly int dialogOpeningGold;
        readonly Dictionary<string,bool> dialogOpeningUnlocked=new Dictionary<string,bool>(StringComparer.Ordinal);
        readonly Dictionary<string,bool> draftUnlocked=new Dictionary<string,bool>(StringComparer.Ordinal);
        readonly HashSet<string> pinnedInView=new HashSet<string>(StringComparer.Ordinal);
        readonly TextBox goldInput=new TextBox{Width=148,Margin=new Padding(4,6,6,4)};
        readonly Label savedGoldLabel=UI.Label(""), goldRangeLabel=UI.Label(""), goldErrorLabel=UI.Label("");
        readonly CheckBox experimental=new WorkshopCheckBox{Text="Allow experimental values",AutoSize=true,Margin=new Padding(12,5,0,2)};
        readonly Button revertGold;
        readonly Label achSummary=UI.Label(""), visibleCount=UI.Label("");
        readonly TextBox searchBox=new TextBox{Width=220};
        readonly ComboBox categoryFilter=UI.Choose(150), statusFilter=UI.Choose(124);
        readonly WorkshopTable table=UI.Table(("Achievement",210),("Category",88),("Condition",360),("Progress",142),("Lobby unlock",146));
        readonly Button unlockAll, revertAchievements, stageButton;
        readonly Label warningLabel;
        bool populating, updatingGold, updatingExp;
        const string ExperimentalGoldHelp="Raises the Gold ceiling from 9,999,999 to 999,999,999 for this session only (shared with the item editor). Leaves over 1.14 billion headroom below 32-bit overflow so earning gold in-game cannot wrap to zero. Starts off when you reopen Death Workshop.";

        internal ProfileDialog(Catalog catalog,SaveDocument document,Func<IWin32Window,bool> confirmExperimental=null,Action experimentalChanged=null)
        {
            db=catalog;doc=document;
            this.confirmExperimental=confirmExperimental??Workshop.ConfirmExperimental;
            this.experimentalChanged=experimentalChanged;
            dialogOpeningGold=doc.Gold;
            foreach(var def in db.Achievements){
                bool unlocked=doc.IsAchievementUnlocked(def);
                draftUnlocked[def.Id]=unlocked;
                dialogOpeningUnlocked[def.Id]=unlocked;
            }

            UI.Style(this,"Gold & achievements",1040,740);
            MinimumSize=UI.ClampMinimum(800,540);
            var root=UI.Stack();root.AutoScroll=false;Controls.Add(root);

            var title=UI.Label("Gold & achievements");title.Font=UI.Title;root.Row(title);

            // Gold section
            root.Row(UI.Heading("Gold"));
            var goldRow=UI.Bar();
            goldInput.AccessibleName="Profile gold";
            revertGold=UI.Button("Revert gold",RevertGoldInput);
            savedGoldLabel.ForeColor=WorkshopTheme.Secondary;
            goldRow.Controls.AddRange(new Control[]{UI.Label("Amount"),goldInput,revertGold,savedGoldLabel});
            root.Row(goldRow);

            var rangeRow=UI.Bar();
            goldRangeLabel.ForeColor=WorkshopTheme.Secondary;
            goldRangeLabel.Margin=new Padding(5,6,4,2);
            experimental.AccessibleName="Allow experimental values";
            var expHelp=UI.HelpBadge("Allow experimental values",ExperimentalGoldHelp);
            expHelp.Margin=new Padding(0,3,4,2);
            rangeRow.Controls.AddRange(new Control[]{goldRangeLabel,experimental,expHelp});
            root.Row(rangeRow);

            goldErrorLabel.ForeColor=WorkshopTheme.Error;
            goldErrorLabel.Margin=new Padding(5,0,4,4);
            goldErrorLabel.Visible=false;
            root.Row(goldErrorLabel);

            // Achievements header & filters
            var achHead=UI.Bar();
            achSummary.Margin=new Padding(12,8,4,2);
            achHead.Controls.AddRange(new Control[]{UI.Heading("Achievements"),achSummary});
            root.Row(achHead);

            searchBox.AccessibleName="Search achievements";
            root.Row(UI.Search("Search &achievements",searchBox));

            var filters=UI.Bar();
            categoryFilter.AccessibleName="Achievement category";
            statusFilter.AccessibleName="Achievement status";
            visibleCount.ForeColor=WorkshopTheme.Secondary;
            filters.Controls.AddRange(new Control[]{UI.Label("Category"),categoryFilter,UI.Label("Status"),statusFilter,visibleCount});
            root.Row(filters);

            var catEntries=new List<object>{new CategoryOption(null,"All categories")};
            foreach(var cat in db.AchievementCategories)catEntries.Add(new CategoryOption(cat.Code,cat.Label));
            UI.Items(categoryFilter,catEntries.ToArray());
            UI.Items(statusFilter,new object[]{"All","Unlocked","Locked","Changed"});

            table.CheckBoxes=true;
            table.ShowItemToolTips=true;
            table.AccessibleName="Achievements list";
            table.ItemChecked+=OnItemChecked;
            table.ClientSizeChanged+=(s,e)=>FitColumns();
            root.Row(table,true);

            var batchBar=UI.Bar();
            unlockAll=UI.Button("Unlock all",UnlockAllRows);
            revertAchievements=UI.Button("Revert achievements",RevertAllAchievements);
            batchBar.Controls.AddRange(new Control[]{unlockAll,revertAchievements});
            root.Row(batchBar);

            // Steam sync callout
            var noticeBox=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,BackColor=WorkshopTheme.Surface,Padding=new Padding(10,8,10,8),Margin=new Padding(4,4,4,4)};
            noticeBox.Paint+=(s,e)=>{using(var pen=new Pen(WorkshopTheme.Edge))e.Graphics.DrawRectangle(pen,0,0,noticeBox.Width-1,noticeBox.Height-1);};
            warningLabel=UI.Label(
                "Unlocking achievements here will automatically sync and unlock them on Steam the next time you load this save while connected to Steam.\r\n"+
                "Unchecking an achievement only updates this local save (resetting progress to 0 for score-based achievements and removing linked Lobby trophies). It will not remove achievements already unlocked on Steam.");
            warningLabel.ForeColor=UI.Pine;
            warningLabel.BackColor=WorkshopTheme.Surface;
            warningLabel.Margin=Padding.Empty;
            noticeBox.Row(warningLabel);
            root.Row(noticeBox);

            // Bottom action bar
            var footer=UI.Bar();
            stageButton=UI.Button("Apply to draft",Accept,true);
            var cancel=UI.Button("Cancel",Close);
            var note=UI.Label("Changes stay in your draft until you save them in Review & save.");
            note.ForeColor=WorkshopTheme.Secondary;
            footer.Controls.AddRange(new Control[]{stageButton,cancel,note});
            CancelButton=cancel;
            root.Row(footer);

            // Wire events
            goldInput.TextChanged+=(s,e)=>{if(!updatingGold)RefreshGoldStatus();};
            goldInput.Leave+=(s,e)=>{
                if(TryParseGold(goldInput.Text,out int val)){
                    updatingGold=true;
                    goldInput.Text=val.ToString("N0",CultureInfo.InvariantCulture);
                    updatingGold=false;
                }
            };
            experimental.CheckedChanged+=OnExperimentalChanged;
            searchBox.TextChanged+=(s,e)=>{pinnedInView.Clear();RefreshTable();};
            categoryFilter.SelectedIndexChanged+=(s,e)=>{pinnedInView.Clear();RefreshTable();};
            statusFilter.SelectedIndexChanged+=(s,e)=>{pinnedInView.Clear();RefreshTable();};
            FormClosing+=(s,e)=>{
                if(DialogResult!=DialogResult.OK && HasDialogEdits && e.CloseReason==CloseReason.UserClosing){
                    if(!ConfirmPrompt(this,"Discard your unsaved edits in Gold & achievements?","Discard changes"))e.Cancel=true;
                }
            };
            root.SizeChanged+=(s,e)=>{
                int maxW=Math.Max(320,root.ClientSize.Width-48);
                warningLabel.MaximumSize=new Size(maxW,0);
                goldErrorLabel.MaximumSize=new Size(maxW,0);
            };
            Load+=(s,e)=>{
                if(!table.IsHandleCreated)table.CreateControl();
                RefreshTable();
            };
            Shown+=(s,e)=>{
                int maxW=Math.Max(320,root.ClientSize.Width-48);
                warningLabel.MaximumSize=new Size(maxW,0);
                goldErrorLabel.MaximumSize=new Size(maxW,0);
                FitColumns();
            };

            // Initialize values
            updatingExp=true;experimental.Checked=db.AllowExperimental;updatingExp=false;
            updatingGold=true;goldInput.Text=doc.Gold.ToString("N0",CultureInfo.InvariantCulture);updatingGold=false;
            RefreshGoldStatus();
            RefreshAchievementSummary();
        }

        bool HasDialogEdits
        {
            get{
                if(!TryParseGold(goldInput.Text,out int parsed) || parsed!=dialogOpeningGold)return true;
                return db.Achievements.Any(a=>draftUnlocked[a.Id]!=dialogOpeningUnlocked[a.Id]);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==(Keys.Control|Keys.F)){searchBox.Focus();searchBox.SelectAll();return true;}
            if(keys==Keys.Escape && searchBox.Focused && searchBox.TextLength>0){searchBox.Clear();return true;}
            return base.ProcessCmdKey(ref msg,keys);
        }

        sealed class CategoryOption
        {
            internal readonly string Code, Label;
            internal CategoryOption(string code,string label){Code=code;Label=label;}
            public override string ToString()=>Label;
        }

        static bool TryParseGold(string text,out int value)
        {
            value=0;
            if(string.IsNullOrWhiteSpace(text))return false;
            string cleaned=text.Trim().Replace(",","").Replace("_","").Replace(" ","");
            return int.TryParse(cleaned,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value);
        }

        bool IsGoldValid(out int parsed,out string error)
        {
            error=null;
            if(!TryParseGold(goldInput.Text,out parsed)){
                error="Enter a whole number for Gold.";
                return false;
            }
            if(parsed==doc.OpeningGold)return true;
            if(parsed<SaveDocument.GoldMin){
                error="Gold cannot be negative.";
                return false;
            }
            int max=SaveDocument.GoldMax(db);
            if(parsed>max){
                error="Gold exceeds the "+(db.AllowExperimental?"experimental":"standard")+" limit of "+
                    max.ToString("N0",CultureInfo.InvariantCulture)+"."+
                    (!db.AllowExperimental && parsed<=SaveDocument.GoldExperimentalMax
                        ?" Check Allow experimental values to allow up to "+SaveDocument.GoldExperimentalMax.ToString("N0",CultureInfo.InvariantCulture)+"."
                        :"");
                return false;
            }
            return true;
        }

        void RefreshGoldStatus()
        {
            int max=SaveDocument.GoldMax(db);
            goldRangeLabel.Text="Allowed range: 0 \u2013 "+max.ToString("N0",CultureInfo.InvariantCulture)+(db.AllowExperimental?" (Experimental)":"");
            bool valid=IsGoldValid(out int parsed,out string error);
            goldErrorLabel.Text=error??"";
            goldErrorLabel.Visible=!valid;
            stageButton.Enabled=valid;
            string savedText="Saved: "+doc.OpeningGold.ToString("N0",CultureInfo.InvariantCulture);
            if(valid && parsed!=doc.OpeningGold){
                long delta=(long)parsed-doc.OpeningGold;
                savedGoldLabel.Text=savedText+"  \u00B7  Change: "+(delta>=0?"+":"")+delta.ToString("N0",CultureInfo.InvariantCulture);
                savedGoldLabel.ForeColor=delta>=0?WorkshopTheme.Success:WorkshopTheme.Error;
                revertGold.Enabled=true;
            }else{
                savedGoldLabel.Text=savedText;
                savedGoldLabel.ForeColor=WorkshopTheme.Secondary;
                revertGold.Enabled=!valid;
            }
        }

        void RevertGoldInput()
        {
            updatingGold=true;
            goldInput.Text=doc.OpeningGold.ToString("N0",CultureInfo.InvariantCulture);
            updatingGold=false;
            RefreshGoldStatus();
        }

        void OnExperimentalChanged(object sender,EventArgs e)
        {
            if(updatingExp)return;
            if(experimental.Checked){
                if(!confirmExperimental(this)){
                    updatingExp=true;experimental.Checked=false;updatingExp=false;return;
                }
                db.AllowExperimental=true;
            }else{
                db.AllowExperimental=false;
            }
            experimentalChanged?.Invoke();
            RefreshGoldStatus();
        }

        int DraftScore(AchievementDef def)
        {
            if(!def.IsScoreBased)return 0;
            bool opening=doc.OpeningAchievementUnlocked(def);
            bool desired=draftUnlocked[def.Id];
            int openingScore=doc.OpeningAchievementScore(def);
            if(desired==opening)return openingScore;
            return desired?Math.Max(openingScore,def.ScoreMaxValue):0;
        }

        string ProgressText(AchievementDef def)
        {
            bool opening=doc.OpeningAchievementUnlocked(def);
            bool desired=draftUnlocked[def.Id];
            if(!def.IsScoreBased){
                if(desired!=opening)return opening?"Unlocked \u2192 Locked":"Locked \u2192 Unlocked";
                return desired?"Unlocked":"Locked";
            }
            int openScore=doc.OpeningAchievementScore(def);
            int curScore=DraftScore(def);
            string maxText=def.ScoreMaxValue.ToString("N0",CultureInfo.InvariantCulture);
            if(desired!=opening)
                return openScore.ToString("N0",CultureInfo.InvariantCulture)+" \u2192 "+curScore.ToString("N0",CultureInfo.InvariantCulture)+" / "+maxText;
            return curScore.ToString("N0",CultureInfo.InvariantCulture)+" / "+maxText;
        }

        Color RowColor(AchievementDef def)
        {
            bool opening=doc.OpeningAchievementUnlocked(def);
            bool desired=draftUnlocked[def.Id];
            if(desired!=opening)return desired?WorkshopTheme.Success:WorkshopTheme.Error;
            return desired?UI.Ink:WorkshopTheme.Secondary;
        }

        bool MatchesFilters(AchievementDef def)
        {
            if(pinnedInView.Contains(def.Id))return true;
            if(categoryFilter.SelectedItem is CategoryOption cat && cat.Code!=null && def.Category!=cat.Code)return false;
            string status=statusFilter.SelectedItem as string??"All";
            bool unlocked=draftUnlocked[def.Id];
            bool changed=unlocked!=doc.OpeningAchievementUnlocked(def);
            if(status=="Unlocked" && !unlocked)return false;
            if(status=="Locked" && unlocked)return false;
            if(status=="Changed" && !changed)return false;
            string q=searchBox.Text.Trim();
            if(q.Length>0){
                string haystack=def.Name+" "+def.Condition+" "+def.CategoryLabel+" "+def.Category+" "+(def.TrophyName??"")+" "+def.Id;
                if(haystack.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)return false;
            }
            return true;
        }

        void RefreshTable()
        {
            if(!table.IsHandleCreated){RefreshAchievementSummary();return;}
            string selectedId=table.SelectedItems.Count==1?(table.SelectedItems[0].Tag as AchievementDef)?.Id:null;
            int topIndex=table.TopItem?.Index??-1;
            populating=true;
            table.BeginUpdate();
            try{
                table.Items.Clear();
                foreach(var def in db.Achievements){
                    if(!MatchesFilters(def))continue;
                    var item=new ListViewItem(new[]{
                        def.Name,
                        def.CategoryLabel,
                        def.Condition,
                        ProgressText(def),
                        def.TrophyName??""
                    }){
                        Tag=def,
                        Checked=draftUnlocked[def.Id],
                        ForeColor=RowColor(def),
                        ToolTipText=def.Name+" ("+def.CategoryLabel+") \u2014 "+def.Condition+(def.HasTrophy?" \u00B7 Lobby unlock: "+def.TrophyName:"")
                    };
                    table.Items.Add(item);
                    if(selectedId!=null && def.Id==selectedId)item.Selected=true;
                }
                if(topIndex>=0 && table.Items.Count>0)table.TopItem=table.Items[Math.Min(topIndex,table.Items.Count-1)];
            }finally{
                table.EndUpdate();
                populating=false;
            }
            RefreshAchievementSummary();
        }

        void RefreshAchievementSummary()
        {
            int total=db.Achievements.Count;
            int unlocked=db.Achievements.Count(a=>draftUnlocked[a.Id]);
            int pending=db.Achievements.Count(a=>draftUnlocked[a.Id]!=doc.OpeningAchievementUnlocked(a));
            achSummary.Text=unlocked+" / "+total+" unlocked"+(pending>0?"  \u00B7  "+pending+(pending==1?" pending change":" pending changes"):"");
            achSummary.ForeColor=pending>0?UI.Pine:WorkshopTheme.Secondary;
            visibleCount.Text="Showing "+table.Items.Count+" of "+total;
            unlockAll.Enabled=unlocked<total;
            revertAchievements.Enabled=pending>0;
        }

        void OnItemChecked(object sender,ItemCheckedEventArgs e)
        {
            if(populating || !(e.Item.Tag is AchievementDef def))return;
            if(draftUnlocked[def.Id]==e.Item.Checked)return;
            draftUnlocked[def.Id]=e.Item.Checked;
            pinnedInView.Add(def.Id);
            populating=true;
            try{
                e.Item.SubItems[3].Text=ProgressText(def);
                e.Item.ForeColor=RowColor(def);
            }finally{populating=false;}
            RefreshAchievementSummary();
        }

        void UnlockAllRows()
        {
            int remaining=db.Achievements.Count(a=>!draftUnlocked[a.Id]);
            if(remaining<=0)return;
            if(!ConfirmPrompt(this,"Unlock all "+remaining+(remaining==1?" remaining achievement":" remaining achievements")+" across all categories? Unlocked achievements will sync permanently to Steam the next time you load this save in-game.","Unlock all achievements"))return;
            foreach(var def in db.Achievements)draftUnlocked[def.Id]=true;
            pinnedInView.Clear();
            RefreshTable();
        }

        void RevertAllAchievements()
        {
            foreach(var def in db.Achievements)draftUnlocked[def.Id]=doc.OpeningAchievementUnlocked(def);
            pinnedInView.Clear();
            RefreshTable();
        }

        void FitColumns()
        {
            int available=table.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4;
            if(available<=0 || table.Columns.Count<5)return;
            float scale=Math.Max(1f,DeviceDpi/96f);
            int pad=(int)Math.Round(16*scale);
            int Measure(string header,string sample)=>Math.Max(
                TextRenderer.MeasureText(header,table.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width,
                TextRenderer.MeasureText(sample,table.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width)+pad;
            int wCat=Measure("Category","General");
            int wProg=Measure("Progress","6,000 \u2192 0 / 6,000");
            int wTrophy=Math.Max(Measure("Lobby unlock","Skeleton Trophy"),Measure("Lobby unlock","Obsidian Shielder Trophy")-(int)Math.Round(25*scale));
            int wAch=Math.Max(Measure("Achievement","A Stake For A Vampire")+(int)Math.Round(36*scale),(int)Math.Round(217*scale));
            int minCond=(int)Math.Round(235*scale);
            int fixedSum=wAch+wCat+wProg+wTrophy;
            if(available<fixedSum+minCond){
                int deficit=fixedSum+minCond-available;
                int trimTrophy=Math.Min(deficit/2,Math.Max(0,wTrophy-(int)Math.Round(110*scale)));
                wTrophy-=trimTrophy;deficit-=trimTrophy;
                int trimProg=Math.Min(deficit/2,Math.Max(0,wProg-(int)Math.Round(115*scale)));
                wProg-=trimProg;deficit-=trimProg;
                int trimAch=Math.Min(deficit,Math.Max(0,wAch-(int)Math.Round(165*scale)));
                wAch-=trimAch;
                fixedSum=wAch+wCat+wProg+wTrophy;
            }
            int wCond=Math.Max((int)Math.Round(170*scale),available-fixedSum);
            table.SetColumnWidths(wAch,wCat,wCond,wProg,wTrophy);
        }

        void Accept()
        {
            Data.Require(IsGoldValid(out int parsedGold,out string error),error??"Invalid Gold value.");
            doc.SetGold(db,parsedGold);
            foreach(var def in db.Achievements)doc.SetAchievement(def,draftUnlocked[def.Id]);
            DialogResult=DialogResult.OK;
        }
    }
}
