using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class ItemDialog:Form
    {
        readonly Catalog db;
        readonly JObject original;
        bool create;
        readonly Func<IWin32Window,bool> confirmExperimental;
        readonly Action experimentalChanged;
        internal Func<IWin32Window,string,string,bool> ConfirmPrompt=UI.Confirm;
        internal bool ConvertedToNewCopy{get;private set;}
        internal JObject Result;
        JObject openingDraft;
        readonly ComboBox bases=UI.Choose(440),rarity=UI.Choose(115),tier=UI.Choose(70);
        readonly ListBox stats=new WorkshopListBox{IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,FormattingEnabled=true};
        readonly ComboBox inputMode=UI.Choose(187);
        enum EntryMode { Bonus, DodgeTarget, StoredLevel }
        EntryMode currentMode;
        readonly System.Collections.Generic.Dictionary<EditorView,Button> viewButtons=new System.Collections.Generic.Dictionary<EditorView,Button>();
        readonly TextBox baseQuery=new TextBox{Width=160},statQuery=new TextBox{Width=132},level=new TextBox{Width=119};
        readonly System.Collections.Generic.HashSet<string> draftCodes=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        readonly CheckBox advanced=new WorkshopCheckBox{Text="Advanced modifier settings",AutoSize=true,Margin=new Padding(5,3,4,2)};
        readonly CheckBox alternate=new WorkshopCheckBox{Text="Round up to reach target",AutoSize=true,Margin=new Padding(4,3,2,2)};
        readonly CheckBox enhanced=new WorkshopCheckBox{Text="Enhanced",AutoSize=true,Margin=new Padding(4,3,2,2)};
        readonly CheckBox experimental=new WorkshopCheckBox{Text="Allow experimental values",AutoSize=true,Margin=new Padding(4,3,2,2)};
        readonly CheckBox hideAdded=new WorkshopCheckBox{Text="Hide already added",AutoSize=true,Margin=new Padding(4,3,4,2)};
        readonly CheckBox hideNoEffect=new WorkshopCheckBox{Text="Hide no-effect & duplicates",Checked=true,AutoSize=true,Margin=new Padding(8,3,4,2)};
        readonly TableLayoutPanel advancedBar=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,ColumnCount=1,Margin=new Padding(4,2,4,4),Padding=new Padding(0,0,2,2)};
        readonly FlowLayoutPanel modeRow,alternateRow,enhancedRow,experimentalRow;
        readonly Label valueLabel=UI.Label("Desired bonus"), unitLabel=UI.Label("");
        readonly Label lockNotice=UI.Label("Already on this item \u2014 click 'Edit this modifier' below to modify it.");
        readonly Label head, stageNote, fixedBanner;
        readonly TableLayoutPanel fixedBannerBox;
        int? inputAnchor;
        bool editingExisting;
        Stat catalogSelection;
        string draftSelection;
        string actionFeedback;
        bool actionFeedbackSuccess;
        Stat DraftStat=>Index<0?null:db.Stats.TryGetValue((string)rows.Items[Index].Tag,out var stat)?stat:null;
        Stat SelectedStat=>editingExisting?DraftStat:stats.SelectedItem as Stat;
        readonly Label operationHeading=UI.Heading("Add modifier");
        int CurrentTier=>(int)Result["TierIndex"];
        readonly ComboBox category=UI.Choose(165);
        readonly ComboBox slotFilter=UI.Choose(115);
        readonly Label info=UI.Label("");
        readonly ItemView hint=new ItemView("Selected modifier preview"),itemPreview=new ItemView("Complete item preview");
        readonly Label matches=UI.Label(""), budget=UI.Label(""), draftState=UI.Label("");
        readonly AdaptiveEditor editor;
        readonly ToolTip tips=new ToolTip();
        readonly WorkshopTable rows=UI.Table(("Modifier",220),("Levels",58),("Contribution",230),("Flag",49));
        readonly FlowLayoutPanel editBar=UI.Bar(),searchBar=UI.Bar(),filterFlagsBar=UI.Bar();
        readonly string presetFolder,saveFolder;
        Button convert,add,remove,restoreLevel,details,acceptButton,resetButton,createCopyButton,compareButton,cancelButton,clearBaseButton;
        Stat activeStat;
        const string RoundUpHelp="Modifiers scale in whole stored levels. When unchecked, your input picks the nearest valid level. When checked, it always rounds up to the smallest level that meets or exceeds your target (for example, typing 100% picks 100.27% instead of 99.73%).";
        const string EnhancementHelp="Allows the game tooltip to highlight eligible base modifiers on ordinary items. Armor, weapon damage and special effects use separate display rules. Unique tooltips use their own budget rule. Changing this flag leaves the modifier's stats, levels, value points and sale price unchanged.";
        const string ExperimentalHelp="Enables higher tested numerical ceilings for eligible modifiers during this session only. Starts off when you reopen Death Workshop. Large values can affect gameplay balance or stability; automatic backups and save verification still apply.";
        bool filling,pendingStat;
        JArray Affixes=>(JArray)Result["Affixes"];
        int Index=>rows.SelectedIndices.Count==1?rows.SelectedIndices[0]:-1;
        bool IsFixed=>Result!=null && (bool)Result["IsUnique"];
        bool IsDraftDirty=>Result!=null && openingDraft!=null && !IsFixed && (pendingStat || !JToken.DeepEquals(Result,openingDraft));
        BaseItem Base=>db.Bases[(string)Result["SubtypeCode"]];
        internal static bool IsDebuff(Stat stat)=>stat!=null && (
            (stat.Simple && stat.Step<0 && stat.Code!="enemhp%-") ||
            stat.Code=="enemhp%" || stat.Code=="thr%_e-" || stat.Code=="drng%-" || stat.Code=="v%-" ||
            stat.Code=="hod-" || stat.Code=="hok-" || stat.Code=="ls-" || stat.Code=="TrojanHorse");
        static string StatLabel(Stat stat)=>stat.Code=="e"?"Evasion":stat.Code=="msrarm-"?"Blessing Upgrades to Master":stat.Name;
        static string FamilyLabel(string family)
        {
            switch(family){
                case "Action frequency": return "Attack & Cast Speed";
                case "Entity or hit count": return "Projectiles & Hit Count";
                case "Raw evasion":
                case "Evasion scaling": return "Evasion";
                case "Fixed parameters":
                case "Compound or fixed": return "Fixed Effects";
                case "Special damage": return "Special Damage";
                case "Summon stats":
                case "Summon cap": return "Summons";
                case "World weight": return "Map & Location Rarity";
                case "Movement": return "Movement & Dash";
                case "Damage reduction": return "Damage Reduction";
                case "On-event chance": return "Trigger Chance";
                case "Fire trails": return "Elemental & Trails";
                case "Boon slots": return "Skill Slots";
                case "Dash charges": return "Dash Charges";
                case "Rarity roll": return "Blessing Rarity";
                case "Conditional damage": return "Conditional Damage";
                case "God limit":
                case "God draw weight": return "God Offers & Limits";
                case "Geometry": return "Area, Range & Pull";
                case "Monster curse": return "Enemy Modifiers";
                case "Healing":
                case "Triggered healing": return "Healing & Regen";
                case "Critical modifier": return "Critical Hits";
                case "Status resistance":
                case "Status application": return "Status Effects & Resistance";
                case "Stat transfer": return "Stat Conversions";
                case "Resource reward": return "Gold & Drops";
                case "Health": return "Health & Life";
                case "Offer charges": return "Rerolls, Banishes & Alterations";
                case "Unique drop input":
                case "Loot rarity modifier": return "Loot & Item Drops";
                case "Selection weight": return "Offer & Selection Weights";
                case "Reduction": return "Stat Reductions";
                case "Scripted ability": return "Scripted Effects";
                case "Unresolved consumer": return "Other Modifiers";
                default: return family;
            }
        }
        static FlowLayoutPanel OptionRow(Padding margin,params Control[] controls)
        {
            var row=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,FlowDirection=FlowDirection.LeftToRight,Margin=margin,Padding=Padding.Empty};
            row.Controls.AddRange(controls);
            return row;
        }
        internal ItemDialog(Catalog catalog,JObject item,bool isNew,string presets,string saves=null,Func<IWin32Window,bool> confirmExperimental=null,Action experimentalChanged=null)
        {
            db=catalog;create=isNew;presetFolder=presets;saveFolder=saves??Installation.DefaultSaves;original=item==null?null:Data.Copy(item);
            this.confirmExperimental=confirmExperimental??Workshop.ConfirmExperimental;
            this.experimentalChanged=experimentalChanged;
            UI.Style(this,isNew?"Create an item":"Edit item",1250,760);
            inputMode.FormattingEnabled=true;
            inputMode.Format+=(s,e)=>{if(e.ListItem is EntryMode m)e.Value=m==EntryMode.StoredLevel?"Stored level":m==EntryMode.DodgeTarget?"Target dodge chance":"Gameplay bonus";};
            MinimumSize=UI.ClampMinimum(800,540);
            var panel=UI.Stack();panel.AutoScroll=false;Controls.Add(panel);
            head=UI.Label(isNew?"Create an item":"Edit item");head.Font=UI.Title;panel.Row(head);
            if(isNew && item==null){
                clearBaseButton=UI.Button("Clear base search",()=>{baseQuery.Clear();baseQuery.Focus();});
                clearBaseButton.Enabled=false;
                var baseFilterRow=UI.Bar();
                baseFilterRow.Controls.AddRange(new Control[]{UI.Label("Equipment slot"),slotFilter,UI.Label("Search item bases"),baseQuery,clearBaseButton});
                panel.Row(baseFilterRow);
                var basePickRow=UI.Bar();
                basePickRow.Controls.AddRange(new Control[]{UI.Label("Item base"),bases});
                panel.Row(basePickRow);
            }
            var values=UI.Bar();
            values.Controls.AddRange(new Control[]{UI.Label("Rarity"),rarity,UI.Label("Tier"),tier,
                UI.Button("Technical item data…",()=>UI.View(this,"Item data",Result.ToString(Formatting.Indented)))});
            panel.Row(values);panel.Row(info);
            fixedBannerBox=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,BackColor=WorkshopTheme.Surface,Padding=new Padding(10,7,10,7),Margin=new Padding(4,2,4,4),Visible=false};
            fixedBannerBox.Paint+=(s,e)=>{using(var pen=new Pen(WorkshopTheme.Edge))e.Graphics.DrawRectangle(pen,0,0,fixedBannerBox.Width-1,fixedBannerBox.Height-1);};
            fixedBanner=UI.Label("");
            fixedBanner.ForeColor=UI.Pine;
            fixedBanner.BackColor=WorkshopTheme.Surface;
            fixedBanner.Margin=Padding.Empty;
            fixedBannerBox.Row(fixedBanner);
            panel.Row(fixedBannerBox);

            var left=UI.Stack();left.Padding=new Padding(4);left.AutoScroll=false;
            left.Row(UI.Heading("Current modifiers"));left.Row(rows,true);
            remove=UI.Button("Remove modifier",Remove,destructive:true);

            var browse=UI.Stack();browse.Padding=new Padding(4);browse.AutoScroll=false;
            browse.Row(UI.Search("Search &modifiers",statQuery));
            matches.ForeColor=WorkshopTheme.Secondary;
            searchBar.Controls.AddRange(new Control[]{UI.Label("Category"),category,matches});browse.Row(searchBar);
            filterFlagsBar.Controls.AddRange(new Control[]{hideAdded,hideNoEffect});browse.Row(filterFlagsBar);
            stats.Dock=DockStyle.Fill;stats.Margin=new Padding(4);UpdateCatalogItemHeight();browse.Row(stats,true);

            var detail=UI.Stack();detail.Padding=new Padding(4);detail.AutoScroll=false;
            var detailHead=UI.Bar();
            details=UI.Button("Definition details\u2026",StatDetails);
            detailHead.Controls.AddRange(new Control[]{operationHeading,details});detail.Row(detailHead);
            lockNotice.ForeColor=UI.Pine;lockNotice.Margin=new Padding(5,0,4,4);lockNotice.Visible=false;detail.Row(lockNotice);
            editBar.Controls.AddRange(new Control[]{valueLabel,level,unitLabel});detail.Row(editBar);
            budget.ForeColor=WorkshopTheme.Secondary;budget.Margin=new Padding(5,0,4,4);detail.Row(budget);
            detail.Row(advanced);
            var editByLabel=UI.Label("Edit by");editByLabel.Margin=new Padding(2,6,6,2);
            inputMode.Margin=new Padding(0,2,4,2);
            modeRow=OptionRow(new Padding(0,0,0,2),editByLabel,inputMode);
            modeRow.Padding=new Padding(0,0,2,2);
            alternateRow=OptionRow(new Padding(0,1,0,1),alternate,UI.HelpBadge("Round up to reach target",RoundUpHelp));
            enhancedRow=OptionRow(new Padding(0,1,0,1),enhanced,UI.HelpBadge("Enhanced modifier flag",EnhancementHelp));
            experimentalRow=OptionRow(new Padding(0,1,0,0),experimental,UI.HelpBadge("Allow experimental values",ExperimentalHelp));
            advancedBar.Row(modeRow);
            advancedBar.Row(alternateRow);
            advancedBar.Row(enhancedRow);
            advancedBar.Row(experimentalRow);
            detail.Row(advancedBar);
            hint.AccessibleName="Selected modifier preview";hint.WordWrap=true;hint.Margin=new Padding(4,3,4,2);
            detail.Row(hint,true);
            var actions=UI.Bar();
            add=UI.Button("Add modifier",PrimaryModifierAction,true);restoreLevel=UI.Button("Reset modifier",ResetStat);
            actions.Controls.AddRange(new Control[]{add,remove,restoreLevel});detail.Row(actions);
            draftState.Margin=new Padding(5,2,4,2);detail.Row(draftState);

            var preview=UI.Stack();preview.Padding=new Padding(4);preview.AutoScroll=false;
            preview.Row(UI.Heading("Item preview"));preview.Row(itemPreview,true);
            editor=new AdaptiveEditor(browse,left,detail,preview);
            var views=UI.Bar();
            foreach(var view in new[]{EditorView.Browse,EditorView.Draft,EditorView.Modifier,EditorView.Preview}){
                var tab=view;
                string label=tab==EditorView.Browse?"Add modifiers":tab==EditorView.Draft?"Current modifiers (0)":
                    tab==EditorView.Modifier?"Selected modifier":"Item preview";
                var button=UI.Button(label,()=>ShowView(tab));
                button.AccessibleName="Show "+button.Text.ToLowerInvariant();
                views.Controls.Add(button);viewButtons.Add(tab,button);
            }
            panel.Row(views);panel.Row(editor,true);
            editor.SizeChanged+=(s,e)=>UpdateNavigation();
            panel.SizeChanged+=(s,e)=>{
                int maxW=Math.Max(320,panel.ClientSize.Width-48);
                fixedBanner.MaximumSize=new Size(maxW,0);
            };
            detail.SizeChanged+=(s,e)=>{
                int maxW=Math.Max(170,detail.ClientSize.Width-18);
                lockNotice.MaximumSize=new Size(maxW,0);
                budget.MaximumSize=new Size(maxW,0);
                draftState.MaximumSize=new Size(maxW,0);
            };

            tips.SetToolTip(level,"Enter the gameplay bonus. Advanced settings can switch to the stored level.");
            tips.SetToolTip(enhanced,PlayerText.WrapTooltip(EnhancementHelp,64));
            tips.SetToolTip(alternate,PlayerText.WrapTooltip(RoundUpHelp,64));
            tips.SetToolTip(experimental,PlayerText.WrapTooltip(ExperimentalHelp,64));
            tips.SetToolTip(advanced,"Show input modes, rounding, Enhanced flag, experimental limits and technical details.");
            tips.SetToolTip(restoreLevel,"Restore this modifier's opening level and Enhanced flag. A new modifier resets to level 1.");
            tips.SetToolTip(remove,"Remove the selected modifier from this draft.");
            FormClosed+=(s,e)=>tips.Dispose();
            FormClosing+=(s,e)=>{
                if(DialogResult!=DialogResult.OK && IsDraftDirty && e.CloseReason==CloseReason.UserClosing){
                    if(!ConfirmPrompt(this,"Discard your unsaved changes to this item?","Discard changes"))e.Cancel=true;
                }
            };

            stageNote=UI.Label(isNew?"Choose a destination, then review and save the item from the main window.":
                "Your changes stay in your draft until you save them in Review & save.");
            stageNote.ForeColor=WorkshopTheme.Secondary;panel.Row(stageNote);
            var footer=UI.Bar();
            acceptButton=UI.Button(isNew?"Choose destination\u2026":"Save item changes",Accept,true);
            footer.Controls.Add(acceptButton);
            createCopyButton=UI.Button("Create editable copy\u2026",CreateEditableCopy,true);
            createCopyButton.Visible=false;
            footer.Controls.Add(createCopyButton);
            if(item!=null){compareButton=UI.Button("Compare with original\u2026",CompareWithOriginal);footer.Controls.Add(compareButton);}
            resetButton=UI.Button("Reset draft",()=>{
                if(!IsDraftDirty)return;
                if(!ConfirmPrompt(this,"Reset all unsaved changes to this item draft?","Reset draft"))return;
                var old=ConvertedToNewCopy?openingDraft:(original??db.Create(Base));
                LoadItem(old);
            });
            footer.Controls.Add(resetButton);
            if(isNew){convert=UI.Button("Use editable base",()=>{var draft=db.EditableCopy(Result);baseQuery.Clear();LoadItem(draft);});footer.Controls.Add(convert);}
            footer.Controls.Add(UI.Button("Save preset…",SavePreset));
            cancelButton=UI.Button("Cancel",Close);footer.Controls.Add(cancelButton);CancelButton=cancelButton;panel.Row(footer);
            Shown+=(s,e)=>{
                fixedBanner.MaximumSize=new Size(Math.Max(320,panel.ClientSize.Width-48),0);
                UpdateCatalogItemHeight();RestoreLayout();ShowView(original!=null && create?EditorView.Preview:create?EditorView.Browse:EditorView.Draft);
            };
            rows.ClientSizeChanged+=(s,e)=>FitColumns();
            statQuery.KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Down && stats.Items.Count>0){stats.Focus();e.SuppressKeyPress=true;}
            };
            stats.DoubleClick+=(s,e)=>{if(stats.SelectedIndex>=0)ShowView(EditorView.Modifier);};
            stats.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter && stats.SelectedIndex>=0){ShowView(EditorView.Modifier);e.SuppressKeyPress=true;}};
            stats.Format+=(s,e)=>{
                if(e.ListItem is Stat stat)e.Value=StatLabel(stat);
            };
            stats.DrawItem+=(s,e)=>{
                var stat=e.Index>=0 && e.Index<stats.Items.Count?stats.Items[e.Index] as Stat:null;
                WorkshopTheme.DrawCatalogStat(stats,e,stat==null?"":StatLabel(stat),stat!=null && draftCodes.Contains(stat.Code),IsDebuff(stat),stat!=null && stat.Display.NoAttachedAbility,stat!=null && stat.Display.IsDuplicateEntry);
            };
            int lastHover=-1;
            stats.MouseMove+=(s,e)=>{
                int index=stats.IndexFromPoint(e.Location);if(index==lastHover)return;lastHover=index;
                var stat=index>=0 && index<stats.Items.Count?stats.Items[index] as Stat:null;
                if(stat==null){tips.SetToolTip(stats,null);return;}
                string label=StatLabel(stat);
                bool added=draftCodes.Contains(stat.Code);
                bool debuff=IsDebuff(stat);
                bool noEffect=stat.Display.NoAttachedAbility;
                bool duplicate=stat.Display.IsDuplicateEntry;
                int avail=stats.ClientSize.Width-12-WorkshopTheme.MeasureCatalogBadgesWidth(added,debuff,noEffect,duplicate);
                tips.SetToolTip(stats,TextRenderer.MeasureText(label,stats.Font).Width>=avail?label:null);
            };
            UI.Items(slotFilter,new[]{"All slots"}.Concat(Catalog.Types).ToArray());
            UI.Items(category,new[]{"All modifiers","Base modifiers","Special effects","Offers & charges","Combat","Survival"}
                .Concat(db.Stats.Values.Select(x=>FamilyLabel(x.Policy.Family)).Distinct().OrderBy(x=>x)).ToArray());
            slotFilter.AccessibleName="Equipment slot filter";baseQuery.AccessibleName="Search base items";bases.AccessibleName="Base item";
            rarity.AccessibleName="Item rarity";tier.AccessibleName="Item tier";inputMode.AccessibleName="Modifier input mode";
            category.AccessibleName="Modifier category";statQuery.AccessibleName="Search modifiers";stats.AccessibleName="Modifier to edit";level.AccessibleName="Modifier value";
            slotFilter.SelectedIndexChanged+=(s,e)=>FilterBases();category.SelectedIndexChanged+=(s,e)=>FilterStats();
            hideAdded.CheckedChanged+=(s,e)=>FilterStats();
            hideNoEffect.CheckedChanged+=(s,e)=>FilterStats();
            UI.Items(rarity,Catalog.Rarities);UI.Items(tier,new object[]{"1","2","3","4","5"});
            baseQuery.TextChanged+=(s,e)=>{if(clearBaseButton!=null)clearBaseButton.Enabled=baseQuery.TextLength>0;FilterBases();};bases.SelectedIndexChanged+=(s,e)=>{
                if(filling || !(bases.SelectedItem is BaseItem selected) || ReferenceEquals(Base,selected))return;
                if((pendingStat || !JToken.DeepEquals(Result,openingDraft)) &&
                    !ConfirmPrompt(this,"Changing the base starts a new item draft. Discard your current draft?","Change item base")){
                    FilterBases();return;
                }
                LoadItem(db.Create(selected));
            };
            statQuery.TextChanged+=(s,e)=>FilterStats();
            stats.SelectedIndexChanged+=(s,e)=>{
                if(filling || editingExisting || !(stats.SelectedItem is Stat selected))return;
                ClearFeedback();
                if(!SelectStat(selected))FilterStats();
                else{catalogSelection=selected;Hint();}
            };
            level.TextChanged+=(s,e)=>{if(!filling && SelectedStat!=null){ClearFeedback();inputAnchor=null;pendingStat=true;Hint();}};
            advanced.CheckedChanged+=(s,e)=>{if(!filling){FitColumns();Hint();}};
            inputMode.SelectedIndexChanged+=(s,e)=>{if(!filling && inputMode.SelectedItem is EntryMode mode){ClearFeedback();ChangeMode(mode);}};
            alternate.CheckedChanged+=(s,e)=>{if(!filling){ClearFeedback();if(!inputAnchor.HasValue)Hint();}};
            enhanced.CheckedChanged+=(s,e)=>{if(!filling){ClearFeedback();pendingStat=true;Hint();}};
            experimental.CheckedChanged+=(s,e)=>{
                if(filling)return;
                if(experimental.Checked){
                    if(!this.confirmExperimental(this)){
                        filling=true;experimental.Checked=false;filling=false;return;
                    }
                    db.AllowExperimental=true;
                    this.experimentalChanged?.Invoke();
                    ClearFeedback();
                    Hint();
                }else{
                    db.AllowExperimental=false;
                    this.experimentalChanged?.Invoke();
                    bool draftHasExp=Result!=null && !IsFixed && Affixes.Any(a=>
                        db.Stats.TryGetValue((string)a["Code"],out var st) && !st.AuthoredOnly && (int)a["Levels"]>st.Limit(CurrentTier));
                    if(draftHasExp)SetFeedback("Experimental values turned off. Standard limits now apply when saving.",false);
                    else ClearFeedback();
                    Hint();
                }
            };
            tier.SelectedIndexChanged+=(s,e)=>{
                if(filling || Result==null)return;
                ClearFeedback();
                Result["TierIndex"]=tier.SelectedIndex;
                if(activeStat!=null){
                    if(pendingStat && currentMode!=EntryMode.StoredLevel)inputAnchor=null;
                    else if(inputAnchor.HasValue)SetInput(inputAnchor.Value);
                }
                RefreshRows();Hint();
            };
            rarity.SelectedIndexChanged+=(s,e)=>{if(!filling && Result!=null){ClearFeedback();Result["Rarity"]=rarity.SelectedIndex;RefreshItemPreview();Hint();}};
            rows.SelectedIndexChanged+=(s,e)=>{
                if(filling || !editingExisting || DraftStat==null)return;
                ClearFeedback();
                if(!SelectStat(DraftStat))SelectDraftRow(draftSelection);
                else{draftSelection=DraftStat.Code;Hint();}
            };
            rows.DoubleClick+=(s,e)=>{if(Index>=0)ShowView(EditorView.Modifier);};
            rows.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter && Index>=0){ShowView(EditorView.Modifier);e.SuppressKeyPress=true;}};
            var first=item??db.Create(db.Bases.Values.First(x=>!x.Unique && x.Type==6));
            filling=true;
            experimental.Checked=db.AllowExperimental;
            UI.Items(bases,db.Bases.Values.OrderBy(x=>x.ToString()).Cast<object>().ToArray(),db.Bases[(string)first["SubtypeCode"]]);
            filling=false;
            LoadItem(first);
        }

        void UpdateCatalogItemHeight()
        {
            float scale=Math.Max(1f,DeviceDpi/96f);
            stats.ItemHeight=Math.Max((int)Math.Round(22*scale),TextRenderer.MeasureText("Ag",stats.Font).Height+(int)Math.Round(6*scale));
        }
        protected override void OnDpiChanged(DpiChangedEventArgs e){base.OnDpiChanged(e);UpdateCatalogItemHeight();}
        void ClearFeedback(){actionFeedback=null;actionFeedbackSuccess=false;}
        void SetFeedback(string message,bool success){actionFeedback=message;actionFeedbackSuccess=success;}

        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==(Keys.Control|Keys.F)){ShowView(EditorView.Browse);if(!editingExisting)statQuery.SelectAll();return true;}
            if(keys==Keys.Escape && statQuery.Focused && statQuery.TextLength>0){statQuery.Clear();return true;}
            if(keys==(Keys.Control|Keys.Enter) && add.Enabled && editor.Active!=EditorView.Preview){PrimaryModifierAction();return true;}
            if(editor.PaneCount>1 && (keys==(Keys.Alt|Keys.Left)||keys==(Keys.Alt|Keys.Right))){
                editor.CatalogShare=Math.Max(.35,Math.Min(.58,editor.CatalogShare+(keys==(Keys.Alt|Keys.Left)?-.03:.03)));
                editor.PerformLayout();SaveLayout();return true;
            }
            return base.ProcessCmdKey(ref msg,keys);
        }

        internal int VisibleCatalogResults=>stats.Visible&&stats.Items.Count>0
            ? Enumerable.Range(stats.TopIndex,stats.Items.Count-stats.TopIndex).TakeWhile(i=>stats.GetItemRectangle(i).Bottom<=stats.ClientSize.Height).Count()
            : 0;
        void ShowView(EditorView view)
        {
            if(view==EditorView.Browse || view==EditorView.Draft){
                bool requested=view==EditorView.Draft;
                if(editingExisting!=requested){
                    if(pendingStat && !ConfirmPrompt(this,"Discard the pending modifier input and switch lists? Values already applied to the item are kept.","Switch modifier list"))return;
                    ClearFeedback();
                    editingExisting=requested;pendingStat=false;
                    if(editingExisting){
                        SelectDraftRow(draftSelection);
                        SelectStat(DraftStat,true);
                    }else{
                        FilterStats();
                        SelectStat(SelectedStat,true);
                    }
                }
            }
            editor.EditingExisting=editingExisting;
            editor.ShowView(view);
            UpdateNavigation();Hint();
            if(view==EditorView.Preview){RefreshItemPreview();itemPreview.Focus();}
            else if(view==EditorView.Browse)statQuery.Focus();
            else if(view==EditorView.Draft)rows.Focus();
            else if(level.Visible)level.Focus();else hint.Focus();
        }
        void UpdateNavigation()
        {
            if(viewButtons.Count!=4)return;
            viewButtons[EditorView.Modifier].Visible=editor.PaneCount==1;
            var active=editor.Active;
            foreach(var pair in viewButtons){
                bool highlighted=pair.Key==active;
                pair.Value.BackColor=highlighted?UI.Pine:WorkshopTheme.Surface;
                pair.Value.ForeColor=highlighted?(SystemInformation.HighContrast?SystemColors.HighlightText:Color.FromArgb(38,27,16)):UI.Ink;
            }
        }
        void RefreshItemPreview(){if(editor.Active==EditorView.Preview)itemPreview.ShowItem(db,Result);}
        void CompareWithOriginal()
        {
            using(var form=new Form()){
                UI.Style(form,"Original and edited item",690,515);
                var layout=UI.Stack();layout.AutoScroll=false;form.Controls.Add(layout);
                var view=new ItemView("Original and edited item values");
                view.ShowLines(ReviewDialog.ComparisonLines(db,original,Result,new ItemComparison(db,original,Result)));
                layout.Row(view,true);var close=UI.Button("Close",form.Close);layout.Row(close);form.CancelButton=close;form.ShowDialog(this);
            }
        }
        string LayoutPath=>Path.Combine(Path.GetDirectoryName(Path.GetFullPath(presetFolder)),"editor-layout.txt");
        void RestoreLayout()
        {
            try{
                if(File.Exists(LayoutPath) && double.TryParse(File.ReadAllText(LayoutPath),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double saved))
                    editor.CatalogShare=Math.Max(.35,Math.Min(.58,saved));
            }catch(IOException){}catch(UnauthorizedAccessException){}
            editor.PerformLayout();
        }
        void SaveLayout()
        {
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(LayoutPath));
                File.WriteAllText(LayoutPath,editor.CatalogShare.ToString("0.####",CultureInfo.InvariantCulture));
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void FitColumns()
        {
            int available=rows.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-3;
            if(available<140)return;
            int levelWidth=advanced.Checked?TextRenderer.MeasureText("Levels",rows.Font).Width+12:0;
            int flagWidth=advanced.Checked?TextRenderer.MeasureText("Flag",rows.Font).Width+14:0;
            int remaining=available-levelWidth-flagWidth;
            int wMod=Math.Max(60,remaining*52/100);
            rows.SetColumnWidths(wMod,levelWidth,Math.Max(48,remaining-wMod),flagWidth);
        }
        bool SelectStat(Stat next,bool force=false)
        {
            if(!force && next==activeStat)return true;
            if(next==null){activeStat=null;pendingStat=false;ClearFeedback();return true;}
            if(!force && pendingStat && !ConfirmPrompt(this,"Discard the pending modifier input and switch? Changes already added to the draft are kept.","Switch modifier"))return false;
            if(next!=activeStat)ClearFeedback();
            activeStat=next;
            var saved=Affixes.FirstOrDefault(x=>(string)x["Code"]==next.Code);
            filling=true;
            alternate.Checked=false;
            currentMode=Bonus==null?EntryMode.StoredLevel:EntryMode.Bonus;
            var modes=Bonus==null?new object[]{EntryMode.StoredLevel}:next.Code=="e"?
                new object[]{EntryMode.Bonus,EntryMode.DodgeTarget,EntryMode.StoredLevel}:new object[]{EntryMode.Bonus,EntryMode.StoredLevel};
            UI.Items(inputMode,modes,currentMode);
            SetInput((int?)saved?["Levels"]??1);
            enhanced.Checked=saved!=null && (bool)saved["Enhanced"];
            filling=false;
            pendingStat=false;
            return true;
        }
        void SelectDraftRow(string code)
        {
            bool wasFilling=filling;
            filling=true;
            foreach(ListViewItem old in rows.SelectedItems.Cast<ListViewItem>().ToArray())old.Selected=false;
            var current=rows.Items.Cast<ListViewItem>().FirstOrDefault(r=>(string)r.Tag==code);
            current=current??rows.Items.Cast<ListViewItem>().FirstOrDefault();
            if(current!=null){current.Selected=true;current.Focused=true;current.EnsureVisible();draftSelection=(string)current.Tag;}
            filling=wasFilling;
        }
        void FilterBases()

        {
            var options=db.Bases.Values.Where(x=>slotFilter.SelectedIndex<=0 || x.Type==slotFilter.SelectedIndex-1).Where(x=>(x.ToString()+" "+x.Code+" "+x.Character+" "+x.CharacterLabel).IndexOf(baseQuery.Text,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(x=>x.ToString()).Cast<object>().ToArray();
            var current=Base;
            filling=true;
            try{
                UI.Items(bases,options,current);
                if(!options.Contains(current))bases.SelectedIndex=-1;
            }finally{filling=false;}
            if(options.Length==0)info.Text="No matching bases. Try a different filter.";
            else if(bases.SelectedIndex<0)info.Text="Choose a base from the matching items.";
            else RefreshRows();
        }
        void FilterStats()
        {
            if(Result==null || filling)return;
            var terms=statQuery.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            var values=db.Stats.Values.Where(x=>MatchesCategory(x) &&
                (!hideAdded.Checked || !draftCodes.Contains(x.Code)) &&
                (!hideNoEffect.Checked || (!x.Display.NoAttachedAbility && !x.Display.IsDuplicateEntry)) &&
                terms.All(term=>x.Display.Search.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)).OrderBy(x=>x.Name).Cast<object>().ToArray();
            var preferred=editingExisting?catalogSelection:activeStat??catalogSelection;
            var choice=values.Contains(preferred)?preferred:!editingExisting && pendingStat?null:values.Cast<Stat>().FirstOrDefault();
            var top=stats.Items.Count>0?stats.Items[stats.TopIndex] as Stat:null;
            filling=true;
            UI.Items(stats,values,choice);
            int topIndex=Array.IndexOf(values,top);
            if(topIndex>=0)stats.TopIndex=topIndex;
            filling=false;
            if(!editingExisting && choice!=null){SelectStat(choice);catalogSelection=choice;}
            matches.Text=values.Length==0?"No matches. Try another search.":values.Length==1?"1 match":values.Length+" matches";
            stats.Enabled=values.Length>0;
            Hint();
        }
        bool MatchesCategory(Stat stat)
        {
            switch(category.SelectedItem as string){
                case null:case "All modifiers":return true;
                case "Base modifiers":return Base.BaseStats?.Contains(stat.Code)==true;
                case "Special effects":return PlayerText.IsFeature(stat);
                case "Offers & charges":return stat.IsRarityRoll || new[]{"reroll","banish","skip","revivals","boon_slot","god_weight"}.Contains(stat.Ability);
                case "Combat":return stat.Special || new[]{"Damage","Action frequency","Critical modifier","Entity or hit count"}.Contains(stat.Policy.Family);
                case "Survival":return new[]{"Raw evasion","Evasion scaling","Armor","Health","Healing","Damage reduction"}.Contains(stat.Policy.Family);
                default:return (string)category.SelectedItem==FamilyLabel(stat.Policy.Family);
            }
        }
        ModifierBonus Bonus=>activeStat==null?null:ModifierBonus.For(activeStat,CurrentTier);

        void SetInput(int n)
        {
            var bonus=Bonus;
            bool wasFilling=filling;filling=true;
            inputAnchor=n;
            level.Text=currentMode==EntryMode.StoredLevel || bonus==null?n.ToString(CultureInfo.InvariantCulture):
                currentMode==EntryMode.DodgeTarget?(100*NumericPolicy.Dodge(activeStat.Component(n,CurrentTier))).ToString("G17",CultureInfo.InvariantCulture):
                bonus.FormatClean(n);
            filling=wasFilling;
        }

        void ChangeMode(EntryMode mode)
        {
            if(SelectedStat==null||currentMode==mode)return;
            try{
                int n=ReadCurrent();
                currentMode=mode;SetInput(n);
                Hint();
            }catch(Exception error) when(error is InvalidDataException || error is OverflowException){
                filling=true;inputMode.SelectedItem=currentMode;filling=false;
                hint.ForeColor=WorkshopTheme.Error;hint.Text=error is OverflowException?"Enter a smaller number before switching modes.":UI.Message(error);
            }
        }

        int ReadCurrent()=>ReadInput(currentMode==EntryMode.StoredLevel,currentMode==EntryMode.DodgeTarget,currentMode==EntryMode.Bonus&&alternate.Checked);

        int Maximum(Stat stat,bool experimental)=>Math.Min(stat.Limit(CurrentTier,experimental),
            NumericPolicy.PriceBound(CurrentTier,(int)Result["Rarity"],stat.Cost[CurrentTier],stat.Gold));

        int ReadInput(bool raw,bool dodgeTarget,bool roundUp)
        {
            if(inputAnchor.HasValue)return inputAnchor.Value;
            var bonus=Bonus;
            if(raw || bonus==null)return Data.Level(level.Text);
            int max=Maximum(activeStat,db.AllowExperimental);
            if(dodgeTarget && activeStat.Code=="e"){
                Data.Require(double.TryParse(level.Text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double pct) && !double.IsNaN(pct) && !double.IsInfinity(pct),
                    "Enter a number using a decimal point, such as 12.5.");
                int n=NumericPolicy.AtLeastDodge(activeStat,pct,CurrentTier,max);
                Data.Require(n<=max,"That dodge target exceeds the active editor limit.");
                return n;
            }
            Data.Require(decimal.TryParse(level.Text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal desired),
                "Enter a number using a decimal point, such as 12.5.");
            if(activeStat.Step<0 && desired>0)
                throw new InvalidDataException("This is a reduction modifier \u2014 enter a negative number (for example, -"+desired.ToString("0.##",CultureInfo.InvariantCulture)+").");
            return bonus.LevelFor(desired,activeStat,CurrentTier,max,roundUp);
        }

        void CreateEditableCopy()
        {
            Data.Require(IsFixed && db.CanCreateEditableCopy(Base),"No compatible editable base exists for this item.");
            var draft=db.EditableCopy(Result);
            create=true;
            ConvertedToNewCopy=true;
            Text="Create an item";
            head.Text="Create an item";
            acceptButton.Text="Choose destination\u2026";
            acceptButton.AccessibleName=acceptButton.Text;
            stageNote.Text="Choose a destination, then review and save the item from the main window.";
            LoadItem(draft);
            ShowView(EditorView.Draft);
        }
        void SyncFixedUniqueUi()
        {
            bool canCopy=IsFixed && db.CanCreateEditableCopy(Base);
            if(IsFixed && !create){
                fixedBanner.Text=canCopy
                    ?"This unique item uses a fixed template and cannot be edited directly. Click Create editable copy\u2026 below to start a customizable copy."
                    :"This unique item uses a fixed template and cannot be edited directly. No compatible editable base exists for this item.";
                fixedBannerBox.Visible=true;
                acceptButton.Visible=false;
                resetButton.Visible=false;
                createCopyButton.Visible=canCopy;
                if(compareButton!=null)compareButton.Visible=false;
                if(convert!=null)convert.Visible=false;
                cancelButton.Text="Close";cancelButton.AccessibleName="Close";
                stageNote.Visible=false;
            }else if(IsFixed && create){
                fixedBanner.Text=canCopy
                    ?"This unique item uses a fixed template. Click Use editable base below to unlock editing, or click Choose destination\u2026 to duplicate it as-is."
                    :"This unique item uses a fixed template and cannot be edited. No compatible editable base exists, so it can only be duplicated as-is.";
                fixedBannerBox.Visible=true;
                acceptButton.Visible=true;
                resetButton.Visible=true;
                createCopyButton.Visible=false;
                if(compareButton!=null)compareButton.Visible=true;
                if(convert!=null)convert.Visible=canCopy;
                cancelButton.Text="Cancel";cancelButton.AccessibleName="Cancel";
                stageNote.Visible=true;
            }else{
                fixedBannerBox.Visible=false;
                acceptButton.Visible=true;
                resetButton.Visible=true;
                createCopyButton.Visible=false;
                if(compareButton!=null)compareButton.Visible=true;
                if(convert!=null)convert.Visible=false;
                cancelButton.Text="Cancel";cancelButton.AccessibleName="Cancel";
                stageNote.Visible=true;
            }
        }
        void SyncDraftButtons()
        {
            if(resetButton!=null)resetButton.Enabled=IsDraftDirty;
        }
        void LoadItem(JObject item)
        {
            filling=true;ClearFeedback();Result=Data.Copy(item);openingDraft=Data.Copy(item);if(bases.Items.Contains(Base))bases.SelectedItem=Base;
            tier.SelectedIndex=(int)Result["TierIndex"];rarity.SelectedIndex=(int)Result["Rarity"];
            SyncFixedUniqueUi();
            tier.Enabled=rarity.Enabled=!IsFixed;
            activeStat=null;catalogSelection=null;draftSelection=null;filling=false;pendingStat=false;RefreshRows();
            var first=Affixes.Count>0 && db.Stats.TryGetValue((string)Affixes[0]["Code"],out var stat)?stat:db.Stats["h"];
            catalogSelection=first;FilterStats();SelectStat(SelectedStat,true);Hint();
        }
        void RefreshRows()
        {
            rows.AccessibleName="Modifiers on this draft";
            info.Text=(Base.Name==Catalog.Types[Base.Type]?Base.Name:Base.Name+"  ·  "+Catalog.Types[Base.Type])+"  ·  "+Base.EquipSummary+"  |  "+Affixes.Count+(Affixes.Count==1?" modifier":" modifiers")+(IsFixed?"  ·  Fixed unique template":"");
            if(viewButtons.TryGetValue(EditorView.Draft,out var draftTab)){
                draftTab.Text="Current modifiers ("+Affixes.Count+")";
                draftTab.AccessibleName="Show current modifiers, "+Affixes.Count+" on item";
            }
            var topCode=rows.TopItem?.Tag as string;
            filling=true;rows.BeginUpdate();rows.Items.Clear();draftCodes.Clear();
            foreach(var a in Affixes){
                string k=(string)a["Code"];int n=(int)a["Levels"];db.Stats.TryGetValue(k,out var st);
                draftCodes.Add(k);
                string kind=st?.Special==true?" · Special":Base.BaseStats?.Contains(k)==true?" · Base":"";
                var entry=new ListViewItem(new[]{(st?.Name??"Unrecognized modifier")+kind,n.ToString(),
                    st==null?"Effect unavailable":PlayerText.Modifier(st,n,CurrentTier).Summary,(bool)a["Enhanced"]?"On":""}){Tag=k};
                entry.ToolTipText=string.Join(" · ",entry.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(x=>x.Text).Where(x=>x.Length>0));
                if(k=="e")entry.ToolTipText+="\r\n"+PlayerText.DodgeHelp;
                rows.Items.Add(entry);
            }
            rows.ShowItemToolTips=true;rows.EndUpdate();
            SelectDraftRow(draftSelection);
            if(topCode!=null){var top=rows.Items.Cast<ListViewItem>().FirstOrDefault(r=>(string)r.Tag==topCode);if(top!=null)rows.TopItem=top;}
            filling=false;stats.Invalidate();FitColumns();RefreshItemPreview();SyncDraftButtons();
        }

        void Hint()
        {
            SyncDraftButtons();
            hint.ForeColor=UI.Ink;
            var st=SelectedStat;
            bool selected=st!=null && st==activeStat;
            editBar.Visible=advanced.Visible=budget.Visible=selected;
            var bonus=selected?Bonus:null;
            alternateRow.Visible=alternate.Visible=bonus!=null && currentMode==EntryMode.Bonus && !IsFixed && st.Step>0;
            advancedBar.Visible=selected && advanced.Checked;
            details.Enabled=selected;details.Visible=selected && advanced.Checked;
            operationHeading.Text=editingExisting?"Edit existing modifier":"Add modifier";
            add.Enabled=restoreLevel.Enabled=remove.Enabled=false;
            remove.Visible=editingExisting && !IsFixed;
            if(!selected){
                lockNotice.Visible=false;
                if(actionFeedback!=null){draftState.ForeColor=actionFeedbackSuccess?WorkshopTheme.Success:UI.Pine;draftState.Text=actionFeedback;}
                else{draftState.ForeColor=WorkshopTheme.Secondary;draftState.Text=pendingStat?"Pending input kept. Clear the search to return to it.":"";}
                hint.Text=editingExisting?"Choose a modifier on this item to edit it.":stats.Items.Count==0?"No matching modifiers. Try another search or clear the filters.":"Choose a matching modifier to see its contribution.";
                budget.Text="";return;
            }
            int t=CurrentTier,normal=st.MaxNormal(t,Base.Type);
            int rarityIndex=(int)Result["Rarity"];
            var saved=Affixes.FirstOrDefault(x=>(string)x["Code"]==st.Code);
            bool existing=saved!=null;
            bool alreadyOnItem=!editingExisting && existing;
            lockNotice.Visible=alreadyOnItem && !IsFixed;
            add.Text=editingExisting?"Update modifier":alreadyOnItem?"Edit this modifier":"Add modifier";
            add.AccessibleName=add.Text;
            add.Enabled=!IsFixed && (editingExisting==existing || alreadyOnItem);
            restoreLevel.Enabled=!IsFixed && !alreadyOnItem;
            remove.Visible=editingExisting && !IsFixed;
            remove.Enabled=editingExisting && existing && !IsFixed;
            advanced.Enabled=!IsFixed;
            experimental.Enabled=!IsFixed;
            if(experimental.Checked!=db.AllowExperimental){filling=true;experimental.Checked=db.AllowExperimental;filling=false;}
            bool raw=currentMode==EntryMode.StoredLevel || bonus==null;
            bool dodgeTarget=currentMode==EntryMode.DodgeTarget;
            string gameplayUnit=raw?"":PlayerText.BonusUnit(st,bonus);
            bool locked=IsFixed || alreadyOnItem;
            level.Enabled=true;level.ReadOnly=locked;level.TabStop=!locked;
            if(!SystemInformation.HighContrast){
                level.BackColor=locked?WorkshopTheme.DisabledSurface:WorkshopTheme.Surface;
                level.ForeColor=locked?WorkshopTheme.DisabledInk:UI.Ink;
            }
            inputMode.Enabled=enhanced.Enabled=alternate.Enabled=!locked;
            valueLabel.Text=raw?"Stored level":dodgeTarget?"Dodge target":st.Code=="e"?"Evasion bonus":bonus.Label;
            unitLabel.Text=raw?"":dodgeTarget?"% dodge":st.Code=="e"?"":gameplayUnit;
            alternate.Text="Round up to reach target";
            if(actionFeedback!=null){
                draftState.ForeColor=actionFeedbackSuccess?WorkshopTheme.Success:UI.Pine;
                draftState.Text=actionFeedback;
            }else{
                draftState.ForeColor=WorkshopTheme.Secondary;
                draftState.Text=IsFixed?"Fixed unique template":alreadyOnItem?"Already on this item. Open it in Current modifiers to change it.":
                    pendingStat?"Pending input · Apply it to the item to keep it":editingExisting?"Editing an existing modifier":"Adding a new modifier";
            }
            int ordinary=Maximum(st,false),experimentalMax=Maximum(st,true),activeMax=Maximum(st,db.AllowExperimental);
            bool expActive=db.AllowExperimental && experimentalMax!=ordinary;
            Func<int,string> displayLimit=v=>dodgeTarget
                ? (100*NumericPolicy.Dodge(st.Component(v,t))).ToString("0.####",CultureInfo.InvariantCulture)+"% dodge"
                : bonus.FormatClean(v,true)+(gameplayUnit=="%"?"%":gameplayUnit.Length>0?" "+gameplayUnit:"");
            if(st.AuthoredOnly){
                var supported=st.SupportedExamples(t).Append(1).Distinct().Where(x=>x<=activeMax).OrderBy(x=>x).ToArray();
                budget.Text="Supported values: "+(raw
                    ? string.Join(", ",supported.Select(x=>x.ToString("N0",CultureInfo.InvariantCulture)))+" levels"
                    : string.Join(", ",supported.Select(displayLimit)));
            }else if(raw){
                budget.Text="Allowed range: 1 \u2013 "+activeMax.ToString("N0",CultureInfo.InvariantCulture)+" levels"+(expActive?" (Experimental)":"");
            }else if(dodgeTarget){
                string lowDodge=(100*NumericPolicy.Dodge(st.Component(1,t))).ToString("0.####",CultureInfo.InvariantCulture)+"%";
                string highDodge=(100*NumericPolicy.Dodge(st.Component(activeMax,t))).ToString("0.####",CultureInfo.InvariantCulture)+"%";
                budget.Text="Allowed range: "+lowDodge+" \u2013 "+highDodge+" dodge"+(expActive?" (Experimental)":"");
            }else{
                decimal v1=bonus.Amount(1), vMax=bonus.Amount(activeMax);
                int lowLvl=v1<=vMax?1:activeMax, highLvl=v1<=vMax?activeMax:1;
                string lowNum=bonus.FormatClean(lowLvl,true), highNum=bonus.FormatClean(highLvl,true);
                string rangeText=gameplayUnit=="%"
                    ? lowNum+"% \u2013 "+highNum+"%"
                    : gameplayUnit.Length>0
                        ? lowNum+" \u2013 "+highNum+" "+gameplayUnit
                        : lowNum+" \u2013 "+highNum;
                budget.Text="Allowed range: "+rangeText+(expActive?" (Experimental)":"");
            }
            int n;
            try{n=ReadCurrent();}
            catch(InvalidDataException error){hint.Text=st.Name+"\r\n\r\n"+UI.Message(error);return;}
            catch(OverflowException){hint.Text="Enter a smaller number.";return;}
            var player=PlayerText.Modifier(st,n,t);
            string effect=string.Join("\r\n",player.Lines);
            int ceiling=NumericPolicy.PriceBound(t,rarityIndex,st.Cost[t],st.Gold);
            var next=st.AuthoredOnly
                ? st.SupportedExamples(t).Where(x=>x>n && x<=ceiling).DefaultIfEmpty(0).Min()
                : n<Math.Min(ceiling,st.Limit(t,db.AllowExperimental))?n+1:0;
            var displayLines=new System.Collections.Generic.List<PreviewLine>{
                new PreviewLine(player.Name+(player.Special?" · "+PlayerText.Kind(st):""),UI.Pine,true,PlayerText.NoteFor(player,-1)),
                new PreviewLine("",UI.Ink,false)
            };
            for(int i=0;i<player.Lines.Length;i++){
                string line=player.Lines[i];
                bool isParam=DisplayModifier.IsParameter(line);
                displayLines.Add(new PreviewLine(line,isParam?UI.Ink:WorkshopTheme.Secondary,isParam,PlayerText.NoteFor(player,i)));
            }
            void Blank()=>displayLines.Add(new PreviewLine("",UI.Ink,false));
            if(bonus==null && !alreadyOnItem){
                Blank();
                if(st.FixedComponents){
                    displayLines.Add(new PreviewLine(
                        "Fixed effect \u2014 Level 1 gives the full effect (higher levels only change gold value).",
                        WorkshopTheme.Secondary,false,
                        new ModifierNote(0,null,"Stored level",
                            "Written directly to the save file's Levels field. All ability parameters on this definition have zero level growth; higher stored levels only scale item value points and gold price.")));
                }else{
                    displayLines.Add(new PreviewLine(
                        "Adjust the level above to scale this effect \u2014 the resulting stats update below.",
                        WorkshopTheme.Secondary,false,
                        new ModifierNote(0,null,"Stored level",
                            "Direct bonus entry is unavailable because this modifier scales multiple parameters or uses a custom game script. Use Stored level to set the exact integer saved in the file, or open Definition details\u2026 for raw handler data.")));
                }
            }else if(bonus!=null && bonus.Explanation.Length>0){
                Blank();
                displayLines.Add(new PreviewLine(bonus.Explanation,WorkshopTheme.Secondary,false));
            }
            if(!raw && !inputAnchor.HasValue && decimal.TryParse(level.Text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal requested)
                && !dodgeTarget && decimal.Round(bonus.Amount(n),bonus.Precision,MidpointRounding.AwayFromZero)!=requested){
                Blank();
                displayLines.Add(new PreviewLine((alternate.Checked?"Smallest supported result meeting the target: ":"Nearest supported result: ")+
                    bonus.FormatClean(n)+(gameplayUnit=="%"?"%":gameplayUnit.Length==0?"":" "+gameplayUnit)+".",WorkshopTheme.Secondary,false));
            }
            if(dodgeTarget)
                displayLines.Add(new PreviewLine("Uses the smallest supported Evasion bonus that reaches the target.",WorkshopTheme.Secondary,false));
            if(advanced.Checked){
                Blank();
                displayLines.Add(new PreviewLine("Level "+n.ToString("N0",CultureInfo.InvariantCulture)+" · "+((long)n*st.Cost[t]).ToString("N0",CultureInfo.InvariantCulture)+" value points ("+st.Cost[t].ToString("N0",CultureInfo.InvariantCulture)+" per level)",WorkshopTheme.Secondary,false));
                displayLines.Add(new PreviewLine("Definition budget for this slot: "+(normal>0?normal.ToString("N0",CultureInfo.InvariantCulture)+" levels":"none listed")+
                    (st.Display.ExcludedFromOrdinaryGeneration?" (definition points only).":" (generation eligibility unverified)."),WorkshopTheme.Secondary,false));
                displayLines.Add(new PreviewLine("Single-modifier price ceiling: "+ceiling.ToString("N0",CultureInfo.InvariantCulture)+" levels. Total item price is checked separately.",WorkshopTheme.Secondary,false));
            }
            if(next>0 && !IsFixed && advanced.Checked){
                var before=NormalizeLines(effect).Split(new[]{"\r\n"},StringSplitOptions.None);
                var after=NormalizeLines(string.Join("\r\n",PlayerText.Modifier(st,next,t).Lines)).Split(new[]{"\r\n"},StringSplitOptions.None);
                var changes=after.Select((line,i)=>i>=before.Length?line:line==before[i]?null:DescribeChange(before[i],line)).Where(line=>line!=null).ToArray();
                Blank();
                displayLines.Add(new PreviewLine("NEXT SUPPORTED LEVEL  "+next.ToString("N0",CultureInfo.InvariantCulture)+"  ·  +"+((long)(next-n)*st.Cost[t]).ToString("N0",CultureInfo.InvariantCulture)+" value points",UI.Pine,false));
                if(changes.Length==0)displayLines.Add(new PreviewLine("Same effect at the displayed precision.",WorkshopTheme.Secondary,false));
                else foreach(var change in changes){
                    bool isParam=DisplayModifier.IsParameter(change);
                    displayLines.Add(new PreviewLine(change,isParam?UI.Ink:WorkshopTheme.Secondary,isParam));
                }
            }
            if(advanced.Checked){
                Blank();
                displayLines.Add(new PreviewLine("Enhanced flag "+(enhanced.Checked?"on":"off")+" · Tooltip highlighting for eligible ordinary base modifiers",WorkshopTheme.Secondary,false));
            }
            if(editingExisting && existing){
                int existingLevel=(int)saved["Levels"];
                if(existingLevel!=n){
                    var currentValue=PlayerText.Modifier(st,existingLevel,t);
                    var beforeValues=currentValue.Lines.Where(DisplayModifier.IsParameter).ToArray();
                    var afterValues=player.Lines.Where(DisplayModifier.IsParameter).ToArray();
                    var changes=beforeValues.Zip(afterValues,(before,after)=>before==after?null:DescribeChange(before,after)).Where(line=>line!=null).ToArray();
                    if(changes.Length==0 && currentValue.Summary!=player.Summary)changes=new[]{DescribeChange(currentValue.Summary,player.Summary)};
                    if(changes.Length!=0){
                        displayLines.Insert(2,new PreviewLine("Current → Proposed",UI.Pine,true));
                        displayLines.InsertRange(3,changes.Select(line=>new PreviewLine(line,UI.Ink,false)));
                        displayLines.Insert(3+changes.Length,new PreviewLine("",UI.Ink,false));
                    }
                }
            }
            hint.ShowLines(displayLines);
        }
        static string DescribeChange(string before,string after)
        {
            const string numeric=@"^(?<label>[^:]+: )(?<value>[+-]?\d+(?:\.\d+)?)(?<unit>%| sec\.)?$";
            var left=Regex.Match(before,numeric);var right=Regex.Match(after,numeric);
            if(left.Success && right.Success && left.Groups["label"].Value==right.Groups["label"].Value &&
                left.Groups["unit"].Value==right.Groups["unit"].Value){
                var unit=left.Groups["unit"].Value;
                return before+" → "+right.Groups["value"].Value+unit;
            }
            return before+" → "+after;
        }
        static string NormalizeLines(string text)=>text.Replace("\r\n","\n").Replace("\n","\r\n");

        void PrimaryModifierAction()
        {
            if(!editingExisting && SelectedStat!=null && draftCodes.Contains(SelectedStat.Code)){
                draftSelection=SelectedStat.Code;
                ShowView(EditorView.Draft);
                if(editingExisting)ShowView(EditorView.Modifier);
                return;
            }
            ApplyFromEditor();
        }

        void ApplyFromEditor()

        {
            try{ApplyStat();}
            catch(Exception error) when(error is InvalidDataException || error is OverflowException){
                hint.ForeColor=WorkshopTheme.Error;
                hint.Text=error is OverflowException?"Enter a smaller number.":UI.Message(error);
                level.Focus();level.SelectAll();
            }
        }
        void ApplyStat()
        {
            Data.Require(!IsFixed && SelectedStat!=null && SelectedStat==activeStat,"Choose a modifier to add.");
            var st=activeStat;int n=ReadCurrent();var candidate=Data.Copy(Result);
            var a=(JArray)candidate["Affixes"];var existing=a.FirstOrDefault(x=>(string)x["Code"]==st.Code);
            bool wasEdit=existing!=null;
            Data.Require(editingExisting==wasEdit,"The modifier changed lists. Select it again.");
            if(wasEdit){existing["Levels"]=n;existing["Enhanced"]=enhanced.Checked;}else a.Add(Catalog.Affix(st.Code,n,enhanced.Checked));
            Rules.Validate(db,candidate);Result=candidate;pendingStat=false;SetInput(n);
            string summary=PlayerText.Modifier(st,n,CurrentTier).Summary;
            string name=StatLabel(st);
            string feedback;
            if(!wasEdit){
                feedback="\u2713 Added "+summary+" ("+Affixes.Count+(Affixes.Count==1?" modifier on item)":" modifiers on item)");
            }else{
                string value=summary;
                string suffix=" "+name;
                if(value.EndsWith(suffix,StringComparison.OrdinalIgnoreCase) && value.Length>suffix.Length)
                    value=value.Substring(0,value.Length-suffix.Length).TrimEnd();
                feedback="\u2713 Updated "+name+" to "+value;
            }
            RefreshRows();
            FilterStats();
            SetFeedback(feedback,true);
            Hint();
        }
        void Remove()
        {
            Data.Require(editingExisting && !IsFixed && Index>=0 && DraftStat==activeStat,"Select a current modifier to remove.");
            if(pendingStat && !ConfirmPrompt(this,"Remove this modifier and discard its pending input?","Remove modifier"))return;
            ClearFeedback();
            int next=Math.Min(Index,Affixes.Count-2);
            Affixes.RemoveAt(Index);
            draftSelection=next<0?null:(string)Affixes[next]["Code"];
            RefreshRows();SelectStat(DraftStat,true);Hint();
        }
        void ResetStat()
        {
            Data.Require(!IsFixed && SelectedStat==activeStat && activeStat!=null,"Choose a modifier.");var st=activeStat;
            ClearFeedback();
            var a=(original?["Affixes"]??db.Create(Base)["Affixes"]).FirstOrDefault(x=>(string)x["Code"]==st.Code);
            SetInput((int?)a?["Levels"]??1);enhanced.Checked=a!=null && (bool)a["Enhanced"];
            if(editingExisting)ApplyStat();else{pendingStat=false;Hint();}
        }
        void StatDetails()
        {
            Data.Require(activeStat!=null,"Choose a modifier first.");var st=activeStat;
            int t=CurrentTier;int n;try{n=ReadCurrent();}catch(InvalidDataException){n=1;}catch(OverflowException){n=1;}
            UI.View(this,st.Name,string.Join("\r\n\r\n",new[]{st.Display.Render(st,n,t),
                st.Display.Source,st.Display.WordingUnverified||st.Display.NoAttachedAbility||st.Display.RecoveredDescription!=null?"Installed localization: "+(st.Display.RawText??"(missing)"):"", "Item naming words in the game: "+(st.Display.Prefix??"—")+" / "+(st.Display.Suffix??"—")+".",
                st.Limits(t,(int)Result["Rarity"])+". "+st.Policy.Reason,
                "Each entry is one saved modifier. A special effect may add several ability parameters. Values here assume the item alone. A full run can change their effects.",
                EnhancementHelp,
                "Technical details · "+st.Code+" · "+st.Group+" · "+st.Ability,
                string.Join("\r\n",st.Display.Parts.Select(p=>"Ability "+(p.Ability+1)+" · "+p.Id+" = "+p.At(n,st.Divisor[t]).ToString("G7",CultureInfo.InvariantCulture)+(p.Scaling!=0?" (can scale in a run)":""))),
                "Tier divisor "+st.Divisor[t]+". Single-modifier price ceiling: "+NumericPolicy.PriceBound(t,(int)Result["Rarity"],st.Cost[t],st.Gold).ToString("N0",CultureInfo.InvariantCulture)+" levels. Other modifiers share that budget."}));
        }
        void Accept()
        {
            Data.Require(!create || original!=null || bases.SelectedIndex>=0,"Choose an item base from the search results.");
            if(pendingStat && !IsFixed){
                ShowView(EditorView.Modifier);
                if(SelectedStat==null){
                    draftState.ForeColor=WorkshopTheme.Error;
                    draftState.Text="Clear the modifier search to apply or reset your pending edit before continuing.";
                    return;
                }
                if(ConfirmPrompt(this,"You have an unapplied modifier edit. Apply it to the item before continuing?","Unapplied modifier edit")){
                    try{ApplyStat();}
                    catch(Exception error) when(error is InvalidDataException || error is OverflowException){
                        draftState.ForeColor=WorkshopTheme.Error;
                        draftState.Text=error is OverflowException?"Enter a smaller number.":UI.Message(error);
                        level.Focus();level.SelectAll();
                        return;
                    }
                }else{
                    draftState.ForeColor=WorkshopTheme.Error;
                    draftState.Text="Apply or reset your pending modifier edit before continuing.";
                    return;
                }
            }
            var warnings=Rules.Validate(db,Result);
            if(warnings.Count>0 && !ConfirmPrompt(this,string.Join(Environment.NewLine+Environment.NewLine,warnings.Take(8))+"\r\n\r\nKeep this configuration in your draft?","Review item effects"))return;
            DialogResult=DialogResult.OK;
        }
        void SavePreset()
        {
            if(pendingStat && !IsFixed){Data.Require(SelectedStat!=null,"Clear the modifier search before saving this pending input.");ApplyStat();}
            var preset=Rules.Portable(db,Result);Directory.CreateDirectory(presetFolder);
            using(var f=new SaveFileDialog{InitialDirectory=presetFolder,Filter="Workshop preset (*.dmditem)|*.dmditem",FileName=Base.Code+".dmditem",AddExtension=true})
                if(f.ShowDialog(this)==DialogResult.OK){
                    Storage.WritePreset(f.FileName,preset,saveFolder,db.Install.Game,Path.Combine(Path.GetDirectoryName(presetFolder),"Backups"));
                }
        }
    }
}
