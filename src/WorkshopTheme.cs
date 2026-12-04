using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeathWorkshop
{
    internal static class WorkshopTheme
    {
        internal static Color Surface => SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(34,38,44);
        internal static Color Edge => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(88,96,110);
        internal static Color Secondary => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(188,194,204);
        internal static Color Error => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(255,176,164);
        internal static Color Success => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(166,224,178);
        internal static Color AddedSurface => SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(44,64,52);
        internal static Color AddedEdge => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(92,140,108);
        internal static Color DebuffSurface => SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(72,40,40);
        internal static Color DebuffEdge => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(136,72,68);
        internal static Color NoEffectSurface => SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(46,50,58);
        internal static Color NoEffectEdge => SystemInformation.HighContrast ? SystemColors.WindowText : Edge;

        internal static Color Rarity(int index)
        {
            var colors=new[]{Secondary,UI.Ink,Color.FromArgb(166,201,252),Color.FromArgb(222,184,247),
                Color.FromArgb(255,162,194),Color.FromArgb(248,205,128)};
            return SystemInformation.HighContrast || index<0 || index>=colors.Length ? UI.Ink : colors[index];
        }

        internal static void Apply(Control control)
        {
            if(control is ItemView)return;
            if(control is TextBoxBase || control is ComboBox || control is ListBox || control is ListView || control is UpDownBase){
                control.BackColor=Surface;
                control.ForeColor=UI.Ink;
            }
            if(control is CheckBox check){check.ForeColor=UI.Ink;check.UseVisualStyleBackColor=true;}
        }

        internal static Color DisabledInk=>SystemInformation.HighContrast?SystemColors.GrayText:Color.FromArgb(159,166,178);
        internal static Color DisabledSurface=>SystemInformation.HighContrast?SystemColors.Control:Color.FromArgb(36,39,45);

        internal static void DrawChoice(ComboBox box,DrawItemEventArgs e)
        {
            bool selected=(e.State&DrawItemState.Selected)!=0 && (e.State&DrawItemState.ComboBoxEdit)==0;
            Color surface=!box.Enabled?DisabledSurface:selected?Color.FromArgb(81,65,46):Surface;
            using(var fill=new SolidBrush(surface))e.Graphics.FillRectangle(fill,e.Bounds);
            if(e.Index<0)return;
            var bounds=Rectangle.Inflate(e.Bounds,-4,0);
            TextRenderer.DrawText(e.Graphics,box.GetItemText(box.Items[e.Index]),e.Font,bounds,box.Enabled?UI.Ink:DisabledInk,
                TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            if((e.State&DrawItemState.Focus)!=0)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(e.Bounds,-2,-2),UI.Ink,surface);
        }

        internal static int MeasureCatalogBadgesWidth(bool added,bool debuff,bool noEffect=false,bool duplicate=false)
        {
            int width=6;
            if(added)width+=MeasurePillWidth("\u2713 Added")+4;
            if(debuff)width+=MeasurePillWidth("Debuff")+4;
            if(duplicate)width+=MeasurePillWidth("Duplicate")+4;
            if(noEffect)width+=MeasurePillWidth("No effect")+4;
            return width;
        }
        static int MeasurePillWidth(string text)=>
            TextRenderer.MeasureText(text,UI.Small,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width+12;

        internal static void DrawCatalogStat(ListBox box,DrawItemEventArgs e,string label,bool added,bool debuff,bool noEffect=false,bool duplicate=false)
        {
            bool hc=SystemInformation.HighContrast;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            Color surface=hc?(selected?SystemColors.Highlight:SystemColors.Window)
                :!box.Enabled?DisabledSurface:selected?Color.FromArgb(81,65,46):Surface;
            Color ink=hc?(selected?SystemColors.HighlightText:SystemColors.WindowText)
                :!box.Enabled?DisabledInk:debuff?Error:(noEffect||duplicate)?DisabledInk:UI.Ink;
            using(var fill=new SolidBrush(surface))e.Graphics.FillRectangle(fill,e.Bounds);
            if(e.Index<0 || string.IsNullOrEmpty(label))return;
            int right=e.Bounds.Right-6;
            void DrawPill(string text,Color pillBg,Color pillBorder,Color pillInk){
                var textSize=TextRenderer.MeasureText(text,UI.Small,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
                int w=textSize.Width+12;
                int h=Math.Min(e.Bounds.Height-4,textSize.Height+4);
                int x=right-w;
                int y=e.Bounds.Top+(e.Bounds.Height-h)/2;
                var rect=new Rectangle(x,y,w,h);
                if(x>e.Bounds.Left+44){
                    using(var bgBrush=new SolidBrush(hc?surface:pillBg))e.Graphics.FillRectangle(bgBrush,rect);
                    using(var pen=new Pen(hc?ink:pillBorder))e.Graphics.DrawRectangle(pen,rect.X,rect.Y,rect.Width-1,rect.Height-1);
                    TextRenderer.DrawText(e.Graphics,text,UI.Small,rect,hc?ink:pillInk,
                        TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
                    right=x-4;
                }
            }
            if(added)DrawPill("\u2713 Added",AddedSurface,AddedEdge,Success);
            if(debuff)DrawPill("Debuff",DebuffSurface,DebuffEdge,Error);
            if(duplicate)DrawPill("Duplicate",NoEffectSurface,NoEffectEdge,DisabledInk);
            if(noEffect)DrawPill("No effect",NoEffectSurface,NoEffectEdge,DisabledInk);
            var textRect=new Rectangle(e.Bounds.Left+6,e.Bounds.Top,Math.Max(20,right-(e.Bounds.Left+6)-4),e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics,label,e.Font,textRect,ink,
                TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            if((e.State&DrawItemState.Focus)!=0)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(e.Bounds,-1,-1),ink,surface);
        }

        internal static Color HeaderSurface => SystemInformation.HighContrast ? SystemColors.Control : Color.FromArgb(45,49,56);

        internal static void DrawHeader(DrawListViewColumnHeaderEventArgs e)
        {
            using(var brush=new SolidBrush(HeaderSurface))e.Graphics.FillRectangle(brush,e.Bounds);
            using(var pen=new Pen(Edge))e.Graphics.DrawLine(pen,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);
            if(e.Bounds.Width<8)return;
            var bounds=Rectangle.Inflate(e.Bounds,-5,0);
            TextRenderer.DrawText(e.Graphics,e.Header.Text,e.Font,bounds,Secondary,
                TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
        }

        internal static ImageList EquipmentIcons()
        {
            var icons=new ImageList {ImageSize=new Size(24,24),ColorDepth=ColorDepth.Depth32Bit};
            for(int slot=0;slot<Catalog.Types.Length;slot++){
                using(var image=new Bitmap(24,24)){
                    using(var g=Graphics.FromImage(image))
                    using(var pen=new Pen(UI.Pine,1.45f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        g.DrawRoundedTile(Edge);
                        if(slot==6){g.DrawEllipse(pen,7,8,10,11);g.DrawPolygon(pen,new[]{new Point(8,8),new Point(12,4),new Point(16,8),new Point(12,11)});}
                        else if(slot==5)g.DrawPolygon(pen,new[]{new Point(8,5),new Point(14,5),new Point(14,13),new Point(19,16),new Point(19,19),new Point(6,19),new Point(6,15),new Point(8,13)});
                        else if(slot==0){g.DrawPolygon(pen,new[]{new Point(19,5),new Point(19,10),new Point(11,17),new Point(7,13),new Point(15,5)});g.DrawLine(pen,6,13,12,19);g.DrawLine(pen,5,20,9,16);}
                        else if(slot==1){g.DrawArc(pen,5,5,14,15,180,180);g.DrawLine(pen,5,13,5,18);g.DrawLine(pen,19,13,19,18);g.DrawLine(pen,5,18,19,18);g.DrawLine(pen,12,13,12,18);}
                        else if(slot==2)g.DrawPolygon(pen,new[]{new Point(8,5),new Point(12,8),new Point(16,5),new Point(20,10),new Point(17,12),new Point(17,19),new Point(7,19),new Point(7,12),new Point(4,10)});
                        else if(slot==3)g.DrawPolygon(pen,new[]{new Point(8,19),new Point(5,12),new Point(8,10),new Point(10,13),new Point(10,5),new Point(13,5),new Point(13,9),new Point(18,9),new Point(18,15),new Point(15,19)});
                        else if(slot==4){g.DrawRectangle(pen,4,9,16,6);g.DrawRectangle(pen,9,7,6,10);}
                        else if(slot==7){g.DrawArc(pen,5,4,14,9,0,180);g.DrawPolygon(pen,new[]{new Point(12,11),new Point(17,16),new Point(12,21),new Point(7,16)});}
                        else if(slot==8){g.DrawPolygon(pen,new[]{new Point(6,6),new Point(18,6),new Point(21,12),new Point(18,18),new Point(6,18),new Point(3,12)});g.DrawEllipse(pen,9,9,6,6);}
                        else if(slot==9){g.DrawPolygon(pen,new[]{new Point(7,6),new Point(17,6),new Point(20,11),new Point(12,20),new Point(4,11)});g.DrawLine(pen,4,11,20,11);}
                        else{g.DrawRectangle(pen,5,6,14,12);g.DrawLine(pen,12,6,12,18);}
                    }
                    icons.Images.Add((Bitmap)image.Clone());
                }
            }
            return icons;
        }

        static void DrawRoundedTile(this Graphics g,Color color)
        {
            using(var pen=new Pen(color))g.DrawRectangle(pen,1,1,21,21);
        }
    }
    // Keep Button semantics, keyboard activation and its accessible role. Paint only the themed surface.
    internal sealed class WorkshopButton : Button
    {
        bool hovered, mouseDown, keyDown;
        protected override void OnEnabledChanged(EventArgs e){mouseDown=keyDown=false;base.OnEnabledChanged(e);Invalidate();}
        protected override void OnMouseEnter(EventArgs e){hovered=true;base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){hovered=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){mouseDown=e.Button==MouseButtons.Left;base.OnMouseDown(e);Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){mouseDown=false;base.OnMouseUp(e);Invalidate();}
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)mouseDown=false;base.OnMouseCaptureChanged(e);Invalidate();}
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space){keyDown=true;Invalidate();}base.OnKeyDown(e);}
        protected override void OnKeyUp(KeyEventArgs e){if(e.KeyCode==Keys.Space){keyDown=false;Invalidate();}base.OnKeyUp(e);}
        protected override void OnLostFocus(EventArgs e){keyDown=false;base.OnLostFocus(e);Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            if(SystemInformation.HighContrast){base.OnPaint(e);return;}
            Color surface=Enabled?BackColor:WorkshopTheme.DisabledSurface;
            if(Enabled && (keyDown || mouseDown && hovered))surface=ControlPaint.Dark(surface,0.08f);
            else if(Enabled && hovered)surface=ControlPaint.Light(surface,0.22f);
            Color ink=Enabled?ForeColor:WorkshopTheme.DisabledInk;
            Color edge=!Enabled?Color.FromArgb(67,72,82):Focused?UI.Pine:FlatAppearance.BorderColor;
            e.Graphics.Clear(surface);
            using(var pen=new Pen(edge))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4),ink,surface);
            bool leftAligned=TextAlign==ContentAlignment.TopLeft || TextAlign==ContentAlignment.MiddleLeft || TextAlign==ContentAlignment.BottomLeft;
            var textBounds=leftAligned?Rectangle.Inflate(ClientRectangle,-10,-2):Rectangle.Inflate(ClientRectangle,-5,-2);
            var alignFlags=leftAligned?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(e.Graphics,Text,Font,textBounds,ink,
                TextFormatFlags.SingleLine|alignFlags|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class WorkshopCheckBox : CheckBox
    {
        internal WorkshopCheckBox(){UseMnemonic=false;}
        public override Size GetPreferredSize(Size proposedSize)
        {
            var size=base.GetPreferredSize(proposedSize);
            if(SystemInformation.HighContrast)return size;
            var textSize=TextRenderer.MeasureText(Text,Font,new Size(int.MaxValue,int.MaxValue),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
            int minW=(int)Math.Ceiling(16*Math.Max(1f,DeviceDpi/96f))+textSize.Width+3;
            return new Size(minW,size.Height);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(SystemInformation.HighContrast || Enabled){base.OnPaint(e);return;}
            Color bg=Parent?.BackColor??UI.Paper;
            e.Graphics.Clear(bg);
            var glyph=CheckBoxRenderer.GetGlyphSize(e.Graphics,System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal);
            int boxY=Math.Max(0,(Height-glyph.Height)/2);
            var box=new Rectangle(0,boxY,glyph.Width,glyph.Height);
            using(var fill=new SolidBrush(WorkshopTheme.DisabledSurface))e.Graphics.FillRectangle(fill,box);
            using(var border=new Pen(Color.FromArgb(67,72,82)))e.Graphics.DrawRectangle(border,box.X,box.Y,box.Width-1,box.Height-1);
            if(Checked){
                var prev=e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var mark=new Pen(WorkshopTheme.DisabledInk,Math.Max(1.6f,glyph.Width/7.5f)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                    e.Graphics.DrawLines(mark,new[]{
                        new PointF(box.Left+box.Width*0.22f,box.Top+box.Height*0.52f),
                        new PointF(box.Left+box.Width*0.44f,box.Top+box.Height*0.74f),
                        new PointF(box.Left+box.Width*0.78f,box.Top+box.Height*0.28f)
                    });
                }
                e.Graphics.SmoothingMode=prev;
            }
            var textRect=new Rectangle(glyph.Width+4,0,Math.Max(1,Width-glyph.Width-4),Height);
            TextRenderer.DrawText(e.Graphics,Text,Font,textRect,WorkshopTheme.DisabledInk,
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
        }
    }

    internal sealed class WorkshopComboBox : ComboBox
    {
        const int WM_PAINT=0x000F, WM_PRINT=0x0317, WM_PRINTCLIENT=0x0318;
        bool hovered;
        protected override void OnMouseEnter(EventArgs e){hovered=true;base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){hovered=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
        protected override void OnDropDown(EventArgs e){base.OnDropDown(e);Invalidate();}
        protected override void OnDropDownClosed(EventArgs e){base.OnDropDownClosed(e);Invalidate();}
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if(SystemInformation.HighContrast)return;
            if(m.Msg==WM_PAINT)PaintChrome(IntPtr.Zero);
            else if((m.Msg==WM_PRINT || m.Msg==WM_PRINTCLIENT) && m.WParam!=IntPtr.Zero)PaintChrome(m.WParam);
        }
        void PaintChrome(IntPtr hdc)
        {
            if(!IsHandleCreated || Width<6 || Height<6)return;
            int w=Width, h=Height;
            int btnW=Math.Max(18,SystemInformation.VerticalScrollBarWidth+2);
            Color border=!Enabled?Color.FromArgb(67,72,82):(Focused||DroppedDown)?UI.Pine:hovered?ControlPaint.Light(WorkshopTheme.Edge,0.22f):WorkshopTheme.Edge;
            Color surface=Enabled?WorkshopTheme.Surface:WorkshopTheme.DisabledSurface;
            Color btnSurface=!Enabled?WorkshopTheme.DisabledSurface:(hovered||DroppedDown)?Color.FromArgb(52,57,66):WorkshopTheme.HeaderSurface;
            Color arrowInk=Enabled?UI.Ink:WorkshopTheme.DisabledInk;
            using(var g=hdc!=IntPtr.Zero?Graphics.FromHdc(hdc):Graphics.FromHwnd(Handle)){
                using(var inner=new Pen(surface,2f))g.DrawRectangle(inner,1,1,w-3,h-3);
                var btnRect=new Rectangle(w-btnW-1,1,btnW,h-2);
                using(var fill=new SolidBrush(btnSurface))g.FillRectangle(fill,btnRect);
                using(var sep=new Pen(border))g.DrawLine(sep,btnRect.Left,1,btnRect.Left,h-2);
                float scale=Math.Max(1f,DeviceDpi/96f);
                float cx=btnRect.Left+btnRect.Width/2f;
                float cy=btnRect.Top+btnRect.Height/2f;
                float halfW=3.8f*scale, halfH=2.1f*scale;
                var prev=g.SmoothingMode;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var arrow=new SolidBrush(arrowInk)){
                    g.FillPolygon(arrow,new[]{
                        new PointF(cx-halfW,cy-halfH),
                        new PointF(cx+halfW,cy-halfH),
                        new PointF(cx,cy+halfH)
                    });
                }
                g.SmoothingMode=prev;
                using(var outer=new Pen(border))g.DrawRectangle(outer,0,0,w-1,h-1);
            }
        }
    }

    internal sealed class WorkshopListBox : ListBox
    {
        const int CS_HREDRAW=0x0002;
        internal WorkshopListBox()
        {
            SetStyle(ControlStyles.ResizeRedraw,true);
        }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp=base.CreateParams;
                cp.ClassStyle|=CS_HREDRAW;
                return cp;
            }
        }
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if(IsHandleCreated){Invalidate(true);Update();}
        }
    }

    internal sealed class HelpBadge : Control
    {
        readonly ToolTip tip=new ToolTip{AutoPopDelay=15000,ShowAlways=true};
        bool hovered;
        internal string HelpTitle{get;}
        internal string HelpText{get;}
        internal string WrappedTooltip{get;}
        internal HelpBadge(string title,string text)
        {
            HelpTitle=title;HelpText=text;
            WrappedTooltip=PlayerText.WrapTooltip(text,64);
            SetStyle(ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            TabStop=true;Cursor=Cursors.Help;
            AccessibleRole=AccessibleRole.PushButton;
            AccessibleName=title+" help";
            AccessibleDescription="Hover for summary or click for full explanation.";
            Margin=new Padding(1,2,4,2);
            Size=ScaledSize();
            tip.ToolTipTitle=title;
            tip.SetToolTip(this,WrappedTooltip);
        }
        Size ScaledSize()
        {
            float scale=Math.Max(1f,DeviceDpi/96f);
            int d=(int)Math.Round(22*scale);
            return new Size(d,d);
        }
        internal void Activate()=>UI.View(FindForm(),HelpTitle,HelpText);
        protected override void OnDpiChangedAfterParent(EventArgs e){base.OnDpiChangedAfterParent(e);Size=ScaledSize();Invalidate();}
        protected override void OnMouseEnter(EventArgs e){hovered=true;base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){hovered=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnMouseClick(MouseEventArgs e){base.OnMouseClick(e);if(e.Button==MouseButtons.Left)Activate();}
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Space){e.SuppressKeyPress=true;Activate();return;}
            base.OnKeyDown(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Color bg=SystemInformation.HighContrast?SystemColors.Window:(Parent?.BackColor??UI.Paper);
            Color fg=SystemInformation.HighContrast?(hovered||Focused?SystemColors.Highlight:SystemColors.WindowText)
                :(hovered||Focused?Color.FromArgb(255,214,146):UI.Pine);
            e.Graphics.Clear(bg);
            TextRenderer.DrawText(e.Graphics,PlayerText.InfoBadge,Font??UI.Body,ClientRectangle,fg,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-1,-1),fg,bg);
        }
        protected override void Dispose(bool disposing){if(disposing)tip.Dispose();base.Dispose(disposing);}
    }

    internal sealed class WorkshopTable : ListView
    {
        const int LVM_GETHEADER=0x101F, WM_ERASEBKGND=0x0014, WM_PAINT=0x000F, WM_NCDESTROY=0x0082, WM_PRINT=0x0317, WM_PRINTCLIENT=0x0318, SB_HORZ=0;
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hWnd,out RECT rect);
        [DllImport("user32.dll")] static extern int GetScrollPos(IntPtr hWnd,int bar);
        [DllImport("user32.dll")] static extern bool InvalidateRect(IntPtr hWnd,IntPtr rect,bool erase);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left,Top,Right,Bottom; }

        HeaderPainter header;
        bool programmaticResize;
        readonly System.Collections.Generic.HashSet<int> hiddenColumns=new System.Collections.Generic.HashSet<int>();

        sealed class HeaderPainter : NativeWindow
        {
            readonly WorkshopTable table;
            internal HeaderPainter(WorkshopTable owner){table=owner;}
            protected override void WndProc(ref Message m)
            {
                if(m.Msg==WM_ERASEBKGND && !SystemInformation.HighContrast){
                    if(GetClientRect(Handle,out var rc)){
                        using(var g=Graphics.FromHwnd(Handle))
                        using(var brush=new SolidBrush(WorkshopTheme.HeaderSurface))
                        using(var pen=new Pen(WorkshopTheme.Edge)){
                            g.FillRectangle(brush,0,0,rc.Right,rc.Bottom);
                            g.DrawLine(pen,0,rc.Bottom-1,rc.Right,rc.Bottom-1);
                        }
                        m.Result=(IntPtr)1;
                        return;
                    }
                }
                if(m.Msg==WM_NCDESTROY){ReleaseHandle();base.WndProc(ref m);return;}
                base.WndProc(ref m);
                if(SystemInformation.HighContrast)return;
                if(m.Msg==WM_PAINT)PaintTail(IntPtr.Zero);
                else if((m.Msg==WM_PRINT || m.Msg==WM_PRINTCLIENT) && m.WParam!=IntPtr.Zero)PaintTail(m.WParam);
            }
            internal void PaintTail(IntPtr hdc)
            {
                if(Handle==IntPtr.Zero || !table.IsHandleCreated)return;
                if(!GetClientRect(Handle,out var rc) || rc.Right<=0 || rc.Bottom<=0)return;
                int right=0;
                foreach(ColumnHeader col in table.Columns)right+=col.Width;
                right-=GetScrollPos(table.Handle,SB_HORZ);
                int start=Math.Max(0,right);
                if(start>=rc.Right)return;
                using(var g=hdc!=IntPtr.Zero?Graphics.FromHdc(hdc):Graphics.FromHwnd(Handle))
                using(var brush=new SolidBrush(WorkshopTheme.HeaderSurface))
                using(var pen=new Pen(WorkshopTheme.Edge)){
                    g.FillRectangle(brush,start,0,rc.Right-start,rc.Bottom);
                    g.DrawLine(pen,start,rc.Bottom-1,rc.Right,rc.Bottom-1);
                }
            }
        }

        internal void SetColumnWidths(params int[] widths)
        {
            if(widths==null || widths.Length!=Columns.Count)return;
            programmaticResize=true;
            hiddenColumns.Clear();
            BeginUpdate();
            try{
                for(int i=0;i<widths.Length;i++){
                    if(widths[i]==0)hiddenColumns.Add(i);
                    Columns[i].Width=widths[i];
                }
            }finally{
                EndUpdate();
                programmaticResize=false;
            }
            InvalidateHeader();
        }

        internal int MinColumnWidth(int index)
        {
            if(index<0 || index>=Columns.Count || hiddenColumns.Contains(index))return 0;
            float scale=Math.Max(1f,DeviceDpi/96f);
            int headerW=TextRenderer.MeasureText(Columns[index].Text,Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width+(int)Math.Round(12*scale);
            int floor=(int)Math.Round((index==0?100:42)*scale);
            return Math.Max(headerW,floor);
        }

        internal int MaxColumnWidth(int index)
        {
            if(index<0 || index>=Columns.Count || hiddenColumns.Contains(index))return 0;
            int minW=MinColumnWidth(index);
            int available=ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4;
            if(available<=0)return Math.Max(minW,Columns[index].Width);
            int otherMin=0;
            for(int i=0;i<Columns.Count;i++)if(i!=index)otherMin+=MinColumnWidth(i);
            return Math.Max(minW,available-otherMin);
        }

        void AttachHeader()
        {
            DetachHeader();
            if(!IsHandleCreated)return;
            IntPtr h=SendMessage(Handle,LVM_GETHEADER,IntPtr.Zero,IntPtr.Zero);
            if(h!=IntPtr.Zero){header=new HeaderPainter(this);header.AssignHandle(h);}
        }
        void DetachHeader()
        {
            if(header!=null){if(header.Handle!=IntPtr.Zero)header.ReleaseHandle();header=null;}
        }
        internal void InvalidateHeader()
        {
            if(header!=null && header.Handle!=IntPtr.Zero)InvalidateRect(header.Handle,IntPtr.Zero,true);
        }

        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);AttachHeader();}
        protected override void OnHandleDestroyed(EventArgs e){DetachHeader();base.OnHandleDestroyed(e);}
        protected override void OnClientSizeChanged(EventArgs e){base.OnClientSizeChanged(e);InvalidateHeader();}
        protected override void OnColumnWidthChanging(ColumnWidthChangingEventArgs e)
        {
            base.OnColumnWidthChanging(e);
            if(programmaticResize || e.ColumnIndex<0 || e.ColumnIndex>=Columns.Count)return;
            if(hiddenColumns.Contains(e.ColumnIndex)){e.NewWidth=0;e.Cancel=true;return;}
            int minW=MinColumnWidth(e.ColumnIndex);
            int maxW=MaxColumnWidth(e.ColumnIndex);
            if(e.NewWidth<minW){e.NewWidth=minW;e.Cancel=true;}
            else if(e.NewWidth>maxW){e.NewWidth=maxW;e.Cancel=true;}
        }
        protected override void OnColumnWidthChanged(ColumnWidthChangedEventArgs e)
        {
            base.OnColumnWidthChanged(e);
            if(programmaticResize || e.ColumnIndex<0 || e.ColumnIndex>=Columns.Count){InvalidateHeader();return;}
            programmaticResize=true;
            try{
                if(hiddenColumns.Contains(e.ColumnIndex)){Columns[e.ColumnIndex].Width=0;return;}
                int minW=MinColumnWidth(e.ColumnIndex);
                int maxW=MaxColumnWidth(e.ColumnIndex);
                if(Columns[e.ColumnIndex].Width<minW)Columns[e.ColumnIndex].Width=minW;
                else if(Columns[e.ColumnIndex].Width>maxW)Columns[e.ColumnIndex].Width=maxW;
                int available=ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4;
                if(available>0){
                    int total=Columns.Cast<ColumnHeader>().Sum(c=>c.Width);
                    int excess=total-available;
                    if(excess>0){
                        for(int i=Columns.Count-1;i>=0 && excess>0;i--){
                            if(i==e.ColumnIndex || hiddenColumns.Contains(i))continue;
                            int floor=MinColumnWidth(i);
                            int canTrim=Math.Max(0,Columns[i].Width-floor);
                            if(canTrim<=0)continue;
                            int cut=Math.Min(canTrim,excess);
                            Columns[i].Width-=cut;excess-=cut;
                        }
                        if(excess>0)Columns[e.ColumnIndex].Width=Math.Max(minW,Columns[e.ColumnIndex].Width-excess);
                    }
                }
            }finally{
                programmaticResize=false;
                InvalidateHeader();
            }
        }
        protected override void Dispose(bool disposing){if(disposing)DetachHeader();base.Dispose(disposing);}
    }
}
