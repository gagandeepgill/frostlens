using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

static class Legend {
    static readonly string[] titles={"Damage","Defense","Priority","Situational","Original"};
    public static Rectangle Place(Item item,Rectangle card,Rectangle game,Point mouse,out bool tip){
        int h=game.Height, line=Math.Max(35,h/29),height=Math.Max(29,h/34);
        int width=Math.Min(card.Width-2,Math.Max(352,(int)(h*.444)));
        int x=card.Left+(card.Width-width)/2;
        var footer=new Rectangle(card.Left,card.Bottom,card.Width,line);
        tip=game.Contains(footer)&&!Rectangle.Inflate(footer,5,5).Contains(mouse);
        if(width<285)return Rectangle.Empty;
        var top=new Rectangle(x,card.Top+item.TitleTop-h/66-height,width,height);
        if(item.TitleTop>0&&game.Contains(top)&&!Rectangle.Inflate(top,6,6).Contains(mouse))return top;
        var below=new Rectangle(x,card.Bottom+3,width,height);
        if(!game.Contains(below)||Rectangle.Inflate(below,6,6).Contains(mouse))return Rectangle.Empty;
        tip=false;
        return below;
    }
    public static void Paint(Graphics g,Rectangle box){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using(var bg=new SolidBrush(Color.FromArgb(248,12,17,22)))
        using(var border=new Pen(Color.FromArgb(156,126,77)))
        using(var font=new Font("Cambria",Math.Min(box.Height*.48f,box.Width/30f),GraphicsUnit.Pixel))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
            g.FillRectangle(bg,box);
            g.DrawRectangle(border,box.Left+.5f,box.Top+.5f,box.Width-1.5f,box.Height-1.5f);
            float r=font.Size*.235f, space=font.Size*.41f;
            var widths=titles.Select(t=>g.MeasureString(t,font,1000,fmt).Width+2*r+space).ToArray();
            float pad=(box.Width-widths.Sum())/10;
            float x=box.Left,cy=box.Top+box.Height*.5f;
            for(int i=0;i<titles.Length;i++){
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
    public static Bitmap Compose(Item item,Bitmap source,Rectangle card,Rectangle game,Point mouse,Build build,bool enabled,out Point origin){
        bool tip;
        var key=Place(item,card,game,mouse,out tip);
        if(!enabled){
            key=Rectangle.Empty;
            var foot=new Rectangle(card.Left,card.Bottom,card.Width,Math.Max(35,game.Height/29));
            tip=game.Contains(foot)&&!Rectangle.Inflate(foot,5,5).Contains(mouse);
        }
        int height=Math.Max(35,game.Height/29);
        var header=new Rectangle(card.Left,card.Top+item.TitleTop-game.Height/66-height,card.Width,height);
        if(!key.IsEmpty && key.Top<card.Bottom)header.Y=key.Top-height;
        bool lift=!tip && item.TitleTop>0 && Market.Estimate(item,DateTime.Now)!="" &&
            game.Contains(header) && !Rectangle.Inflate(header,6,6).Contains(mouse);
        using(var marks=Marks.Render(item,source,game.Height,build,tip||lift)){
            var bounds=new Rectangle(card.Location,tip?marks.Size:card.Size);
            if(lift)bounds=Rectangle.Union(bounds,header);
            if(!key.IsEmpty)bounds=Rectangle.Union(bounds,key);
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
            }
            return layer;
        }
    }
}
