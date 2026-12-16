using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Globalization;
using System.IO;
using System.Text;

// The right-aligned desktop panel uses a fixed fraction of the client height.
// Only inspect pixels already in the user's single capture.
sealed partial class Inventory {
    static readonly Dictionary<string,Rectangle> slots=new Dictionary<string,Rectangle>{
        {"bows",new Rectangle(67,116,89,182)},{"quivers",new Rectangle(442,116,88,182)},
        {"helmets",new Rectangle(254,103,90,89)},{"body armours",new Rectangle(254,210,90,138)},
        {"amulets",new Rectangle(373,199,40,40)},{"belts",new Rectangle(255,367,88,37)},
        {"gloves",new Rectangle(137,318,88,87)},{"boots",new Rectangle(373,318,87,87)},
        {"rings",new Rectangle(185,258,40,40)},{"rings2",new Rectangle(373,258,40,40)}
    };
    struct Icon { public ulong Shape,Dim; public double Mean; }
    readonly Dictionary<string,Icon> icons=new Dictionary<string,Icon>();
    // The last observation belongs to this scan only. Snapshots inherit the
    // baseline, never an unconfirmed sample from another gesture.
    readonly Dictionary<string,Icon> observed=new Dictionary<string,Icon>();
    public readonly HashSet<string> Pending=new HashSet<string>();
    // Message state only. An unsuccessful Alt read cannot identify a side.
    public readonly HashSet<string> FailedAlt=new HashSet<string>();
    public readonly HashSet<string> Inspected=new HashSet<string>();
    // A restored match needs a fresh look at its slot before it can label a side.
    public readonly HashSet<string> AwaitingIcon=new HashSet<string>();
    public static string Label(string key){
        return key=="rings2"?"Ring 2":key=="rings"?"Ring 1":Reference.Label(key);
    }
    public string Reminder(){
        if(Pending.Count==0)return "";
        string key=Pending.OrderBy(k=>k).First();
        return "Alt over equipped "+Label(key)+(Pending.Count>1?"  +"+(Pending.Count-1)+" more":"");
    }
    // Session-only icon shapes from a verified inventory. A tooltip can cover
    // the heading on the next Alt press. Require corroboration in that frame.
    readonly Dictionary<string,Icon> panel=new Dictionary<string,Icon>();
    public Inventory Snapshot(){
        var next=new Inventory();
        foreach(var pair in panel)next.panel.Add(pair.Key,pair.Value);
        foreach(var pair in icons)next.icons.Add(pair.Key,pair.Value);
        next.Pending.UnionWith(Pending);
        next.Inspected.UnionWith(Inspected);
        next.AwaitingIcon.UnionWith(AwaitingIcon);
        next.FailedAlt.UnionWith(FailedAlt);
        return next;
    }
    public void Reset(string key){
        Pending.Remove(key);
        Inspected.Remove(key);
        FailedAlt.Remove(key);
        AwaitingIcon.Remove(key);
        icons.Remove(key);
        observed.Remove(key);
    }
    public void Confirm(string key,bool replacement=false){
        FailedAlt.Remove(key);
        AwaitingIcon.Remove(key);
        bool pending=Pending.Remove(key);
        Icon current;
        if(observed.TryGetValue(key,out current))icons[key]=current;
        else if(pending || replacement)icons.Remove(key);
    }
    static Rectangle Scale(Bitmap frame,Rectangle r){return Scale(frame.Size,r);}
    static Rectangle Scale(Size frame,Rectangle r){
        double unit=frame.Height/973.0;
        return new Rectangle(frame.Width-(int)((600-r.X)*unit),(int)(r.Y*unit),
            (int)(r.Width*unit),(int)(r.Height*unit));
    }
    public static string AtSlot(Size size,Point mouse){
        if(size.Height<720 || size.Width<size.Height*.62)return null;
        foreach(var slot in slots)
            if(Hover(size,slot.Key).Contains(mouse))return slot.Key;
        return null;
    }
    // A hold is fixed to its original slot. Never sample the screen again to
    // extend it. A one-cell fallback cannot walk into the next backpack item.
    public static Rectangle AltArea(Size size,Point p,Bitmap frame=null,string slot=null){
        if(size.Height<720 || size.Width<size.Height*.62)return Rectangle.Empty;
        double unit=size.Height/973.0;
        foreach(var pair in slots){
            var box=Hover(size,pair.Key);
            if(box.Contains(p))return slot==null || slot==pair.Key || slot=="rings" && pair.Key=="rings2"
                ?box:Rectangle.Empty;
        }
        // Twelve columns and five rows. Scale edges independently so the
        // right and bottom cells don't accumulate rounding errors.
        Func<int,int> x=i=>size.Width-(int)Math.Round((585.0-47.5*i)*unit);
        Func<int,int> y=i=>(int)Math.Round((530.5+47.5*i)*unit);
        if(p.X<x(0)||p.X>=x(12)||p.Y<y(0)||p.Y>=y(5))return Rectangle.Empty;
        int col=0,row=0;
        while(p.X>=x(col+1))col++;
        while(p.Y>=y(row+1))row++;
        var cell=Rectangle.FromLTRB(x(col),y(row),x(col+1),y(row+1));
        if(frame==null || slot=="rings" || slot=="amulets" || slot=="charms")return cell;
        // Look for the contiguous green selection behind the art. Neighbouring
        // icons, partial rows and ambiguous groups must not enlarge a hold.
        var hits=new Dictionary<Point,int>();
        Func<int,int,int> tint=(i,j)=>{
            if(i<0 || i>=12 || j<0 || j>=5)return 0;
            var key=new Point(i,j);
            int n;
            if(hits.TryGetValue(key,out n))return n;
            for(int a=1;a<=10;a++)for(int b=1;b<=10;b++){
                var c=frame.GetPixel(x(i)+(x(i+1)-x(i))*a/11,y(j)+(y(j+1)-y(j))*b/11);
                if(Selected(c))n++;
            }
            return hits[key]=n;
        };
        if(tint(col,row)<12)return cell;
        int l=col,r=col,t=row,bottom=row;
        while(tint(l-1,row)>=12)l--;
        while(tint(r+1,row)>=12)r++;
        while(tint(col,t-1)>=12)t--;
        while(tint(col,bottom+1)>=12)bottom++;
        int w=r-l+1,h=bottom-t+1;
        if(!Footprint(w,h,slot))return cell;
        int total=0;
        for(int i=l;i<=r;i++){
            if(tint(i,t-1)>=12 || tint(i,bottom+1)>=12)return cell;
            for(int j=t;j<=bottom;j++){
                if(tint(i,j)<12 || tint(l-1,j)>=12 || tint(r+1,j)>=12)return cell;
                total+=tint(i,j);
            }
        }
        return total>=w*h*40?Rectangle.FromLTRB(x(l),y(t),x(r+1),y(bottom+1)):cell;
    }
    static bool Selected(Color c){return c.G>=23 && c.G<=110 && c.G>c.R+12 && c.G>c.B+10;}
    static bool Footprint(int w,int h,string slot){
        if(w==1){
            if(h==1)return slot==null || slot=="rings" || slot=="amulets" || slot=="charms";
            return h==2 && (slot==null || slot=="life flasks" || slot=="mana flasks");
        }
        return w==2 && h>=1 && h<=4 && (slot==null || h==Rows(slot));
    }
    static int Rows(string slot){
        return slot=="bows"?4:slot=="body armours" || slot=="quivers"?3:
            slot=="boots" || slot=="helmets" || slot=="gloves"?2:slot=="belts"?1:0;
    }
    // Pointer only, no frame: the pointer rests in the stash or shop panel
    // region at least one stash cell from where the press started.
    public static bool StashGlide(Size game,Point p,Point from){
        int h=game.Height;
        double cell=47.5*h/973;
        if(h<720 || p.X<0 || p.X>=h*.62 || p.Y<h*.11 || p.Y>=h)return false;
        return Math.Max(Math.Abs(p.X-from.X),Math.Abs(p.Y-from.Y))>=cell;
    }
    // Stash tabs have different origins. Only accept an isolated rectangular
    // highlight in the left panel. Keep its sampled edges inside the tint.
    public static Rectangle StashArea(Bitmap frame,Point p,string slot=null){
        double cell=47.5*frame.Height/973;
        if(frame.Height<720 || p.X>=frame.Height*.62 || p.Y<frame.Height*.11)return Rectangle.Empty;
        int step=Math.Max(3,(int)Math.Round(cell/10));
        int dx=(int)(cell*2.25),dy=(int)(cell*4.25);
        int l=frame.Width,r=-1,t=frame.Height,b=-1,hits=0;
        for(int y=Math.Max(0,p.Y-dy);y<=Math.Min(frame.Height-1,p.Y+dy);y+=step)
        for(int x=Math.Max(0,p.X-dx);x<=Math.Min(frame.Width-1,p.X+dx);x+=step){
            if(!Selected(frame.GetPixel(x,y)))continue;
            l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);hits++;
        }
        var area=Rectangle.FromLTRB(l,t,r+1,b+1);
        if(!area.Contains(p) || r>=frame.Height*.62 || t<frame.Height*.11)return Rectangle.Empty;
        double w=(r-l+step)/cell,h=(b-t+step)/cell;
        int cols=(int)Math.Round(w),rows=(int)Math.Round(h);
        if(Math.Abs(w-cols)>.18 || Math.Abs(h-rows)>.18 || rows<1 || rows>4 ||
            !Footprint(cols,rows,slot) || hits*step*step<.4*cols*rows*cell*cell)return Rectangle.Empty;
        // Reject L-shaped groups or gaps between separate items.
        for(int i=0;i<cols;i++)for(int j=0;j<rows;j++){
            int count=0;
            for(int x=1;x<=5;x++)for(int y=1;y<=5;y++){
                var c=frame.GetPixel(l+area.Width*(6*i+x)/(6*cols),t+area.Height*(6*j+y)/(6*rows));
                if(Selected(c))count++;
            }
            if(count<4)return Rectangle.Empty;
        }
        return area;
    }
    static bool CloseButton(Bitmap frame){
        if(frame.Height<720 || frame.Width<frame.Height*.62)return false;
        // Require the red close control and the gold title in their expected
        // positions before spending time on OCR. Ignore chat and other panels.
        var close=Scale(frame,new Rectangle(562,55,14,14));
        int red=0;
        for(int i=0;i<5;i++)for(int j=0;j<5;j++){
            var c=frame.GetPixel(close.X+i*close.Width/5,close.Y+j*close.Height/5);
            if(c.R>60 && c.R>c.G*2 && c.R>c.B*2)red++;
        }
        return red>=5;
    }
    public static bool PanelEdges(Bitmap frame){
        if(!CloseButton(frame))return false;
        var title=Scale(frame,new Rectangle(236,48,128,31));
        int gold=0;
        for(int x=0;x<20;x++){
            var c=frame.GetPixel(title.X+x*title.Width/20,title.Top+title.Height/2);
            if(c.R>160 && c.G>140 && c.B<c.R)gold++;
        }
        return gold>=6;
    }
    // An equipped tooltip can darken the title underneath it. Still require
    // the close button and an exact inventory heading in this same image.
    public static bool DimTitle(Bitmap frame,Rectangle card,Point mouse){
        if(card.IsEmpty || AtSlot(frame.Size,mouse)==null || !CloseButton(frame))return false;
        // The stat rows can be narrower than the tooltip's dark edge.
        return PanelEdges(frame) || card.IntersectsWith(Scale(frame,new Rectangle(232,48,132,31)));
    }
    static async Task<bool> ReadDimTitle(Bitmap frame){
        var title=Scale(frame,new Rectangle(232,48,132,31));
        using(var roi=frame.Clone(title,PixelFormat.Format32bppArgb)){
            // A chest or helmet can shade only the first letter. Contrast
            // then varies by column. The middle half avoids bright borders.
            for(int x=0;x<roi.Width;x++){
                int green=0;
                for(int y=roi.Height/4;y<3*roi.Height/4;y++)green=Math.Max(green,roi.GetPixel(x,y).G);
                int threshold=Math.Max(32,green/2);
                for(int y=0;y<roi.Height;y++)roi.SetPixel(x,y,roi.GetPixel(x,y).G>=threshold?Color.White:Color.Black);
            }
            using(var heading=new Bitmap(roi,300,300*roi.Height/roi.Width)){
                var rows=await Reader.Heading(heading).ConfigureAwait(false);
                return rows.Length==1 && rows[0].Text.Trim().Equals("Inventory",StringComparison.OrdinalIgnoreCase);
            }
        }
    }
    static async Task<bool> Open(Bitmap frame){
        if(!PanelEdges(frame))return false;
        var title=Scale(frame,new Rectangle(236,48,128,31));
        using(var crop=frame.Clone(title,PixelFormat.Format32bppArgb))
        using(var heading=new Bitmap(crop,300,300*crop.Height/crop.Width)){
            var rows=await Reader.Heading(heading).ConfigureAwait(false);
            return rows.Any(l=>l.Text.Trim().Equals("Inventory",StringComparison.OrdinalIgnoreCase));
        }
    }

    // Coarse luminance only. A highlight can tint a slot without changing its
    // shape. A different shape can invalidate a reference, never supply stats.
    static Icon Fingerprint(Bitmap frame,Rectangle rect,double? referenceMean=null){
        var light=new int[64];
        for(int i=0;i<64;i++){
            int x=rect.X+(2*(i%8)+1)*rect.Width/16,y=rect.Y+(2*(i/8)+1)*rect.Height/16;
            for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){
                var c=frame.GetPixel(x+dx,y+dy);
                light[i]+=c.R+c.G+c.B;
            }
        }
        double mean=referenceMean??light.Average();
        var result=new Icon{Mean=mean};
        for(int i=0;i<64;i++){
            if(light[i]>mean+6*27)result.Shape|=1UL<<i;
            if(light[i]>mean+4*27)result.Dim|=1UL<<i;
        }
        return result;
    }
    static bool Changed(Icon old,Icon current){
        // A tint can push the entire shape below the normal contrast cutoff.
        // Preserve an exact dim match across that transition. If both normal
        // masks are empty, still detect removal of a previously dim icon.
        ulong diff=old.Shape^current.Shape;
        if(old.Shape==0 || current.Shape==0){
            if(old.Dim==current.Dim)return false;
            if(diff==0 && old.Dim!=0)diff=old.Dim^current.Dim;
        }
        int bits=0;
        for(;diff!=0;diff&=diff-1)bits++;
        return bits>=14;
    }

    static int Bits(ulong mask){
        int count=0;
        for(;mask!=0;mask&=mask-1)count++;
        return count;
    }
    bool MatchesIcon(Bitmap frame,string key){
        Icon old;
        if(!panel.TryGetValue(key,out old) || Bits(old.Shape)<7 || Bits(old.Shape)>56)return false;
        var current=Fingerprint(frame,Scale(frame,slots[key]));
        return current.Shape!=0 && Bits(old.Shape^current.Shape)<=6 && Bits(old.Dim^current.Dim)<=8;
    }
    // Compare an uncovered portion against the original contrast threshold.
    // Never use a single pixel from the tooltip to prove the inventory.
    static bool VisibleMatch(Bitmap frame,Rectangle rect,Rectangle card,Icon prior){
        var blocked=Rectangle.Inflate(card,2,2);
        ulong visible=0;
        for(int i=0;i<64;i++){
            int x=rect.X+(2*(i%8)+1)*rect.Width/16,y=rect.Y+(2*(i/8)+1)*rect.Height/16;
            if(!blocked.Contains(x,y))visible|=1UL<<i;
        }
        if(Bits(visible)<24 || Bits(prior.Shape&visible)<6 || Bits(~prior.Dim&visible)<6)return false;
        var current=Fingerprint(frame,rect,prior.Mean);
        return Bits((prior.Shape^current.Shape)&visible)<=2 && Bits((prior.Dim^current.Dim)&visible)<=3;
    }
    public bool KnownPanel(Bitmap frame,Rectangle card,Point mouse){
        Recall();
        string key=AtSlot(frame.Size,mouse);
        if(key==null || card.IsEmpty || panel.Count<3)return false;
        // Do not use a saved profile or a single hovered icon as panel evidence.
        var shapes=new HashSet<ulong>();
        foreach(var entry in panel){
            if(entry.Key==key || card.IntersectsWith(Scale(frame,slots[entry.Key])))continue;
            if(MatchesIcon(frame,entry.Key))shapes.Add(entry.Value.Shape);
            if(shapes.Count>=3)return true;
        }
        // A centered card can leave just the belt fully outside the OCR
        // crop. Require a complete neighbor before checking visible pieces.
        if(shapes.Count==0 || key!="boots" && key!="gloves" && key!="rings2")return false;
        foreach(var entry in panel){
            if(entry.Key==key || shapes.Contains(entry.Value.Shape))continue;
            var rect=Scale(frame,slots[entry.Key]);
            if(card.IntersectsWith(rect) && VisibleMatch(frame,rect,card,entry.Value))shapes.Add(entry.Value.Shape);
            if(shapes.Count>=3)return true;
        }
        // Two neighbours (gloves can be partly covered) and the hovered item's
        // own unchanged icon, as the last I saw it, are three matches. A tall boots card hides the
        // heading and close button, so the panel edges cannot be required.
        return shapes.Count==2 && (key=="boots" || key=="gloves") &&
            AboveArmour(frame,card,key,Scale(frame,slots[key]));
    }
    // Work only on a draft. Lens validates the gesture and the active build
    // before publishing any observations.
    public async Task<string> Read(Bitmap frame,Point mouse,Rectangle card,bool shift){
        // An Alt that found no card proves nothing about the panel. The game's
        // short plain box before the card would otherwise flag its neighbours.
        if(!shift && card.IsEmpty)return null;
        Recall();
        bool verified=await Open(frame).ConfigureAwait(false) ||
            !shift && DimTitle(frame,card,mouse) && await ReadDimTitle(frame).ConfigureAwait(false);
        if(!verified && (shift || !KnownPanel(frame,card,mouse)))return null;
        if(shift)card=Detect.Find(frame,mouse,frame.Height);
        string hovered;
        Observe(frame,mouse,card,!shift,out hovered,rememberPanel:verified,hint:Hint(frame,mouse));
        return hovered;
    }
    // An inventory tap doesn't depend on the pointer. A covered slot cannot
    // establish a new baseline. No item rolls come from the icon alone.
    public static Rectangle Crop(Rectangle game){
        int w=Math.Min(game.Width,(game.Height*5+7)/8);
        return new Rectangle(game.Right-w,game.Top,w,game.Height);
    }
    // A card starting left of the crop can hide an icon while all of its
    // modifier text is outside the image. Look for both edges of a title
    // banner reaching into the equipment area. Its bottom is unknown.
    static Rectangle ClippedCard(Bitmap frame){
        int h=frame.Height,first=Scale(frame,slots["bows"]).Left;
        int previous=-1,width=0;
        for(int y=0;y<h/2;y++){
            int x=0,hits=0;
            for(int i=0;i<frame.Width && i-x<=4;i+=4){
                var c=frame.GetPixel(i,y);
                if(c.G<75 || Math.Max(c.R,c.B)<120)continue;
                x=i+4;
                hits++;
            }
            if(x<=first || hits*4<x*.85)continue;
            if(previous>=0 && y-previous>=h/30 && y-previous<=h/12 && Math.Abs(x-width)<h/60)
                return new Rectangle(0,previous,Math.Max(width,x),h-previous);
            previous=y;width=x;
        }
        return Rectangle.Empty;
    }
    // The pointer is in frame pixels. Slots under it, its key hint or the
    // game's short plain box are left unchecked, never flagged or learned.
    public async Task<int> ScanPanel(Bitmap frame,Point? pointer=null){
        if(!await Open(frame).ConfigureAwait(false))return -1;
        var center=new Point(frame.Width/2,frame.Height/4);
        string unused;
        var card=Detect.Find(frame,center,frame.Height);
        // Only a pointer on a worn slot puts a hint or plain box over the
        // equipment. A backpack item's hint stays below it.
        var hidden=Rectangle.Empty;
        if(pointer!=null && AtSlot(frame.Size,pointer.Value)!=null){
            var p=pointer.Value;
            hidden=Hint(frame,p);
            if(Detect.Single(frame,p,frame.Height).IsEmpty)hidden=Rectangle.Union(hidden,PlainBox(frame,p));
        }
        else pointer=null;
        return Observe(frame,center,card,false,out unused,ClippedCard(frame),hint:hidden,pointer:pointer);
    }
    // About 250 ms after the pointer reaches a worn slot and before its card,
    // the game can show a dark box with the item name and two numbered rows,
    // centred above the pointer (2560 x 1372 clips: up to 420 x 130 px,
    // bottom 25 px above the tip). Allow for longer rows.
    static Rectangle PlainBox(Bitmap frame,Point p){
        int h=frame.Height;
        return Rectangle.FromLTRB(p.X-h/5,p.Y-h/7,p.X+h/5,p.Y);
    }
    // The game's pointer is a crystal below and right of its tip.
    static Rectangle PointerBox(Bitmap frame,Point p){
        int h=frame.Height;
        return new Rectangle(p.X-h/150,p.Y-h/150,h*4/100,h*5/100);
    }
    static int Samples(Rectangle rect,Rectangle area){
        int n=0;
        for(int i=0;i<64;i++)
            if(area.Contains(rect.X+(2*(i%8)+1)*rect.Width/16,rect.Y+(2*(i/8)+1)*rect.Height/16))n++;
        return n;
    }
    // The game draws its pointer and a key hint box ("Alt Inspect", "Shift
    // Alt Price Check") beside the hovered item, outside the item's card.
    // The hint starts just right of the item and is about a seventh of the
    // client height wide. Either one over a neighbouring icon reads as a swap.
    static Rectangle Hint(Bitmap frame,Point p){
        int h=frame.Height,right=p.X+h/4;
        foreach(var slot in slots){
            var hover=Hover(frame.Size,slot.Key);
            if(hover.Contains(p))right=hover.Right+h/50+h*3/20;
        }
        return Rectangle.FromLTRB(p.X-h/60,p.Y-h/40,right,p.Y+h*7/100);
    }
    // A centered card above gloves or boots can cover almost every other
    // slot. Require a verified inventory and strong prior icon agreement.
    // The OCR crop is clipped at the right edge over boots.
    // Proven: the heading or three other worn icons show the inventory. The
    // hovered item's own icon is then not needed, so a newly worn pair of
    // boots or gloves is recognised on its first Alt.
    bool AboveArmour(Bitmap frame,Rectangle card,string key,Rectangle rect,bool proven=false,Point mouse=default(Point)){
        int h=frame.Height;
        int center=card.Left+(int)(h*.253);
        bool clipped=key=="boots" && card.Right==frame.Width;
        if(card.Top>rect.Top-h/8 || Math.Abs(card.Bottom-rect.Top)>h/17)return false;
        if(Math.Abs(center-rect.Left-rect.Width/2)>(clipped?rect.Width/2:h/38) &&
            !PushedLeft(frame,card,key,rect,center))return false;
        return StableIcon(frame,key,rect) || proven && Worn(frame,rect,mouse);
    }
    // Owner, 16 Dec 2026 (Nemesis Track Cinched Boots): with advanced mods
    // (Prefix/Suffix labels and tiers) a boots card is wider than Detect's
    // box and the game pushes it left so it ends at the window edge. Its
    // measured left edge, mirrored about the title centre, must reach that
    // edge, and the boots must lie under the card.
    static bool PushedLeft(Bitmap frame,Rectangle card,string key,Rectangle rect,int center){
        if(key!="boots")return false;
        var body=Detect.Body(frame,card);
        return body.Left<card.Left && Math.Abs(2*center-body.Left-frame.Width)<=frame.Height/60 &&
            rect.Left>=body.Left && rect.Right<=frame.Width;
    }
    bool StableIcon(Bitmap frame,string key,Rectangle rect){
        Icon prior;
        if(!panel.TryGetValue(key,out prior) || Bits(prior.Shape)<7 || Bits(prior.Shape)>56)return false;
        var current=Fingerprint(frame,rect);
        // Both outlines must retain three quarters of their bright samples.
        // Dim pixels vary more with hover tint. Still reject a changed icon.
        return !Changed(prior,current) &&
            Bits(prior.Shape&current.Shape)*4>=3*Math.Max(Bits(prior.Shape),Bits(current.Shape)) &&
            Bits(prior.Dim&current.Dim)*2>=Bits(prior.Dim|current.Dim);
    }
    // The pointer crystal sits on the hovered icon and the hover tint shifts
    // a few samples. Compare only the samples beside the pointer, with the
    // small tolerance used for partly covered neighbours. Proof of the slot
    // only: the caller never learns this icon as a baseline.
    bool BesidePointer(Bitmap frame,string key,Rectangle rect,Point mouse){
        Icon prior;
        if(!panel.TryGetValue(key,out prior) || Bits(prior.Shape)<7 || Bits(prior.Shape)>56)return false;
        var blocked=PointerBox(frame,mouse);
        ulong visible=0;
        for(int i=0;i<64;i++)
            if(!blocked.Contains(rect.X+(2*(i%8)+1)*rect.Width/16,rect.Y+(2*(i/8)+1)*rect.Height/16))visible|=1UL<<i;
        // The crystal can hide most of a small icon's bright outline. Its
        // dim body and the dark background beside it must still agree.
        if(Bits(visible)<24 || Bits(prior.Dim&visible)<6 || Bits(~prior.Dim&visible)<6)return false;
        var current=Fingerprint(frame,rect,prior.Mean);
        return Bits((prior.Shape^current.Shape)&visible)<=2 && Bits((prior.Dim^current.Dim)&visible)<=3;
    }
    // The hovered slot holds an item: beside the pointer crystal its icon has
    // bright samples and a dark background (clip frames: the amulet can show
    // only 4 bright samples beside the crystal), and no bright line
    // runs across it (a card's rule over the slot). Proof that the slot is
    // not empty or covered, never a baseline.
    static bool Worn(Bitmap frame,Rectangle rect,Point mouse){
        var blocked=PointerBox(frame,mouse);
        ulong visible=0;
        double light=0;
        for(int i=0;i<64;i++){
            int x=rect.X+(2*(i%8)+1)*rect.Width/16,y=rect.Y+(2*(i/8)+1)*rect.Height/16;
            if(blocked.Contains(x,y))continue;
            visible|=1UL<<i;
            for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){var c=frame.GetPixel(x+dx,y+dy);light+=c.R+c.G+c.B;}
        }
        if(Bits(visible)<24)return false;
        // The bright crystal would raise the contrast cutoff: use the mean
        // of the samples beside it.
        var now=Fingerprint(frame,rect,light/Bits(visible));
        if(Bits(visible)<24 || Bits(now.Shape&visible)<4 || Bits(~now.Dim&visible)<6)return false;
        for(int row=0;row<8;row++)if(((now.Shape>>(row*8))&255)==255)return false;
        return true;
    }
    // A short slot can sit under the padded bottom of the advanced tooltip.
    // Resolve position from the previous visible slot and this frame's other
    // icons. The caller must still verify the item class before saving.
    bool AboveSmallSlot(Bitmap frame,Point mouse,Rectangle card,string key,Rectangle rect,bool verifiedTitle){
        if(key!="rings" && key!="rings2" && key!="amulets" && key!="belts")return false;
        int h=frame.Height;
        int center=card.Right==frame.Width?card.Left+(int)(h*.253):card.Left+card.Width/2;
        bool separated=card.Bottom+h/200<=rect.Top && card.Left<=rect.Left && card.Right>=rect.Right;
        if(card.Top>rect.Top-h/8)return false;
        int offset=rect.Left+rect.Width/2-center,depth=card.Bottom-rect.Top;
        // A tall amulet tooltip can extend across the ring below it. The
        // pointer and the item class still have to agree on the amulet.
        if(key=="amulets" && card.Right==frame.Width && Math.Abs(offset)<=rect.Width/2 &&
            depth>=0 && depth<=h/8 && (verifiedTitle || KnownPanel(frame,card,mouse)))
            return StableIcon(frame,key,rect) || BesidePointer(frame,key,rect,mouse) || Worn(frame,rect,mouse);
        // Some right ring tooltips shift left instead of clipping. An
        // extended belt crop can include text below the whole belt. For
        // either exceptional position require the unchanged icon as proof.
        bool inset=key=="rings2" && frame.Width-card.Right<=h/30 &&
            offset>h/38 && offset<=h/14 && Math.Abs(depth)<=h/8;
        bool deep=key=="belts" && verifiedTitle && Math.Abs(offset)<=h/100 &&
            depth>h/14 && depth<=h/8;
        // With the inventory proven, the ring's own old icon is not needed:
        // a newly worn ring is recognised on its first Alt.
        if(inset && (verifiedTitle || KnownPanel(frame,card,mouse)) && Worn(frame,rect,mouse))return true;
        if(inset || deep){
            Icon prior;
            if(!panel.TryGetValue(key,out prior) || Bits(prior.Shape)<7 || Bits(prior.Shape)>56)return false;
            var now=Fingerprint(frame,rect);
            bool same=now.Shape==prior.Shape && now.Dim==prior.Dim || inset && BesidePointer(frame,key,rect,mouse);
            return same && (verifiedTitle || KnownPanel(frame,card,mouse));
        }
        if((!separated && Math.Abs(offset)>h/38) || Math.Abs(depth)>h/14)return false;
        // A centered belt tooltip can cover all nine neighbors. Only a
        // visible heading can substitute for the three independent matches.
        if(MatchesIcon(frame,key) || BesidePointer(frame,key,rect,mouse) || key!="belts" && Worn(frame,rect,mouse))
            return verifiedTitle || KnownPanel(frame,card,mouse);
        // A centered ring card can shade part of the icon. Require three
        // independent neighbors and a shared pattern across multiple rows.
        // This proves the slot only. Never learn the shaded icon as a baseline.
        Icon old;
        if((key!="rings" && key!="rings2") || Math.Abs(center-rect.Left-rect.Width/2)>h/100 ||
            !panel.TryGetValue(key,out old) || !KnownPanel(frame,card,mouse))return false;
        var current=Fingerprint(frame,rect);
        ulong shared=old.Shape & current.Shape;
        int common=Bits(shared);
        if(common<7 || common*5<2*Math.Max(Bits(old.Shape),Bits(current.Shape)))return false;
        int rows=0;
        for(int i=0;i<8;i++){
            ulong row=(shared>>(i*8))&255;
            if(row!=0 && row!=255)rows++;
        }
        return rows>=3;
    }
    internal int Observe(Bitmap frame,Point mouse,Rectangle card,bool inspect,out string hovered,Rectangle clipped=default(Rectangle),bool rememberPanel=true,Rectangle hint=default(Rectangle),Point? pointer=null){
        observed.Clear();
        // Alt reads at the pointer. I looks from the panel centre but knows
        // where the pointer rests.
        var tip=pointer??mouse;
        hovered=null;
        var other=card.IsEmpty?Rectangle.Empty:Detect.Find(frame,mouse,frame.Height,card);
        if(!other.IsEmpty && !Detect.Find(frame,mouse,frame.Height,card,other).IsEmpty)return 0;
        // A card sized to a long line (a bow) reaches past Detect's fixed
        // width. Slots under its measured body are covered too.
        var body=Detect.Body(frame,card,other);
        var otherBody=Detect.Body(frame,other,card);
        int count=0;
        foreach(var slot in slots){
            var rect=Scale(frame,slot.Value);
            var safe=Rectangle.Inflate(rect,frame.Height/40,frame.Height/20);
            if(!clipped.IsEmpty && safe.IntersectsWith(clipped))continue;
            // Alt can place the tooltip just beside the worn item. Keep the
            // larger guard for passive scans, stacked cards and vertical edges.
            bool target=inspect && !card.IsEmpty && other.IsEmpty && Hover(frame.Size,slot.Key).Contains(mouse);
            int gap=Math.Max(rect.Left-card.Right,card.Left-rect.Right);
            bool adjacent=target && (gap>=frame.Height/200 || WornBounds.Beside(frame,card,rect));
            if(target && !adjacent && safe.IntersectsWith(card) && (
                (slot.Key=="gloves" || slot.Key=="boots") &&
                    AboveArmour(frame,card,slot.Key,rect,rememberPanel || KnownPanel(frame,card,mouse),mouse) ||
                AboveSmallSlot(frame,mouse,card,slot.Key,rect,rememberPanel))){
                hovered=slot.Key;
                continue;
            }
            if(!adjacent && (safe.IntersectsWith(card) || safe.IntersectsWith(other) ||
                safe.IntersectsWith(body) || safe.IntersectsWith(otherBody)))continue;
            // Never sample or learn a neighbour under the pointer or its key hint.
            bool under=Hover(frame.Size,slot.Key).Contains(tip);
            if(!under && rect.IntersectsWith(hint))continue;
            // On I the hovered icon carries the pointer, the hover tint and
            // possibly the plain box. Leave it to Alt or the next I.
            if(under && pointer!=null && !inspect)continue;
            var key=slot.Key;
            Icon old,current=Fingerprint(frame,rect);
            // The pointer can cover a small icon on its own Alt. Its samples
            // could then flag the slot or become its baseline. Leave both to
            // the read, and to the next I with the pointer elsewhere.
            if(inspect && under && Samples(rect,PointerBox(frame,tip))>=14){
                count++;
                if(target && current.Shape!=0)hovered=key;
                continue;
            }
            if(rememberPanel)panel[key]=current;
            observed[key]=current;
            // Small changes must not move the baseline between confirmations.
            if(!icons.TryGetValue(key,out old)){
                // A newly seen icon cannot prove a pre-restart item with no baseline.
                if(!AwaitingIcon.Contains(key))icons[key]=current;
            }
            else if(Changed(old,current))Pending.Add(key);
            else if(current.Shape!=0)AwaitingIcon.Remove(key);
            count++;
            if(target && current.Shape!=0)hovered=key;
        }
        if(rememberPanel)Keep(panel);
        return count;
    }
}

// Worn-slot icons from the last inventory FrostLens saw, kept between
// restarts and build switches. They only prove that the inventory is open
// (three unchanged neighbours, KnownPanel). They never supply stats, never
// flag a slot for a recheck and never become a slot's baseline. The file is a
// cache: an unreadable one is ignored and replaced by the next verified look.
sealed partial class Inventory {
#if TEST
    // Checks stay independent of each other unless one opts in.
    internal static string MemoryFile=null;
#else
    internal static string MemoryFile=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrostLens","panel.tsv");
#endif
    static readonly object memoryLock=new object();
    static Dictionary<string,Icon> remembered;
    static string rememberedFile;
    static Dictionary<string,Icon> Memory(){
        if(remembered!=null && rememberedFile==MemoryFile)return remembered;
        remembered=new Dictionary<string,Icon>();
        rememberedFile=MemoryFile;
        try{
            if(MemoryFile!=null && File.Exists(MemoryFile))
                foreach(var line in File.ReadAllLines(MemoryFile)){
                    var f=line.Split('\t');
                    if(f.Length!=4 || !slots.ContainsKey(f[0]))continue;
                    remembered[f[0]]=new Icon{Shape=ulong.Parse(f[1],NumberStyles.HexNumber),
                        Dim=ulong.Parse(f[2],NumberStyles.HexNumber),Mean=double.Parse(f[3],CultureInfo.InvariantCulture)};
                }
        }catch(Exception){remembered.Clear();}
        return remembered;
    }
    // Fill only the slots this session has not seen itself.
    void Recall(){
        lock(memoryLock){
            if(MemoryFile==null)return;
            foreach(var pair in Memory())if(!panel.ContainsKey(pair.Key))panel[pair.Key]=pair.Value;
        }
    }
    // Called after a verified look. Writes a few hundred bytes, and only when
    // an icon changed.
    static void Keep(Dictionary<string,Icon> seen){
        lock(memoryLock){
            if(MemoryFile==null)return;
            var memory=Memory();
            bool changed=false;
            foreach(var pair in seen){
                Icon old;
                if(memory.TryGetValue(pair.Key,out old) && old.Shape==pair.Value.Shape && old.Dim==pair.Value.Dim)continue;
                memory[pair.Key]=pair.Value;
                changed=true;
            }
            if(!changed)return;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(MemoryFile));
                var text=new StringBuilder();
                foreach(var pair in memory.OrderBy(p=>p.Key,StringComparer.Ordinal))
                    text.Append(pair.Key).Append('\t').Append(pair.Value.Shape.ToString("x16")).Append('\t')
                        .Append(pair.Value.Dim.ToString("x16")).Append('\t')
                        .Append(pair.Value.Mean.ToString("R",CultureInfo.InvariantCulture)).Append('\n');
                string temp=MemoryFile+".tmp";
                File.WriteAllText(temp,text.ToString());
                if(File.Exists(MemoryFile))File.Replace(temp,MemoryFile,null);
                else File.Move(temp,MemoryFile);
            }catch(Exception){}
        }
    }
    internal static void ForgetMemory(){lock(memoryLock){remembered=null;rememberedFile=null;}}
}

// Brief click-through summary beside the inventory. Counts describe the
// visible slot regions and the available references separately.
sealed class InventorySummary {
    public readonly int Checked,Saved;
    public readonly string Progress;
    public readonly string Detail;
    readonly bool warning;
    public InventorySummary(int count,Build build){
        Checked=count;Saved=build.SavedCount;Progress=build.SaveProgress;
        var pending=build.Inventory.Pending.OrderBy(k=>k).Select(Inventory.Label).ToArray();
        warning=pending.Length>0 || count<10 || build.DifferentImport || build.PartialCount>0;
        if(pending.Length>0){
            int shown=build.DifferentImport?1:3;
            Detail=(build.DifferentImport?"Different import  ·  Hold Alt again on ":"Hold Alt again  ·  ")+string.Join(", ",pending.Take(shown));
            if(pending.Length>shown)Detail+=" +"+(pending.Length-shown);
        }else if(count==0)Detail="Equipment area obscured";
        else if(count<10)Detail="Some slots were hidden";
        else if(build.PartialCount>0){
            var slot=Inventory.Positions.First(k=>build.AtPosition(k)!=null && build.AtPosition(k).Partial);
            Detail="Retry Alt on "+Inventory.Label(slot)+" for missing stats";
        }
        else if(Saved==0)Detail="Hold Alt on worn gear to save its stats";
        else Detail=build.Source==null?"Using saved rolls for this build":build.LoadoutLabel;
    }
    public Rectangle Place(Rectangle game){
        var panel=Inventory.Crop(game);
        int width=Math.Min(panel.Left-game.Left-24,Math.Max(320,Math.Min(580,game.Height*34/100)));
        return width<280?Rectangle.Empty:new Rectangle(panel.Left-width-10,game.Top+game.Height/15,width,width*100/420);
    }
    public Bitmap Render(Size size){
        var image=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(image))
        using(var edge=new Pen(Color.FromArgb(171,132,76)))
        using(var gold=new SolidBrush(Color.FromArgb(238,209,157)))
        using(var accent=new SolidBrush(warning?Color.Wheat:Color.FromArgb(158,218,201)))
        using(var heading=new Font("Cambria",22,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var body=new Font("Cambria",18,GraphicsUnit.Pixel))
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
            FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter}){
            g.ScaleTransform(size.Width/420f,size.Height/100f);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(245,16,14,14));
            g.DrawRectangle(edge,1,1,418,98);
            g.DrawLine(edge,23,39,397,39);
            Marks.Diamond(g,210,39,4,gold.Color);
            g.DrawString("Equipment   ·   "+Checked+"/10 slots checked",heading,gold,new RectangleF(8,6,404,30),format);
            g.DrawString(Progress,body,Brushes.Ivory,new RectangleF(8,44,404,24),format);
            g.DrawString(Detail,body,accent,new RectangleF(8,68,404,24),format);
        }
        return image;
    }
}
