using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DeathWorkshop
{
    internal static class UI
    {
        internal static Color Ink=>SystemInformation.HighContrast?SystemColors.WindowText:Color.FromArgb(242,237,228);
        internal static Color Pine=>SystemInformation.HighContrast?SystemColors.Highlight:Color.FromArgb(239,181,104);
        internal static Color Paper=>SystemInformation.HighContrast?SystemColors.Window:Color.FromArgb(26,28,32);
        internal static readonly Font Section=new Font("Segoe UI Semibold",12);
        internal static readonly Font Body=new Font("Segoe UI",10),Title=new Font("Georgia",19),Small=new Font("Segoe UI",9);
        static readonly Lazy<Icon> AppIcon=new Lazy<Icon>(()=>{
            try{
                var path=Application.ExecutablePath;
                return !string.IsNullOrEmpty(path) && System.IO.File.Exists(path)?Icon.ExtractAssociatedIcon(path):null;
            }catch{return null;}
        });
        internal static FlowLayoutPanel Bar()=>new FlowLayoutPanel {AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,WrapContents=true,Padding=new Padding(2),Margin=Padding.Empty};
        internal static Label Label(string text,bool mnemonic=false)=>new Label{Text=text,AutoSize=true,UseMnemonic=mnemonic,Margin=new Padding(5,9,7,4),ForeColor=Ink};
        internal static ComboBox Choose(int width)
        {
            var box=new WorkshopComboBox {Width=width,DropDownStyle=ComboBoxStyle.DropDownList,IntegralHeight=false,DropDownHeight=340,Margin=new Padding(4)};
            if(!SystemInformation.HighContrast){
                box.FlatStyle=FlatStyle.Flat;
                box.DrawMode=DrawMode.OwnerDrawFixed;
                box.DrawItem+=(sender,e)=>WorkshopTheme.DrawChoice(box,e);
            }
            return box;
        }
        internal static Label Heading(string text)=>new Label{Text=text,AutoSize=true,UseMnemonic=false,Font=Section,
            Margin=new Padding(4,4,4,7),ForeColor=Pine};
        internal static HelpBadge HelpBadge(string title,string text)=>new HelpBadge(title,text);
        internal static Control Search(string name,TextBox search)
        {
            var line=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,ColumnCount=3,
                Margin=Padding.Empty,Padding=Padding.Empty};
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var clear=Button("Clear",()=>{search.Clear();search.Focus();});
            clear.AccessibleName="Clear "+name.Replace("&","").ToLowerInvariant();
            clear.Enabled=search.TextLength>0;
            search.TextChanged+=(s,e)=>clear.Enabled=search.TextLength>0;
            search.Dock=DockStyle.Fill;search.Margin=new Padding(4,6,4,4);
            line.Controls.Add(Label(name,mnemonic:true),0,0);line.Controls.Add(search,1,0);line.Controls.Add(clear,2,0);
            return line;
        }
        internal static Button Button(string text,Action action,bool primary=false,bool destructive=false)
        {
            var b=new WorkshopButton {Text=text,AccessibleName=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(62,30),Padding=new Padding(6,1,6,1),
                Margin=new Padding(3),FlatStyle=FlatStyle.Flat,BackColor=primary?Pine:WorkshopTheme.Surface,ForeColor=primary?(SystemInformation.HighContrast?SystemColors.HighlightText:Color.FromArgb(38,27,16)):Ink,UseVisualStyleBackColor=false,UseMnemonic=false};
            b.FlatAppearance.BorderColor=primary?Pine:WorkshopTheme.Edge;
            if(destructive)b.ForeColor=WorkshopTheme.Error;
            b.FlatAppearance.MouseOverBackColor=primary?ControlPaint.Light(Pine):ControlPaint.Light(WorkshopTheme.Surface,0.18f);
            b.Click+=(s,e)=>Guard(action);return b;
        }
        internal static string Message(Exception ex) {if(ex is UnauthorizedAccessException)return "Windows denied access. Choose folders your Windows account can read and write.";if(ex is System.IO.IOException && (ex.HResult&65535)==112)return "There is insufficient disk space. Free space for a complete backup and try again.";return ex.Message;}
        internal static void Guard(Action a){try{a();}catch(Exception ex){MessageBox.Show(Form.ActiveForm,Message(ex),"Death Workshop",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        internal static bool Confirm(IWin32Window window,string msg,string title)=>MessageBox.Show(window,msg,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        internal static TableLayoutPanel Stack()=>new TableLayoutPanel {Dock=DockStyle.Fill,AutoScroll=true,ColumnCount=1,Padding=new Padding(12),BackColor=Paper};
        internal static void Row(this TableLayoutPanel panel,Control c,bool fill=false)
        {
            int i=panel.RowStyles.Count;panel.RowCount=i+1;panel.RowStyles.Add(new RowStyle(fill?SizeType.Percent:SizeType.AutoSize,fill?100:0));panel.Controls.Add(c,0,i);
        }
        internal static Size ClampClientSize(int w,int h,Rectangle area,Size chrome)
        {
            int maxW=Math.Max(320,area.Width-Math.Max(16,chrome.Width)-16);
            int maxH=Math.Max(200,area.Height-Math.Max(39,chrome.Height)-16);
            return new Size(Math.Min(w,maxW),Math.Min(h,maxH));
        }
        internal static Size ClampMinimum(int w,int h,Rectangle? workingArea=null)
        {
            var area=workingArea??Screen.FromPoint(Cursor.Position).WorkingArea;
            return new Size(Math.Max(240,Math.Min(w,area.Width-16)),Math.Max(180,Math.Min(h,area.Height-16)));
        }
        internal static void ClampToScreen(Form f)
        {
            var area=Screen.FromControl(f).WorkingArea;
            if(f.MinimumSize.Width>0 || f.MinimumSize.Height>0){
                var min=ClampMinimum(f.MinimumSize.Width,f.MinimumSize.Height,area);
                if(f.MinimumSize!=min)f.MinimumSize=min;
            }
            var chrome=new Size(Math.Max(16,f.Width-f.ClientSize.Width),Math.Max(39,f.Height-f.ClientSize.Height));
            var clamped=ClampClientSize(f.ClientSize.Width,f.ClientSize.Height,area,chrome);
            if(clamped!=f.ClientSize)f.ClientSize=clamped;
        }
        internal static void Style(Form f,string title,int w,int h)
        {
            f.Text=title;f.Font=Body;f.BackColor=Paper;f.ForeColor=Ink;f.AutoScaleMode=AutoScaleMode.Dpi;
            f.StartPosition=FormStartPosition.CenterScreen;f.AutoScaleDimensions=new SizeF(96,96);
            var icon=AppIcon.Value;if(icon!=null)f.Icon=icon;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            f.ClientSize=new Size(w,h);
            var chrome=new Size(Math.Max(16,f.Width-f.ClientSize.Width),Math.Max(39,f.Height-f.ClientSize.Height));
            var clamped=ClampClientSize(w,h,area,chrome);
            if(clamped!=f.ClientSize)f.ClientSize=clamped;
            f.MinimumSize=ClampMinimum(Math.Min(w,730),Math.Min(h,500),area);
            f.Load+=(s,e)=>ClampToScreen(f);
            f.ControlAdded+=(s,e)=>ThemeTree(e.Control);
        }
        internal static TextBox TextView()=>new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=WorkshopTheme.Surface,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
        internal static void View(IWin32Window owner,string title,string text)
        {
            using(var f=new Form()){Style(f,title,710,500);var stack=Stack();f.Controls.Add(stack);var box=TextView();box.Text=text;stack.Row(box,true);var close=Button("Close",()=>f.Close());stack.Row(close);f.CancelButton=close;f.ShowDialog(owner);}
        }
        internal static WorkshopTable Table(params (string,int)[] cols)
        {
            var v=new WorkshopTable{Dock=DockStyle.Fill,View=System.Windows.Forms.View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.FixedSingle,BackColor=WorkshopTheme.Surface,ForeColor=Ink};
            foreach(var c in cols)v.Columns.Add(c.Item1,c.Item2);
            if(!SystemInformation.HighContrast){
                v.OwnerDraw=true;
                v.DrawColumnHeader+=(s,e)=>WorkshopTheme.DrawHeader(e);
                v.DrawItem+=(s,e)=>e.DrawDefault=true;
                v.DrawSubItem+=(s,e)=>e.DrawDefault=true;
            }
            return v;
        }
        static void ThemeTree(Control control)
        {
            WorkshopTheme.Apply(control);
            foreach(Control child in control.Controls)ThemeTree(child);
            control.ControlAdded+=(s,e)=>ThemeTree(e.Control);
        }
        internal static void Items(ListBox c,object[] values,object preferred=null)
        {
            c.BeginUpdate();
            try{c.Items.Clear();c.Items.AddRange(values);c.SelectedIndex=Array.IndexOf(values,preferred);}
            finally{c.EndUpdate();}
        }

        internal static void Items(ComboBox c,object[] values,object preferred=null)
        {c.BeginUpdate();c.Items.Clear();c.Items.AddRange(values);if(values.Length>0)c.SelectedIndex=Math.Max(0,Array.IndexOf(values,preferred));c.EndUpdate();}
    }
}
