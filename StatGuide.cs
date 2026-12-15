using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

static class StatGuide {
    const int Width=510,Limit=6;
    // Only dock over scenery beside the card, outside the equipment area.
    // A second tooltip makes that fallback unsafe. Reuse the Alt capture.
    public static Func<Rectangle,bool> Scenery(Bitmap frame,Rectangle crop,Rectangle game,Rectangle card,Point mouse,Rectangle reserved){
        bool? single=null;
        var local=card;
        local.Offset(-crop.X,-crop.Y);
        return box=>{
            if(!crop.Contains(box) || reserved.IntersectsWith(box) || Inventory.Crop(game).IntersectsWith(box)
                || (box.Left<card.Right && box.Right>card.Left))return false;
            if(!single.HasValue)single=Detect.Find(frame,new Point(mouse.X-crop.X,mouse.Y-crop.Y),game.Height,local).IsEmpty;
            return single.Value;
        };
    }

    public static Rectangle Place(Item item,Rectangle occupied,Rectangle game,Point mouse,Func<Rectangle,bool> free,Func<Rectangle,bool> dock=null){
        if(free==null || item.State=="Off build" || item.Targets==null || item.Targets.Length==0)return Rectangle.Empty;
        double scale=Math.Max(.86,Math.Min(1.8,game.Height/1180.0));
        var box=Find(item,occupied,game,mouse,free,scale);
        double small=Math.Max(.86,scale*.84);
        if(box.IsEmpty && small<scale)box=Find(item,occupied,game,mouse,free,small);
        if(box.IsEmpty && dock!=null){
            box=Find(item,occupied,game,mouse,dock,scale);
            if(box.IsEmpty && small<scale)box=Find(item,occupied,game,mouse,dock,small);
        }
        return box;
    }

    static int Height(Item item){
        return 47+27*Math.Min(Limit,item.Targets.Length)+(item.ReadyToCompare?30:0);
    }
    static Rectangle Find(Item item,Rectangle occupied,Rectangle game,Point mouse,Func<Rectangle,bool> free,double scale){
        int w=(int)Math.Round(Width*scale);
        int h=(int)Math.Ceiling(Height(item)*scale);
        int gap=Math.Max(6,game.Height/160);
        int x=occupied.Left+(occupied.Width-w)/2;
        int y=Math.Max(game.Top,Math.Min(occupied.Top,game.Bottom-h));
        foreach(var p in new[]{new Point(x,occupied.Bottom+gap),new Point(x,occupied.Top-h-gap),
            new Point(occupied.Right+gap,y),new Point(occupied.Left-w-gap,y),
            new Point(Math.Min(occupied.Left,Inventory.Crop(game).Left)-w-gap,y)}){
            var r=new Rectangle(p,new Size(w,h));
            if(game.Contains(r) && !Rectangle.Inflate(r,18,18).Contains(mouse) && free(r))return r;
        }
        return Rectangle.Empty;
    }

    public static void Paint(Graphics g,Rectangle box,Item item,Build build){
        var saved=g.Save();
        g.SetClip(box,CombineMode.Intersect);
        g.TranslateTransform(box.Left,box.Top);
        float scale=box.Width/(float)Width;
        g.ScaleTransform(scale,scale);
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        int height=Height(item);
        using(var bg=new SolidBrush(Color.FromArgb(250,12,17,22)))
        using(var border=new Pen(Color.FromArgb(156,126,77)))
        using(var rule=new Pen(Color.FromArgb(70,62,48))){
            g.FillRectangle(bg,0,0,Width,height);
            g.DrawRectangle(border,1,1,Width-2,height-2);
            g.DrawLine(rule,14,36,Width-14,36);
            string title=build.Name+"   /   "+Reference.Label(item.Slot).ToUpperInvariant();
            bool unclear=item.State=="Check reading";
            string count=unclear?"Check numbers":item.Matched+" of "+item.Targets.Length+" found";
            var fit=GearScore.Rate(item,build);
            if(fit!=null)count="Fit "+fit.Points+"/100   ·   "+item.Matched+"/"+item.Targets.Length;
            if(item.Targets.Length>Limit)count+="   ·   "+(item.Targets.Length-Limit)+" more";
            PanelView.Label(g,title,15,7,295,19,PanelView.Gold,true,false,true);
            PanelView.Label(g,count,312,9,183,16,PanelView.White,false,true,true);
            int y=42;
            foreach(var t in item.Targets.Take(Limit)){
                string status=t.Hit?"Has":unclear?"Check":"Look for";
                PanelView.Label(g,status,15,y,69,16,t.Hit?PanelView.colors[0]:PanelView.Gold,true,false,true);
                PanelView.Label(g,t.Name,91,y,build.Custom?404:184,17,PanelView.White,false,false,true);
                if(!build.Custom)PanelView.Label(g,t.Why,281,y,214,16,PanelView.Muted,false,false,true);
                y+=27;
            }
            if(item.ReadyToCompare){
                g.DrawLine(rule,14,y,Width-14,y);
                PanelView.Label(g,"Worn item found",15,y+6,153,16,PanelView.colors[0],true,false,true);
                PanelView.Label(g,"Release Alt. Hold Shift over the spare.",169,y+6,330,16,PanelView.White,false,false,true);
            }
        }
        g.Restore(saved);
    }
}
