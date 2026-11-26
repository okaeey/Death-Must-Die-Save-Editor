using System;
using System.Drawing;
using System.Windows.Forms;

namespace DeathWorkshop
{
    internal enum EditorView { Browse, Draft, Modifier, Preview }
    internal sealed class AdaptiveEditor : Panel
    {
        readonly Control catalog, draft, modifier, preview;
        internal EditorView Active {get;private set;}
        internal double CatalogShare {get;set;}=0.42;
        internal bool EditingExisting {get;set;}
        internal int PaneCount {get;private set;}
        internal AdaptiveEditor(Control catalog,Control draft,Control modifier,Control preview)
        {
            Dock=DockStyle.Fill;AccessibleName="Adaptive item editor";
            this.catalog=catalog;this.draft=draft;this.modifier=modifier;this.preview=preview;
            foreach(var child in new[]{catalog,draft,modifier,preview}){
                child.Dock=DockStyle.None;Controls.Add(child);
            }
        }
        internal void ShowView(EditorView view){Active=view;PerformLayout();}
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if(catalog==null||ClientSize.Width<1||ClientSize.Height<1)return;
            var area=ClientRectangle;
            double scale=DeviceDpi/96.0;
            int gap=(int)(9*scale);
            PaneCount=area.Width>=875*scale?2:1;
            var list=EditingExisting?draft:catalog;
            var detail=Active==EditorView.Preview?preview:modifier;
            if(PaneCount==1){
                var visible=Active==EditorView.Preview||Active==EditorView.Modifier?detail:list;
                foreach(var child in new[]{catalog,draft,modifier,preview})Place(child,child==visible,area);
                return;
            }
            int width=(int)((area.Width-gap)*Math.Max(.35,Math.Min(.58,EditingExisting?CatalogShare+0.08:CatalogShare)));
            var left=new Rectangle(0,0,width,area.Height);
            var right=new Rectangle(width+gap,0,area.Width-width-gap,area.Height);
            Place(catalog,list==catalog,left);
            Place(draft,list==draft,left);
            Place(modifier,detail==modifier,right);
            Place(preview,detail==preview,right);
        }
        static void Place(Control control,bool visible,Rectangle bounds)
        {
            if(visible&&control.Bounds!=bounds)control.Bounds=bounds;
            control.Visible=visible;
        }
    }
}

