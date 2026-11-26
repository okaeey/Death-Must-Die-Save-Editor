using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DeathWorkshop
{
    internal static class UI
    {
        internal static readonly Color Ink=Color.FromArgb(33,43,42), Pine=Color.FromArgb(30,75,65), Paper=Color.FromArgb(245,245,240);
        internal static readonly Font Section=new Font("Segoe UI Semibold",12);
        internal static readonly Font Body=new Font("Segoe UI",10),Title=new Font("Segoe UI Semibold",18),Small=new Font("Segoe UI",9);
        internal static FlowLayoutPanel Bar()=>new FlowLayoutPanel {AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,WrapContents=true,Padding=new Padding(2),Margin=Padding.Empty};
        internal static Label Label(string text)=>new Label{Text=text,AutoSize=true,Margin=new Padding(5,9,7,4),ForeColor=Ink};
        internal static ComboBox Choose(int width)=>new ComboBox {Width=width,DropDownStyle=ComboBoxStyle.DropDownList,IntegralHeight=false,DropDownHeight=340,Margin=new Padding(4)};
        internal static Label Heading(string text)=>new Label{Text=text,AutoSize=true,Font=Section,
            Margin=new Padding(4,4,4,7),ForeColor=Pine};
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
            line.Controls.Add(Label(name),0,0);line.Controls.Add(search,1,0);line.Controls.Add(clear,2,0);
            return line;
        }
        internal static Button Button(string text,Action action,bool primary=false)
        {
            var b=new Button {Text=text.TrimEnd('.'),AccessibleName=text.TrimEnd('.'),AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(62,30),Padding=new Padding(6,1,6,1),
                Margin=new Padding(3),FlatStyle=FlatStyle.Flat,BackColor=primary?Pine:Color.White,ForeColor=primary?Color.White:Ink,UseVisualStyleBackColor=false};
            b.FlatAppearance.BorderColor=primary?Pine:Color.FromArgb(187,195,188); b.Click+=(s,e)=>Guard(action);return b;
        }
        internal static string Message(Exception ex) {if(ex is UnauthorizedAccessException)return "Windows denied access. Choose folders your Windows account can read and write.";if(ex is System.IO.IOException && (ex.HResult&65535)==112)return "There is insufficient disk space. Free space for a complete backup and try again.";return ex.Message;}
        internal static void Guard(Action a){try{a();}catch(Exception ex){MessageBox.Show(Form.ActiveForm,Message(ex),"Death Workshop",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        internal static bool Confirm(IWin32Window window,string msg,string title)=>MessageBox.Show(window,msg,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        internal static TableLayoutPanel Stack()=>new TableLayoutPanel {Dock=DockStyle.Fill,AutoScroll=true,ColumnCount=1,Padding=new Padding(12),BackColor=Paper};
        internal static void Row(this TableLayoutPanel panel,Control c,bool fill=false)
        {
            int i=panel.RowStyles.Count;panel.RowCount=i+1;panel.RowStyles.Add(new RowStyle(fill?SizeType.Percent:SizeType.AutoSize,fill?100:0));panel.Controls.Add(c,0,i);
        }
        internal static void Style(Form f,string title,int w,int h)
        {f.Text=title;f.Font=Body;f.BackColor=Paper;f.ForeColor=Ink;f.AutoScaleMode=AutoScaleMode.Dpi;f.StartPosition=FormStartPosition.CenterScreen;f.AutoScaleDimensions=new SizeF(96,96);f.ClientSize=new Size(w,h);f.MinimumSize=new Size(Math.Min(w,730),Math.Min(h,500));}
        internal static TextBox TextView()=>new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
        internal static void View(IWin32Window owner,string title,string text)
        {
            using(var f=new Form()){Style(f,title,710,500);var stack=Stack();f.Controls.Add(stack);var box=TextView();box.Text=text;stack.Row(box,true);var close=Button("Close",()=>f.Close());stack.Row(close);f.CancelButton=close;f.ShowDialog(owner);}
        }
        internal static ListView Table(params (string,int)[] cols)
        {
            var v=new ListView{Dock=DockStyle.Fill,View=System.Windows.Forms.View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.FixedSingle};
            foreach(var c in cols)v.Columns.Add(c.Item1,c.Item2);return v;
        }
        internal static void Items(ComboBox c,object[] values,object preferred=null)
        {c.BeginUpdate();c.Items.Clear();c.Items.AddRange(values);if(values.Length>0)c.SelectedIndex=Math.Max(0,Array.IndexOf(values,preferred));c.EndUpdate();}
    }
}
