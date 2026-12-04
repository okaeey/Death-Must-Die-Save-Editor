using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;

namespace DeathWorkshop
{
    internal sealed class SetupDialog:Form
    {
        readonly string work;
        string scannedFolder;
        readonly TextBox gameBox=new TextBox{AccessibleName="Game installation folder"};
        readonly TextBox saveBox=new TextBox{AccessibleName="Active save folder"};
        readonly ComboBox slots=UI.Choose(210);
        readonly Label feedback=UI.Label("");
        readonly Label help;
        readonly Button open;
        bool scanValid, recoveryAvailable;
        int activeProfileCount;
        internal string Game=>gameBox.Text;
        internal string Saves=>saveBox.Text;
        internal string Profile=>slots.SelectedItem as string;
        static TableLayoutPanel PathRow(TextBox box,Button button)
        {
            var row=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty};
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            box.Dock=DockStyle.Fill;box.Margin=new Padding(4,6,6,4);
            row.Controls.Add(box,0,0);row.Controls.Add(button,1,0);
            return row;
        }
        internal SetupDialog(string game,string saves,string selected,string data)
        {
            work=data;UI.Style(this,"Set up Death Workshop",760,525);
            var stack=UI.Stack();stack.AutoScroll=false;stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(stack);
            var heading=UI.Label("Open your game profile");heading.Font=UI.Title;stack.Row(heading);
            stack.Row(UI.Label("Game installation"));
            gameBox.Text=game;stack.Row(PathRow(gameBox,UI.Button("Browse game folder\u2026",()=>Browse(gameBox))));
            stack.Row(UI.Label("Active save folder"));
            saveBox.Text=saves;stack.Row(PathRow(saveBox,UI.Button("Browse save folder\u2026",()=>Browse(saveBox))));
            var choices=UI.Bar();slots.AccessibleName="Active profile";choices.Controls.Add(UI.Label("Save profile"));choices.Controls.Add(slots);
            choices.Controls.Add(UI.Button("Choose save file\u2026",PickFile));choices.Controls.Add(UI.Button("Rescan",Rescan));choices.Controls.Add(UI.Button("Open save folder",()=>{Data.Require(Directory.Exists(Saves),"Choose an existing save folder.");Process.Start(new ProcessStartInfo(Saves){UseShellExecute=true});}));stack.Row(choices);
            stack.Row(feedback);
            help=UI.Label("Changes stay in your draft until you review and save them. Before saving, close the game and wait for Steam Cloud. Death Workshop verifies a backup of the save folder before changing a slot.");
            help.ForeColor=WorkshopTheme.Secondary;
            stack.Row(help);
            var actions=UI.Bar();open=UI.Button("Open profile",()=>{CheckSelection();DialogResult=DialogResult.OK;},true);actions.Controls.Add(open);actions.Controls.Add(UI.Button("Reset to detected locations",()=>{gameBox.Text=Discovery.Game;saveBox.Text=Discovery.Saves;Scan(null);}));var cancel=UI.Button("Cancel",Close);actions.Controls.Add(cancel);stack.Row(actions);
            AcceptButton=open;CancelButton=cancel;
            SizeChanged+=(s,e)=>ReflowText();
            Shown+=(s,e)=>ReflowText();
            ReflowText();
            gameBox.Validated+=(s,e)=>Rescan();saveBox.Validated+=(s,e)=>Rescan();
            slots.SelectedIndexChanged+=(s,e)=>UpdateSelectionFeedback();
            Scan(selected);
        }
        void ReflowText()
        {
            int maxW=Math.Max(320,ClientSize.Width-44);
            feedback.MaximumSize=new Size(maxW,0);
            help.MaximumSize=new Size(maxW,0);
        }
        void Browse(TextBox box)
        {
            using(var f=new FolderBrowserDialog{ShowNewFolderButton=false,SelectedPath=Directory.Exists(box.Text)?box.Text:""})
                if(f.ShowDialog(this)==DialogResult.OK){box.Text=f.SelectedPath;Scan(null);}
        }
        void PickFile()
        {
            using(var f=new OpenFileDialog{Filter="Death Must Die profile (Slot_*.sav)|Slot_*.sav",InitialDirectory=Directory.Exists(Saves)?Saves:""}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                var folder=Path.GetDirectoryName(f.FileName);var name=Path.GetFileName(f.FileName);
                new Storage(folder,work).Slot(name);RequireActiveFolder(folder);SaveDocument.Open(f.FileName);
                saveBox.Text=folder;Scan(name);
            }
        }
        static void RequireActiveFolder(string folder)
        {
            Data.Require(Directory.Exists(folder),"Choose the Saves folder containing the game's active profiles.");
            Data.Require(!Path.GetFullPath(folder).Split('\\','/').Contains("Backups",StringComparer.OrdinalIgnoreCase),"This is a backup directory. Select the active saves folder. Use Backups in the main window to restore a snapshot.");
        }
        void Rescan()=>Scan(string.Equals(Saves,scannedFolder,StringComparison.OrdinalIgnoreCase)?Profile:null);
        void UpdateSelectionFeedback()
        {
            if(!scanValid)return;
            if(activeProfileCount==0){
                feedback.Text="Compatible game "+Installation.Product+"  |  "+(recoveryAvailable?"No active profiles here. Open Backups for recovery.":"No active profiles found here.");
                feedback.ForeColor=WorkshopTheme.Error;
                open.Enabled=recoveryAvailable;
                return;
            }
            string countText=activeProfileCount==1?"1 active profile.":activeProfileCount+" active profiles.";
            bool selected=slots.SelectedIndex>=0;
            feedback.Text="Compatible game "+Installation.Product+"  |  "+countText+(selected?"":" Select the one to open.");
            feedback.ForeColor=selected?WorkshopTheme.Success:WorkshopTheme.Error;
            open.Enabled=selected;
        }
        void Scan(string selected)
        {
            scannedFolder=Saves;
            scanValid=false;recoveryAvailable=false;activeProfileCount=0;
            slots.Items.Clear();
            try{
                RequireActiveFolder(Saves);var store=new Storage(Saves,work);var names=store.Profiles().Cast<object>().ToArray();
                UI.Items(slots,names,selected);
                if(names.Length>1 && !names.Contains(selected))slots.SelectedIndex=-1;
                new Installation(Game);
                scanValid=true;activeProfileCount=names.Length;recoveryAvailable=names.Length==0 && store.Available().Any();
                UpdateSelectionFeedback();
            }catch(Exception ex){feedback.Text=UI.Message(ex);feedback.ForeColor=WorkshopTheme.Error;open.Enabled=false;}
        }
        void CheckSelection()
        {
            new Installation(Game);RequireActiveFolder(Saves);var store=new Storage(Saves,work);
            if(Profile==null){Data.Require(!store.Profiles().Any() && store.Available().Any(),"Select a profile or choose the folder containing Slot_0.sav.");return;}
            try{SaveDocument.Open(store.Slot(Profile));}
            catch(Exception) when(store.Available().Any()){Data.Require(UI.Confirm(this,"This slot cannot be opened. Open the recovery screen to choose a verified backup?","Profile recovery"),"Choose an intact slot or a verified backup.");}
        }
    }
}
