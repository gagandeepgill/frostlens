using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

[Flags]
enum GuideRows { None=0, Key=1, Price=2, Refresh=4 }

static class StatGuide {
    const int Width=510,Limit=6;
    // Keep scenery docking outside the inventory and the stash grid.
    // A second tooltip makes that fallback unsafe. Reuse the Alt capture.
    public static Func<Rectangle,bool> Scenery(Bitmap frame,Rectangle crop,Rectangle game,Rectangle card,Point mouse,Rectangle reserved){
        bool? single=null;
        var local=card;
        local.Offset(-crop.X,-crop.Y);
        return box=>{
            if(!crop.Contains(box) || reserved.IntersectsWith(box) || Inventory.Crop(game).IntersectsWith(box))return false;
            bool below=box.Top>=card.Bottom && box.Bottom<=game.Top+game.Height*69/100;
            if(!below && box.Left<card.Right && box.Right>card.Left)return false;
            if(box.Left<game.Left+game.Height*62/100 && box.Bottom>game.Top+game.Height*11/100)return false;
            if(!single.HasValue)single=Detect.Find(frame,new Point(mouse.X-crop.X,mouse.Y-crop.Y),game.Height,local).IsEmpty;
            return single.Value;
        };
    }

    public static Rectangle Place(Item item,Rectangle occupied,Rectangle game,Point mouse,Func<Rectangle,bool> free,Func<Rectangle,bool> dock=null,GuideRows rows=GuideRows.None){
        if(free==null || item.State=="Off build" || item.Targets==null || item.Targets.Length==0)return Rectangle.Empty;
        double scale=Math.Max(.86,Math.Min(1.8,game.Height/1180.0));
        double small=Math.Max(.86,scale*.84);
        int height=Height(item,rows);
        foreach(var allowed in new[]{free,dock}){
            if(allowed==null)continue;
            var box=Find(height,occupied,game,mouse,allowed,scale);
            if(box.IsEmpty && small<scale)box=Find(height,occupied,game,mouse,allowed,small);
            if(!box.IsEmpty)return box;
        }
        return Rectangle.Empty;
    }

    static int Height(Item item,GuideRows rows){
        return 47+27*Math.Min(Limit,item.Targets.Length)+(item.SaveTitle!=null || item.ReadyToCompare?30:0)
            +((rows&GuideRows.Key)!=0?34:0)+((rows&(GuideRows.Price|GuideRows.Refresh))!=0?34:0);
    }
    static Rectangle Find(int height,Rectangle occupied,Rectangle game,Point mouse,Func<Rectangle,bool> free,double scale){
        int w=(int)Math.Round(Width*scale);
        int h=(int)Math.Ceiling(height*(double)w/Width);
        int gap=Math.Max(6,game.Height/160);
        int x=occupied.Left+(occupied.Width-w)/2;
        int y=Math.Max(game.Top,Math.Min(occupied.Top,game.Bottom-h));
        int inside=Inventory.Crop(game).Left-w-gap;
        foreach(var p in new[]{new Point(x,occupied.Bottom+gap),new Point(x,occupied.Top-h-gap),
            new Point(Math.Min(x,inside),occupied.Bottom+gap),
            new Point(occupied.Right+gap,y),new Point(occupied.Left-w-gap,y),
            new Point(Math.Min(occupied.Left,Inventory.Crop(game).Left)-w-gap,y)}){
            var r=new Rectangle(p,new Size(w,h));
            if(game.Contains(r) && !Rectangle.Inflate(r,18,18).Contains(mouse) && free(r))return r;
        }
        return Rectangle.Empty;
    }

    public static void Paint(Graphics g,Rectangle box,Item item,Build build,GuideRows rows=GuideRows.None){
        var saved=g.Save();
        g.SetClip(box,CombineMode.Intersect);
        g.TranslateTransform(box.Left,box.Top);
        float scale=box.Width/(float)Width;
        g.ScaleTransform(scale,scale);
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        int height=Height(item,rows);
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
            if(item.SaveTitle!=null){
                g.DrawLine(rule,14,y,Width-14,y);
                PanelView.Label(g,item.SaveTitle,15,y+6,159,16,item.SaveConfirmed?PanelView.colors[0]:PanelView.Gold,true,false,true);
                PanelView.Label(g,item.SaveDetail,178,y+6,318,16,PanelView.White,false,false,true);
                y+=30;
            }else if(item.ReadyToCompare){
                g.DrawLine(rule,14,y,Width-14,y);
                PanelView.Label(g,"Worn item found",15,y+6,153,16,PanelView.colors[0],true,false,true);
                PanelView.Label(g,"Release Alt. Hold Shift over the spare.",169,y+6,330,16,PanelView.White,false,false,true);
                y+=30;
            }
            if((rows&(GuideRows.Price|GuideRows.Refresh))!=0){
                g.DrawLine(rule,14,y,Width-14,y);
                if((rows&GuideRows.Price)!=0){
                    PanelView.Label(g,"Est. price",15,y+7,113,17,PanelView.White,false,false,true);
                    PanelView.Label(g,Market.Range+" Divine",128,y+4,180,21,PanelView.Gold,true,false,true);
                    PanelView.Label(g,Market.DateLabel+" listings",312,y+7,183,16,PanelView.Muted,false,true,true);
                }else{
                    PanelView.Label(g,"Price expired. Check Greatbow listings in the tray.",15,y+7,480,17,PanelView.Muted,false,false,true);
                }
                y+=34;
            }
            if((rows&GuideRows.Key)!=0){
                g.DrawLine(rule,14,y,Width-14,y);
                Legend.Paint(g,new Rectangle(8,y+2,Width-16,32),false);
            }
        }
        g.Restore(saved);
    }
}
