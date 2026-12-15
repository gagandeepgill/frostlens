using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Both cards and their placement come from the same immutable frame.
sealed class Comparison {
    readonly Reference left,right;
    readonly int equipped; // -1 left, +1 right, 0 no readable marker
    public readonly string[] Keys;
    public readonly Rectangle Cards;

    Comparison(Reference a,Reference b,int side,string[] keys,Rectangle cards){
        left=a;right=b;equipped=side;Keys=keys;Cards=cards;
    }
    public static Comparison Match(Reference a,Reference b,bool wornLeft,bool wornRight,Build build,Rectangle cards){
        if(a==null || b==null || wornLeft&&wornRight)return null;
        var keys=a.Shared(b,build).ToArray();
        if(keys.Length==0)return null;
        return new Comparison(a,b,wornLeft?-1:wornRight?1:0,keys,cards);
    }

    static bool Equipped(Fragment line){
        return Regex.IsMatch(line.Text.Trim(),@"^(currently\s+)?equipped\s*:?$",RegexOptions.IgnoreCase);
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
        var l=Reference.Read(model.Read(first.Where(line=>!Equipped(line)),build));
        var r=Reference.Read(model.Read(second.Where(line=>!Equipped(line)),build));
        return Match(l,r,first.Any(Equipped),second.Any(Equipped),build,Rectangle.Union(a,b));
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
        for(int count=Math.Min(6,Keys.Length);count>0;count--){
            Rectangle fallback=Rectangle.Empty;
            int h=Height(w,count);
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
    static int Height(int width,int count){return (int)Math.Round(width*(.116+.056*count));}

    static readonly Color Brass=Color.FromArgb(173,133,81),Ivory=Color.FromArgb(235,211,166),
        Violet=Color.FromArgb(187,189,250),Gain=Color.FromArgb(148,222,171),Loss=Color.FromArgb(244,153,130);

    public Bitmap Render(Size size){
        var layer=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(layer))
        using(var border=new Pen(Brass,1))
        using(var inset=new Pen(Color.FromArgb(97,Brass)))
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
            using(var bg=new LinearGradientBrush(new RectangleF(0,0,500,43),Color.FromArgb(62,47,32),Color.FromArgb(18,15,15),90f))
                g.FillRectangle(bg,1,1,498,42);
            g.DrawRectangle(border,1,1,498,h-2);
            g.DrawRectangle(inset,4,4,492,h-8);
            g.DrawLine(border,6,42,494,42);
            foreach(int x in new[]{14,250,486}){
                Marks.Diamond(g,x,42,5,Brass);
                Marks.Diamond(g,x,42,3,Color.FromArgb(46,32,23));
            }
            Action<string,Font,Color,float,float,float> label=(text,f,c,x,y,w)=>{
                if(g.MeasureString(text,f,1000,fmt).Width>w)f=small;
                using(var ink=new SolidBrush(c))g.DrawString(text,f,ink,new RectangleF(x-w/2,y-14,w,28),fmt);
            };
            label(equipped<0?"Equipped":equipped>0?"Candidate":"Left item",title,Ivory,89,23,152);
            label(Reference.Label(left.Slot).ToUpperInvariant(),title,Brass,250,23,160);
            label(equipped>0?"Equipped":equipped<0?"Candidate":"Right item",title,Ivory,411,23,152);
            for(int i=0;i<Keys.Length && Height(size.Width,i+1)<=size.Height;i++){
                float y=64+28*i;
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
