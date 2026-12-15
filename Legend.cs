using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

static class Legend {
    static readonly string[] titles={"Damage","Defense","Priority","Situational","Original"};
    const int SingleRowWidth=420;
    // Check the untouched screen crop before drawing an external bar. The last
    // detected modifier may be followed by a row OCR missed or another item.
    public static Func<Rectangle,bool> FreeSpace(Bitmap frame,Rectangle crop){
        return box=>{
            box.Offset(-crop.X,-crop.Y);
            return Corners.Clear(frame,box);
        };
    }
    static bool Fits(Rectangle box,Rectangle game,Point mouse,Func<Rectangle,bool> free){
        return game.Contains(box) && !Rectangle.Inflate(box,6,6).Contains(mouse) && (free==null || free(box));
    }
    public static Rectangle Place(Item item,Rectangle card,Rectangle game,Point mouse,out bool tip,Func<Rectangle,bool> free=null,bool show=true){
        int h=game.Height, line=Math.Max(35,h/29),height=Math.Max(29,h/34);
        int width=Math.Min(card.Width-2,Math.Max(352,(int)(h*.444)));
        if(width<SingleRowWidth)height=Math.Max(52,height);
        int x=card.Left+(card.Width-width)/2;
        var footer=new Rectangle(card.Left,card.Bottom,card.Width,line);
        tip=Fits(footer,game,mouse,free);
        if(!show || width<260)return Rectangle.Empty;
        var top=new Rectangle(x,card.Top+item.TitleTop-h/66-height,width,height);
        if(item.TitleTop>0 && Fits(top,game,mouse,free))return top;
        var below=new Rectangle(x,card.Bottom+3,width,height);
        if(!Fits(below,game,mouse,free))return Rectangle.Empty;
        tip=false;
        return below;
    }
    public static void Paint(Graphics g,Rectangle box,bool framed=true){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using(var bg=new SolidBrush(Color.FromArgb(248,12,17,22)))
        using(var border=new Pen(Color.FromArgb(156,126,77)))
        using(var font=new Font("Cambria",box.Width<SingleRowWidth?15f:Math.Min(box.Height*.48f,box.Width/30f),GraphicsUnit.Pixel))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
            if(framed){
                g.FillRectangle(bg,box);
                g.DrawRectangle(border,box.Left+.5f,box.Top+.5f,box.Width-1.5f,box.Height-1.5f);
            }
            float r=font.Size*.235f, space=font.Size*.41f;
            var widths=titles.Select(t=>g.MeasureString(t,font,1000,fmt).Width+2*r+space).ToArray();
            bool wrap=box.Width<SingleRowWidth;
            float x=0,cy=0,pad=0;
            for(int i=0;i<titles.Length;i++){
                if(i==0 || (wrap && i==3)){
                    int count=wrap?(i==0?3:2):titles.Length;
                    pad=(box.Width-widths.Skip(i).Take(count).Sum())/(2*count);
                    x=box.Left;
                    cy=box.Top+box.Height*(wrap ? (i==0 ? .28f : .72f) : .5f);
                }
                var color=i==4?PanelView.White:PanelView.colors[i];
                using(var ink=new SolidBrush(color))
                using(var pen=new Pen(color,1.4f)){
                    if(i==4)g.DrawEllipse(pen,x+pad,cy-r,2*r,2*r);
                    else g.FillEllipse(ink,x+pad,cy-r,2*r,2*r);
                    g.DrawString(titles[i],font,ink,new PointF(x+pad+2*r+space,cy),fmt);
                }
                x+=widths[i]+2*pad;
            }
        }
    }
    public static Bitmap Compose(Item item,Bitmap source,Rectangle card,Rectangle game,Point mouse,Build build,bool enabled,out Point origin,Func<Rectangle,bool> free=null,Func<Rectangle,bool> dock=null,DateTime? now=null){
        bool tip,current;
        string estimate=Market.Estimate(item,now??DateTime.Now,out current);
        var cursor=new Point(mouse.X-card.X,mouse.Y-card.Y);
        var left=enabled?Corners.Find(source,item,game.Height,cursor,false):Rectangle.Empty;
        var right=current?Corners.Find(source,item,game.Height,cursor,true):Rectangle.Empty;
        var key=Place(item,card,game,mouse,out tip,free,enabled && left.IsEmpty);
        int height=Math.Max(35,game.Height/29);
        var header=new Rectangle(card.Left,card.Top+item.TitleTop-game.Height/66-height,card.Width,height);
        if(!key.IsEmpty && key.Top<card.Bottom)header.Y=key.Top-height;
        bool lift=!tip && item.TitleTop>0 &&
            Fits(header,game,mouse,free);
        var bounds=card;
        if(tip)bounds.Height+=height;
        if(lift)bounds=Rectangle.Union(bounds,header);
        if(!key.IsEmpty)bounds=Rectangle.Union(bounds,key);

        // Keep the original corners and external bars whenever possible.
        // A comparison can consume the whole price hint, so let it keep its own line.
        var rows=enabled && left.IsEmpty && key.IsEmpty?GuideRows.Key:GuideRows.None;
        if(right.IsEmpty && estimate!="" && ((!tip && !lift) || item.Comparison!=null))
            rows|=current?GuideRows.Price:GuideRows.Refresh;
        var guide=StatGuide.Place(item,bounds,game,mouse,free,dock,rows);
        // If only one extra row fits, keep the time-sensitive estimate.
        if(guide.IsEmpty && (rows&GuideRows.Key)!=0 && rows!=GuideRows.Key){
            rows&=~GuideRows.Key;
            guide=StatGuide.Place(item,bounds,game,mouse,free,dock,rows);
        }
        if(guide.IsEmpty && rows!=GuideRows.None){
            rows=GuideRows.None;
            guide=StatGuide.Place(item,bounds,game,mouse,free,dock);
        }
        if(!guide.IsEmpty)bounds=Rectangle.Union(bounds,guide);
        bool priceElsewhere=!right.IsEmpty || (rows&(GuideRows.Price|GuideRows.Refresh))!=0;
        using(var marks=Marks.Render(item,source,game.Height,build,tip||lift,priceElsewhere?"":estimate)){
            using(var ink=Graphics.FromImage(marks)){
                if(!left.IsEmpty)Corners.Paint(ink,left,false);
                if(!right.IsEmpty)Corners.Paint(ink,right,true);
            }
            origin=bounds.Location;
            var layer=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(layer)){
                if(lift){
                    g.DrawImage(marks,new Rectangle(card.Left-origin.X,card.Top-origin.Y,card.Width,card.Height),
                        0,0,card.Width,card.Height,GraphicsUnit.Pixel);
                    g.DrawImage(marks,new Rectangle(header.Left-origin.X,header.Top-origin.Y,header.Width,height),
                        0,card.Height,card.Width,height,GraphicsUnit.Pixel);
                }else g.DrawImageUnscaled(marks,card.Left-origin.X,card.Top-origin.Y);
                if(!key.IsEmpty){
                    key.Offset(-origin.X,-origin.Y);
                    Paint(g,key);
                }
                if(!guide.IsEmpty){
                    guide.Offset(-origin.X,-origin.Y);
                    StatGuide.Paint(g,guide,item,build,rows);
                }
            }
            return layer;
        }
    }
}
