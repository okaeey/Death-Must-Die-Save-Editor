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
        readonly bool create;
        internal JObject Result;
        JObject openingDraft;
        readonly ComboBox bases=UI.Choose(350),stats=UI.Choose(285),rarity=UI.Choose(115),tier=UI.Choose(70);
        readonly TextBox baseQuery=new TextBox{Width=160},statQuery=new TextBox{Width=132},level=new TextBox{Width=76};
        readonly CheckBox advanced=new CheckBox{Text="Advanced modifier settings",AutoSize=true};
        readonly CheckBox alternate=new CheckBox{AutoSize=true};
        readonly FlowLayoutPanel advancedBar=UI.Bar();
        readonly Label valueLabel=UI.Label("Desired bonus"), unitLabel=UI.Label("");
        int? inputAnchor;
        Stat SelectedStat=>stats.SelectedItem as Stat;
        int CurrentTier=>(int)Result["TierIndex"];
        readonly CheckBox enhanced=new CheckBox{Text="Enhanced",AutoSize=true,Margin=new Padding(6,7,5,2)};
        readonly ComboBox category=UI.Choose(141);
        readonly ComboBox slotFilter=UI.Choose(115);
        readonly Label info=UI.Label("");
        readonly Label editorHelp=UI.Label("Ctrl+F Search    ·    Ctrl+Enter Add or update    ·    Alt+←/→ Resize panes");
        readonly TextBox hint=UI.TextView();
        readonly Label matches=UI.Label(""), budget=UI.Label(""), draftState=UI.Label("");
        readonly SplitContainer editorSplit=new SplitContainer{Dock=DockStyle.Fill,SplitterWidth=7,AccessibleName="Resize modifier list and preview"};
        readonly ToolTip tips=new ToolTip();
        readonly ListView rows=UI.Table(("Modifier",220),("Levels",58),("Contribution",230),("Flag",49));
        readonly FlowLayoutPanel editBar=UI.Bar(),searchBar=UI.Bar();
        readonly string presetFolder,saveFolder;
        Button convert,add,remove,restoreLevel,details;
        Stat activeStat;
        bool layoutReady;
        const string EnhancementHelp="Allows the game tooltip to highlight eligible base modifiers on ordinary items. Armor, weapon damage and special effects use separate display rules. Unique tooltips use their own budget rule. Changing this flag leaves the modifier's stats, levels, value points and sale price unchanged.";
        bool filling,pendingStat;
        JArray Affixes=>(JArray)Result["Affixes"];
        int Index=>rows.SelectedIndices.Count==1?rows.SelectedIndices[0]:-1;
        bool IsFixed=>Result!=null && (bool)Result["IsUnique"];
        BaseItem Base=>db.Bases[(string)Result["SubtypeCode"]];
        internal ItemDialog(Catalog catalog,JObject item,bool isNew,string presets,string saves=null)
        {
            db=catalog;create=isNew;presetFolder=presets;saveFolder=saves??Installation.DefaultSaves;original=item==null?null:Data.Copy(item);
            UI.Style(this,isNew?"Create an item":"Edit item",1150,760);
            MinimumSize=new Size(800,640);
            var panel=UI.Stack();panel.AutoScroll=false;Controls.Add(panel);
            var head=UI.Label(isNew?"Create an item":"Edit item");head.Font=UI.Title;panel.Row(head);
            if(isNew && item==null){
                var b=UI.Bar();b.Controls.AddRange(new Control[]{UI.Label("Equipment slot"),slotFilter,UI.Label("Search item bases"),baseQuery,
                    UI.Button("Clear base search",()=>{baseQuery.Clear();baseQuery.Focus();}),bases});panel.Row(b);
            }
            var values=UI.Bar();
            values.Controls.AddRange(new Control[]{UI.Label("Rarity"),rarity,UI.Label("Tier"),tier,
                UI.Button("Technical item data…",()=>UI.View(this,"Item data",Result.ToString(Formatting.Indented)))});
            panel.Row(values);panel.Row(info);

            var left=UI.Stack();left.Margin=Padding.Empty;left.Padding=new Padding(4,0,4,3);left.AutoScroll=false;
            left.Row(UI.Heading("Modifiers on this draft"));left.Row(rows,true);
            remove=UI.Button("Remove selected",Remove);

            editorSplit.Panel1.Controls.Add(left);
            var right=UI.Stack();right.Padding=new Padding(9,0,4,3);right.AutoScroll=false;
            right.Row(UI.Heading("Find and edit a modifier"));
            right.Row(UI.Search("Search &modifiers",statQuery));
            searchBar.Controls.AddRange(new Control[]{UI.Label("Category"),category,matches});
            right.Row(searchBar);
            stats.Dock=DockStyle.Top;stats.Margin=new Padding(4,2,4,3);
            var pickerRow=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,ColumnCount=2,Margin=Padding.Empty};
            pickerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pickerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            pickerRow.Controls.Add(UI.Label("Modifier to add or edit"),0,0);
            pickerRow.Controls.Add(stats,1,0);right.Row(pickerRow);
            add=UI.Button("Add modifier",ApplyFromEditor,true);
            restoreLevel=UI.Button("Reset modifier",ResetStat);
            details=UI.Button("Modifier details…",StatDetails);
            editBar.Controls.AddRange(new Control[]{valueLabel,level,unitLabel});
            left.Row(editBar);left.Row(alternate);left.Row(advanced);
            advancedBar.Controls.AddRange(new Control[]{enhanced,UI.Button("Flag help",()=>UI.View(this,"Enhanced modifier flag",EnhancementHelp))});
            left.Row(advancedBar);
            var actions=UI.Bar();actions.Controls.AddRange(new Control[]{add,remove,restoreLevel});
            left.Row(actions);left.Row(draftState);
            var previewHeader=UI.Bar();previewHeader.Controls.AddRange(new Control[]{UI.Heading("Modifier preview"),details});
            right.Row(previewHeader);
            hint.AccessibleName="Selected modifier preview";hint.WordWrap=true;hint.Margin=new Padding(4,3,4,2);
            right.Row(hint,true);
            budget.Margin=new Padding(4,3,4,4);right.Row(budget);
            editorSplit.Panel2.Controls.Add(right);panel.Row(editorSplit,true);

            tips.SetToolTip(level,"Enter the bonus you want. Advanced settings expose the raw level.");
            tips.SetToolTip(enhanced,EnhancementHelp);
            tips.SetToolTip(advanced,"Show raw levels, value points and the stored Enhanced flag.");
            tips.SetToolTip(restoreLevel,"Restore this modifier's opening level and Enhanced flag. A new modifier resets to level 1.");
            tips.SetToolTip(remove,"Remove the highlighted modifier from this draft.");
            FormClosed+=(s,e)=>tips.Dispose();

            var footer=UI.Bar();footer.Controls.Add(UI.Button(isNew?"Choose destination":"Review draft in inventory",Accept,true));
            if(item!=null)footer.Controls.Add(UI.Button("Compare with original…",()=>UI.View(this,"Original and edited item",Changes())));
            footer.Controls.Add(UI.Button("Reset draft",()=>{var old=original??db.Create(Base);LoadItem(old);}));
            if(isNew){convert=UI.Button("Use editable base",()=>{var draft=db.EditableCopy(Result);baseQuery.Clear();LoadItem(draft);});footer.Controls.Add(convert);}
            footer.Controls.Add(UI.Button("Save preset…",SavePreset));
            var cancel=UI.Button("Cancel",Close);footer.Controls.Add(cancel);CancelButton=cancel;panel.Row(footer);editorHelp.Font=UI.Small;panel.Row(editorHelp);
            Shown+=(s,e)=>{RestoreLayout();statQuery.Focus();};
            editorSplit.SplitterMoved+=(s,e)=>{if(layoutReady)SaveLayout();};
            editorSplit.Panel2.Resize+=(s,e)=>budget.MaximumSize=new Size(Math.Max(135,editorSplit.Panel2.ClientSize.Width-28),0);
            rows.ClientSizeChanged+=(s,e)=>FitColumns();
            statQuery.KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Down && stats.Items.Count>0){
                    if(stats.SelectedIndex<0)stats.SelectedIndex=0;
                    stats.Focus();stats.DroppedDown=true;e.SuppressKeyPress=true;
                }else if(e.KeyCode==Keys.Escape && statQuery.TextLength>0){
                    statQuery.Clear();e.SuppressKeyPress=true;
                }
            };
            UI.Items(slotFilter,new[]{"All slots"}.Concat(Catalog.Types).ToArray());
            UI.Items(category,new[]{"All modifiers","Base modifiers","Special effects"}.Concat(db.Stats.Values.Select(x=>x.Policy.Family).Distinct().OrderBy(x=>x)).ToArray());
            slotFilter.AccessibleName="Equipment slot filter";baseQuery.AccessibleName="Search base items";bases.AccessibleName="Base item";
            rarity.AccessibleName="Item rarity";tier.AccessibleName="Item tier";
            category.AccessibleName="Modifier category";statQuery.AccessibleName="Search modifiers";stats.AccessibleName="Modifier to edit";level.AccessibleName="Modifier value";
            slotFilter.SelectedIndexChanged+=(s,e)=>FilterBases();category.SelectedIndexChanged+=(s,e)=>FilterStats();
            UI.Items(rarity,Catalog.Rarities);UI.Items(tier,new object[]{"1","2","3","4","5"});
            baseQuery.TextChanged+=(s,e)=>FilterBases();bases.SelectedIndexChanged+=(s,e)=>{
                if(filling || !(bases.SelectedItem is BaseItem selected) || ReferenceEquals(Base,selected))return;
                if((pendingStat || !JToken.DeepEquals(Result,openingDraft)) &&
                    !UI.Confirm(this,"Changing the base starts a new item draft. Discard your current draft?","Change item base")){
                    FilterBases();return;
                }
                LoadItem(db.Create(selected));
            };
            statQuery.TextChanged+=(s,e)=>FilterStats();
            stats.SelectedIndexChanged+=(s,e)=>{
                if(filling || !(stats.SelectedItem is Stat selected))return;
                if(!SelectStat(selected))FilterStats();else Hint();
            };
            level.TextChanged+=(s,e)=>{if(!filling && SelectedStat!=null){inputAnchor=null;pendingStat=true;Hint();}};
            advanced.CheckedChanged+=(s,e)=>{if(!filling)ChangeMode(advanced);};
            alternate.CheckedChanged+=(s,e)=>{if(!filling)ChangeMode(alternate);};
            enhanced.CheckedChanged+=(s,e)=>{if(!filling){pendingStat=true;Hint();}};
            tier.SelectedIndexChanged+=(s,e)=>{
                if(filling || Result==null)return;
                Result["TierIndex"]=tier.SelectedIndex;
                if(activeStat!=null){
                    if(pendingStat && !advanced.Checked)inputAnchor=null;
                    else if(inputAnchor.HasValue)SetInput(inputAnchor.Value);
                }
                RefreshRows();Hint();
            };
            rarity.SelectedIndexChanged+=(s,e)=>{if(!filling && Result!=null){Result["Rarity"]=rarity.SelectedIndex;Hint();}};
            rows.SelectedIndexChanged+=(s,e)=>{
                if(filling || Index<0)return;
                if(db.Stats.TryGetValue((string)Affixes[Index]["Code"],out var selected)){
                    if(!SelectStat(selected))SelectDraftRow(SelectedStat);
                    else ClearFilters();
                }
            };
            var first=item??db.Create(db.Bases.Values.First(x=>!x.Unique && x.Type==6));
            filling=true;
            UI.Items(bases,db.Bases.Values.OrderBy(x=>x.ToString()).Cast<object>().ToArray(),db.Bases[(string)first["SubtypeCode"]]);
            filling=false;
            LoadItem(first);
        }

        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==(Keys.Control|Keys.F)){statQuery.Focus();statQuery.SelectAll();return true;}
            if(keys==(Keys.Control|Keys.Enter) && add.Enabled){ApplyFromEditor();return true;}
            if(layoutReady && (keys==(Keys.Alt|Keys.Left)||keys==(Keys.Alt|Keys.Right))){
                int last=editorSplit.Width-editorSplit.Panel2MinSize-editorSplit.SplitterWidth;
                editorSplit.SplitterDistance=Math.Max(editorSplit.Panel1MinSize,Math.Min(last,editorSplit.SplitterDistance+(keys==(Keys.Alt|Keys.Left)?-30:30)));
                SaveLayout();return true;
            }
            return base.ProcessCmdKey(ref msg,keys);
        }

        string LayoutPath=>Path.Combine(Path.GetDirectoryName(Path.GetFullPath(presetFolder)),"editor-layout.txt");
        void RestoreLayout()
        {
            int width=editorSplit.ClientSize.Width;
            if(width<550)return;
            editorSplit.Panel1MinSize=230;editorSplit.Panel2MinSize=310;
            double fraction=0.42;
            try{
                if(File.Exists(LayoutPath) && double.TryParse(File.ReadAllText(LayoutPath),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double saved))
                    fraction=saved;
            }catch(IOException){}catch(UnauthorizedAccessException){}
            editorSplit.SplitterDistance=Math.Max(editorSplit.Panel1MinSize,Math.Min(width-editorSplit.Panel2MinSize-editorSplit.SplitterWidth,(int)(width*fraction)));
            layoutReady=true;
        }
        void SaveLayout()
        {
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(LayoutPath));
                double fraction=(double)editorSplit.SplitterDistance/editorSplit.ClientSize.Width;
                File.WriteAllText(LayoutPath,fraction.ToString("0.####",CultureInfo.InvariantCulture));
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void FitColumns()
        {
            int available=rows.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-3;
            if(available<140)return;
            int levelWidth=advanced.Checked?TextRenderer.MeasureText("Levels",rows.Font).Width+12:0;
            int flagWidth=advanced.Checked?TextRenderer.MeasureText("Flag",rows.Font).Width+14:0;
            int remaining=available-levelWidth-flagWidth;
            rows.Columns[0].Width=Math.Max(60,remaining*52/100);
            rows.Columns[1].Width=levelWidth;
            rows.Columns[2].Width=Math.Max(48,remaining-rows.Columns[0].Width);
            rows.Columns[3].Width=flagWidth;
        }
        bool SelectStat(Stat next,bool force=false)
        {
            if(!force && next==activeStat)return true;
            if(!force && pendingStat && !UI.Confirm(this,"Discard the pending modifier input and switch? Changes already added to the draft are kept.","Switch modifier"))return false;
            activeStat=next;
            var saved=Affixes.FirstOrDefault(x=>(string)x["Code"]==next.Code);
            filling=true;
            alternate.Checked=false;
            SetInput((int?)saved?["Levels"]??1);
            enhanced.Checked=saved!=null && (bool)saved["Enhanced"];
            filling=false;
            pendingStat=false;
            SelectDraftRow(next);
            return true;
        }
        void SelectDraftRow(Stat selected)
        {
            bool wasFilling=filling;
            filling=true;
            foreach(ListViewItem old in rows.SelectedItems.Cast<ListViewItem>().ToArray())old.Selected=false;
            var current=rows.Items.Cast<ListViewItem>().FirstOrDefault(r=>(string)r.Tag==selected?.Code);
            if(current!=null){current.Selected=true;current.Focused=true;current.EnsureVisible();}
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
            var values=db.Stats.Values.Where(x=>(category.SelectedIndex<=0 || (string)category.SelectedItem==x.Policy.Family || category.SelectedIndex==1 && Base.BaseStats?.Contains(x.Code)==true || category.SelectedIndex==2 && x.Special)
                && terms.All(term=>x.Display.Search.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)).OrderBy(x=>x.Display.WordingUnverified).ThenBy(x=>x.Name).Cast<object>().ToArray();
            var choice=values.Contains(activeStat)?activeStat:pendingStat?null:values.Cast<Stat>().FirstOrDefault();
            filling=true;
            UI.Items(stats,values,choice);
            if(choice==null)stats.SelectedIndex=-1;
            filling=false;
            if(choice!=null)SelectStat(choice);
            else SelectDraftRow(null);
            matches.Text=values.Length==0?"No matches. Try another search.":values.Length==1?"1 match":values.Length+" matches";
            stats.Enabled=values.Length>0;
            Hint();
        }
        void ClearFilters()
        {
            filling=true;category.SelectedIndex=0;statQuery.Clear();filling=false;
            FilterStats();
        }
        ModifierBonus Bonus=>activeStat==null?null:ModifierBonus.For(activeStat,CurrentTier);

        void SetInput(int n)
        {
            var bonus=Bonus;
            bool wasFilling=filling;filling=true;
            inputAnchor=n;
            level.Text=advanced.Checked || bonus==null?n.ToString(CultureInfo.InvariantCulture):
                alternate.Checked && activeStat.Code=="e"?(100*NumericPolicy.Dodge(activeStat.Component(n,CurrentTier))).ToString("0.################",CultureInfo.InvariantCulture):
                bonus.Format(n);
            filling=wasFilling;
        }

        void ChangeMode(CheckBox changed)
        {
            if(SelectedStat==null)return;
            try{
                int n=ReadInput(changed==advanced?!advanced.Checked:advanced.Checked,changed==alternate?!alternate.Checked:alternate.Checked);
                SetInput(n);
            }catch(Exception error) when(error is InvalidDataException || error is OverflowException){
                filling=true;changed.Checked=!changed.Checked;filling=false;
                hint.ForeColor=Color.Firebrick;hint.Text=error is OverflowException?"Enter a smaller number before switching modes.":UI.Message(error);return;
            }
            FitColumns();Hint();
        }

        int Maximum(Stat stat,bool experimental)=>Math.Min(stat.Limit(CurrentTier,experimental),
            NumericPolicy.PriceBound(CurrentTier,(int)Result["Rarity"],stat.Cost[CurrentTier],stat.Gold));

        int ReadInput(bool raw,bool target)
        {
            if(inputAnchor.HasValue)return inputAnchor.Value;
            var bonus=Bonus;
            if(raw || bonus==null)return Data.Level(level.Text);
            Data.Require(decimal.TryParse(level.Text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal desired),
                "Enter a number using a decimal point, such as 12.5.");
            int max=Maximum(activeStat,db.AllowExperimental);
            if(target && activeStat.Code=="e"){
                int n=NumericPolicy.AtLeastDodge(activeStat,(double)desired,CurrentTier);
                Data.Require(n<=max,"That dodge target exceeds the active editor limit.");
                return n;
            }
            return bonus.LevelFor(desired,activeStat,CurrentTier,max,target);
        }

        void LoadItem(JObject item)
        {
            filling=true;Result=Data.Copy(item);openingDraft=Data.Copy(item);if(bases.Items.Contains(Base))bases.SelectedItem=Base;
            tier.SelectedIndex=(int)Result["TierIndex"];rarity.SelectedIndex=(int)Result["Rarity"];
            if(convert!=null)convert.Visible=IsFixed && !string.IsNullOrEmpty(Base.OrdinaryBase);
            tier.Enabled=rarity.Enabled=editBar.Enabled=!IsFixed;
            activeStat=null;filling=false;pendingStat=false;RefreshRows();
            var first=Affixes.Count>0 && db.Stats.TryGetValue((string)Affixes[0]["Code"],out var stat)?stat:db.Stats["h"];
            SelectStat(first,true);FilterStats();
        }
        void RefreshRows()
        {
            rows.AccessibleName="Modifiers on this draft";
            info.Text=(Base.Name==Catalog.Types[Base.Type]?Base.Name:Base.Name+"  ·  "+Catalog.Types[Base.Type])+"  ·  "+(Base.Class=="none"?"All classes":Base.ClassLabel??Base.Class)+"  ·  "+(string.IsNullOrWhiteSpace(Base.Character)||Base.Character=="none"?"Any character":Base.CharacterLabel??Base.Character)+"  |  "+Affixes.Count+" saved affixes"+(IsFixed?"  ·  Fixed unique template":"");
            rows.BeginUpdate();rows.Items.Clear();
            foreach(var a in Affixes){
                string k=(string)a["Code"];int n=(int)a["Levels"];db.Stats.TryGetValue(k,out var st);
                string kind=st?.Special==true?" · Special":Base.BaseStats?.Contains(k)==true?" · Base":"";
                var entry=new ListViewItem(new[]{(st?.Name??"Unrecognized modifier")+kind,n.ToString(),
                    st?.Display.Render(st,n,(int)Result["TierIndex"]).Split('\n')[0].Trim()??"Unverified",(bool)a["Enhanced"]?"On":""}){Tag=k};
                entry.ToolTipText=string.Join(" · ",entry.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(x=>x.Text).Where(x=>x.Length>0));
                rows.Items.Add(entry);
            }
            rows.ShowItemToolTips=true;rows.EndUpdate();FitColumns();SelectDraftRow(SelectedStat);
        }

        void Hint()

        {
            hint.ForeColor=UI.Ink;
            var st=SelectedStat;
            bool selected=st!=null && st==activeStat;
            editBar.Visible=advanced.Visible=selected;
            var bonus=selected?Bonus:null;
            alternate.Visible=bonus!=null && !advanced.Checked && !IsFixed && (st.Code=="e" || st.IsRarityRoll && st.Step>0);
            advancedBar.Visible=selected && advanced.Checked;
            details.Enabled=selected;
            add.Enabled=restoreLevel.Enabled=remove.Enabled=false;
            if(!selected){
                draftState.Text=pendingStat?"Pending input kept. Clear the search to return to it.":"";
                hint.Text=stats.Items.Count==0?"No matching modifiers. Try another search or clear the filters.":"Choose a matching modifier to see its contribution.";
                budget.Text="";return;
            }
            int t=CurrentTier,normal=st.MaxNormal(t,Base.Type);
            int rarityIndex=(int)Result["Rarity"];
            bool existing=Affixes.Any(x=>(string)x["Code"]==st.Code);
            add.Text=existing?"Update modifier":"Add modifier";add.AccessibleName=add.Text;
            advanced.Enabled=!IsFixed;
            add.Enabled=restoreLevel.Enabled=!IsFixed;
            remove.Enabled=existing && !IsFixed;
            bool raw=advanced.Checked || bonus==null;
            level.Enabled=!IsFixed;
            valueLabel.Text=raw?"Raw level":alternate.Checked && st.Code=="e"?"Dodge target":bonus.Label;
            unitLabel.Text=raw?"":alternate.Checked && st.Code=="e"?"% dodge":bonus.Unit;
            alternate.Text=st.Code=="e"?"Target dodge chance":"Meet or exceed target";
            draftState.Text=IsFixed?"Fixed unique template":pendingStat?"Pending input · Add or update to keep it":existing?"Editing an existing draft modifier":"New modifier";
            int ordinary=Maximum(st,false),experimental=Maximum(st,true);
            Func<int,string> displayLimit=n=>alternate.Checked && st.Code=="e" && !raw
                ? (100*NumericPolicy.Dodge(st.Component(n,t))).ToString("0.####",CultureInfo.InvariantCulture)+"% dodge"
                : bonus.Format(n)+(bonus.Unit=="%"?"%":bonus.Unit.Length>0?" "+bonus.Unit:"");
            string limits=raw?st.Limits(t,rarityIndex).Replace("Reviewed levels","Supported levels"):
                st.AuthoredOnly?"Supported bonuses: "+string.Join(", ",st.SupportedExamples(t).Append(1).Distinct().Where(x=>x<=ordinary).OrderBy(x=>x).Select(displayLimit)):
                "Standard "+displayLimit(1)+" to "+displayLimit(ordinary)+(experimental!=ordinary?" · Experimental to "+displayLimit(experimental):"");
            budget.Text=limits+(experimental!=ordinary?(db.AllowExperimental?" · Experimental enabled":" · Experimental off"):" · Same limits in both modes");
            int n;
            try{n=ReadInput(advanced.Checked,alternate.Checked && !advanced.Checked);}
            catch(InvalidDataException error){hint.Text=st.Name+"\r\n\r\n"+UI.Message(error);return;}
            catch(OverflowException){hint.Text="Enter a smaller number.";return;}
            string effect=st.Display.Render(st,n,t);
            int ceiling=NumericPolicy.PriceBound(t,rarityIndex,st.Cost[t],st.Gold);
            var next=st.AuthoredOnly
                ? st.SupportedExamples(t).Where(x=>x>n && x<=ceiling).DefaultIfEmpty(0).Min()
                : n<Math.Min(ceiling,st.Limit(t,db.AllowExperimental))?n+1:0;
            string current="Level "+n+" · "+((long)n*st.Cost[t]).ToString("N0")+" value points ("+st.Cost[t]+" per level)";
            string output=st.Name+"\r\n\r\nITEM CONTRIBUTION\r\n"+NormalizeLines(effect);
            if(bonus==null)output+="\r\n\r\nDirect bonus entry is unavailable for this modifier. Adjust its supported raw levels.";
            else if(bonus.Explanation.Length>0)output+="\r\n\r\n"+bonus.Explanation;
            if(!raw && !inputAnchor.HasValue && decimal.TryParse(level.Text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal requested)
                && !(alternate.Checked && st.Code=="e") && requested!=bonus.Amount(n))
                output+="\r\n\r\n"+(alternate.Checked?"Smallest supported result meeting the target: ":"Nearest supported result: ")+bonus.Format(n)+" "+bonus.Unit+".";
            if(alternate.Checked && st.Code=="e" && !raw)output+="\r\nUses the smallest supported amount of raw evasion that reaches the target.";
            if(advanced.Checked || bonus==null)output+="\r\n\r\n"+current+
                "\r\nDefinition budget for this slot: "+(normal>0?normal+" levels":"none listed")+
                (st.Display.ExcludedFromOrdinaryGeneration?" (definition points only).":" (generation eligibility unverified).")+
                "\r\nSingle-modifier price ceiling: "+ceiling+" levels. Total item price is checked separately.";
            if(next>0 && !IsFixed && (advanced.Checked || bonus==null)){
                var before=NormalizeLines(effect).Split(new[]{"\r\n"},StringSplitOptions.None);
                var after=NormalizeLines(st.Display.Render(st,next,t)).Split(new[]{"\r\n"},StringSplitOptions.None);
                var changes=after.Select((line,i)=>i>=before.Length?line:line==before[i]?null:DescribeChange(before[i],line)).Where(line=>line!=null).ToArray();
                output+="\r\n\r\nNEXT SUPPORTED LEVEL  "+next+"  ·  +"+((long)(next-n)*st.Cost[t]).ToString("N0")+" value points\r\n"+
                    (changes.Length==0?"Same effect at the displayed precision.":string.Join("\r\n",changes));
            }
            if(advanced.Checked)output+="\r\n\r\nEnhanced flag "+(enhanced.Checked?"on":"off")+" · Tooltip highlighting for eligible ordinary base modifiers";
            hint.Text=output;
            hint.SelectionStart=0;hint.ScrollToCaret();
        }
        static string DescribeChange(string before,string after)
        {
            const string numeric=@"^(?<label>[^:]+: )(?<value>[+-]?\d+(?:\.\d+)?)(?<unit>%| sec\.)?$";
            var left=Regex.Match(before,numeric);var right=Regex.Match(after,numeric);
            if(left.Success && right.Success && left.Groups["label"].Value==right.Groups["label"].Value &&
                left.Groups["unit"].Value==right.Groups["unit"].Value &&
                decimal.TryParse(left.Groups["value"].Value,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal from) &&
                decimal.TryParse(right.Groups["value"].Value,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal to)){
                var unit=left.Groups["unit"].Value;
                var delta=(to-from).ToString("+0.####;-0.####;0",CultureInfo.InvariantCulture);
                return before+" → "+right.Groups["value"].Value+unit+" ("+delta+(unit=="%"?" pp":unit)+")";
            }
            return before+" → "+after;
        }
        static string NormalizeLines(string text)=>text.Replace("\r\n","\n").Replace("\n","\r\n");

        void ApplyFromEditor()

        {
            try{ApplyStat();}
            catch(Exception error) when(error is InvalidDataException || error is OverflowException){
                hint.ForeColor=Color.Firebrick;
                hint.Text=error is OverflowException?"Enter a smaller number.":UI.Message(error);
                level.Focus();level.SelectAll();
            }
        }
        void ApplyStat()
        {
            Data.Require(!IsFixed && SelectedStat!=null && SelectedStat==activeStat,"Choose a modifier to add.");
            var st=activeStat;int n=ReadInput(advanced.Checked,alternate.Checked && !advanced.Checked);var candidate=Data.Copy(Result);
            var a=(JArray)candidate["Affixes"];var existing=a.FirstOrDefault(x=>(string)x["Code"]==st.Code);
            if(existing!=null){existing["Levels"]=n;existing["Enhanced"]=enhanced.Checked;}else a.Add(Catalog.Affix(st.Code,n,enhanced.Checked));
            Rules.Validate(db,candidate);Result=candidate;pendingStat=false;SetInput(n);RefreshRows();Hint();
        }
        void Remove(){Data.Require(!IsFixed && Index>=0,"Select a modifier on the draft.");Affixes.RemoveAt(Index);RefreshRows();SelectStat(activeStat,true);Hint();}
        void ResetStat()
        {
            Data.Require(!IsFixed && SelectedStat==activeStat && activeStat!=null,"Choose a modifier.");var st=activeStat;
            var a=(original?["Affixes"]??db.Create(Base)["Affixes"]).FirstOrDefault(x=>(string)x["Code"]==st.Code);
            SetInput((int?)a?["Levels"]??1);enhanced.Checked=a!=null && (bool)a["Enhanced"];ApplyStat();
        }
        void StatDetails()
        {
            Data.Require(activeStat!=null,"Choose a modifier first.");var st=activeStat;
            int t=CurrentTier;int n;try{n=ReadInput(advanced.Checked,alternate.Checked && !advanced.Checked);}catch(InvalidDataException){n=1;}catch(OverflowException){n=1;}
            UI.View(this,st.Name,string.Join("\r\n\r\n",new[]{st.Display.Render(st,n,t),
                st.Display.Source,st.Display.WordingUnverified?"Installed localization: "+(st.Display.RawText??"(missing)"):"", "Item naming words in the game: "+(st.Display.Prefix??"—")+" / "+(st.Display.Suffix??"—")+".",
                st.Limits(t,(int)Result["Rarity"])+". "+st.Policy.Reason,
                "An affix is one saved modifier. A special effect may add several ability parameters. Values here assume the item alone. A full run can change their effects.",
                EnhancementHelp,
                "Technical details · "+st.Code+" · "+st.Group+" · "+st.Ability,
                string.Join("\r\n",st.Display.Parts.Select(p=>"Ability "+(p.Ability+1)+" · "+p.Id+" = "+p.At(n,st.Divisor[t]).ToString("G7",CultureInfo.InvariantCulture)+(p.Scaling!=0?" (can scale in a run)":""))),
                "Tier divisor "+st.Divisor[t]+". Single-affix price ceiling "+NumericPolicy.PriceBound(t,(int)Result["Rarity"],st.Cost[t],st.Gold)+" levels. Other modifiers share that budget."}));
        }
        string Changes()
        {
            if(original==null)return "New item.";
            var a=(JArray)original["Affixes"];var changes=new System.Collections.Generic.List<string>();
            foreach(var key in new[]{"TierIndex","Rarity"})if(!JToken.DeepEquals(original[key],Result[key])){
                Func<JToken,string> label=v=>key=="TierIndex"?((int)v+1).ToString():Catalog.Rarities[(int)v];
                changes.Add((key=="TierIndex"?"Tier":key)+"  "+label(original[key])+" → "+label(Result[key]));
            }
            foreach(var k in a.Concat(Affixes).Select(x=>(string)x["Code"]).Distinct()){
                var before=a.FirstOrDefault(x=>(string)x["Code"]==k);var after=Affixes.FirstOrDefault(x=>(string)x["Code"]==k);
                if(JToken.DeepEquals(before,after))continue;
                string name=db.Stats.TryGetValue(k,out var stat)?stat.Name:"Unrecognized modifier";
                Func<JToken,string> label=x=>x["Levels"]+" levels"+((bool)x["Enhanced"]?" (enhanced)":"");
                changes.Add(before==null?"Added "+name+" · "+label(after):after==null?"Removed "+name:"Changed "+name+" · "+label(before)+" → "+label(after));
            }
            return changes.Count==0?"No staged differences from the starting item.":string.Join("\r\n",changes);
        }
        void Accept()
        {
            Data.Require(!create || original!=null || bases.SelectedIndex>=0,"Choose an item base from the search results.");
            if(pendingStat && !IsFixed){
                hint.Text=SelectedStat==null?"Restore or discard the pending modifier input before reviewing the draft.":"Use Add or Update to apply the pending input before reviewing the draft.";
                return;
            }
            var warnings=Rules.Validate(db,Result);
            if(warnings.Count>0 && !UI.Confirm(this,string.Join(Environment.NewLine+Environment.NewLine,warnings.Take(8))+"\r\n\r\nStage this configuration?","Review item effects"))return;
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
