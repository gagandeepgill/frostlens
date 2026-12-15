using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Target presence is separate from roll size. A weaker roll can still match.
sealed class ShiftChecklist {
    public readonly string Profile,Summary;
    public readonly GearPick Pick;
    public readonly int Left,Right,Total;
    public readonly List<KeyValuePair<string,string>> Rows=new List<KeyValuePair<string,string>>();

    public ShiftChecklist(Item a,Item b,Reference left,Reference right,int equipped,Build build){
        Profile=build.Name;
        if(build.Custom&&!build.Accepts(a.Slot))return;
        Left=a.Matched;Right=b.Matched;Total=a.Targets.Length;
        var gain=new List<string>();
        var loss=new List<string>();
        var missing=new List<string>();
        var both=new List<string>();
        // Each item was rated by Targets.Rate with the same build and slot.
        for(int i=0;i<Total;i++){
            var target=a.Targets[i];
            bool l=target.Hit,r=b.Targets[i].Hit;
            if(l==r){
                (l?both:missing).Add(target.Name);
                continue;
            }
            bool gained=equipped<0?r:l;
            var label=build.Custom?target.Name:WithRoll(target.Name,l?left:right);
            (gained?gain:loss).Add(label);
        }
        if(equipped==0){
            Summary="Compare by side";
            Add("Left only",gain);
            Add("Right only",loss);
        }else{
            if(Total>0)Pick=equipped<0?GearPick.Choose(a,b,left,right,build):GearPick.Choose(b,a,right,left,build);
            Summary=Left+Right==0?"No targets matched":gain.Count>0 && loss.Count>0?"Trade-off":
                gain.Count>0?"Candidate matches more":loss.Count>0?"Equipped matches more":"Same targets";
            if(Pick!=null && Pick.Before!=null)
                Rows.Add(new KeyValuePair<string,string>(build.Hybrid?"Before Hybrid":"Before Critical",Pick.Before));
            Add("Gain",gain);
            Add("Lose",loss);
        }
        Add("Still need",missing);
        Add("Both",both);
    }

    // Show the observed roll on the side that meets a target. Never infer a zero
    // or combine several elements into a single resistance number.
    static string WithRoll(string name,Reference item){
        string value=item.Get(name=="30+ Spirit"?"Spirit":name);
        if(name=="Elemental resist"){
            var elements=new[]{"Fire","Cold","Lightning"}.Where(e=>item.Get(e+" resist")!=null).ToArray();
            if(elements.Length==1 && item.Get("All elemental resists")==null)
                value=item.Get(elements[0]+" resist")+" "+elements[0].ToLowerInvariant();
            if(elements.Length==0 && item.Get("All elemental resists")!=null)
                value=item.Get("All elemental resists")+" all";
        }
        return value==null?name:name+"  ·  "+value;
    }

    void Add(string label,List<string> names){
        string line="";
        foreach(var name in names){
            if(line.Length>0 && line.Length+5+name.Length>36){
                Rows.Add(new KeyValuePair<string,string>(label,line));
                label="";line="";
            }
            line+=(line.Length>0?"  ·  ":"")+name;
        }
        if(line.Length>0)Rows.Add(new KeyValuePair<string,string>(label,line));
    }
}

// Both cards and their placement come from the same immutable frame.
sealed class Comparison {
    readonly Reference left,right;
    readonly int equipped; // -1 left, +1 right, 0 no readable marker
    public readonly string[] Keys;
    public readonly Rectangle Cards;

    public readonly ShiftChecklist Checklist;
    bool tracked;
    // Called on the UI thread only after the originating hold is still valid.
    public bool TrackEquipped(Build build){
        tracked=equipped!=0 && build.Track(equipped<0?left:right);
        return tracked;
    }
    Comparison(Reference a,Reference b,int side,string[] keys,Rectangle cards,ShiftChecklist checklist){
        left=a;right=b;equipped=side;Keys=keys;Cards=cards;Checklist=checklist;
    }
    public static Comparison Match(Item a,Item b,bool wornLeft,bool wornRight,Build build,Rectangle cards){
        if(a==null || b==null || a.Slot!=b.Slot || wornLeft&&wornRight)return null;
        var l=Reference.Read(a,forChecklist:true);
        var r=Reference.Read(b,forChecklist:true);
        if(l==null || r==null)return null;
        int side=wornLeft?-1:wornRight?1:0;
        var keys=l.Shared(r,build).ToArray();
        var checklist=new ShiftChecklist(a,b,l,r,side,build);
        if(keys.Length==0 && checklist.Total==0)return null;
        return new Comparison(l,r,side,keys,cards,checklist);
    }

    static bool Equipped(Fragment line){
        return Regex.IsMatch(line.Text.Trim(),@"^(currently\s+)?equipped\s*:?$",RegexOptions.IgnoreCase);
    }
    static bool Caption(Fragment[] lines,Item item){
        var labels=lines.Where(Equipped).ToArray();
        if(item==null || labels.Length!=1)return false;
        var box=labels[0].Box;
        var basis=item.BaseBox;
        return box.Height>0 && basis.Height>0 && box.Bottom<=basis.Top &&
            basis.Top-box.Bottom<=8*basis.Height &&
            Math.Abs(box.Left+box.Width/2-basis.Left-basis.Width/2)<=4*basis.Height;
    }
    static async Task<Fragment[]> Lines(Bitmap frame,Rectangle rect){
        using(var roi=frame.Clone(rect,PixelFormat.Format32bppArgb))
            return await Reader.Scan(roi).ConfigureAwait(false);
    }
    public static async Task<Comparison> Read(Bitmap frame,Point mouse,Model model,Build build){
        int h=frame.Height;
        var a=Detect.Find(frame,mouse,h);
        if(a.IsEmpty)return null;
        var b=Detect.Find(frame,mouse,h,a);
        if(b.IsEmpty || !Detect.Find(frame,mouse,h,a,b).IsEmpty)return null;
        if(a.Left>b.Left){var swap=a;a=b;b=swap;}
        if(a.Width<h*.30 || b.Width<h*.30 || b.Left-a.Right>h*.16 ||
            Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top)<h*.055)return null;
        // Separate adjacent cards before OCR. Keep room for the equipped caption.
        int split=(a.Right+b.Left)/2;
        var bounds=new Rectangle(Point.Empty,frame.Size);
        a=Rectangle.Intersect(bounds,Rectangle.FromLTRB(a.Left,a.Top-h/18,Math.Min(split,a.Right),a.Bottom+h/23));
        b=Rectangle.Intersect(bounds,Rectangle.FromLTRB(Math.Max(split,b.Left),b.Top-h/18,b.Right,b.Bottom+h/23));
        var first=await Lines(frame,a).ConfigureAwait(false);
        var second=await Lines(frame,b).ConfigureAwait(false);
        var l=model.Read(first.Where(line=>!Equipped(line)),build);
        var r=model.Read(second.Where(line=>!Equipped(line)),build);
        if(first.Any(Equipped) && second.Any(Equipped))return null;
        return Match(l,r,Caption(first,l),Caption(second,r),build,Rectangle.Union(a,b));
    }

    // No inferred direction from mouse position, equipment icons or saved gear.
    public string Delta(string key){
        if(equipped==0 || left.Get(key)==null || right.Get(key)==null)return "";
        decimal a,b;
        if(!decimal.TryParse(left.Get(key).TrimEnd('%'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out a) ||
           !decimal.TryParse(right.Get(key).TrimEnd('%'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out b))return "";
        decimal diff=equipped<0?b-a:a-b;
        if(diff==0)return "";
        return diff.ToString("+0.##;−0.##",CultureInfo.InvariantCulture)+(left.Get(key).EndsWith("%")?"%":"");
    }

    public Rectangle Place(Bitmap frame,Point mouse){
        int w=Math.Max(360,Math.Min(760,frame.Height*46/100));
        int x=Math.Max(0,Math.Min(frame.Width-w,Cards.Left+(Cards.Width-w)/2));
        int gap=Math.Max(5,frame.Height/180);
        // Prefer a complete checklist, then as many shared rolls as fit.
        // In a tight corner retain the old numeric panel if necessary.
        if(Checklist.Total>0){
            var full=Fit(frame,mouse,w,x,gap,true);
            if(!full.IsEmpty)return full;
        }
        return Fit(frame,mouse,w,x,gap,false);
    }
    Rectangle Fit(Bitmap frame,Point mouse,int w,int x,int gap,bool goals){
        for(int count=Math.Min(6,Keys.Length);count>=(goals?0:1);count--){
            Rectangle fallback=Rectangle.Empty;
            int h=Height(w,count,goals);
            int y=Math.Max(0,Math.Min(frame.Height-h,Cards.Top+(Cards.Height-h)/2));
            foreach(var box in new[]{new Rectangle(x,Cards.Bottom+gap,w,h),new Rectangle(x,Cards.Top-h-gap,w,h),
                new Rectangle(Cards.Left-w-gap,y,w,h),new Rectangle(Cards.Right+gap,y,w,h)}){
                if(!new Rectangle(Point.Empty,frame.Size).Contains(box) || Rectangle.Inflate(box,gap,gap).Contains(mouse))continue;
                if(Corners.Clear(frame,box))return box;
                if(fallback.IsEmpty)fallback=box;
            }
            // Preserve the most rows that fit, even over a textured inventory.
            if(!fallback.IsEmpty)return fallback;
        }
        return Rectangle.Empty;
    }
    int AdviceHeight {get{return Checklist.Pick==null?0:50;}}
    int Extra {get{return AdviceHeight+30+Checklist.Rows.Count*25;}}
    int Height(int width,int count,bool goals){
        return (int)Math.Round(width*(58+28*count+(goals?Extra:0))/500.0);
    }

    static readonly Color Brass=Color.FromArgb(173,133,81),Ivory=Color.FromArgb(235,211,166),
        Violet=Color.FromArgb(187,189,250),Gain=Color.FromArgb(148,222,171),Loss=Color.FromArgb(244,153,130);

    public Bitmap Render(Size size){
        var layer=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(layer))
        using(var border=new Pen(Brass,1))
        using(var inset=new Pen(Color.FromArgb(97,Brass)))
        using(var action=new Font("Cambria",22f,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var title=new Font("Georgia",16f,GraphicsUnit.Pixel))
        using(var font=new Font("Cambria",19f,GraphicsUnit.Pixel))
        using(var small=new Font("Cambria",16f,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
            Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
            float scale=size.Width/500f,h=size.Height/scale;
            g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(246,11,10,12));
            bool goals=Checklist.Total>0 && size.Height>=Height(size.Width,0,true);
            int offset=goals?AdviceHeight:0;
            int banner=goals?65+offset:42;
            using(var bg=new LinearGradientBrush(new RectangleF(0,0,500,banner+1),Color.FromArgb(62,47,32),Color.FromArgb(18,15,15),90f))
                g.FillRectangle(bg,1,1,498,banner);
            g.DrawRectangle(border,1,1,498,h-2);
            g.DrawRectangle(inset,4,4,492,h-8);
            g.DrawLine(border,6,banner,494,banner);
            foreach(int x in new[]{14,250,486}){
                Marks.Diamond(g,x,banner,5,Brass);
                Marks.Diamond(g,x,banner,3,Color.FromArgb(46,32,23));
            }
            Action<string,Font,Color,float,float,float> label=(text,f,c,x,y,w)=>{
                if(g.MeasureString(text,f,1000,fmt).Width>w)f=small;
                using(var ink=new SolidBrush(c))g.DrawString(text,f,ink,new RectangleF(x-w/2,y-14,w,28),fmt);
            };
            if(offset>0){
                var pick=Checklist.Pick;
                label(pick.Action,action,pick.Upgrade?Gain:Color.Wheat,250,20,468);
                label(pick.Reason,font,Ivory,250,42,468);
                g.DrawLine(inset,24,56,476,56);
            }
            string worn=tracked?"Equipped · tracked":"Equipped";
            label(equipped<0?worn:equipped>0?"Candidate":"Left item",title,Ivory,89,23+offset,152);
            label(goals?Checklist.Profile:Reference.Label(left.Slot).ToUpperInvariant(),title,Ivory,250,23+offset,195);
            label(equipped>0?worn:equipped<0?"Candidate":"Right item",title,Ivory,411,23+offset,152);
            if(goals){
                string suffix="/"+Checklist.Total+(Checklist.Total==1?" target":" targets");
                label(Checklist.Left+suffix,small,Ivory,89,46+offset,145);
                label(Checklist.Right+suffix,small,Ivory,411,46+offset,145);
                label(Checklist.Summary,small,Color.Wheat,250,46+offset,190);
                int rowY=85+offset;
                foreach(var row in Checklist.Rows){
                    Color shade=row.Key=="Gain"?Gain:row.Key=="Lose"?Loss:
                        row.Key=="Still need"?Color.Wheat:Violet;
                    label(row.Key,small,shade,76,rowY,124);
                    var face=g.MeasureString(row.Value,font,1000,fmt).Width>343?small:font;
                    using(var brush=new SolidBrush(Ivory))
                    using(var align=new StringFormat(fmt){Alignment=StringAlignment.Near})
                        g.DrawString(row.Value,face,brush,new RectangleF(143,rowY-14,343,28),align);
                    rowY+=25;
                }
                if(size.Height>=Height(size.Width,1,true))g.DrawLine(border,18,rowY-8,482,rowY-8);
            }
            for(int i=0;i<Keys.Length && Height(size.Width,i+1,goals)<=size.Height;i++){
                float y=64+(goals?Extra:0)+28*i;
                string key=Keys[i],delta=Delta(key);
                Color tint=delta.StartsWith("+",StringComparison.Ordinal)?Gain:Loss;
                if(i!=0)g.DrawLine(inset,36,y-14,464,y-14);
                label(key,font,Violet,250,y,194);
                bool changeLeft=delta.Length!=0 && equipped>0,changeRight=delta.Length!=0 && equipped<0;
                label(left.Get(key),font,changeLeft?tint:Ivory,changeLeft?113:89,y,changeLeft?78:136);
                label(right.Get(key),font,changeRight?tint:Ivory,changeRight?387:411,y,changeRight?78:136);
                if(delta.Length!=0)label(delta,small,tint,equipped<0?455:45,y,76);
            }
        }
        return layer;
    }
}
