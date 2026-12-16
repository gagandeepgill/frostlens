using System;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

class Glass : Form {
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{
        get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x20|0x80000|0x80;return p;}
    }
    // A close sent to an overlay (taskkill without /F) asks FrostLens to exit
    // instead of throwing the overlay away under a still-running app.
    internal static Action CloseAsked;
    protected override void WndProc(ref Message m){
        if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
        if(m.Msg==0x10){var ask=CloseAsked;if(ask!=null)ask();return;}
        base.WndProc(ref m);
    }
    public Glass(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
    }
}

class Marks : Glass {
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    struct Blend { public byte Op,Flags,Alpha,Format; }
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dest,ref Point pt,ref Size size,IntPtr dc,ref Point src,uint key,ref Blend blend,uint flags);
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
    public Marks(){Text="FrostLens • Item priorities";}
    public static void Diamond(Graphics g,float x,float y,float r,Color color){
        using(var brush=new SolidBrush(color))
            g.FillPolygon(brush,new[]{new PointF(x-r,y),new PointF(x,y-r),new PointF(x+r,y),new PointF(x,y+r)});
    }
    public static bool Blue(Color c){
        if(c.B<68 || c.B-c.R<=17)return false;
        // Ordinary periwinkle and the pale cyan used on socketed modifiers.
        return c.B-c.G>17 && Math.Abs(c.G-c.R)<30 ||
            c.G-c.R>=12 && c.G-c.R<=70 && c.B>=c.G-3 && c.B-c.G<54;
    }
    public static bool Gold(Color c){
        return c.R>=85 && c.R<=215 && c.R-c.G>=9 && c.R-c.G<=37 && c.G-c.B>=22 && c.G-c.B<=66;
    }
    public static bool Glyph(Color c){return Blue(c)||Gold(c);}
    public static Rectangle Band(Stat s,Item item,Size size,int h){
        var box=s.Box;
        int mid=box.Top+box.Height/2;
        if((int)s.Kind>3||s.Detail=="value unclear"||box.Height<h*.006||box.Height>h*.024||
            box.Width<h*.035||box.Width>size.Width||Math.Abs(box.Left+box.Width/2-size.Width/2)>h*.071||
            item.Stats.Any(t=>t!=s && Math.Abs(t.Box.Top+t.Box.Height/2-mid)<h*.012))return Rectangle.Empty;
        int half=Math.Max(size.Width/2-box.Left,box.Right-size.Width/2)+h/125;
        int d=Math.Max(5,(int)Math.Round(h*.009));
        int top=mid-d,bottom=mid+d+1;
        foreach(var other in item.Stats.Where(x=>x!=s)){
            int y=other.Box.Top+other.Box.Height/2;
            if(y<mid)top=Math.Max(top,(y+mid+1)/2);
            else bottom=Math.Min(bottom,(y+mid+1)/2);
        }
        return Rectangle.Intersect(new Rectangle(Point.Empty,size),Rectangle.FromLTRB(size.Width/2-half,top,size.Width/2+half,bottom));
    }
    public static unsafe Bitmap Render(Item item,Bitmap source,int h,Build build,bool tip,string price=null){
        int extra=tip?Math.Max(35,h/29):0;
        var bitmap=new Bitmap(source.Width,source.Height+extra,PixelFormat.Format32bppPArgb);
        var area=new Rectangle(Point.Empty,source.Size);
        var points=new List<Tuple<int,int,Color>>();
        var a=source.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            var b=bitmap.LockBits(area,ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try{
                foreach(var s in item.Stats){
                    var box=Band(s,item,source.Size,h);
                    if(box.IsEmpty)continue;
                    Color c=PanelView.colors[(int)s.Kind];
                    int left=box.Right,right=box.Left,count=0;
                    for(int y=box.Top;y<box.Bottom;y++){
                        byte* p=(byte*)a.Scan0+y*a.Stride;
                        byte* q=(byte*)b.Scan0+y*b.Stride;
                        for(int x=box.Left;x<box.Right;x++){
                            int i=x*4;
                            var pixel=Color.FromArgb(p[i+2],p[i+1],p[i]);
                            if(!Glyph(pixel))continue;
                            int lum=Math.Min(255,Gold(pixel)?pixel.R*255/187:p[i]+4);
                            int alpha=lum*94/100;
                            q[i]=(byte)(c.B*alpha*lum/65025);
                            q[i+1]=(byte)(c.G*alpha*lum/65025);
                            q[i+2]=(byte)(c.R*alpha*lum/65025);
                            q[i+3]=(byte)alpha;
                            left=Math.Min(left,x);right=Math.Max(right,x);count++;
                        }
                    }
                    if(s.Matches && count>h/20 && left>h/65 && right<area.Width-h/65){
                        int mid=s.Box.Top+s.Box.Height/2;
                        points.Add(Tuple.Create(left-h/105,mid,c));
                        points.Add(Tuple.Create(right+h/105,mid,c));
                    }
                }
            }finally{bitmap.UnlockBits(b);}
        }finally{source.UnlockBits(a);}
        using(var g=Graphics.FromImage(bitmap)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            foreach(var p in points)Diamond(g,p.Item1,p.Item2,Math.Max(3,h*.0038f),p.Item3);
            if(tip){
                int w=Math.Min(area.Width-4,(int)(h*.43));
                var bar=new Rectangle((area.Width-w)/2,area.Height+3,w,extra-5);
                using(var bg=new SolidBrush(Color.FromArgb(246,12,17,22)))
                using(var pen=new Pen(Color.FromArgb(151,119,68)))
                using(var font=new Font("Cambria",Math.Max(14,h*.013f),GraphicsUnit.Pixel))
                using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
                    FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter}){
                    g.FillRectangle(bg,bar);g.DrawRectangle(pen,bar);
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    if(price==null)price=Market.Estimate(item,DateTime.Now);
                    string caption=item.Focus;
                    if(price!=""){
                        caption=price;
                        if(item.Comparison!=null){
                            string compact=item.Comparison+"   ·   "+(price.EndsWith(Market.AskingPrice)?Market.AskingPrice:"Recheck prices");
                            caption=g.MeasureString(compact,font).Width<=w-14?compact:item.Comparison;
                        }
                    }else if(g.MeasureString(build.Name+"   ·   "+caption,font).Width<=w-24){
                        caption=build.Name+"   ·   "+caption;
                    }else if(item.Comparison!=null && g.MeasureString(caption,font).Width>w-14){
                        caption=item.Comparison;
                    }
                    var textBox=Rectangle.Inflate(bar,-6,0);
                    float size=font.Size;
                    while(size>13 && g.MeasureString(caption,font).Width*size/font.Size>textBox.Width)size--;
                    using(var fit=new Font("Cambria",size,GraphicsUnit.Pixel))
                        g.DrawString(caption,fit,Brushes.Wheat,textBox,fmt);
                }
            }
        }
        return bitmap;
    }
    public bool ShowLegend=true;
    public void Present(Item item,Bitmap source,Rectangle card,Rectangle game,Point mouse,Build build,Func<Rectangle,bool> free=null,Func<Rectangle,bool> dock=null){
        Point dst;
        using(var bitmap=Legend.Compose(item,source,card,game,mouse,build,ShowLegend,out dst,free,dock))
            ShowLayer(bitmap,dst);
    }
    public void ShowLayer(Bitmap bitmap,Point dst){
        var dc=CreateCompatibleDC(IntPtr.Zero);
        if(dc==IntPtr.Zero){Hide();return;}
        IntPtr handle=IntPtr.Zero,old=IntPtr.Zero;
        try{
            handle=bitmap.GetHbitmap(Color.FromArgb(0));
            old=SelectObject(dc,handle);
            var blend=new Blend{Alpha=255,Format=1};
            var size=bitmap.Size;var src=Point.Empty;
            if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref dst,ref size,dc,ref src,0,ref blend,2)){Hide();return;}
            if(!Visible)Show();
        }finally{
            if(old!=IntPtr.Zero)SelectObject(dc,old);
            if(handle!=IntPtr.Zero)DeleteObject(handle);
            DeleteDC(dc);
        }
    }
}

#if TEST
// Recheck visible text and the spaces around it without running OCR over the tint.
sealed class HoverStamp {
    public readonly Rectangle Card;
    readonly List<Point> title=new List<Point>();
    readonly List<Point> light=new List<Point>(),dark=new List<Point>();
    public HoverStamp(Bitmap src,Rectangle card,Item item){
        Card=card;
        // The overlay leaves title glyphs alone. Check these separately so the
        // tint cannot keep itself alive when two items have the same modifiers.
        Rectangle name=Rectangle.Intersect(item.TitleBox,new Rectangle(Point.Empty,src.Size));
        for(int y=name.Top;y<name.Bottom;y+=2)for(int x=name.Left;x<name.Right;x+=2){
            Color c=src.GetPixel(x,y);
            if(Math.Max(c.R,Math.Max(c.G,c.B))>=178)title.Add(new Point(x,y));
        }
        int start=Math.Max(0,item.Stats.Min(s=>s.Box.Top)-card.Width/6);
        for(int y=start;y<src.Height;y+=3)for(int x=src.Width/5;x<src.Width*4/5;x+=4){
            var c=src.GetPixel(x,y);
            if(Math.Max(c.R,Math.Max(c.G,c.B))>=184)light.Add(new Point(x,y));
            else if(c.R<55&&c.B<55&&c.G<55&&(x+y)%5==0)dark.Add(new Point(x,y));
        }
    }
    public bool Matches(Bitmap current){return Matches(current,Rectangle.Empty);}
    public bool Matches(Bitmap current,Rectangle cursor){
        if(current.Size!=Card.Size||light.Count<10)return false;
        int misses=0;
        foreach(var p in title){
            if(cursor.Contains(p))continue;
            Color c=current.GetPixel(p.X,p.Y);
            if(Math.Max(c.R,Math.Max(c.G,c.B))<130&&++misses>Math.Max(3,title.Count/8))return false;
        }
        misses=0;
        foreach(var p in light){
            if(cursor.Contains(p))continue;
            Color c=current.GetPixel(p.X,p.Y);
            if(Math.Max(c.R,Math.Max(c.G,c.B))<128&&++misses>light.Count/18)return false;
        }
        misses=0;
        foreach(var p in dark){
            if(cursor.Contains(p))continue;
            Color c=current.GetPixel(p.X,p.Y);
            if(Math.Max(c.R,Math.Max(c.G,c.B))>145&&++misses>Math.Max(5,dark.Count/65))return false;
        }
        return true;
    }
}
#endif
