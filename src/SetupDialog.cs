using System;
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
        readonly TextBox gameBox=new TextBox{Width=415,AccessibleName="Game installation folder"};
        readonly TextBox saveBox=new TextBox{Width=415,AccessibleName="Active save folder"};
        readonly ComboBox slots=UI.Choose(210);
        readonly Label feedback=UI.Label("");
        internal string Game=>gameBox.Text;
        internal string Saves=>saveBox.Text;
        internal string Profile=>slots.SelectedItem as string;
        internal SetupDialog(string game,string saves,string selected,string data)
        {
            work=data;UI.Style(this,"Set up Death Workshop",760,525);
            var stack=UI.Stack();Controls.Add(stack);
            var heading=UI.Label("Open your game profile");heading.Font=UI.Title;stack.Row(heading);
            stack.Row(UI.Label("Game installation"));
            gameBox.Text=game;var g=UI.Bar();g.Controls.Add(gameBox);g.Controls.Add(UI.Button("Browse game folder",()=>Browse(gameBox)));stack.Row(g);
            stack.Row(UI.Label("Active save folder"));
            saveBox.Text=saves;var p=UI.Bar();p.Controls.Add(saveBox);p.Controls.Add(UI.Button("Browse save folder",()=>Browse(saveBox)));stack.Row(p);
            var choices=UI.Bar();slots.AccessibleName="Active profile";choices.Controls.Add(UI.Label("Save profile"));choices.Controls.Add(slots);
            choices.Controls.Add(UI.Button("Choose save file",PickFile));choices.Controls.Add(UI.Button("Rescan",Rescan));choices.Controls.Add(UI.Button("Open save folder",()=>{Data.Require(Directory.Exists(Saves),"Choose an existing save folder.");Process.Start(new ProcessStartInfo(Saves){UseShellExecute=true});}));stack.Row(choices);
            feedback.MaximumSize=new System.Drawing.Size(655,0);stack.Row(feedback);
            var help=UI.Label("Changes are staged for review. Before applying them, close the game and wait for Steam Cloud. Death Workshop verifies a backup of the save folder before changing a slot.");help.MaximumSize=new System.Drawing.Size(645,0);stack.Row(help);
            var actions=UI.Bar();var open=UI.Button("Open profile",()=>{CheckSelection();DialogResult=DialogResult.OK;},true);actions.Controls.Add(open);actions.Controls.Add(UI.Button("Reset to detected locations",()=>{gameBox.Text=Discovery.Game;saveBox.Text=Discovery.Saves;Scan(null);}));var cancel=UI.Button("Cancel",Close);actions.Controls.Add(cancel);stack.Row(actions);
            AcceptButton=open;CancelButton=cancel;
            gameBox.Validated+=(s,e)=>Rescan();saveBox.Validated+=(s,e)=>Rescan();
            Scan(selected);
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
        void Scan(string selected)
        {
            scannedFolder=Saves;
            slots.Items.Clear();
            try{
                RequireActiveFolder(Saves);var store=new Storage(Saves,work);var names=store.Profiles().Cast<object>().ToArray();
                UI.Items(slots,names,selected);
                if(names.Length>1 && !names.Contains(selected))slots.SelectedIndex=-1;
                new Installation(Game);
                feedback.Text="Compatible game "+Installation.Product+"  |  "+(names.Length==0?"No active profiles here. Open Backups for recovery.":names.Length+" active profile(s)."+(slots.SelectedIndex<0?" Select the one to open.":""));
            }catch(Exception ex){feedback.Text=UI.Message(ex);}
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
