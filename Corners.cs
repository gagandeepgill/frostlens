using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;

// All coordinates are relative to the captured tooltip, including the cursor.
static class Corners {
    static readonly string[] Labels={"Damage","Defense","Build priority","Situational","Other stats"};

    public static Rectangle Find(Bitmap source,Item item,int height,Point cursor,bool right){
        if(item.BaseBox.IsEmpty || item.TitleBox.IsEmpty || item.Stats.Count==0 ||
            source.Width<height*.48 || item.BaseBox.Bottom<item.TitleBox.Bottom)return Rectangle.Empty;
        int max=Math.Min(height/68,source.Width/34);
        if(max<14)return Rectangle.Empty;
        int pad=Math.Max(4,height/240);
        int y=item.BaseBox.Bottom+height/60;
        // Detect.Find estimates the crop width. Require the actual banner to
        // reach the side we intend to use, even on a completely dark background.
        if(!Banner(source,item,right,pad,y-pad))return Rectangle.Empty;
        int stop=item.Stats.Min(s=>s.Box.Top)-pad;
        var frame=new Rectangle(Point.Empty,source.Size);
        for(int size=max;size>=14;size--){
            int width=(int)Math.Round(8.3*size);
            int x=right?source.Width-width-2*pad:2*pad;
            var box=new Rectangle(x,y,width,(int)Math.Round(6.8*size));
            var guard=Rectangle.Inflate(box,pad,pad);
            if(guard.Bottom>stop || !frame.Contains(guard) ||
                Rectangle.Inflate(guard,height/55,height/55).Contains(cursor) ||
                item.TextBoxes.Any(b=>guard.IntersectsWith(b)))continue;
            if(Clear(source,guard))return box;
        }
        return Rectangle.Empty;
    }

    static bool Banner(Bitmap source,Item item,bool right,int pad,int bottom){
        int x=right?source.Width-6*pad:2*pad;
        for(int y=Math.Max(0,item.TitleBox.Top-3*pad);y<Math.Min(bottom,source.Height);y++){
            int lit=0;
            for(int i=x;i<x+4*pad;i++){
                Color c=source.GetPixel(i,y);
                if(c.G>87 && Math.Abs(c.R-c.B)>18)lit++;
            }
            if(lit>=3*pad)return true;
        }
        return false;
    }

    // OCR can skip numbers, socket icons or part of a line. Veto visible ink
    // even when the recognizer reported no text here.
    public static unsafe bool Clear(Bitmap source,Rectangle region){
        if(!new Rectangle(Point.Empty,source.Size).Contains(region) || region.Width<=0 || region.Height<=0)return false;
        var data=source.LockBits(region,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            for(int y=0;y<data.Height;y++){
                byte* row=(byte*)data.Scan0+y*data.Stride;
                int muted=0;
                for(int x=0;x<data.Width;x++){
                    byte* p=row+x*4;
                    int v=Math.Max(p[0],Math.Max(p[1],p[2]));
                    if(v>=96 || (v>=72 && ++muted>=6))return false;
                }
            }
            return true;
        }finally{source.UnlockBits(data);}
    }

    public static void Paint(Graphics g,Rectangle box,bool price){
        var saved=g.Save();
        g.SetClip(box,CombineMode.Intersect);
        g.TranslateTransform(box.X,box.Y);
        g.ScaleTransform(box.Width/166f,box.Height/136f);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using(var shade=new SolidBrush(Color.FromArgb(205,6,7,9)))
        using(var rule=new LinearGradientBrush(new Rectangle(0,0,166,136),Color.Transparent,Color.Wheat,90f)){
            g.FillRectangle(shade,0,0,166,136);
            rule.InterpolationColors=new ColorBlend{Colors=new[]{Color.Transparent,Color.FromArgb(166,127,73),Color.Transparent},Positions=new[]{0f,.5f,1f}};
            g.FillRectangle(rule,price?0:164,0,1.4f,136);
        }
        if(price){
            Center(g,"EST. PRICE",23,16,Color.Wheat,false);
            Center(g,Market.Range+" Divine",63,24,PanelView.Gold,true);
            using(var pen=new Pen(Color.FromArgb(166,134,79))){
                g.DrawLine(pen,31,87,75,87);g.DrawLine(pen,91,87,135,87);
                g.DrawPolygon(pen,new[]{new Point(83,83),new Point(87,87),new Point(83,91),new Point(79,87)});
            }
            Center(g,Market.DateLabel+" listings",111,17,Color.FromArgb(217,211,199),false);
        }else{
            using(var font=new Font("Cambria",20,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
                for(int i=0;i<Labels.Length;i++){
                    int y=18+25*i;
                    var c=i==4?PanelView.White:PanelView.colors[i];
                    using(var ink=new SolidBrush(c))
                    using(var pen=new Pen(c,1.6f)){
                        if(i==4)g.DrawEllipse(pen,12,y-4,8,8);
                        else g.FillEllipse(ink,11,y-5,10,10);
                        g.DrawString(Labels[i],font,ink,new PointF(32,y),fmt);
                    }
                }
            }
        }
        g.Restore(saved);
    }

    static void Center(Graphics g,string text,int y,int px,Color ink,bool headline){
        using(var font=new Font(headline?"Cambria":"Segoe UI",px,headline?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(ink))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
            g.DrawString(text,font,brush,new PointF(83,y),fmt);
    }
}
