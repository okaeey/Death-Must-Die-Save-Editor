using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Globalization;
using System.Collections.Generic;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class Workshop:Form
    {
        readonly string work;
        string game,saves,preferred;
        bool configured;
        internal const string Release="1.0.2";
        Storage store;
        Catalog db;
        SaveDocument doc;
        string profile;
        readonly Label session=UI.Label("Experimental values on");
        readonly Label profileSummary=UI.Label("");
        bool refreshing;
        readonly ComboBox profiles=UI.Choose(142),equipment=UI.Choose(125);
        readonly ListBox locations=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true};
        readonly SplitContainer outerSplit=new SplitContainer{Dock=DockStyle.Fill,SplitterWidth=7,FixedPanel=FixedPanel.Panel1,AccessibleName="Resize locations and inventory workspace"};
        readonly TableLayoutPanel rail=UI.Stack();
        readonly ImageList equipmentIcons=WorkshopTheme.EquipmentIcons();
        Container displayedLocation;
        readonly TextBox filter=new TextBox {Width=160};
        readonly WorkshopTable inventory=UI.Table(("Item",190),("Class",68),("Type",66),("Rarity",68),("Tier",44),("Mods",52),("Slot",46));
        readonly Label status=UI.Label(""),version=UI.Label("");
        readonly ItemView preview=new ItemView("Selected item preview");
        readonly Button review;
        internal Workshop(string dataRoot=null,string gamePath=null,string savePath=null)
        {
            work=dataRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeathWorkshop");
            game=gamePath??Installation.DefaultGame;saves=savePath??Installation.DefaultSaves;
            if(gamePath==null && File.Exists(SettingsPath))try{var settings=Data.Object(File.ReadAllText(SettingsPath));game=Data.String(settings,"Game");saves=Data.String(settings,"Saves");preferred=(string)settings["Profile"];configured=preferred!=null;}catch{}
            UI.Style(this,"Death Workshop • Death Must Die inventory editor",1220,690);
            MinimumSize=new Size(880,540);
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var stack=UI.Stack();Controls.Add(stack);
            var head=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,ColumnCount=6,RowCount=1,Margin=Padding.Empty,Padding=new Padding(2,2,2,4)};
            head.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            for(int i=0;i<5;i++)head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var title=UI.Label("Death Workshop");title.Font=UI.Title;title.Margin=new Padding(4,0,14,2);title.Anchor=AnchorStyles.Left;
            version.Margin=new Padding(0,4,18,0);version.ForeColor=WorkshopTheme.Secondary;version.Anchor=AnchorStyles.Left;
            var profileLabel=UI.Label("Profile");profileLabel.Margin=new Padding(0,4,6,0);profileLabel.ForeColor=WorkshopTheme.Secondary;profileLabel.Anchor=AnchorStyles.Left;
            profiles.Margin=new Padding(0,3,12,0);profiles.Anchor=AnchorStyles.Left;
            session.ForeColor=UI.Pine;session.Visible=false;session.Margin=new Padding(4,4,4,0);session.Anchor=AnchorStyles.Left;
            head.Controls.Add(title,0,0);head.Controls.Add(version,1,0);head.Controls.Add(profileLabel,2,0);head.Controls.Add(profiles,3,0);head.Controls.Add(session,4,0);
            stack.Row(head);
            var aboutButton=UI.Button("About",Help);
            if(!SystemInformation.HighContrast){
                aboutButton.BackColor=UI.Paper;
                aboutButton.ForeColor=WorkshopTheme.Secondary;
                aboutButton.FlatAppearance.BorderColor=Color.FromArgb(62,68,78);
            }
            Func<Control> divider=()=>new Panel{Width=1,Height=22,BackColor=WorkshopTheme.Edge,Margin=new Padding(6,7,6,4)};
            var tools=UI.Bar();tools.Controls.AddRange(new Control[]{
                UI.Button("Generate item…",()=>Editor(true),true),
                UI.Button("Open preset…",Import),
                UI.Button("Gold & achievements…",EditProfile),
                divider(),
                UI.Button("Game & saves…",Folders),
                UI.Button("Backups…",Backups),
                UI.Button("Reload",()=>{if(Discard())Connect();}),
                divider(),
                UI.Button("Diagnostics…",Diagnostics),
                aboutButton
            });stack.Row(tools);
            profileSummary.AccessibleName="Profile gold and achievements summary";
            profileSummary.ForeColor=WorkshopTheme.Secondary;
            profileSummary.Margin=new Padding(6,2,6,4);
            profileSummary.Visible=false;
            stack.Row(profileSummary);
            rail.AutoScroll=false;rail.Padding=new Padding(0,0,4,0);
            rail.Row(UI.Heading("Locations"));rail.Row(locations,true);
            outerSplit.Panel1.Controls.Add(rail);
            var workspace=UI.Stack();workspace.AutoScroll=false;workspace.Padding=new Padding(4,0,0,0);
            var find=UI.Search("Search &inventory",filter);workspace.Row(find);
            var filters=UI.Bar();filters.Controls.AddRange(new Control[]{UI.Label("Equipment slot"),equipment});workspace.Row(filters);
            UI.Items(equipment,new[]{"All slots"}.Concat(Catalog.Types).ToArray());
            equipment.AccessibleName="Filter inventory by equipment slot";equipment.SelectedIndexChanged+=(s,e)=>ShowItems();
            outerSplit.Panel2.Controls.Add(workspace);stack.Row(outerSplit,true);
            inventory.SmallImageList=equipmentIcons;Disposed+=(s,e)=>equipmentIcons.Dispose();
            var browser=new SplitContainer{Dock=DockStyle.Fill,SplitterWidth=7,AccessibleName="Resize inventory and item preview"};
            var itemList=UI.Stack();itemList.AutoScroll=false;itemList.Padding=new Padding(3,0,4,3);
            itemList.Row(UI.Heading("Items in this location"));itemList.Row(inventory,true);
            var selectedItem=UI.Stack();selectedItem.AutoScroll=false;selectedItem.Padding=new Padding(7,0,4,3);
            selectedItem.Row(UI.Heading("Item preview"));selectedItem.Row(preview,true);
            browser.Panel1.Controls.Add(itemList);browser.Panel2.Controls.Add(selectedItem);workspace.Row(browser,true);
            Shown+=(s,e)=>{
                UpdateLocationsWidth();
                if(browser.Width>520){
                    browser.Panel1MinSize=280;browser.Panel2MinSize=220;
                    browser.SplitterDistance=Math.Max(browser.Panel1MinSize,Math.Min(browser.Width-250,browser.Width*63/100));
                }
                FitInventoryColumns();
            };
            inventory.ClientSizeChanged+=(s,e)=>FitInventoryColumns();
            inventory.ShowItemToolTips=true;
            profiles.AccessibleName="Active save profile";locations.AccessibleName="Inventory or stash location";filter.AccessibleName="Search inventory";inventory.AccessibleName="Items in the active location";preview.AccessibleName="Selected item preview";
            inventory.SelectedIndexChanged+=(s,e)=>ShowPreview();
            var row=UI.Bar();row.Controls.AddRange(new Control[]{UI.Button("Edit item…",()=>Editor(false)),UI.Button("Duplicate / template…",Template),UI.Button("Technical item data…",Inspect),UI.Button("Revert item",()=>{int i=Selected();doc.Revert(Data.Id(LocationSelected.Slots[i]["Id"]));ShowItems();}),UI.Button("Delete…",Delete)});
            stack.Row(row);
            var commit=UI.Bar();review=UI.Button("Review & save…",Review,true);commit.Controls.AddRange(new Control[]{review,UI.Button("Discard staged changes",()=>{if(doc!=null && doc.HasStagedChanges && Discard())Open(profile);})});stack.Row(commit);
            status.MaximumSize=new Size(1100,0);SizeChanged+=(s,e)=>status.MaximumSize=new Size(Math.Max(400,ClientSize.Width-40),0);stack.Row(status);
            locations.SelectedIndexChanged+=(s,e)=>ShowItems();filter.TextChanged+=(s,e)=>ShowItems();inventory.DoubleClick+=(s,e)=>UI.Guard(()=>Editor(false));
            profiles.SelectedIndexChanged+=(s,e)=>{if(refreshing || !(profiles.SelectedItem is string name) || name==profile)return;
                if(Discard())UI.Guard(()=>{Open(name);if(doc!=null){preferred=name;Remember();}});else{refreshing=true;profiles.SelectedItem=profile;refreshing=false;}};
            FormClosing+=(s,e)=>{if(!Discard())e.Cancel=true;};
            if(gamePath!=null || configured)Connect();else{status.Text="Choose the game and save profile to begin.";Shown+=(s,e)=>Folders();}
        }
        string SettingsPath=>Path.Combine(work,"folders.json");
        string Presets=>Path.Combine(work,"Presets");
        Container LocationSelected=>locations.SelectedItem as Container;
        bool Discard()=>doc==null || !doc.HasStagedChanges || UI.Confirm(this,"Discard all "+doc.TotalStagedOperations+" staged operations?","Discard changes");
        internal void SyncExperimentalBadge(){session.Visible=db!=null && db.AllowExperimental;}
        void SyncProfileSummary()
        {
            if(doc==null || db==null){profileSummary.Text="";profileSummary.Visible=false;return;}
            string goldText="Gold: "+doc.Gold.ToString("N0",CultureInfo.InvariantCulture)+(doc.GoldChanged?" (staged)":"");
            int unlocked=doc.UnlockedAchievementCount(db);
            int achChanged=doc.StagedAchievementCount;
            string achText="Achievements: "+unlocked+" / "+db.Achievements.Count+(achChanged>0?" ("+achChanged+" changed)":"");
            profileSummary.Text=goldText+"   \u00B7   "+achText;
            profileSummary.ForeColor=(doc.GoldChanged || achChanged>0)?UI.Pine:WorkshopTheme.Secondary;
            profileSummary.Visible=true;
        }
        void EditProfile()
        {
            Ready();
            using(var f=new ProfileDialog(db,doc,ConfirmExperimental,SyncExperimentalBadge)){
                var result=f.ShowDialog(this);
                SyncExperimentalBadge();
                if(result!=DialogResult.OK)return;
                SyncProfileSummary();
                ShowItems();
            }
        }
        void Connect()
        {
            bool keepExperimental=db!=null && db.AllowExperimental;
            doc=null;db=null;profile=null;refreshing=true;locations.Items.Clear();profiles.Items.Clear();inventory.Items.Clear();preview.Clear();review.Enabled=false;SyncProfileSummary();
            try{
                store=new Storage(saves,work);db=new Catalog(new Installation(game));db.AllowExperimental=keepExperimental;
                version.Text=Release+"   |   Death Must Die "+Installation.Product+"   ·   Build "+Installation.Build;
                var available=store.Profiles().Cast<object>().ToArray();UI.Items(profiles,available,preferred);
                if(available.Length>1 && !available.Contains(preferred))profiles.SelectedIndex=-1;
                if(profiles.SelectedItem is string name)Open(name);
                else status.Text=available.Length>0?"Choose a profile above to open its inventory.":"No active slots found. Choose your Saves folder or open Backups.";
            }catch(Exception e){status.Text=UI.Message(e);version.Text=db==null?"Compatibility check required":"Save unavailable";}finally{refreshing=false;SyncExperimentalBadge();}
        }
        void UpdateLocationsWidth()
        {
            if(outerSplit.Width<420)return;
            float scale=Math.Max(1f,DeviceDpi/96f);
            int minW=(int)Math.Round(232*scale);
            int maxW=(int)Math.Round(360*scale);
            int maxText=0;
            var samples=locations.Items.Cast<object>().Select(x=>locations.GetItemText(x))
                .Concat(new[]{"Chest 4 · Page 9  ·  40 free","Sorceress (Merris) · Legacy equipment"});
            foreach(var label in samples)
                maxText=Math.Max(maxText,TextRenderer.MeasureText(label,locations.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width);
            int chrome=SystemInformation.VerticalScrollBarWidth+rail.Padding.Horizontal+locations.Margin.Horizontal+(int)Math.Round(22*scale);
            int desired=Math.Max(minW,Math.Min(maxW,maxText+chrome));
            int limit=Math.Max(minW,outerSplit.Width-(int)Math.Round(560*scale));
            outerSplit.Panel1MinSize=Math.Min(minW,outerSplit.Width/3);
            outerSplit.Panel2MinSize=Math.Min(480,outerSplit.Width/2);
            outerSplit.SplitterDistance=Math.Max(outerSplit.Panel1MinSize,Math.Min(desired,limit));
        }
        void FitInventoryColumns()
        {
            int available=inventory.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4;
            if(available<=0 || inventory.Columns.Count<7)return;
            float scale=Math.Max(1f,DeviceDpi/96f);
            int pad=(int)Math.Round(16*scale);
            int Measure(string header,string sample)=>Math.Max(
                TextRenderer.MeasureText(header,inventory.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width,
                TextRenderer.MeasureText(sample,inventory.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width)+pad;
            int wClass=Measure("Class","Medium");
            int wType=Measure("Type","Weapon");
            int wRarity=Measure("Rarity","Immortal");
            int wTier=Measure("Tier","5");
            int wMods=Measure("Mods","99");
            int wSlot=Measure("Slot","40");
            int fixedSum=wClass+wType+wRarity+wTier+wMods+wSlot;
            int minItem=(int)Math.Round(140*scale);
            if(available<fixedSum+minItem){
                int hPad=(int)Math.Round(12*scale);
                int H(string text)=>TextRenderer.MeasureText(text,inventory.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width+hPad;
                wClass=Math.Max(H("Class"),Math.Min(wClass,available*13/100));
                wType=Math.Max(H("Type"),Math.Min(wType,available*13/100));
                wRarity=Math.Max(H("Rarity"),Math.Min(wRarity,available*14/100));
                wTier=Math.Max(H("Tier"),Math.Min(wTier,available*9/100));
                wMods=Math.Max(H("Mods"),Math.Min(wMods,available*10/100));
                wSlot=Math.Max(H("Slot"),Math.Min(wSlot,available*9/100));
                fixedSum=wClass+wType+wRarity+wTier+wMods+wSlot;
            }
            int wItem=Math.Max(100,available-fixedSum);
            int extra=available-fixedSum-minItem;
            if(extra>120){
                int bump=Math.Min((int)Math.Round(24*scale),extra/12);
                wClass+=bump;wType+=bump/2;wRarity+=bump/2;
                wItem=Math.Max(minItem,available-(wClass+wType+wRarity+wTier+wMods+wSlot));
            }
            inventory.SetColumnWidths(wItem,wClass,wType,wRarity,wTier,wMods,wSlot);
        }
        void Open(string name)
        {
            doc=null;profile=name;locations.Items.Clear();inventory.Items.Clear();preview.Clear();review.Enabled=false;SyncProfileSummary();
            try{doc=SaveDocument.Open(store.Slot(name));db?.LocalizeContainers(doc);UI.Items(locations,doc.Containers.Cast<object>().ToArray(),doc.Containers.FirstOrDefault());UpdateLocationsWidth();SyncProfileSummary();ShowItems();}
            catch(Exception e){status.Text="Slot unavailable. "+UI.Message(e);}
        }
        void ShowItems()
        {
            var savedContainer=LocationSelected;
            int? oldSlot=ReferenceEquals(displayedLocation,savedContainer) && inventory.SelectedItems.Count==1?(int?)inventory.SelectedItems[0].Tag:null;
            displayedLocation=savedContainer;
            inventory.BeginUpdate();inventory.Items.Clear();
            try{
                if(doc==null || LocationSelected==null)return;var c=LocationSelected;
                for(int i=0;i<c.Slots.Count;i++){
                    var item=doc.At(c,i);if(item==null)continue;
                    string subtype=(string)item["SubtypeCode"];string name=db.Name(item);
                    string equipCol=db.EquipColumn(item),equipSummary=db.EquipSummary(item);
                    if((name+" "+subtype+" "+item["Code"]+" "+equipCol+" "+equipSummary).IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
                    int type=(int)item["Type"],rarity=(int)item["Rarity"];
                    if(equipment.SelectedIndex>0 && type!=equipment.SelectedIndex-1)continue;
                    string typeText=PlayerText.Type(type),rarityText=PlayerText.Rarity(rarity),tierText=((int)item["TierIndex"]+1).ToString();
                    var r=new ListViewItem(new[]{name,equipCol,typeText,rarityText,tierText,((JArray)item["Affixes"]).Count.ToString(),(i+1).ToString()}){
                        Tag=i,ImageIndex=type>=0&&type<Catalog.Types.Length?type:-1,ForeColor=WorkshopTheme.Rarity(rarity)
                    };
                    r.ToolTipText=name+" · "+typeText+" · "+rarityText+" · Tier "+tierText+" · Equip: "+equipSummary;
                    inventory.Items.Add(r);
                }
                status.Text=c.Label+"   ·   "+(c.Slots.Count-c.Free)+" / "+c.Slots.Count+" occupied   ·   "+doc.TotalStagedOperations+" staged operation(s)";
                if(c.Writable && c.Free==0)status.Text+="   ·   Full. Choose a stash page when inserting.";
                review.Enabled=doc.HasStagedChanges;
                SyncProfileSummary();
                if(inventory.Items.Count>0)(inventory.Items.Cast<ListViewItem>().FirstOrDefault(i=>(int)i.Tag==oldSlot)??inventory.Items[0]).Selected=true;
                ShowPreview();
                if(inventory.Items.Count==0 && filter.TextLength>0)preview.Text="No matching items. Try another search or clear the filter.";
            }finally{inventory.EndUpdate();}
        }
        void ShowPreview()
        {
            var container=LocationSelected;
            preview.ShowItem(db,doc==null || container==null || inventory.SelectedItems.Count==0?
                null:doc.At(container,(int)inventory.SelectedItems[0].Tag));
        }
        void Diagnostics()
        {
            var lines=new List<string>{"Death Workshop "+Release,"Supported product "+Installation.Product+" • Steam "+Installation.Build+" • schema 10",
                "Game: "+game,"Saves: "+saves,"Workshop data: "+work,"","Active slot: "+(profile??"none"),"Status: "+status.Text};
            if(db!=null){lines.Add("Catalog: "+db.Bases.Count+" item definitions, "+db.Stats.Count+" affixes, "+db.Achievements.Count+" achievements");}
            if(doc!=null){
                lines.Add("Current slot bytes: "+doc.Original.Length+" • SHA-256 "+doc.Fingerprint);
                lines.Add("Player repository: "+doc.Entries.Count+" items, "+doc.Containers.Count+" nonempty-size containers");
                if(db!=null)lines.Add("Profile: Gold "+doc.Gold.ToString("N0",CultureInfo.InvariantCulture)+" • Achievements "+doc.UnlockedAchievementCount(db)+" / "+db.Achievements.Count);
            }
            lines.Add("");foreach(var expected in Installation.Fingerprints){
                string path=Path.Combine(game,"Death Must Die_Data",expected.Key);lines.Add(expected.Key+"   "+(File.Exists(path)?Data.FileHash(path):"missing"));
            }
            UI.View(this,"Compatibility diagnostics",string.Join("\r\n",lines));
        }
        void Ready(){Data.Require(db!=null && doc!=null,"Open a supported game and save profile first.");}
        int Selected(){Ready();Data.Require(inventory.SelectedItems.Count>0,"Select an inventory item first.");return (int)inventory.SelectedItems[0].Tag;}
        void Inspect(){int index=Selected();var c=LocationSelected;UI.View(this,c.Label+" · Slot "+(index+1),doc.At(c,index).ToString());}
        void Editor(bool create)
        {
            Ready();int i=create?-1:Selected();var c=LocationSelected;var item=create?null:doc.At(c,i);
            if(!create && !db.Bases.ContainsKey((string)item["SubtypeCode"])){Inspect();return;}
            using(var f=new ItemDialog(db,item,create,Presets,saves,ConfirmExperimental,SyncExperimentalBadge)){
                var result=f.ShowDialog(this);
                SyncExperimentalBadge();
                if(result!=DialogResult.OK)return;
                if(create)Destination(f.Result);else if(!(bool)item["IsUnique"]){doc.Edit(db,Data.Id(c.Slots[i]["Id"]),f.Result);ShowItems();}
            }
        }
        void Template(){var item=doc.At(LocationSelected,Selected());ConfigureCopy(item,true);}
        void ConfigureCopy(JObject item,bool duplicate=false)
        {
            using(var f=new ItemDialog(db,item,true,Presets,saves,ConfirmExperimental,SyncExperimentalBadge)){
                var result=f.ShowDialog(this);
                SyncExperimentalBadge();
                if(result==DialogResult.OK)Destination(f.Result,duplicate);
            }
        }
        internal JObject ImportPresetObject(JObject preset,Func<bool> confirmExperimental=null)
        {
            try{return Rules.Import(db,preset);}
            catch(InvalidDataException) when(db!=null && !db.AllowExperimental && NeedsExperimental(db,preset)){
                var prompt=confirmExperimental??(()=>ConfirmExperimental(this));
                if(!prompt())return null;
                db.AllowExperimental=true;
                SyncExperimentalBadge();
                return Rules.Import(db,preset);
            }
        }
        static bool NeedsExperimental(Catalog catalog,JObject preset)
        {
            bool saved=catalog.AllowExperimental;
            try{catalog.AllowExperimental=true;Rules.Import(catalog,preset);return true;}
            catch(InvalidDataException){return false;}
            finally{catalog.AllowExperimental=saved;}
        }
        void Import()
        {
            Ready();Directory.CreateDirectory(Presets);
            using(var f=new OpenFileDialog{InitialDirectory=Presets,Filter="Workshop presets (*.dmditem)|*.dmditem|JSON (*.json)|*.json"})
                if(f.ShowDialog(this)==DialogResult.OK){
                    var item=ImportPresetObject(Data.Object(Data.Utf8.GetString(Data.LimitedRead(f.FileName,1024*1024))));
                    if(item!=null)ConfigureCopy(item);
                }
        }
        void Destination(JObject item,bool duplicate=false)
        {
            var targets=doc.Containers.Where(x=>x.Writable && x.Free>0).ToArray();Data.Require(targets.Length>0,"All backpack and stash slots are full.");
            using(var f=new Form()){
                UI.Style(f,"Insert "+db.Name(item),610,260);var s=UI.Stack();f.Controls.Add(s);s.Row(UI.Heading("Choose where to put the item"));var destNote=UI.Label("Changes go to your draft for "+profile+". Open Review & save from the main window to write them.");destNote.UseMnemonic=false;s.Row(destNote);
                var choose=UI.Choose(420);UI.Items(choose,targets.Cast<object>().ToArray(),LocationSelected);s.Row(choose);
                var count=new NumericUpDown{Minimum=1,Maximum=((Container)choose.SelectedItem).Free,Value=1,Width=80};
                choose.SelectedIndexChanged+=(a,b)=>{count.Maximum=((Container)choose.SelectedItem).Free;};
                var line=UI.Bar();line.Controls.AddRange(new Control[]{UI.Label("Quantity"),count});s.Row(line);
                var buttons=UI.Bar();buttons.Controls.Add(UI.Button("Add to inventory draft",()=>f.DialogResult=DialogResult.OK,true));buttons.Controls.Add(UI.Button("Cancel",f.Close));s.Row(buttons);
                if(f.ShowDialog(this)==DialogResult.OK){var target=(Container)choose.SelectedItem;doc.Insert(db,target,item,(int)count.Value,duplicate);locations.SelectedItem=target;ShowItems();}
            }
        }
        void Delete()
        {
            int i=Selected();var c=LocationSelected;
            if(UI.Confirm(this,"Stage deletion of "+db.Name(doc.At(c,i))+" from "+c.Name+", slot "+(i+1)+"?","Delete item")){doc.Delete(db,c,i);ShowItems();}
        }
        void Review()
        {
            Ready();
            var reviewed=new ReviewedWrite(doc,profile);
            using(var form=new ReviewDialog(db,reviewed)){
                if(form.ShowDialog(this)!=DialogResult.OK)return;
                var name=LocationSelected?.Name;
                store.Commit(db,profile,doc,reviewed);
                Open(profile);
                locations.SelectedItem=doc.Containers.FirstOrDefault(x=>x.Name==name)??doc.Containers.First();
                ShowItems();status.Text="Applied and verified. "+status.Text;
            }
        }
        void Remember()
        {
            Directory.CreateDirectory(work);
            string tmp=Path.Combine(work,Guid.NewGuid().ToString("N")+".tmp");
            try{
                File.WriteAllText(tmp,Data.Json(new JObject{["Game"]=game,["Saves"]=saves,["Profile"]=preferred}),Data.Utf8);
                if(File.Exists(SettingsPath))File.Replace(tmp,SettingsPath,null);else File.Move(tmp,SettingsPath);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        void Folders()
        {
            if(!Discard())return;
            using(var f=new SetupDialog(game,saves,preferred,work)){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                game=f.Game;saves=f.Saves;preferred=f.Profile;Remember();Connect();
            }
        }
        internal static bool ConfirmExperimental(IWin32Window owner)
        {
            using(var dialog=new Form()){
                UI.Style(dialog,"Experimental stat values",670,475);
                var layout=UI.Stack();dialog.Controls.Add(layout);
                layout.Row(UI.Heading("Experimental stat values"));
                var body=UI.TextView();
                body.Text="Some modifiers have a higher tested numerical ceiling. Experimental mode enables only those extra values for this session. The modifier preview shows its standard and experimental ranges. Modifiers with fixed parameters or a restricted set of supported levels may have the same limits in both modes.\r\n\r\n"+
                    "The editor still checks positive whole stored levels, supported definitions, unique templates and total item-price arithmetic. Save verification, automatic backups and stale-save protection continue to apply.\r\n\r\n"+
                    "Large values can increase casts, projectiles, summons or other work. Combinations can cause unintended gameplay, slowdown or crashes. Keep backups when trying values beyond the standard range.\r\n\r\n"+
                    "Uncheck Allow experimental values under Advanced modifier settings to return to the standard limits. The option starts off when you reopen the application.";
                layout.Row(body,true);
                var actions=UI.Bar();layout.Row(actions);
                var close=UI.Button("Keep standard limits",()=>dialog.DialogResult=DialogResult.Cancel);
                actions.Controls.Add(UI.Button("Enable for this session",()=>dialog.DialogResult=DialogResult.OK,true));
                actions.Controls.Add(close);dialog.CancelButton=close;dialog.AcceptButton=close;
                dialog.Shown+=(s,e)=>{close.Focus();body.SelectionLength=0;body.SelectionStart=0;};
                return dialog.ShowDialog(owner)==DialogResult.OK;
            }
        }
        void Help()
        {
            UI.View(this,"About Death Workshop","Death Workshop "+Release+"\r\nUnofficial community tool for Death Must Die "+Installation.Product+".\r\n\r\nGenerate or edit items, or open Gold & achievements to adjust profile gold and local achievement progress. Choose a destination with free space for new items, then open Review & save to inspect your staged changes before writing to disk.\r\n\r\nAn affix is one saved modifier. A named effect can contribute several abilities. Base modifiers and class restrictions come from the template. The game chooses naming prefixes and suffixes. True uniques use fixed templates.\r\n\r\nUse the inline Desired bonus field to specify an item contribution. Other equipment, talents and temporary effects change character totals. Advanced settings show definition budgets. A definition budget alone does not establish normal drop eligibility. Experimental limits require session confirmation.\r\n\r\nBackups lets you recover one slot from a verified snapshot. Close the game and wait for Steam Cloud before changing progress. All operations run locally.");
        }
        void Backups()
        {
            Data.Require(store!=null && Directory.Exists(store.Saves),"Select a save folder first.");
            using(var f=new Form()){
                UI.Style(f,"Backups and recovery",790,430);var s=UI.Stack();f.Controls.Add(s);
                s.Row(UI.Heading("Restore from a verified backup"));s.Row(UI.Label("Choose a backup below, then select the active profile to restore."));
                var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};s.Row(list,true);var slots=UI.Choose(160);list.AccessibleName="Verified backups";slots.AccessibleName="Profile to restore";
                string[] paths=null;
                Action reload=()=>{paths=store.Available().ToArray();list.Items.Clear();foreach(var p in paths)list.Items.Add(store.Describe(p));if(paths.Length>0)list.SelectedIndex=0;};
                list.SelectedIndexChanged+=(a,b)=>{
                    slots.Items.Clear();if(list.SelectedIndex<0)return;
                    var available=Directory.GetFiles(Path.Combine(paths[list.SelectedIndex],"files"),"Slot_*.sav").Select(Path.GetFileName).OrderBy(x=>x).Cast<object>().ToArray();
                    UI.Items(slots,available,profile);
                    if(available.Length>1 && !available.Contains(profile))slots.SelectedIndex=-1;
                };
                reload();var bar=UI.Bar();bar.Controls.Add(UI.Button("Create backup",()=>{store.Snapshot("Manual backup");reload();}));bar.Controls.Add(UI.Label("Profile"));bar.Controls.Add(slots);
                bar.Controls.Add(UI.Button("Restore slot…",()=>{Data.Require(slots.SelectedItem is string && list.SelectedIndex>=0,"Choose a backup and slot.");
                    string name=(string)slots.SelectedItem;if(!UI.Confirm(f,"Replace "+name+" with the selected snapshot? The current folder will be backed up first. Staged changes will be discarded.","Restore saved progress"))return;
                    Data.Require(db!=null,"Restoration requires a compatible installation.");store.Restore(db.Install,name,paths[list.SelectedIndex]);f.DialogResult=DialogResult.OK;},true));s.Row(bar);
                if(f.ShowDialog(this)==DialogResult.OK)Connect();
            }
        }
    }
    internal static class Program
    {
        [STAThread] static void Main(string[] args)
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException+=(s,e)=>MessageBox.Show(e.Exception.Message,"Death Workshop");
            string settings=null;
            if(args.Length!=0){
                if(args.Length!=2 || args[0]!="--settings-folder" || !Path.IsPathRooted(args[1])){MessageBox.Show("Choose an absolute directory with --settings-folder, or start without arguments.","Death Workshop");return;}
                settings=Path.GetFullPath(args[1]);
            }
            Application.Run(new Workshop(settings));
        }
    }
}
