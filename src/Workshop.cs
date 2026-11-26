using System;
using System.IO;
using System.Linq;
using System.Drawing;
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
        internal const string Release="1.0.0";
        Storage store;
        Catalog db;
        SaveDocument doc;
        string profile;
        readonly CheckBox experimental=new CheckBox{Text="Allow experimental stat values",AutoSize=true,Margin=new Padding(12,14,5,2)};
        bool refreshing;
        readonly ComboBox profiles=UI.Choose(134),locations=UI.Choose(267);
        readonly TextBox filter=new TextBox {Width=160};
        readonly ListView inventory=UI.Table(("Slot",53),("Item",230),("Slot type",75),("Rarity",70),("Tier",43),("Mods",48));
        readonly Label status=UI.Label(""),version=UI.Label("");
        readonly TextBox preview=UI.TextView();
        readonly Button review;
        internal Workshop(string dataRoot=null,string gamePath=null,string savePath=null)
        {
            work=dataRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeathWorkshop");
            game=gamePath??Installation.DefaultGame;saves=savePath??Installation.DefaultSaves;
            if(gamePath==null && File.Exists(SettingsPath))try{var settings=Data.Object(File.ReadAllText(SettingsPath));game=Data.String(settings,"Game");saves=Data.String(settings,"Saves");preferred=(string)settings["Profile"];configured=preferred!=null;}catch{}
            UI.Style(this,"Death Workshop • Death Must Die inventory editor",1000,663);
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var stack=UI.Stack();Controls.Add(stack);
            var head=UI.Bar();var title=UI.Label("Death Workshop");title.Font=UI.Title;head.Controls.Add(title);
            version.Margin=new Padding(10,18,0,0);head.Controls.Add(version);head.Controls.Add(experimental);
            head.Controls.Add(UI.Button("About experimental values",()=>ShowExperimental(false)));
            experimental.CheckedChanged+=(s,e)=>{
                if(experimental.Checked && !ShowExperimental(true)){experimental.Checked=false;return;}
                if(db!=null)db.AllowExperimental=experimental.Checked;
            };
            stack.Row(head);
            var tools=UI.Bar();tools.Controls.AddRange(new Control[]{UI.Button("Generate item…",()=>Editor(true),true),UI.Button("Open preset…",Import),
                UI.Button("Backups…",Backups),UI.Button("Game and saves",Folders),UI.Button("Help",Help),UI.Button("Diagnostics…",Diagnostics),UI.Button("Reload",()=>{if(Discard())Connect();})});stack.Row(tools);
            var nav=UI.Bar();nav.Controls.AddRange(new Control[]{UI.Label("Save profile"),profiles,UI.Label("Inventory or stash"),locations});stack.Row(nav);stack.Row(UI.Search("Search &inventory",filter));
            var browser=new SplitContainer{Dock=DockStyle.Fill,SplitterWidth=7,AccessibleName="Resize inventory and item preview"};
            var itemList=UI.Stack();itemList.AutoScroll=false;itemList.Padding=new Padding(3,0,4,3);
            itemList.Row(UI.Heading("Items in this location"));itemList.Row(inventory,true);
            var selectedItem=UI.Stack();selectedItem.AutoScroll=false;selectedItem.Padding=new Padding(7,0,4,3);
            selectedItem.Row(UI.Heading("Item preview"));selectedItem.Row(preview,true);
            browser.Panel1.Controls.Add(itemList);browser.Panel2.Controls.Add(selectedItem);stack.Row(browser,true);
            Shown+=(s,e)=>{if(browser.Width>580){browser.Panel1MinSize=250;browser.Panel2MinSize=230;browser.SplitterDistance=browser.Width*62/100;}};
            inventory.ClientSizeChanged+=(s,e)=>{
                var fixedWidth=inventory.Columns.Cast<ColumnHeader>().Where(c=>c.Index!=1).Sum(c=>c.Width);
                inventory.Columns[1].Width=Math.Max(130,inventory.ClientSize.Width-fixedWidth-SystemInformation.VerticalScrollBarWidth-4);
            };
            inventory.ShowItemToolTips=true;
            profiles.AccessibleName="Active save profile";locations.AccessibleName="Inventory or stash location";filter.AccessibleName="Search inventory";inventory.AccessibleName="Items in the active location";preview.AccessibleName="Selected item preview";
            inventory.SelectedIndexChanged+=(s,e)=>ShowPreview();
            var row=UI.Bar();row.Controls.AddRange(new Control[]{UI.Button("Edit item…",()=>Editor(false)),UI.Button("Duplicate / template…",Template),UI.Button("Technical item data…",Inspect),UI.Button("Revert item",()=>{int i=Selected();doc.Revert(Data.Id(LocationSelected.Slots[i]["Id"]));ShowItems();}),UI.Button("Delete…",Delete)});
            stack.Row(row);
            var commit=UI.Bar();review=UI.Button("Review & apply…",Review,true);commit.Controls.AddRange(new Control[]{review,UI.Button("Discard staged changes",()=>{if(doc!=null && doc.Changes.Count>0 && Discard())Open(profile);})});stack.Row(commit);
            status.MaximumSize=new Size(910,0);stack.Row(status);
            locations.SelectedIndexChanged+=(s,e)=>ShowItems();filter.TextChanged+=(s,e)=>ShowItems();inventory.DoubleClick+=(s,e)=>UI.Guard(()=>Editor(false));
            profiles.SelectedIndexChanged+=(s,e)=>{if(refreshing || !(profiles.SelectedItem is string name) || name==profile)return;
                if(Discard())UI.Guard(()=>{Open(name);if(doc!=null){preferred=name;Remember();}});else{refreshing=true;profiles.SelectedItem=profile;refreshing=false;}};
            FormClosing+=(s,e)=>{if(!Discard())e.Cancel=true;};
            if(gamePath!=null || configured)Connect();else{status.Text="Choose the game and save profile to begin.";Shown+=(s,e)=>Folders();}
        }
        string SettingsPath=>Path.Combine(work,"folders.json");
        string Presets=>Path.Combine(work,"Presets");
        Container LocationSelected=>locations.SelectedItem as Container;
        bool Discard()=>doc==null || doc.Changes.Count==0 || UI.Confirm(this,"Discard all "+doc.Changes.Count+" staged operations?","Discard changes");
        void Connect()
        {
            doc=null;db=null;profile=null;refreshing=true;locations.Items.Clear();profiles.Items.Clear();inventory.Items.Clear();preview.Clear();review.Enabled=false;
            try{
                store=new Storage(saves,work);db=new Catalog(new Installation(game));db.AllowExperimental=experimental.Checked;
                version.Text=Release+"   |   Death Must Die "+Installation.Product+"   ·   Build "+Installation.Build;
                var available=store.Profiles().Cast<object>().ToArray();UI.Items(profiles,available,preferred);
                if(available.Length>1 && !available.Contains(preferred))profiles.SelectedIndex=-1;
                if(profiles.SelectedItem is string name)Open(name);
                else status.Text=available.Length>0?"Choose a profile above to open its inventory.":"No active slots found. Choose your Saves folder or open Backups.";
            }catch(Exception e){status.Text=UI.Message(e);version.Text=db==null?"Compatibility check required":"Save unavailable";}finally{refreshing=false;}
        }
        void Open(string name)
        {
            doc=null;profile=name;locations.Items.Clear();inventory.Items.Clear();preview.Clear();review.Enabled=false;
            try{doc=SaveDocument.Open(store.Slot(name));UI.Items(locations,doc.Containers.Cast<object>().ToArray());ShowItems();}
            catch(Exception e){status.Text="Slot unavailable. "+UI.Message(e);}
        }
        void ShowItems()
        {
            inventory.BeginUpdate();inventory.Items.Clear();
            try{
                if(doc==null || LocationSelected==null)return;var c=LocationSelected;
                for(int i=0;i<c.Slots.Count;i++){
                    var item=doc.At(c,i);if(item==null)continue;
                    string subtype=(string)item["SubtypeCode"];string name=db.Name(item);
                    if((name+" "+subtype+" "+item["Code"]).IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
                    int type=(int)item["Type"],rarity=(int)item["Rarity"];
                    var r=new ListViewItem(new[]{(i+1).ToString(),name,type>=0&&type<11?Catalog.Types[type]:"Unknown",rarity>=0 && rarity<6?Catalog.Rarities[rarity]:"Unknown",
                        ((int)item["TierIndex"]+1).ToString(),((JArray)item["Affixes"]).Count.ToString()}){Tag=i};
                    r.ToolTipText=name+" · "+r.SubItems[2].Text+" · "+r.SubItems[3].Text+" · Tier "+r.SubItems[4].Text;
                    if((bool)item["IsUnique"])r.ForeColor=Color.FromArgb(122,72,21);inventory.Items.Add(r);
                }
                status.Text=c.Name+"   ·   "+(c.Slots.Count-c.Free)+" / "+c.Slots.Count+" occupied   ·   "+doc.Changes.Count+" staged operation(s)";
                if(c.Writable && c.Free==0)status.Text+="   ·   Full. Choose a stash page when inserting.";
                review.Enabled=doc.Changes.Count>0;if(inventory.Items.Count>0)inventory.Items[0].Selected=true;ShowPreview();
                if(inventory.Items.Count==0 && filter.TextLength>0)preview.Text="No matching items. Try another search or clear the filter.";
            }finally{inventory.EndUpdate();}
        }
        void ShowPreview()
        {
            if(doc==null || LocationSelected==null || inventory.SelectedItems.Count==0){preview.Text="Select an item to inspect its properties.";return;}
            var item=doc.At(LocationSelected,(int)inventory.SelectedItems[0].Tag);if(item==null){preview.Clear();return;}
            int tier=(int)item["TierIndex"];
            var lines=new List<string>{db.Name(item),"",((bool)item["IsUnique"]?"Unique • ":"")+"Tier "+(tier+1)+" · "+Catalog.Rarities[(int)item["Rarity"]]+" · "+Catalog.Types[(int)item["Type"]],"Item contributions","",};
            foreach(var aff in Data.Array(item,"Affixes")){
                string code=(string)aff["Code"];int level=(int)aff["Levels"];
                if(db.Stats.TryGetValue(code,out var st) && tier>=0 && tier<5)lines.Add(st.Name+"\r\n"+st.Display.Render(st,level,tier)+"\r\n");
                else lines.Add(code+"   ·   "+level+" levels");
            }
            preview.Lines=lines.ToArray();
        }
        void Diagnostics()
        {
            var lines=new List<string>{"Death Workshop "+Release,"Supported product "+Installation.Product+" • Steam "+Installation.Build+" • schema 10",
                "Game: "+game,"Saves: "+saves,"Workshop data: "+work,"","Active slot: "+(profile??"none"),"Status: "+status.Text};
            if(db!=null){lines.Add("Catalog: "+db.Bases.Count+" item definitions, "+db.Stats.Count+" affixes");}
            if(doc!=null){lines.Add("Current slot bytes: "+doc.Original.Length+" • SHA-256 "+doc.Fingerprint);lines.Add("Player repository: "+doc.Entries.Count+" items, "+doc.Containers.Count+" nonempty-size containers");}
            lines.Add("");foreach(var expected in Installation.Fingerprints){
                string path=Path.Combine(game,"Death Must Die_Data",expected.Key);lines.Add(expected.Key+"   "+(File.Exists(path)?Data.FileHash(path):"missing"));
            }
            UI.View(this,"Compatibility diagnostics",string.Join("\r\n",lines));
        }
        void Ready(){Data.Require(db!=null && doc!=null,"Open a supported game and save profile first.");}
        int Selected(){Ready();Data.Require(inventory.SelectedItems.Count>0,"Select an inventory item first.");return (int)inventory.SelectedItems[0].Tag;}
        void Inspect(){int index=Selected();var c=LocationSelected;UI.View(this,c.Name+" · Slot "+(index+1),doc.At(c,index).ToString());}
        void Editor(bool create)
        {
            Ready();int i=create?-1:Selected();var c=LocationSelected;var item=create?null:doc.At(c,i);
            if(!create && !db.Bases.ContainsKey((string)item["SubtypeCode"])){Inspect();return;}
            using(var f=new ItemDialog(db,item,create,Presets,saves)){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                if(create)Destination(f.Result);else if(!(bool)item["IsUnique"]){doc.Edit(db,Data.Id(c.Slots[i]["Id"]),f.Result);ShowItems();}
            }
        }
        void Template(){var item=doc.At(LocationSelected,Selected());ConfigureCopy(item);}
        void ConfigureCopy(JObject item)
        {
            using(var f=new ItemDialog(db,item,true,Presets,saves)){if(f.ShowDialog(this)==DialogResult.OK)Destination(f.Result);}
        }
        void Import()
        {
            Ready();Directory.CreateDirectory(Presets);
            using(var f=new OpenFileDialog{InitialDirectory=Presets,Filter="Workshop presets (*.dmditem)|*.dmditem|JSON (*.json)|*.json"})
                if(f.ShowDialog(this)==DialogResult.OK)ConfigureCopy(Rules.Import(db,Data.Object(Data.Utf8.GetString(Data.LimitedRead(f.FileName,1024*1024)))));
        }
        void Destination(JObject item)
        {
            var targets=doc.Containers.Where(x=>x.Writable && x.Free>0).ToArray();Data.Require(targets.Length>0,"All backpack and stash slots are full.");
            using(var f=new Form()){
                UI.Style(f,"Insert "+db.Name(item),610,260);var s=UI.Stack();f.Controls.Add(s);s.Row(UI.Heading("Choose where to put the item"));s.Row(UI.Label("Changes go to your draft for "+profile+". Review and apply from the inventory screen to save them."));
                var choose=UI.Choose(420);UI.Items(choose,targets.Cast<object>().ToArray(),LocationSelected);s.Row(choose);
                var count=new NumericUpDown{Minimum=1,Maximum=((Container)choose.SelectedItem).Free,Value=1,Width=80};
                choose.SelectedIndexChanged+=(a,b)=>{count.Maximum=((Container)choose.SelectedItem).Free;};
                var line=UI.Bar();line.Controls.AddRange(new Control[]{UI.Label("Quantity"),count});s.Row(line);
                var buttons=UI.Bar();buttons.Controls.Add(UI.Button("Add to inventory draft",()=>f.DialogResult=DialogResult.OK,true));buttons.Controls.Add(UI.Button("Cancel",f.Close));s.Row(buttons);
                if(f.ShowDialog(this)==DialogResult.OK){var target=(Container)choose.SelectedItem;doc.Insert(db,target,item,(int)count.Value);locations.SelectedItem=target;ShowItems();}
            }
        }
        void Delete()
        {
            int i=Selected();var c=LocationSelected;
            if(UI.Confirm(this,"Stage deletion of "+db.Name(doc.At(c,i))+" from "+c.Name+", slot "+(i+1)+"?","Delete item")){doc.Delete(db,c,i);ShowItems();}
        }
        void Review()
        {
            Ready();string list=string.Join("\r\n",doc.Changes);
            using(var f=new Form()){
                UI.Style(f,"Review inventory changes",690,440);var s=UI.Stack();f.Controls.Add(s);s.Row(UI.Label(profile+"   ·   "+doc.Changes.Count+" staged operations"));var v=UI.TextView();v.Text=list;s.Row(v,true);
                s.Row(UI.Label("Close the game and wait for Steam to finish syncing. Applying creates a verified backup."));var b=UI.Bar();
                b.Controls.Add(UI.Button("Back up & apply",()=>f.DialogResult=DialogResult.OK,true));b.Controls.Add(UI.Button("Keep editing",f.Close));s.Row(b);
                if(f.ShowDialog(this)==DialogResult.OK){var name=LocationSelected?.Name;store.Commit(db,profile,doc);Open(profile);locations.SelectedItem=doc.Containers.FirstOrDefault(x=>x.Name==name)??doc.Containers.First();ShowItems();status.Text="Applied and verified. "+status.Text;}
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
        bool ShowExperimental(bool confirm)
        {
            using(var dialog=new Form()){
                UI.Style(dialog,"Experimental stat values",670,475);
                var layout=UI.Stack();dialog.Controls.Add(layout);
                layout.Row(UI.Heading("Experimental stat values"));
                var body=UI.TextView();
                body.Text="Some modifiers have a higher tested numerical ceiling. Experimental mode enables only those extra values for this session. The modifier preview shows its standard and experimental ranges. Modifiers with fixed parameters or a restricted set of supported levels may have the same limits in both modes.\r\n\r\n"+
                    "The editor still checks positive whole stored levels, supported definitions, unique templates and total item-price arithmetic. Save verification, automatic backups and stale-save protection continue to apply.\r\n\r\n"+
                    "Large values can increase casts, projectiles, summons or other work. Combinations can cause unintended gameplay, slowdown or crashes. Keep backups when trying values beyond the standard range.\r\n\r\n"+
                    "Uncheck Allow experimental stat values to return to the standard limits. The option starts off when you reopen the application.";
                layout.Row(body,true);
                var actions=UI.Bar();layout.Row(actions);
                var close=UI.Button(confirm?"Keep standard limits":"Close",()=>dialog.DialogResult=DialogResult.Cancel);
                if(confirm)actions.Controls.Add(UI.Button("Enable for this session",()=>dialog.DialogResult=DialogResult.OK,true));
                actions.Controls.Add(close);dialog.CancelButton=close;dialog.AcceptButton=close;
                dialog.Shown+=(s,e)=>{close.Focus();body.SelectionLength=0;body.SelectionStart=0;};
                return dialog.ShowDialog(this)==DialogResult.OK;
            }
        }
        void Help()
        {
            UI.View(this,"About Death Workshop","Death Workshop "+Release+"\r\nUnofficial community tool for Death Must Die "+Installation.Product+".\r\n\r\nGenerate an item, choose a base and add modifiers. Choose a destination with free space and review the changes before applying. To edit an existing item, select its location and double-click it.\r\n\r\nAn affix is one saved modifier. A named effect can contribute several abilities. Base modifiers and class restrictions come from the template. The game chooses naming prefixes and suffixes. True uniques use fixed templates.\r\n\r\nUse the inline Desired bonus field to specify an item contribution. Other equipment, talents and temporary effects change character totals. Advanced settings show definition budgets. A definition budget alone does not establish normal drop eligibility. Experimental levels require confirmation.\r\n\r\nBackups lets you recover one slot from a verified snapshot. Close the game and wait for Steam Cloud before changing progress. All operations run locally.");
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
