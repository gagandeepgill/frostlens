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
    public readonly string Fit,SwapRequest,LeftFit,RightFit;
    public string Simulation;
    public readonly List<KeyValuePair<string,string>> Rows=new List<KeyValuePair<string,string>>();

    public readonly Dictionary<int,string> Reasons=new Dictionary<int,string>();
    public ShiftChecklist(){}
    public ShiftChecklist(Item a,Item b,Reference left,Reference right,int equipped,Build build,bool detailed=false){
        if(Utility.Supports(a.Slot)){
            if(!detailed || build.Custom)return;
            Profile=a.Slot=="charms"?a.Base:Reference.Label(a.Slot).ToUpperInvariant();
            Summary="Visible stats only";
            Left=a.Matched;Right=b.Matched;Total=a.Targets.Length;
            for(int i=0;i<Total;i++){
                var t=a.Targets[i];
                Reasons.Add(i,t.Why);
                var state=t.Hit?(b.Targets[i].Hit?"Both":"Left only"):b.Targets[i].Hit?"Right only":"Check";
                Rows.Add(new KeyValuePair<string,string>(state,t.Name));
            }
            return;
        }
        Profile=build.Name;
        if(build.Custom&&!build.Accepts(a.Slot))return;
        Left=a.Matched;Right=b.Matched;Total=a.Targets.Length;
        var gain=new List<string>();
        var loss=new List<string>();
        var missing=new List<string>();
        var both=new List<string>();
        string gainLabel=equipped==0?"Left only":"Gain",lossLabel=equipped==0?"Right only":"Lose";
        // Each item was rated by Targets.Rate with the same build and slot.
        for(int i=0;i<Total;i++){
            var target=a.Targets[i];
            bool l=target.Hit,r=b.Targets[i].Hit;
            bool gained=equipped<0?r:l;
            var label=build.Custom || l==r?target.Name:WithRoll(target.Name,l?left:right);
            var group=l==r?(l?both:missing):(gained?gain:loss);
            group.Add(label);
            if(detailed){
                string state=l==r?(l?"Both":"Still need"):(gained?gainLabel:lossLabel);
                Reasons.Add(Rows.Count,target.Why);
                Rows.Add(new KeyValuePair<string,string>(state,label));
            }
        }
        if(equipped==0){
            Summary="Compare by side";
        }else{
            if(Total>0)Pick=equipped<0?GearPick.Choose(a,b,left,right,build):GearPick.Choose(b,a,right,left,build);
            Summary=Left+Right==0?"No targets matched":gain.Count>0 && loss.Count>0?"Trade-off":
                gain.Count>0?"Spare matches more":loss.Count>0?"Equipped matches more":"Same targets";
            if(Pick!=null && Pick.Before!=null){
                var warning=new KeyValuePair<string,string>(build.Hybrid?"Before Hybrid":"Before Critical",Pick.Before);
                Rows.Add(warning);
            }
        }
        if(Pick!=null && Pick.Verdict!=GearVerdict.CheckFirst && !left.Ambiguous && !right.Ambiguous &&
            !build.DifferentImport && !build.NeedsCheck(a.Slot) &&
            (a.Slot!="rings" || (!build.Inventory.Pending.Contains("rings") && !build.Inventory.Pending.Contains("rings2")))){
            var x=GearScore.Rate(a,build);
            var y=GearScore.Rate(b,build);
            if(x!=null && y!=null){
                LeftFit="Fit "+x.Points+"/100";
                RightFit="Fit "+y.Points+"/100";
                Fit="Fit   "+x.Points+" / "+y.Points;
                if(detailed && build.PobPath!=null && a.ExactBase && b.ExactBase && a.Name!=a.Base && b.Name!=b.Base &&
                    a.Name!=b.Name && (a.Stats.Count>=2 || a.CardProof!=null) && (b.Stats.Count>=2 || b.CardProof!=null)){
                    SwapRequest=PobSwap.Request(build.PobPath,equipped<0?a:b,equipped<0?b:a);
                    Simulation="PoB   ·   Checking saved items…";
                }
            }
        }
        if(detailed)return;
        Add(gainLabel,gain);
        Add(lossLabel,loss);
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
    readonly int equipped; // -1 left, +1 right, 0 unknown
    readonly bool altMatch;
    readonly Reference caption;
    public readonly bool SideGuessed;
    public string Slot {get{return left.Slot;}}
    // Which card was taken as the worn one: -1 left, +1 right, 0 unknown.
    public int Side {get{return equipped;}}
    public readonly string[] Keys;
    public readonly Rectangle Cards;

    public readonly ShiftChecklist Checklist;
    public readonly VerdictBanner Verdict;
    bool tracked;
    // Called on the UI thread only after the originating hold is still valid.
    public bool TrackEquipped(Build build){
        tracked=caption!=null && build.Track(caption);
        return tracked;
    }
    Comparison(Reference a,Reference b,int side,string[] keys,Rectangle cards,ShiftChecklist checklist,bool fromAlt,bool altEnabled,bool sideGuessed,Reference marked,bool incomplete,string altProblem=null){
        caption=marked;
        altMatch=fromAlt;SideGuessed=sideGuessed;
        left=a;right=b;equipped=side;Keys=keys;Cards=cards;Checklist=checklist;
        if(incomplete || checklist.Pick!=null || (side==0 && checklist.Total>0 && !Utility.Supports(a.Slot)))
            Verdict=new VerdictBanner(checklist.Pick,side,a.Slot,altEnabled,incomplete,a,b,altProblem);
    }
    public static Comparison Match(Item a,Item b,bool wornLeft,bool wornRight,Build build,Rectangle cards,bool allowAlt=true,bool detailed=false,int usual=0){
        if(a==null || b==null || a.Slot!=b.Slot || wornLeft&&wornRight)return null;
        var l=Reference.Read(a,forChecklist:true);
        var r=Reference.Read(b,forChecklist:true);
        if(l==null || r==null)return null;
        int side=wornLeft?-1:wornRight?1:0;
        // Multiple charms can be worn. Only a caption can identify a side,
        // and neither these nor flasks belong in the ten tracked gear slots.
        if(Utility.Supports(a.Slot)){
            if(a.Slot=="charms" && a.Base!=b.Base || build.Custom && !build.Accepts(a.Slot))return null;
            var shared=l.Shared(r,build).ToArray();
            if(shared.Length==0)return null;
            return new Comparison(l,r,side,shared,cards,new ShiftChecklist(a,b,l,r,side,build,detailed),
                false,false,false,null,false);
        }
        // A saved Alt reading may identify a side but is never a new observation.
        if(side==0 && allowAlt && !build.Custom && a.Slot!="rings" && build.SeenOnAlt(a.Slot) &&
            l.Name!=r.Name && (!l.Ambiguous || l.MultiplePhysical) && (!r.Ambiguous || r.MultiplePhysical)){
            var saved=build.Saved(a.Slot);
            // The spare can have two physical lines. Only the unambiguous
            // worn reference may match. GearPick still blocks a swap.
            if(saved!=null)side=saved.MatchesAlt(l)?-1:saved.MatchesAlt(r)?1:0;
        }
        // A Broadhead Quiver with a physical prefix saves partial, so Alt never
        // counts it as seen (Build.Inspect). Its exact save this session still
        // marks the worn side; a restored, rechecked or failed save does not.
        if(side==0 && allowAlt && !build.Custom && a.Slot=="quivers" && l.Name!=r.Name && !build.NeedsCheck(a.Slot) &&
            !build.Restored(a.Slot) && !build.Inventory.FailedAlt.Contains(a.Slot)){
            var saved=build.Saved(a.Slot);
            if(saved!=null)side=saved.MatchesPartialQuiver(l)?-1:saved.MatchesPartialQuiver(r)?1:0;
        }
        bool fromAlt=side!=0 && !wornLeft && !wornRight;
        // Guess only without any Alt evidence: a save that matches neither
        // card, a failed or partial Alt or a recheck keeps its warning.
        bool manual=side==0 && usual!=0 && !build.Custom && a.Slot!="rings" && !build.SeenOnAlt(a.Slot) &&
            !build.Inventory.FailedAlt.Contains(a.Slot) && !build.NeedsCheck(a.Slot) &&
            (build.Saved(a.Slot)==null || !build.Saved(a.Slot).Partial);
        if(manual)side=usual;
        // Keep a real caption for deferred tracking. Neither inferred nor
        // manually confirmed sides may write back to the live build.
        var marked=wornLeft?l:wornRight?r:null;
        bool incomplete=side!=0 && !fromAlt && build.IncompleteCaption(side<0?l:r);
        // Missing OCR rows cannot establish a missing target on either side.
        string problem=null;
        if(allowAlt && !build.Custom && a.Slot!="rings" && (side==0 || incomplete)){
            if(build.Inventory.FailedAlt.Contains(a.Slot))problem="Alt couldn't read all the worn item's stats.";
            else if(build.NeedsCheck(a.Slot))problem="Your equipped item may have changed.";
            else if(build.Saved(a.Slot)!=null && build.Saved(a.Slot).Partial)
                problem="Alt saved partial stats. Some rolls are unclear.";
            else if(build.Restored(a.Slot) && build.Inventory.Inspected.Contains(a.Slot) &&
                build.Saved(a.Slot)!=null && build.Saved(a.Slot).CanIdentify)problem=VerdictBanner.RecheckIcon;
            else if(build.SeenOnAlt(a.Slot)){
                var seen=build.Saved(a.Slot);
                problem=seen==null || !seen.CanIdentify?"Alt needs a clear name and two stats.":
                    l.Name==r.Name?"Both items have the same name.":
                    l.Ambiguous || r.Ambiguous?"Some rolls overlap on these items.":
                    "Shift could not match your saved "+Reference.Label(a.Slot)+".";
            }
        }
        if(incomplete)return new Comparison(l,r,0,new string[0],cards,new ShiftChecklist(),false,allowAlt,false,marked,true,problem);
        var keys=l.Shared(r,build).ToArray();
        var checklist=new ShiftChecklist(a,b,l,r,side,build,detailed);
        if(keys.Length==0 && checklist.Total==0)return null;
        return new Comparison(l,r,side,keys,cards,checklist,fromAlt,allowAlt && !build.Custom,manual,marked,false,problem);
    }

    internal static bool Restriction(Fragment line,Item item){
        // The quiver's usage restriction sits under its modifiers. It isn't
        // an Equipped caption, even when OCR splits the final word onto a new line.
        return item!=null && item.Slot=="quivers" && item.Stats.Count>0 &&
            line.Box.Top>=item.Stats.Max(s=>s.Box.Bottom) &&
            Regex.IsMatch(line.Text.Trim(),@"^can only be equipped (if|'f) you are wielding a( bow[.]?)?$",RegexOptions.IgnoreCase);
    }
    static bool Marker(Fragment[] rows,Item item){
        return rows.Any(line=>line.Text.IndexOf("equip",StringComparison.OrdinalIgnoreCase)>=0 && !Restriction(line,item));
    }
    static int Footer(Fragment[] rows,Item item,Rectangle crop){
        var footer=rows.FirstOrDefault(line=>Restriction(line,item));
        if(footer==null)return 0;
        return crop.Top+footer.Box.Bottom+(footer.Text.Trim().EndsWith(" a",StringComparison.OrdinalIgnoreCase)?2*footer.Box.Height:0);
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
    public static async Task<Comparison> Read(Bitmap frame,Point mouse,Model model,Build build,bool altEnabled=true,bool detailed=false,int usualSide=0,Action<ShiftMiss> why=null){
        int h=frame.Height;
        Action<int,string,Item,Item> miss=(n,reason,x,y)=>{if(why!=null)why(new ShiftMiss(n,reason,x,y));};
        var a=Detect.Find(frame,mouse,h);
        if(a.IsEmpty){miss(0,ShiftMiss.NoCard,null,null);return null;}
        var b=Detect.Find(frame,mouse,h,a);
        if(b.IsEmpty){miss(1,ShiftMiss.OneCard,null,null);return null;}
        if(!Detect.Find(frame,mouse,h,a,b).IsEmpty){miss(3,ShiftMiss.ThreeCards,null,null);return null;}
        if(a.Left>b.Left){var swap=a;a=b;b=swap;}
        // Detect gives every card one fixed width. Cards sized to a long
        // line (a bow) are wider, so measure the gap and crop each card
        // from its measured body, never across into the other card.
        var bodyA=Detect.Body(frame,a,b);
        var bodyB=Detect.Body(frame,b,a);
        if(a.Width<h*.30 || b.Width<h*.30 || bodyB.Left-bodyA.Right>h*.16 ||
            Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top)<h*.055){miss(2,ShiftMiss.NotPair,null,null);return null;}
        // Separate adjacent cards before OCR. Keep room for the equipped caption.
        int split=bodyA.Right<=bodyB.Left?(bodyA.Right+bodyB.Left)/2:(a.Right+b.Left)/2;
        var foundA=a;
        var foundB=b;
        var bounds=new Rectangle(Point.Empty,frame.Size);
        // Keep today's crop for a card about Detect's width: widen only a
        // side whose measured edge is well past Detect's.
        Func<int,int,int> wide=(found,measured)=>Math.Abs(measured-found)>h/25?measured:found;
        a=Rectangle.Intersect(bounds,Rectangle.FromLTRB(wide(a.Left,bodyA.Left),a.Top-h/18,Math.Min(split,wide(a.Right,bodyA.Right)),a.Bottom+h/23));
        b=Rectangle.Intersect(bounds,Rectangle.FromLTRB(Math.Max(split,wide(b.Left,bodyB.Left)),b.Top-h/18,wide(b.Right,bodyB.Right),b.Bottom+h/23));
        Fragment[][] cardsText;
        // Clone both crops from the one capture before either reader starts.
        // WhenAll preserves card order even if the right side finishes first.
        using(var left=frame.Clone(a,PixelFormat.Format32bppArgb))
        using(var right=frame.Clone(b,PixelFormat.Format32bppArgb))
            cardsText=await Task.WhenAll(Reader.Scan(left),Reader.Scan(right,true)).ConfigureAwait(false);
        var first=cardsText[0];
        var second=cardsText[1];
        var l=model.Read(first.Where(line=>!Equipped(line)),build);
        var r=model.Read(second.Where(line=>!Equipped(line)),build);
        // A card that gave no item gets one more look at the wider scale, from
        // this same capture, unless it is unidentified (nothing to compare).
        string lostL=l==null?Model.Unread(first):null,lostR=r==null?Model.Unread(second):null;
        if(lostL==Model.NoType){
            using(var again=frame.Clone(a,PixelFormat.Format32bppArgb))first=await Reader.Again(again).ConfigureAwait(false);
            l=model.Read(first.Where(line=>!Equipped(line)),build);
            lostL=l==null?Model.Unread(first):null;
        }
        if(lostR==Model.NoType){
            using(var again=frame.Clone(b,PixelFormat.Format32bppArgb))second=await Reader.Again(again).ConfigureAwait(false);
            r=model.Read(second.Where(line=>!Equipped(line)),build);
            lostR=r==null?Model.Unread(second):null;
        }
        miss=(n,reason,x,y)=>{if(why!=null)why(new ShiftMiss(n,reason,x,y,lostL,lostR));};
#if TEST
        TestRows=new[]{Describe(first,l),Describe(second,r)};
#endif
        if(first.Any(Equipped) && second.Any(Equipped)){miss(2,ShiftMiss.BothWorn,l,r);return null;}
        // A card sized to a long line can run past the fixed-width crop.
        // Re-read cut rows from each card's measured width, same capture.
        if(l!=null && r!=null){
            l=await WornReader.Edges(frame,a,bodyA,0,split,first,l,model,build,f=>!Equipped(f)).ConfigureAwait(false);
            r=await WornReader.Edges(frame,b,bodyB,split,frame.Width,second,r,model,build,f=>!Equipped(f)).ConfigureAwait(false);
        }
        if(detailed && build.PobPath!=null){
            if(Caption(first,l))model.VerifyCandidate(r,second,frame,b);
            if(Caption(second,r))model.VerifyCandidate(l,first,frame,a);
        }
        // A partial, misplaced or duplicated marker cannot be repaired with an older reference.
        bool noMarker=!Marker(first,l) && !Marker(second,r);
        // The OCR crop extends past both items. Only reserve that extra space
        // when the last modifier actually needs it.
        var cards=Rectangle.Union(a,b);
        // Sandy ground under a translucent card can pass for gold text, so the
        // detected card may run past its own background. Trust the read rows.
        int detectedBottom=Math.Max(CardEnd(frame,foundA,l,first,a),CardEnd(frame,foundB,r,second,b));
        int bottom=Math.Max(detectedBottom,Math.Max(LastRow(l,a,h),LastRow(r,b,h)));
        int footer=Math.Max(Footer(first,l,a),Footer(second,r,b));
        cards.Height=Math.Min(frame.Height,Math.Max(footer,Math.Min(cards.Bottom,bottom)))-cards.Top;
        // The owner's usual layout: the worn card is on the left in the
        // backpack and on the right in the stash or a shop. Never apply it
        // elsewhere or when a caption is partially readable. The caller works
        // it out from the whole window: a Shift crop near an edge is narrower.
        int usual=noMarker?usualSide:0;
        var pair=Match(l,r,Caption(first,l),Caption(second,r),build,cards,noMarker && altEnabled,detailed,usual);
        // Windows OCR can drop a leading "20%". When that leaves the pair with
        // no shared stat, re-read the unclear values of each card from this
        // same capture, as Alt does (WornReader.WornRead), and match again.
        if((pair==null || pair.Keys.Length==0) && l!=null && r!=null &&
            (l.State=="Check reading" || r.State=="Check reading")){
            var l2=await WornReader.WornRead(frame,a,model,build,l).ConfigureAwait(false);
            var r2=await WornReader.WornRead(frame,b,model,build,r).ConfigureAwait(false);
            if(!ReferenceEquals(l2,l) || !ReferenceEquals(r2,r)){
                var again=Match(l2,r2,Caption(first,l2),Caption(second,r2),build,cards,noMarker && altEnabled,detailed,usual);
                if(again!=null && (pair==null || again.Keys.Length>0))pair=again;
            }
        }
        // Both items read as the same type but share nothing to compare.
        if(pair==null)miss(2,l==null || r==null?ShiftMiss.Unread:l.Slot!=r.Slot?ShiftMiss.Types:ShiftMiss.NoShared,l,r);
        return pair;
    }
#if TEST
    // What OCR returned for each card of the last Shift read, and which stats
    // the model took from it (replay prints this when no comparison is built).
    internal static string[] TestRows;
    static string Describe(Fragment[] rows,Item item){
        return string.Join(" ; ",rows.Select(f=>f.Text))+" => "+(item==null?"no item":item.Slot+" ["+string.Join(", ",item.Stats.Select(t=>t.Text))+"]");
    }
#endif
    // The detected bottom, cut at the first row below the last read text
    // where the card's dark background ends. Only ever shortens the card.
    internal static int CardEnd(Bitmap frame,Rectangle found,Item item,Fragment[] rows,Rectangle crop){
        if(item==null || item.Stats.Count==0)return found.Bottom;
        int h=frame.Height,center=found.Left+found.Width/2;
        if(center-8*h/48<0 || center+8*h/48>=frame.Width)return found.Bottom;
        // Any read line with words counts, so unscored text below the
        // modifiers keeps its room.
        int last=item.Stats.Max(s=>s.Box.Bottom);
        foreach(var line in rows ?? new Fragment[0])
            if(line.Box.Height>0 && line.Text!=null && line.Text.Count(char.IsLetter)>=4)last=Math.Max(last,line.Box.Bottom);
        int from=Math.Max(0,crop.Top+last);
        for(int y=from;y<Math.Min(found.Bottom,frame.Height);y++){
            int dark=0;
            for(int i=-8;i<=8;i++)if(frame.GetPixel(center+i*h/48,y).G<42)dark++;
            if(dark<5)return y;
        }
        return found.Bottom;
    }
    // Exactly one card in the frame, as when Shift was pressed before the game
    // drew the worn card. Reuses the same capture; never takes another.
    public static Rectangle Lone(Bitmap frame,Point mouse){
        int h=frame.Height;
        var a=Detect.Find(frame,mouse,h);
        if(a.IsEmpty || !Detect.Find(frame,mouse,h,a).IsEmpty)return Rectangle.Empty;
        return a;
    }
    // Every card Read found (up to three), for placing a note beside them.
    // Reuses the same capture; never takes another.
    public static Rectangle Found(Bitmap frame,Point mouse){
        int h=frame.Height;
        var a=Detect.Find(frame,mouse,h);
        if(a.IsEmpty)return a;
        var b=Detect.Find(frame,mouse,h,a);
        if(b.IsEmpty)return a;
        var c=Detect.Find(frame,mouse,h,a,b);
        return c.IsEmpty?Rectangle.Union(a,b):Rectangle.Union(Rectangle.Union(a,b),c);
    }
    // Left (-1) over the backpack, right (+1) over the stash or shop panel
    // on the left of the window, otherwise none. Window size and window coordinates.
    public static int UsualSide(Size frame,Point mouse){
        int h=frame.Height;
        if(Backpack(frame,mouse))return -1;
        return mouse.X>=0 && mouse.X<h*.62 && mouse.Y>h*.11 && mouse.Y<frame.Height?1:0;
    }
    public static bool Backpack(Size frame,Point mouse){
        int h=frame.Height;
        return mouse.Y>h*.52 && mouse.Y<h*.82 && mouse.X>frame.Width-h*.61 && mouse.X<frame.Width;
    }
    static int LastRow(Item item,Rectangle crop,int height){
        if(item==null || item.Stats.Count==0)return 0;
        return crop.Top+item.Stats.Max(s=>s.Box.Bottom)+Math.Max(height/42,Math.Min(32,height/33));
    }

    // Cursor position and icon shape never determine the direction.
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
        // Keep the verdict attached to the lower card, even if this means
        // reducing the table. Only move away when the pointer or edge blocks it.
        foreach(bool below in new[]{true,false}){
            if(Checklist.Total>0){
                var full=Fit(frame,mouse,w,x,gap,true,below);
                if(!full.IsEmpty)return full;
            }
            var simple=Fit(frame,mouse,w,x,gap,false,below);
            if(!simple.IsEmpty)return simple;
        }
        return Rectangle.Empty;
    }
    Rectangle Fit(Bitmap frame,Point mouse,int w,int x,int gap,bool goals,bool below){
        int minRows=(goals && !Utility.Supports(left.Slot)) || Verdict!=null?0:1;
        var limits=new Rectangle(Point.Empty,frame.Size);
        for(int count=Math.Min(6,Keys.Length);count>=minRows;count--){
            Rectangle fallback=Rectangle.Empty;
            int h=Height(w,count,goals);
            if(below){
                var centered=new Rectangle(x,Cards.Bottom+gap,w,h);
                if(limits.Contains(centered) && !Rectangle.Inflate(centered,gap,gap).Contains(mouse))return centered;
                continue;
            }
            int y=Math.Max(0,Math.Min(frame.Height-h,Cards.Top+(Cards.Height-h)/2));
            foreach(var box in new[]{new Rectangle(x,Cards.Top-h-gap,w,h),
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
    const int SimulationHeight=28;
    int AdviceHeight {get{return (Verdict==null?0:Verdict.Height)+(Checklist.Simulation==null?0:SimulationHeight);}}
    int Extra {get{return 30+Checklist.Rows.Count*25;}}
    int Height(int width,int count,bool goals){
        // With no numbers below the checklist, reclaim the divider and table padding.
        int table=count>0 ? 58+28*count+(goals?Extra:0) : goals?77+Checklist.Rows.Count*20:0;
        return (int)Math.Round(width*(AdviceHeight+table)/500.0);
    }

    static readonly Color Brass=Color.FromArgb(173,133,81),Ivory=Color.FromArgb(235,211,166),
        Violet=Color.FromArgb(187,189,250),Gain=Color.FromArgb(148,222,171),Loss=Color.FromArgb(244,153,130);

    static void DrawSimulation(Graphics g,string text,int top){
        // Keep both signed changes visible even if the skill name needs shortening.
        int split=text.LastIndexOf(" DPS ",StringComparison.Ordinal);
        if(split>0){
            using(var font=new Font("Cambria",13,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
                if(g.MeasureString(text,font,2000,fmt).Width>470){
                    string values=text.Substring(split+1);
                    float width=(float)Math.Ceiling(g.MeasureString(values,font,2000,fmt).Width)+4;
                    if(width<=400){
                        PanelView.Label(g,text.Substring(0,split),16,top+5,462-width,13,PanelView.Ice,true,false,true);
                        PanelView.Label(g,values,486-width,top+5,width,13,PanelView.Ice,true,false,true);
                        return;
                    }
                    text="PoB map · Result too large to display";
                }
            }
        }
        PanelView.Label(g,text,16,top+2,470,16,PanelView.Ice,true,false,true);
    }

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
            bool goals=Checklist.Total>0 && size.Height>=Height(size.Width,0,true);
            int offset=AdviceHeight;
            bool onlyVerdict=Verdict!=null && size.Height==Height(size.Width,0,false);
            int banner=offset+(goals?65:42);
            using(var bg=new LinearGradientBrush(new RectangleF(0,0,500,banner+1),Color.FromArgb(62,47,32),Color.FromArgb(18,15,15),90f))
                g.FillRectangle(bg,1,1,498,banner);
            if(Verdict!=null)Verdict.Draw(g,fmt,onlyVerdict && altMatch,onlyVerdict && SideGuessed);
            if(Checklist.Simulation!=null)
                DrawSimulation(g,Checklist.Simulation,offset-SimulationHeight);
            g.DrawRectangle(border,1,1,498,h-2);
            g.DrawRectangle(inset,4,4,492,h-8);
            if(onlyVerdict){
                if(Checklist.Fit!=null){
                    using(var patch=new SolidBrush(Color.FromArgb(32,25,21))){
                        g.FillRectangle(patch,32,7,116,21);
                        g.FillRectangle(patch,352,7,116,21);
                    }
                    PanelView.Label(g,Checklist.LeftFit,39,9,104,15,PanelView.Ice,true,false,true);
                    PanelView.Label(g,Checklist.RightFit,359,9,104,15,PanelView.Ice,true,false,true);
                }
                return layer;
            }
            g.DrawLine(border,6,banner,494,banner);
            foreach(int x in new[]{14,250,486}){
                Marks.Diamond(g,x,banner,5,Brass);
                Marks.Diamond(g,x,banner,3,Color.FromArgb(46,32,23));
            }
            Action<string,Font,Color,float,float,float> label=(text,f,c,x,y,w)=>{
                if(g.MeasureString(text,f,1000,fmt).Width>w)f=small;
                using(var ink=new SolidBrush(c))g.DrawString(text,f,ink,new RectangleF(x-w/2,y-14,w,28),fmt);
            };
            string worn=SideGuessed?"Worn · Usual side":altMatch?"Worn · Alt match":tracked?"Equipped · tracked":"Equipped";
            label(equipped<0?worn:equipped>0?"Spare":"Left item",title,Ivory,89,23+offset,152);
            label(!goals && Checklist.Fit!=null?Checklist.Fit:goals?Checklist.Profile:Reference.Label(left.Slot).ToUpperInvariant(),title,Ivory,250,23+offset,195);
            label(equipped>0?worn:equipped<0?"Spare":"Right item",title,Ivory,411,23+offset,152);
            if(goals){
                string suffix="/"+Checklist.Total+(Checklist.Total==1?" target":" targets");
                label(Checklist.LeftFit ?? (Checklist.Left+suffix),small,Ivory,89,46+offset,145);
                label(Checklist.RightFit ?? (Checklist.Right+suffix),small,Ivory,411,46+offset,145);
                label(Checklist.Summary,small,Color.Wheat,250,46+offset,190);
                bool numbers=Keys.Length>0 && size.Height>=Height(size.Width,1,true);
                int rowY=(numbers?85:81)+offset;
                for(int i=0;i<Checklist.Rows.Count;i++){
                    var row=Checklist.Rows[i];
                    Color shade=row.Key=="Gain"?Gain:row.Key=="Lose"?Loss:
                        row.Key=="Still need"?Color.Wheat:Violet;
                    string reason;
                    if(Checklist.Reasons.TryGetValue(i,out reason)){
                        PanelView.Label(g,row.Key,16,rowY-10,84,16,shade,true,false,true);
                        PanelView.Label(g,row.Value,106,rowY-10,177,17,Ivory,false,false,true);
                        PanelView.Label(g,reason,290,rowY-10,196,16,PanelView.Muted,false,false,true);
                        rowY+=numbers?25:20;
                        continue;
                    }
                    label(row.Key,small,shade,76,rowY,124);
                    var face=g.MeasureString(row.Value,font,1000,fmt).Width>343?small:font;
                    using(var brush=new SolidBrush(Ivory))
                    using(var align=new StringFormat(fmt){Alignment=StringAlignment.Near})
                        g.DrawString(row.Value,face,brush,new RectangleF(143,rowY-14,343,28),align);
                    rowY+=numbers?25:20;
                }
                if(numbers)g.DrawLine(border,18,rowY-8,482,rowY-8);
            }
            for(int i=0;i<Keys.Length && Height(size.Width,i+1,goals)<=size.Height;i++){
                float y=64+offset+(goals?Extra:0)+28*i;
                string key=Keys[i],delta=Delta(key);
                Color tint=Utility.Supports(left.Slot)?Ivory:delta.StartsWith("+",StringComparison.Ordinal)?Gain:Loss;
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


// The word and symbol carry the same meaning as the color. Never infer a
// winner from target counts, column position or localized recommendation text.
sealed class VerdictBanner {
    public readonly GearVerdict Kind;
    public readonly string Title,Detail,Condition,Requirement;
    readonly bool bow;
    readonly int wornSide;
    public readonly string Eligibility,Next,Benefit,LeftFact,RightFact;
    // Only compare scalar values found on both cards, never interpret an
    // unreadable stat as a zero. These lines do not influence the verdict.
    static string Gains(Reference worn,Reference spare){
        var gains=new List<string>();
        foreach(string key in new[]{"Move speed","Life","Attack speed","Physical damage/sec","Projectile levels",
            "Bow damage","Energy shield","Evasion","Fire resist","Cold resist","Lightning resist","Accuracy"}){
            var x=worn.Get(key);var y=spare.Get(key);
            decimal a,b;
            if(x==null || y==null || !decimal.TryParse(x.TrimEnd('%'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out a) ||
               !decimal.TryParse(y.TrimEnd('%'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out b) || b<=a)continue;
            string name=key=="Physical damage/sec"?"physical DPS":key.ToLowerInvariant();
            gains.Add("+"+(b-a).ToString("0.##",CultureInfo.InvariantCulture)+(x.EndsWith("%")?"%":"")+" "+name);
            if(gains.Count==2)break;
        }
        return gains.Count==0?null:"Gain   "+string.Join("   ·   ",gains);
    }

    static string Fact(Reference item,Reference other){
        foreach(string key in new[]{"Physical damage/sec","Bow damage","Move speed","Cold to attacks","Physical to attacks",
            "Attack speed","Life","Energy shield","Evasion","Projectile levels","Fire resist","Cold resist",
            "Lightning resist","Fire to attacks","Lightning to attacks","Accuracy","Spirit","Armour"}){
            var value=item.Get(key);
            if(value==null || value==other.Get(key))continue;
            var label=key=="Physical damage/sec"?"physical DPS":key.Replace(" to attacks"," damage").ToLowerInvariant();
            return value+" "+label;
        }
        return null;
    }

    const int Row=20;
    public int Height {get{
        int extra=(Next==null?0:1)+(Benefit==null && LeftFact==null && RightFact==null?0:1)+
            (Eligibility==null?0:1)+(Condition==null?0:1)+(Requirement==null?0:1);
        return 55+extra*Row;
    }}
    public const string RecheckIcon="Press I to check your saved gear.";
    public VerdictBanner(GearPick pick,int equipped,string slot,bool altEnabled,bool incomplete,Reference leftItem,Reference rightItem,string altProblem=null){
        wornSide=equipped;
        Eligibility=pick==null?null:pick.Eligibility;
        Kind=pick==null?GearVerdict.CheckFirst:pick.Verdict;
        if(incomplete || pick==null){
            Title=incomplete?"CHECK FIRST":"WORN ITEM UNKNOWN";
            string name=Reference.Label(slot);
            if(!incomplete){
                LeftFact=Fact(leftItem,rightItem);
                RightFact=Fact(rightItem,leftItem);
            }else Condition="Part of the equipped item was unreadable";
            if(slot=="rings"){
                Detail="Match the ring name to the one you wear.";
                Next="Check both ring slots before swapping.";
            }else if(altProblem!=null){
                Detail=altProblem;
                Next=altProblem==RecheckIcon?"Retry Shift or hold Alt on the worn "+name+".":"Keep yours. Check both names and rolls.";
            }else if(altEnabled){
                Detail="Hold Alt on worn "+name+", release at ‘Saved’.";
                Next="Hold Shift on the spare "+name+" in your bag or stash.";
            }else{
                Detail="Check the "+name+" names against what you wear.";
                Next="The two tooltips can switch sides.";
            }
            return;
        }
        if(Kind==GearVerdict.CheckFirst){
            var worn=equipped<0?leftItem:rightItem;
            var spare=equipped<0?rightItem:leftItem;
            Benefit=Gains(worn,spare);
            if(Benefit==null){
                LeftFact=Fact(leftItem,rightItem);
                RightFact=Fact(rightItem,leftItem);
            }
        }
        bow=slot=="bows" && equipped!=0;
        if(bow){
            bool swap=Kind==GearVerdict.Replace,wait=Kind==GearVerdict.CheckFirst;
            bool left=swap?equipped>0:equipped<0;
            Title=wait?"CHECK FIRST":swap?"REPLACE":"KEEP";
            Detail=(swap?"Equip":"Keep")+" the "+(left?"left":"right")+" bow";
            if(wait)Detail+=" for now";
            if(!wait || pick.Drawback!=null)Detail+="  ·  "+pick.Reason;
            Condition=pick.Drawback ?? (wait?pick.Reason:null);
            Requirement=pick.Requirement;
        }else if(Kind==GearVerdict.CheckFirst){
            Title="CHECK FIRST";
            Detail=pick.Reason;
            if(pick.Before!=null)Condition=pick.Action;
            else if(Detail.StartsWith("−"))Detail="Lose   "+Detail;
            else if(pick.Action=="Check candidate requirements first")Title="CHECK REQUIREMENTS";
            else if(Detail=="Overlapping or combined rolls" && (leftItem.MultiplePhysical || rightItem.MultiplePhysical)){
                Title="KEEP FOR NOW";
                Detail="Two physical damage rolls make the total unclear.";
            }else if(Detail=="Overlapping or combined rolls"){
                Title="KEEP FOR NOW";
                Detail="Some bonuses overlap. Check their totals.";
            }else if(Detail=="No advantage on readable build stats")
                Detail="Keep yours for now. No clear improvement.";
        }else{
            bool replace=Kind==GearVerdict.Replace;
            Title=replace?"REPLACE":"KEEP";
            bool useLeft=replace?equipped>0:equipped<0;
            Detail=(replace?"Equip the ":"Keep the ")+(useLeft?"left":"right")+" item   ·   "+pick.Reason;
        }
    }

    public void Draw(Graphics g,StringFormat fmt,bool compactAlt,bool compactManual=false){
        bool keep=Kind==GearVerdict.Keep,swap=Kind==GearVerdict.Replace;
        var bright=keep?Color.FromArgb(245,148,135):swap?Color.FromArgb(143,224,167):Color.FromArgb(255,209,112);
        var brass=Color.FromArgb(168,129,73);
        using(var bg=new LinearGradientBrush(new Rectangle(0,0,500,Height),Color.FromArgb(48,37,24),Color.FromArgb(12,11,11),90f))
        using(var edge=new Pen(brass,1))
        using(var ink=new SolidBrush(bright))
        using(var ivory=new SolidBrush(Color.FromArgb(249,239,214)))
        using(var gold=new SolidBrush(Color.FromArgb(242,204,142)))
        using(var title=new Font("Cambria",22,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var small=new Font("Cambria",17,GraphicsUnit.Pixel)){
            g.FillRectangle(bg,2,2,496,Height-2);
            g.DrawLine(edge,5,Height,495,Height);
            float width=g.MeasureString(Title,title,1000,fmt).Width;
            float start=(500-width-28)/2;
            const int y=19;
            g.DrawLine(edge,22,y,start-14,y);
            g.DrawLine(edge,514-start,y,478,y);
            foreach(float x in new[]{22f,478f}){
                Marks.Diamond(g,x,y,4,brass);
                Marks.Diamond(g,x,y,2,Color.FromArgb(34,26,19));
            }
            Symbol(g,bright,start+10,y,keep,swap);
            g.DrawString(Title,title,ink,new RectangleF(start+24,y-15,width+8,30),fmt);
            int cy=39;
            Action<string,Brush> line=(text,brush)=>{
                if(text==null)return;
                float measured=g.MeasureString(text,small,1000,fmt).Width;
                float size=Math.Min(small.Size,small.Size*460/Math.Max(1,measured));
                using(var fit=new Font("Cambria",size,GraphicsUnit.Pixel))
                    g.DrawString(text,fit,brush,new RectangleF(12,cy-12,476,24),fmt);
                cy+=Row;
            };
            if(Benefit!=null){
                using(var green=new SolidBrush(Color.FromArgb(148,222,171)))line(Benefit,green);
            }else if(LeftFact!=null || RightFact!=null){
                var leftLabel=wornSide==0?"Left":wornSide<0?"Worn":"Spare";
                var rightLabel=wornSide==0?"Right":wornSide>0?"Worn":"Spare";
                line(leftLabel+"   "+(LeftFact??"See tooltip")+"     |     "+rightLabel+"   "+(RightFact??"See tooltip"),gold);
            }
            if(!bow)line(Condition,gold);
            using(var red=new SolidBrush(Color.FromArgb(255,168,145)))
                line(compactManual?"Usual side  ·  "+Detail:compactAlt?"Alt match  ·  "+Detail:Detail,Detail.StartsWith("Lose   ")?red:ivory);
            line(Next,ivory);
            if(Requirement!=null){
                using(var band=new SolidBrush(Color.FromArgb(74,45,10)))g.FillRectangle(band,5,cy-10,490,Row);
                line(Requirement,gold);
            }
            if(bow)line(Condition,gold);
            if(Eligibility!=null)line(Eligibility.Replace("Eligibility unknown","Check requirements"),ivory);
        }
    }
    static void Symbol(Graphics g,Color color,float x,float y,bool keep,bool swap){
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(.68f,.68f);
        using(var pen=new Pen(color,2.8f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
            if(keep){
                g.DrawPolygon(pen,new[]{new Point(0,-13),new Point(11,-9),new Point(10,3),
                    new Point(7,8),new Point(0,13),new Point(-7,8),new Point(-10,3),new Point(-11,-9)});
                g.DrawLine(pen,-5,0,5,0);
            }else if(swap){
                foreach(int dy in new[]{-2,9})
                    g.DrawLines(pen,new[]{new Point(-11,dy),new Point(0,dy-10),new Point(11,dy)});
            }else{
                g.DrawPolygon(pen,new[]{new Point(0,-14),new Point(14,11),new Point(-14,11)});
                g.DrawLine(pen,0,-4,0,2);
                g.DrawLine(pen,0,6,0,6.5f);
            }
        }
        g.Restore(state);
    }
}

// Why a Shift read built no comparison: the cards found, each card's item type
// and a fixed reason, for the press log and the note by the pointer.
sealed class ShiftMiss {
    public const string NoCard="no card",OneCard="one card",ThreeCards="three cards",NotPair="cards not side by side",
        BothWorn="both cards say equipped",Unread="a card unread",Types="different item types",NoShared="no shared stats";
    public readonly int Cards;
    public readonly string Reason,Left,Right;
    // lostLeft/lostRight: Model.Unread's reason for a card that gave no item.
    public ShiftMiss(int cards,string reason,Item left,Item right,string lostLeft=null,string lostRight=null){
        Cards=cards;Reason=reason;
        bool read=cards==2 && reason!=NotPair;
        Left=!read?null:left==null?lostLeft??"unread":left.Slot??"unknown";
        Right=!read?null:right==null?lostRight??"unread":right.Slot??"unknown";
    }
    // The tray line, as before for the common case.
    public string Status {get{
        return Reason==NoShared?"No shared stats to compare on these two items":
            Reason==ThreeCards?"Three cards showed, FrostLens compares two":
            Reason==Unread && (Left==Model.Unidentified || Right==Model.Unidentified)?ShiftHint.Unidentified:
            "Need two readable items of the same type";
    }}
    // The note by the pointer, or null to stay quiet: no card at all is Shift
    // used in play, and two cards apart from each other may be unrelated.
    // It gives the real reason; a card that failed has already had its second
    // look, so it never asks for the same press again.
    public string Note(bool detailed){
        if(Reason==OneCard)return detailed?ShiftHint.OneCardDetail:ShiftHint.OneCard;
        if(Reason==ThreeCards)return ShiftHint.Three;
        if(Reason==Unread){
            if(Left==Model.Unidentified || Right==Model.Unidentified)return ShiftHint.Unidentified;
            return "Couldn't read the "+(Left==Model.NoType || Left=="unread"?"left":"right")+" card's item type.";
        }
        if(Reason==Types)return "The two cards read as different items.";
        if(Reason==NoShared)return ShiftHint.NoShared;
        if(Reason==BothWorn)return "Both cards say equipped.";
        return null;
    }
    public string Log {get{
        return Cards+(Left==null?"":", types "+Left+" / "+Right)+", "+Reason;
    }}
}
// A short click-through note for a Shift press that ends without a panel.
// It is drawn from what the press already saw and never takes a capture.
static class ShiftHint {
    public const string Three="Three cards showed. FrostLens compares two.";
    public const string NoShared="These two share no stats to compare.";
    public const string NoRoom="No room for the comparison here.";
    public const string Unidentified="Unidentified item: nothing to compare until it's identified.";
    public const string OneCard="Only one card showed. Press Shift again.";
    public const string OneCardDetail="Only one card showed. Press Shift + Alt again.";
    public const string Held="Release Shift, then press it over the item.";
    public const string HeldAlt="Release Alt, then hold it over the item.";
    public const int ShowMs=2000;
    static readonly Color Brass=Color.FromArgb(173,133,81),Ivory=Color.FromArgb(235,211,166);
    static Font Make(int h){return new Font("Cambria",Math.Max(14,h/52),GraphicsUnit.Pixel);}
    public static Size Measure(string text,int h){
        using(var font=Make(h))
        using(var probe=new Bitmap(1,1))
        using(var g=Graphics.FromImage(probe)){
            var size=g.MeasureString(text,font);
            int pad=Math.Max(10,h/90);
            return new Size((int)Math.Ceiling(size.Width)+2*pad,(int)Math.Ceiling(size.Height)+pad);
        }
    }
    public static Bitmap Render(string text,int h){
        var size=Measure(text,h);
        var layer=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(layer))
        using(var font=Make(h))
        using(var ink=new SolidBrush(Ivory))
        using(var border=new Pen(Brass,2))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(246,11,10,12));
            g.DrawRectangle(border,1,1,size.Width-3,size.Height-3);
            g.DrawString(text,font,ink,new RectangleF(0,0,size.Width,size.Height),fmt);
        }
        return layer;
    }
    // Beside the card at its top, then above, then below. Inside the game
    // and clear of the pointer, or nowhere.
    public static Rectangle Place(Rectangle game,Rectangle near,Point mouse,Size size){
        int gap=Math.Max(8,game.Height/120);
        var spots=new[]{
            new Rectangle(near.Left-gap-size.Width,near.Top,size.Width,size.Height),
            new Rectangle(near.Right+gap,near.Top,size.Width,size.Height),
            new Rectangle(near.Left+(near.Width-size.Width)/2,near.Top-gap-size.Height,size.Width,size.Height),
            new Rectangle(near.Left+(near.Width-size.Width)/2,near.Bottom+gap,size.Width,size.Height)};
        foreach(var spot in spots){
            // Slide along the screen edge rather than give up in a corner.
            var box=new Rectangle(Math.Max(game.Left,Math.Min(spot.X,game.Right-size.Width)),
                Math.Max(game.Top,Math.Min(spot.Y,game.Bottom-size.Height)),size.Width,size.Height);
            if(game.Contains(box) && !Rectangle.Inflate(box,gap,gap).Contains(mouse) && !box.IntersectsWith(near))return box;
        }
        return Rectangle.Empty;
    }
}
