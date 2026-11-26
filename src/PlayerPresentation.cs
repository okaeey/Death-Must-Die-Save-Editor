using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal sealed class ModifierNote
    {
        internal readonly int LineIndex;
        internal readonly string TargetPhrase,Title,Text;
        internal ModifierNote(int lineIndex,string targetPhrase,string title,string text)
        {LineIndex=lineIndex;TargetPhrase=targetPhrase;Title=title;Text=text;}
    }

    internal sealed class PreviewLine
    {
        internal readonly string Text;
        internal readonly Color Color;
        internal readonly bool Bold;
        internal readonly ModifierNote Note;
        internal PreviewLine(string text,Color color,bool bold,ModifierNote note=null)
        {Text=text;Color=color;Bold=bold;Note=note;}
    }

    internal sealed class ItemNoteSpan
    {
        internal readonly int Start,Length,BadgeStart,BadgeLength;
        internal readonly string Title,Text;
        internal ItemNoteSpan(int start,int length,int badgeStart,int badgeLength,string title,string text)
        {Start=start;Length=length;BadgeStart=badgeStart;BadgeLength=badgeLength;Title=title;Text=text;}
    }

    internal sealed class DisplayModifier
    {
        internal readonly string Name;
        internal readonly string[] Lines;
        internal readonly ModifierNote[] Notes;
        internal readonly string Classification;
        internal bool Special=>Classification!=null;
        internal string Summary=>Special?Lines.FirstOrDefault(line=>IsParameter(line) && line.StartsWith("Damage:",StringComparison.Ordinal))
            ?? Lines.FirstOrDefault(IsParameter) ?? Lines[0]:Lines[0];
        internal static bool IsParameter(string line)
        {
            int colon=line.IndexOf(": ",StringComparison.Ordinal);
            return colon>0 && colon<53 && line.Skip(colon+2).Take(2).Any(char.IsDigit);
        }
        internal DisplayModifier(string name,string[] lines,string classification=null,ModifierNote[] notes=null)
        {Name=name;Lines=lines;Classification=classification;Notes=notes??Array.Empty<ModifierNote>();}
    }

    internal static class PlayerText
    {
        internal const string DodgeHelp="This item's Evasion is converted to dodge chance starting from zero Evasion. Evasion has diminishing returns, so the increase depends on your existing total. Combine Evasion amounts before converting. The displayed item percentages cannot simply be added.";
        internal const string InfoBadge="\u24D8";
        internal static string Rarity(int index)=>index>=0&&index<Catalog.Rarities.Length?Catalog.Rarities[index]:"Unknown rarity";
        internal static string Type(int index)=>index>=0&&index<Catalog.Types.Length?Catalog.Types[index]:"Unknown slot";
        internal static string BonusUnit(Stat stat,ModifierBonus bonus)=>stat.IsRarityRoll || stat.Ability=="god_weight"?"%":stat.Code=="e"?"Evasion":bonus.Unit;
        internal static string Kind(Stat stat)
        {
            if(stat.Display.NoAttachedAbility)return "No effect";
            if(stat.Display.RecoveredKind!=null)return stat.Display.RecoveredKind;
            if(stat.Code=="Warwheel")return "Unique effect";
            return stat.Group!=null&&stat.Group.StartsWith("P.Skill.",StringComparison.Ordinal)?stat.Group.Substring(8):"Triggered effect";
        }
        internal static bool IsFeature(Stat stat)=>stat.Special || stat.Code=="ColorlessRainbow";
        internal static string WrapTooltip(string text,int maxLine=64)
        {
            if(string.IsNullOrEmpty(text))return "";
            var output=new List<string>();
            foreach(var rawParagraph in text.Replace("\r\n","\n").Split('\n')){
                var words=rawParagraph.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                if(words.Length==0){output.Add("");continue;}
                var line=new StringBuilder(words[0]);
                for(int i=1;i<words.Length;i++){
                    if(line.Length+1+words[i].Length>maxLine){output.Add(line.ToString());line.Clear();line.Append(words[i]);}
                    else line.Append(' ').Append(words[i]);
                }
                output.Add(line.ToString());
            }
            return string.Join("\r\n",output);
        }
        internal static DisplayModifier Modifier(Stat stat,int level,int tier)
        {
            var lines=stat.Display.RenderEffects(stat,level,tier)
                .SelectMany(s=>s.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)).ToList();
            var notes=new List<ModifierNote>();
            bool special=IsFeature(stat);
            string name=stat.Code=="e"?"Evasion":stat.Code=="215"?"Master Offers (fixed)":stat.Name;
            if(stat.Code=="e"){
                double dodge=100*NumericPolicy.Dodge(stat.Component(level,tier));
                string phrase="(+"+dodge.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"% dodge chance)";
                lines[0]=lines[0]+" "+phrase;
                notes.Add(new ModifierNote(0,phrase,"Evasion and dodge chance",DodgeHelp));
            }
            if(stat.Code=="215")lines[0]=lines[0].Replace(" percentage points to the Master roll","% Master Offers");
            if(stat.IsRarityRoll && stat.Target=="prl")
                lines[0]=lines[0].Replace(" (Legend Offers can only spawn on Master Offers)","");
            if(stat.Code=="soh10"){
                for(int i=0;i<lines.Count;i++)if(lines[i].StartsWith("Area: ",StringComparison.Ordinal))lines[i]+=" sq";
                notes.Add(new ModifierNote(-1,null,"Before run modifiers","Chance and damage are shown before run modifiers."));
            }
            if(stat.Code=="Warwheel")
                notes.Add(new ModifierNote(-1,null,"Warwheel","The resulting Attack bonuses depend on your Dash bonuses."));
            foreach(var note in stat.Display.AdvisoryNotes(stat,level,tier)){
                if(stat.Code=="e")continue;
                int lineIndex=note.attachToHeader && special?-1:0;
                if(stat.Code=="TheEightColorStaff"){
                    int repeatLine=lines.FindIndex(l=>l.StartsWith("Repeat chance:",StringComparison.Ordinal));
                    lineIndex=repeatLine>=0?repeatLine:0;
                }
                notes.Add(new ModifierNote(lineIndex,null,note.title,note.text));
            }
            if(stat.Code!="TheEightColorStaff"){
                int chanceLine=lines.FindIndex(line=>Regex.IsMatch(line,@"^Chance: (?:1[0-9]{2}|[2-9][0-9]{2}|[0-9]{4,})(?:[.][0-9]+)?%"));
                if(chanceLine>=0)
                    notes.Add(new ModifierNote(chanceLine,null,"Activation chance","The listed chance is the item parameter. Activation still depends on the effect\u2019s trigger and requirements."));
            }
            return new DisplayModifier(name,lines.ToArray(),special?Kind(stat):null,notes.ToArray());
        }

        internal static DisplayModifier Modifier(Catalog catalog,JToken entry,int tier)
        {
            string code=(string)entry["Code"];
            int level=(int?)entry["Levels"]??0;
            if(tier>=0 && tier<5 && level>0 && code!=null && catalog.Stats.TryGetValue(code,out var stat))
                return Modifier(stat,level,tier);
            return new DisplayModifier(code??"Unknown modifier",new[]{"Gameplay details unavailable","Stored level: "+level});
        }

        internal static IEnumerable<PreviewLine> ItemLines(Catalog catalog,JObject item)
        {
            int rarity=(int?)item["Rarity"]??-1,tier=(int?)item["TierIndex"]??-1;
            var color=WorkshopTheme.Rarity(rarity);
            string subtype=(string)item["SubtypeCode"];
            string type=Type((int?)item["Type"]??-1);
            var meta=new List<string>{Rarity(rarity),type,tier>=0&&tier<5?"Tier "+(tier+1):"Unknown tier"};
            if((bool?)item["IsUnique"]==true)meta.Add("Unique");
            meta.Add(catalog.EquipSummary(item));
            yield return new PreviewLine(subtype==null?"Unknown item":catalog.Name(item),color,true);
            yield return new PreviewLine(string.Join(" · ",meta),color,false);
            yield return new PreviewLine("",UI.Ink,false);
            var parts=Data.Array(item,"Affixes").Select(entry=>Modifier(catalog,entry,tier)).ToArray();
            if(parts.Length==0)yield return new PreviewLine("This item has no modifiers.",WorkshopTheme.Secondary,false);
            foreach(var part in parts.Where(x=>!x.Special)){
                for(int i=0;i<part.Lines.Length;i++)
                    yield return new PreviewLine(part.Lines[i],i==0?UI.Ink:WorkshopTheme.Secondary,false,NoteFor(part,i));
            }
            if(parts.Any(x=>x.Special))yield return new PreviewLine("",UI.Ink,false);
            foreach(var part in parts.Where(x=>x.Special)){
                yield return new PreviewLine(part.Name+"  ·  "+part.Classification,UI.Pine,true,NoteFor(part,-1));
                for(int i=0;i<part.Lines.Length;i++)
                    yield return new PreviewLine(part.Lines[i],UI.Ink,false,NoteFor(part,i));
                yield return new PreviewLine("",UI.Ink,false);
            }
        }
        internal static ModifierNote NoteFor(DisplayModifier part,int lineIndex)
        {
            var matching=part.Notes.Where(n=>n.LineIndex==lineIndex).ToArray();
            if(matching.Length==0)return null;
            if(matching.Length==1)return matching[0];
            return new ModifierNote(lineIndex,matching[0].TargetPhrase,matching[0].Title,string.Join("\r\n\r\n",matching.Select(m=>m.Text)));
        }
        internal static IEnumerable<(string,Color,bool)> Item(Catalog catalog,JObject item)=>
            ItemLines(catalog,item).Select(row=>(row.Text,row.Color,row.Bold));
    }

    internal sealed class ItemView : RichTextBox
    {
        readonly ToolTip tip=new ToolTip {AutoPopDelay=15000,ShowAlways=true};
        ItemNoteSpan[] notes=Array.Empty<ItemNoteSpan>();
        ItemNoteSpan current;
        bool tipShown;
        internal IReadOnlyList<ItemNoteSpan> NoteSpans=>notes;
        internal string ActiveTooltipText{get;private set;}
        internal Point ActiveTooltipPoint{get;private set;}
        internal ItemView(string name)
        {
            Dock=DockStyle.Fill;ReadOnly=true;BorderStyle=BorderStyle.FixedSingle;
            BackColor=WorkshopTheme.Surface;ForeColor=UI.Ink;DetectUrls=false;WordWrap=true;
            AccessibleName=name;
            AccessibleDescription="Hover or click an info badge, or press F1, for calculation and mechanic notes.";
            MouseLeave+=(s,e)=>HideNote();
            VScroll+=(s,e)=>HideNote();
            Leave+=(s,e)=>HideNote();
        }
        void HideNote()
        {
            bool had=current!=null;
            current=null;ActiveTooltipText=null;Cursor=Cursors.IBeam;
            if(had)tip.Hide(this);
        }
        ItemNoteSpan HitTest(Point location,bool badgeOnly=false)
        {
            if(notes.Length==0 || TextLength==0)return null;
            int index=GetCharIndexFromPosition(location);
            if(index<0 || index>=TextLength)return null;
            var span=notes.FirstOrDefault(m=>badgeOnly
                ? index>=m.BadgeStart && index<m.BadgeStart+m.BadgeLength
                : index>=m.Start && index<m.Start+m.Length);
            if(span==null)return null;
            Point origin=GetPositionFromCharIndex(index);
            int charW=Math.Max(Font.Height,TextRenderer.MeasureText(Text[index].ToString(),Font).Width)+2;
            if(location.Y<origin.Y || location.Y>=origin.Y+Font.Height+4 || location.X<origin.X || location.X>=origin.X+charW)return null;
            return span;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var span=HitTest(e.Location);
            if(span==current)return;
            HideNote();
            if(span==null)return;
            current=span;Cursor=Cursors.Help;
            string wrapped=PlayerText.WrapTooltip(span.Text,64);
            var tipFont=SystemFonts.StatusFont??Font;
            var bodySize=TextRenderer.MeasureText(wrapped,tipFont);
            var titleSize=string.IsNullOrEmpty(span.Title)?Size.Empty:TextRenderer.MeasureText(span.Title,tipFont);
            int tipW=Math.Max(bodySize.Width,titleSize.Width)+28;
            int tipH=bodySize.Height+(string.IsNullOrEmpty(span.Title)?0:titleSize.Height+8)+20;
            Point below=PointToScreen(new Point(e.X,e.Y+Font.Height+4));
            Rectangle screen=Screen.FromControl(this).WorkingArea;
            Form owner=FindForm();
            Rectangle clamp=owner!=null && owner.Bounds.Width>=tipW+16?Rectangle.Intersect(owner.Bounds,screen):screen;
            if(clamp.Width<tipW+16 || clamp.Height<tipH+16)clamp=screen;
            int sx=Math.Max(clamp.Left+8,Math.Min(below.X,clamp.Right-tipW-8));
            int sy=below.Y;
            if(sy+tipH>clamp.Bottom-8)sy=PointToScreen(new Point(e.X,e.Y)).Y-tipH-6;
            sy=Math.Max(clamp.Top+8,Math.Min(sy,clamp.Bottom-tipH-8));
            Point local=PointToClient(new Point(sx,sy));
            ActiveTooltipText=wrapped;
            ActiveTooltipPoint=local;
            tip.ToolTipTitle=span.Title??"";
            if(!tipShown){tip.Show(wrapped,this,local.X,local.Y,15000);tipShown=true;}
            tip.Show(wrapped,this,local.X,local.Y,15000);
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if(e.Button!=MouseButtons.Left || SelectionLength!=0)return;
            var span=HitTest(e.Location,true);
            if(span==null)return;
            HideNote();
            UI.View(FindForm(),span.Title,span.Text);
        }
        protected override bool ProcessCmdKey(ref Message message,Keys keys)
        {
            if(keys==Keys.F1 && notes.Length!=0){
                var distinct=new List<ItemNoteSpan>();
                var seen=new HashSet<string>(StringComparer.Ordinal);
                foreach(var n in notes)if(seen.Add(n.Title+"\n"+n.Text))distinct.Add(n);
                if(distinct.Count==1)UI.View(FindForm(),distinct[0].Title,distinct[0].Text);
                else UI.View(FindForm(),"Item notes and calculation help",string.Join("\r\n\r\n",distinct.Select(n=>n.Title+"\r\n"+n.Text)));
                return true;
            }
            return base.ProcessCmdKey(ref message,keys);
        }
        protected override void Dispose(bool disposing)
        {if(disposing)tip.Dispose();base.Dispose(disposing);}

        internal void ShowItem(Catalog db,JObject item)
        {
            if(item==null){Text="Select an item to see its bonuses and effects.";notes=Array.Empty<ItemNoteSpan>();HideNote();return;}
            ShowLines(PlayerText.ItemLines(db,item));
        }
        internal void ShowLines(IEnumerable<(string text,Color color,bool bold)> lines)=>
            ShowLines(lines.Select(x=>new PreviewLine(x.text,x.color,x.bold)));
        internal void ShowLines(IEnumerable<PreviewLine> lines)
        {
            var rows=lines.ToArray();
            var colors=rows.Select(x=>x.Color).Concat(new[]{UI.Pine,WorkshopTheme.Secondary}).Distinct().ToList();
            var header=new StringBuilder(@"{\rtf1\ansi\uc1{\fonttbl{\f0 Segoe UI;}}{\colortbl ;");
            foreach(var c in colors)header.Append(@"\red").Append(c.R).Append(@"\green").Append(c.G).Append(@"\blue").Append(c.B).Append(';');
            header.Append(@"}\f0\fs").Append((int)Math.Round(Font.SizeInPoints*2)).Append(' ');
            var spans=new List<ItemNoteSpan>();
            int offset=0;
            void Emit(string text,Color color,bool bold){
                header.Append(@"\cf").Append(colors.IndexOf(color)+1).Append(bold?@"\b ":@"\b0 ");
                foreach(char ch in text){
                    if(ch=='\\'||ch=='{'||ch=='}')header.Append('\\').Append(ch);
                    else if(ch=='\r')continue;
                    else if(ch=='\n')header.Append(@"\line ");
                    else if(ch>127)header.Append(@"\u").Append((short)ch).Append('?');
                    else header.Append(ch);
                }
            }
            foreach(var row in rows){
                string text=row.Text??"";
                if(row.Note==null || text.Length==0){
                    Emit(text,row.Color,row.Bold);
                    offset+=text.Replace("\r","").Length;
                }else{
                    Color badgeColor=row.Color==UI.Pine?WorkshopTheme.Secondary:UI.Pine;
                    string badge=" "+PlayerText.InfoBadge;
                    int phraseIndex=string.IsNullOrEmpty(row.Note.TargetPhrase)?-1:text.IndexOf(row.Note.TargetPhrase,StringComparison.Ordinal);
                    if(phraseIndex>=0){
                        int insertAt=phraseIndex+row.Note.TargetPhrase.Length;
                        string before=text.Substring(0,insertAt);
                        string after=text.Substring(insertAt);
                        Emit(before,row.Color,row.Bold);
                        Emit(badge,badgeColor,false);
                        if(after.Length>0)Emit(after,row.Color,row.Bold);
                        int spanStart=offset+phraseIndex;
                        int badgeStart=offset+insertAt+1;
                        spans.Add(new ItemNoteSpan(spanStart,row.Note.TargetPhrase.Length+badge.Length,badgeStart,PlayerText.InfoBadge.Length,row.Note.Title,row.Note.Text));
                        offset+=text.Replace("\r","").Length+badge.Length;
                    }else{
                        Emit(text,row.Color,row.Bold);
                        Emit(badge,badgeColor,false);
                        int badgeStart=offset+text.Replace("\r","").Length+1;
                        spans.Add(new ItemNoteSpan(offset,text.Replace("\r","").Length+badge.Length,badgeStart,PlayerText.InfoBadge.Length,row.Note.Title,row.Note.Text));
                        offset+=text.Replace("\r","").Length+badge.Length;
                    }
                }
                header.Append(@"\line ");
                offset++;
            }
            Rtf=header.Append('}').ToString();
            notes=spans.ToArray();
            HideNote();
            SelectionStart=0;
        }
    }
}
