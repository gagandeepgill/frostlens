using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

// The right-aligned desktop panel uses a fixed fraction of the client height.
// Only inspect pixels already in the user's single Alt or Shift capture.
sealed class Inventory {
    static readonly Dictionary<string,Rectangle> slots=new Dictionary<string,Rectangle>{
        {"bows",new Rectangle(67,116,89,182)},{"quivers",new Rectangle(442,116,88,182)},
        {"helmets",new Rectangle(254,103,90,89)},{"body armours",new Rectangle(254,210,90,138)},
        {"amulets",new Rectangle(373,199,40,40)},{"belts",new Rectangle(255,367,88,37)},
        {"gloves",new Rectangle(137,318,88,87)},{"boots",new Rectangle(373,318,87,87)},
        {"rings",new Rectangle(185,258,40,40)},{"rings2",new Rectangle(373,258,40,40)}
    };
    readonly Dictionary<string,ulong> icons=new Dictionary<string,ulong>();
    public readonly HashSet<string> Pending=new HashSet<string>();
    public readonly HashSet<string> Inspected=new HashSet<string>();
    public static string Label(string key){
        return key=="rings2"?"Ring 2":key=="rings"?"Ring 1":Reference.Label(key);
    }
    public string Reminder(){
        if(Pending.Count==0)return "";
        string key=Pending.OrderBy(k=>k).First();
        return "Alt over equipped "+Label(key)+(Pending.Count>1?"  +"+(Pending.Count-1)+" more":"");
    }
    public Inventory Snapshot(){
        var next=new Inventory();
        foreach(var pair in icons)next.icons.Add(pair.Key,pair.Value);
        next.Pending.UnionWith(Pending);
        next.Inspected.UnionWith(Inspected);
        return next;
    }
    public void Reset(string key){
        Pending.Remove(key);
        Inspected.Remove(key);
        icons.Remove(key);
    }
    static Rectangle Scale(Bitmap frame,Rectangle r){
        double unit=frame.Height/973.0;
        return new Rectangle(frame.Width-(int)((600-r.X)*unit),(int)(r.Y*unit),
            (int)(r.Width*unit),(int)(r.Height*unit));
    }
    static async Task<bool> Open(Bitmap frame){
        if(frame.Height<720 || frame.Width<frame.Height*.62)return false;
        // Require the red close control and the gold title in their expected
        // positions before spending time on OCR. Ignore chat and other panels.
        var close=Scale(frame,new Rectangle(562,55,14,14));
        int red=0;
        for(int i=0;i<5;i++)for(int j=0;j<5;j++){
            var c=frame.GetPixel(close.X+i*close.Width/5,close.Y+j*close.Height/5);
            if(c.R>60 && c.R>c.G*2 && c.R>c.B*2)red++;
        }
        if(red<5)return false;
        var title=Scale(frame,new Rectangle(236,48,128,31));
        int gold=0;
        for(int x=0;x<20;x++){
            var c=frame.GetPixel(title.X+x*title.Width/20,title.Top+title.Height/2);
            if(c.R>160 && c.G>140 && c.B<c.R)gold++;
        }
        if(gold<6)return false;
        using(var crop=frame.Clone(title,PixelFormat.Format32bppArgb))
        using(var heading=new Bitmap(crop,300,300*crop.Height/crop.Width)){
            var rows=await Reader.Recognize(heading,1,175,5).ConfigureAwait(false);
            return rows.Any(l=>l.Text.Trim().Equals("Inventory",StringComparison.OrdinalIgnoreCase));
        }
    }

    // Coarse luminance only. A highlight can tint a slot without changing its
    // shape. A different shape can invalidate a reference, never supply stats.
    static ulong Fingerprint(Bitmap frame,Rectangle rect){
        var light=new int[64];
        for(int i=0;i<64;i++){
            int x=rect.X+(2*(i%8)+1)*rect.Width/16,y=rect.Y+(2*(i/8)+1)*rect.Height/16;
            for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){
                var c=frame.GetPixel(x+dx,y+dy);
                light[i]+=c.R+c.G+c.B;
            }
        }
        double threshold=light.Average()+6*27;
        ulong result=0;
        for(int i=0;i<64;i++)if(light[i]>threshold)result|=1UL<<i;
        return result;
    }
    static bool Changed(ulong a,ulong b){
        int bits=0;
        for(ulong diff=a^b;diff!=0;diff&=diff-1)bits++;
        return bits>=14;
    }

    // Work only on a draft. Lens publishes it after checking focus, elapsed
    // time, pointer, active build and the original key press again.
    public async Task<string> Read(Bitmap frame,Point mouse,Rectangle card,bool shift){
        if(!await Open(frame).ConfigureAwait(false))return null;
        if(shift)card=Detect.Find(frame,mouse,frame.Height);
        var other=card.IsEmpty?Rectangle.Empty:Detect.Find(frame,mouse,frame.Height,card);
        if(!other.IsEmpty && !Detect.Find(frame,mouse,frame.Height,card,other).IsEmpty)return null;
        string hovered=null;
        foreach(var slot in slots){
            var rect=Scale(frame,slot.Value);
            var safe=Rectangle.Inflate(rect,frame.Height/40,frame.Height/20);
            if(safe.IntersectsWith(card) || safe.IntersectsWith(other))continue;
            var key=slot.Key;
            ulong old,current=Fingerprint(frame,rect);
            if(icons.TryGetValue(key,out old) && Changed(old,current))Pending.Add(key);
            icons[key]=current;
            if(!shift && current!=0 && other.IsEmpty && !card.IsEmpty && rect.Contains(mouse))hovered=key;
        }
        return hovered;
    }
}
