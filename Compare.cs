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
    public readonly string Fit,LeftFit,RightFit;
    string request;
    public string SwapRequest {get{
        if(request==null && Plain)request=PobSwap.Request(plainPath,plainWorn,PlainSpare,true);
        return request;
    }}
    public string Simulation;
    // A plain Shift request: the answer goes to the banner (Comparison.Judge),
    // not to the Shift + Alt PoB line. Built when first asked for, so
    // Comparison.Read can prove the spare's card (Model.VerifyPlain) first.
    public bool Plain {get;private set;}
    // Plain Shift with a priority answer that the character won't judge: why (no names or numbers).
    public string PlainSkip {get;private set;}
    public Item PlainSpare {get;private set;}
    public Item PlainWorn {get{return plainWorn;}}
    Item plainWorn;
    string plainPath;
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
                    request=PobSwap.Request(build.PobPath,equipped<0?a:b,equipped<0?b:a);
                    Simulation="PoB   ·   Checking saved items…";
                }
            }
        }
        // Plain Shift: the linked character judges the pair (owner, 15 Dec 2026,
        // "A: my character judges every Shift"). Same gate as above, but any
        // priority answer, so the character can also turn a "not proven" into a swap.
        // Anything that keeps the character out says why (PlainSkip), for
        // the banner and the press log, so a fallback never passes as its answer.
        if(!detailed && Pick!=null){
            PlainSkip=build.PobPath==null?PobJudge.NoLink:
                left.Ambiguous || right.Ambiguous?"some rolls overlap":
                build.DifferentImport?"another import is saved for this preset":
                build.NeedsCheck(a.Slot) || a.Slot=="rings" && (build.Inventory.Pending.Contains("rings") || build.Inventory.Pending.Contains("rings2"))?
                    "your worn "+Reference.Label(a.Slot)+" needs Alt again":
                !a.ExactBase || !b.ExactBase?"a card's item type wasn't read exactly":
                a.Name==a.Base || b.Name==b.Base?"a card has no rare name FrostLens could read":
                a.Name==b.Name?"both items have the same name":
                GearScore.Rate(a,build)==null || GearScore.Rate(b,build)==null?"a roll on a card was unclear":null;
            if(PlainSkip==null){
                plainPath=build.PobPath;
                plainWorn=equipped<0?a:b;
                PlainSpare=equipped<0?b:a;
                Plain=true;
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
    // Shift + Alt keeps the numbers table; plain Shift shows the answer only.
    readonly bool detailed;
    // Each card's visible box in the frame (top at its title rule), when
    // measured. Empty means no tags: the banner names the side in words.
    internal Rectangle LeftCard,RightCard;
    Comparison(Reference a,Reference b,int side,string[] keys,Rectangle cards,ShiftChecklist checklist,bool fromAlt,bool altEnabled,bool sideGuessed,Reference marked,bool incomplete,string altProblem=null,bool detailed=true,string stage=null){
        caption=marked;
        SideGuessed=sideGuessed;
        this.detailed=detailed;
        left=a;right=b;equipped=side;Keys=keys;Cards=cards;Checklist=checklist;
        if(incomplete || checklist.Pick!=null || (side==0 && checklist.Total>0 && !Utility.Supports(a.Slot))){
            Verdict=new VerdictBanner(checklist.Pick,side,a.Slot,altEnabled,incomplete,a,b,altProblem,detailed,stage);
            if(!Verdict.Question && side!=0 && a.Slot!="rings"){
                string where=side<0?"left":"right";
                Verdict.Note=marked!=null?"Yours is the "+where+" card (Equipped label).":
                    fromAlt?"Yours is the "+where+" card (saved with Alt).":
                    sideGuessed?"Taken as yours: the "+where+" card ("+(side<0?"usual side in your bag":"usual side in the stash or a shop")+").":
                    "Yours is the "+where+" card.";
            }
        }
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
                false,false,false,null,false,null,detailed);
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
        string stage=build.Hybrid?"Hybrid":build.Crit?"Critical":null;
        if(incomplete)return new Comparison(l,r,0,new string[0],cards,new ShiftChecklist(),false,allowAlt,false,marked,true,problem,detailed,stage);
        var keys=l.Shared(r,build).ToArray();
        var checklist=new ShiftChecklist(a,b,l,r,side,build,detailed);
        if(keys.Length==0 && checklist.Total==0)return null;
        var pair=new Comparison(l,r,side,keys,cards,checklist,fromAlt,allowAlt && !build.Custom,manual,marked,false,problem,detailed,stage);
        // Plain Shift names what judged it. Shift + Alt keeps its own PoB line.
        // Until Path of Building answers, the headline says it is checking and
        // the priority answer is only a hint; a pair it won't judge says why.
        if(!detailed && pair.Verdict!=null && !pair.Verdict.Question){
            if(checklist.Plain)pair.Verdict.Wait(PobJudge.Meanwhile);
            else if(checklist.PlainSkip!=null)pair.Verdict.NotJudged(PobJudge.NotJudged(checklist.PlainSkip));
            pair.priorityPick=checklist.Pick;
        }
        return pair;
    }
    GearPick priorityPick;
    // The plain Shift answer from Path of Building. Called on the UI thread;
    // the layer keeps its size (VerdictBanner.Reserve). character: "Level 70
    // Deadeye, saved 2 days ago", or null when the save could not be described.
    // Returns the press log text (no numbers or names, like every log line).
    internal string Judge(string answer,string character){
        if(Verdict==null || Verdict.Question || !Checklist.Plain)return null;
        var found=PobJudge.Parse(answer);
        if(answer==PobJudge.Needs){
            // The character can't wear it: never a swap, whatever the priorities said.
            Verdict.Judged(GearVerdict.Keep,equipped,"Your character's attributes are too low for the spare.",PobJudge.By(character));
            return "keep, attributes too low";
        }
        if(found==null){
            Verdict.NotJudged(PobJudge.NotJudged(PobJudge.Fallback(answer,left.Slot)));
            return "priorities, "+PobJudge.Reason(answer);
        }
        var worn=equipped<0?left:right;
        var spare=equipped<0?right:left;
        string veto=PobJudge.Veto(worn,spare,priorityPick,found.NewItem);
        bool swap=veto==null && PobJudge.Swap(found.Dps,found.Ehp);
        Verdict.Judged(swap?GearVerdict.Replace:GearVerdict.Keep,equipped,PobJudge.Detail(found,swap,veto),
            PobJudge.By(character,found.WornCard?left.Slot:null));
        // The press log keeps no item numbers: the answer and its kind only.
        return swap?"swap":veto!=null?"keep, a loss it can't price":"keep";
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
        // Plain Shift with a linked character: prove both cards from this same
        // capture before the request is built. The worn card is used only when
        // the worn item isn't in the save (gear changed since the last import).
        if(pair!=null && pair.Checklist.Plain && pair.Checklist.PlainSpare!=null){
            bool spareRight=pair.Side<0;
            model.VerifyPlain(pair.Checklist.PlainSpare,(spareRight?second:first).Where(line=>!Equipped(line)).ToArray(),frame,spareRight?b:a);
            model.VerifyPlain(pair.Checklist.PlainWorn,(spareRight?first:second).Where(line=>!Equipped(line)).ToArray(),frame,spareRight?a:b);
        }
        // Each card's own box for its tag: the title rule on top, its measured
        // sides and its read bottom. Same capture; no tag without a top.
        if(pair!=null){
            // Over a plain dark backdrop the measured sides can run into the
            // gap; the tags stop either side of the split so they never meet.
            var sideA=Rectangle.FromLTRB(bodyA.Left,bodyA.Top,Math.Min(bodyA.Right,split-2),bodyA.Bottom);
            var sideB=Rectangle.FromLTRB(Math.Max(bodyB.Left,split+2),bodyB.Top,bodyB.Right,bodyB.Bottom);
            pair.LeftCard=Visible(frame,foundA,sideA,Math.Min(foundA.Bottom,CardEnd(frame,foundA,l,first,a)));
            pair.RightCard=Visible(frame,foundB,sideB,Math.Min(foundB.Bottom,CardEnd(frame,foundB,r,second,b)));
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
    internal static Rectangle Visible(Bitmap frame,Rectangle found,Rectangle body,int bottom){
        int top=Detect.Top(frame,found);
        if(top<0 || bottom<=top)return Rectangle.Empty;
        return Rectangle.FromLTRB(body.Left,top,body.Right,bottom);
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

    // The last placement: the banner and each card's tag, relative to the
    // returned area. Render draws them all on one layer.
    Rectangle placed,bannerAt,leftTag,rightTag;
    public Rectangle Place(Bitmap frame,Point mouse){
        placed=bannerAt=leftTag=rightTag=Rectangle.Empty;
        int w=Math.Max(360,Math.Min(760,frame.Height*46/100));
        int x=Math.Max(0,Math.Min(frame.Width-w,Cards.Left+(Cards.Width-w)/2));
        int gap=Math.Max(5,frame.Height/180);
        // Tags above both cards, else under both; never over the pointer.
        Rectangle tagL=Rectangle.Empty,tagR=Rectangle.Empty;
        if(Verdict!=null && left.Slot!="rings" && !LeftCard.IsEmpty && !RightCard.IsEmpty){
            int th=TagHeight(frame.Height),tg=Math.Max(3,frame.Height/340);
            var limits=new Rectangle(Point.Empty,frame.Size);
            foreach(bool above in new[]{true,false}){
                Func<Rectangle,Rectangle> at=c=>new Rectangle(c.Left,above?c.Top-th-tg:c.Bottom+tg,c.Width,th);
                var a=at(LeftCard);var b=at(RightCard);
                if(limits.Contains(a) && limits.Contains(b) && !a.IntersectsWith(b) &&
                    !Rectangle.Inflate(a,gap,gap).Contains(mouse) && !Rectangle.Inflate(b,gap,gap).Contains(mouse)){
                    tagL=a;tagR=b;break;
                }
            }
        }
        int floor=tagL.IsEmpty || tagL.Bottom<=Cards.Bottom && tagR.Bottom<=Cards.Bottom?Cards.Bottom:Math.Max(tagL.Bottom,tagR.Bottom);
        Verdict_Tagged(!tagL.IsEmpty);
        if(Verdict!=null)Verdict.Compact=false;
        var box=Banner(frame,mouse,w,x,gap,floor);
        // A banner that would cover a tag keeps the words and drops the tags.
        if(!box.IsEmpty && !tagL.IsEmpty && (box.IntersectsWith(tagL) || box.IntersectsWith(tagR))){
            tagL=tagR=Rectangle.Empty;
            Verdict_Tagged(false);
            box=Banner(frame,mouse,w,x,gap,Cards.Bottom);
        }
        if(box.IsEmpty)return Rectangle.Empty;
        placed=tagL.IsEmpty?box:Rectangle.Union(box,Rectangle.Union(tagL,tagR));
        Func<Rectangle,Rectangle> rel=r=>r.IsEmpty?r:new Rectangle(r.X-placed.X,r.Y-placed.Y,r.Width,r.Height);
        bannerAt=rel(box);leftTag=rel(tagL);rightTag=rel(tagR);
        return placed;
    }
    // The banner alone, in frame coordinates, from the last Place.
    public Rectangle BannerBox {get{return bannerAt.IsEmpty?Rectangle.Empty:new Rectangle(bannerAt.X+placed.X,bannerAt.Y+placed.Y,bannerAt.Width,bannerAt.Height);}}
    public bool Tagged {get{return !leftTag.IsEmpty;}}
    internal Rectangle LeftTagBox {get{return leftTag.IsEmpty?leftTag:new Rectangle(leftTag.X+placed.X,leftTag.Y+placed.Y,leftTag.Width,leftTag.Height);}}
    internal Rectangle RightTagBox {get{return rightTag.IsEmpty?rightTag:new Rectangle(rightTag.X+placed.X,rightTag.Y+placed.Y,rightTag.Width,rightTag.Height);}}
    void Verdict_Tagged(bool on){if(Verdict!=null)Verdict.Tagged=on;}
    internal static int TagHeight(int frameHeight){return Math.Max(26,frameHeight*37/1000);}
    // Plain Shift with an answer shows the banner alone; the numbers table
    // stays with Shift + Alt and with charms and flasks, which have no verdict.
    bool Table {get{return Verdict==null || detailed;}}
    Rectangle Banner(Bitmap frame,Point mouse,int w,int x,int gap,int floor){
        var box=Banner(frame,mouse,w,x,gap,floor,false);
        if(box.IsEmpty && Verdict!=null && Verdict.Note!=null){
            Verdict.Compact=true;
            box=Banner(frame,mouse,w,x,gap,floor,false);
            if(box.IsEmpty)Verdict.Compact=false;
        }
        return box;
    }
    Rectangle Banner(Bitmap frame,Point mouse,int w,int x,int gap,int floor,bool unused){
        // Keep the verdict attached to the lower card, even if this means
        // reducing the table. Only move away when the pointer or edge blocks it.
        foreach(bool below in new[]{true,false}){
            if(Table && Checklist.Total>0){
                var full=Fit(frame,mouse,w,x,gap,true,below,floor);
                if(!full.IsEmpty)return full;
            }
            var simple=Fit(frame,mouse,w,x,gap,false,below,floor);
            if(!simple.IsEmpty)return simple;
        }
        return Rectangle.Empty;
    }
    Rectangle Fit(Bitmap frame,Point mouse,int w,int x,int gap,bool goals,bool below,int floor){
        int minRows=(goals && !Utility.Supports(left.Slot)) || Verdict!=null?0:1;
        var limits=new Rectangle(Point.Empty,frame.Size);
        for(int count=Table?Math.Min(6,Keys.Length):0;count>=minRows;count--){
            Rectangle fallback=Rectangle.Empty;
            int h=Height(w,count,goals);
            if(below){
                var centered=new Rectangle(x,floor+gap,w,h);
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

    // The size Place returned: the banner and both tags on one transparent
    // layer. Any other size is the banner alone, as before tags existed.
    public Bitmap Render(Size size){
        if(placed.IsEmpty || size!=placed.Size || leftTag.IsEmpty)return RenderBanner(size);
        var layer=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(layer)){
            using(var banner=RenderBanner(bannerAt.Size))g.DrawImageUnscaled(banner,bannerAt.Location);
            DrawTag(g,leftTag,-1);
            DrawTag(g,rightTag,1);
        }
        return layer;
    }

    // One strip per card. The card to wear: green border, tick and the
    // answer. The other card: what it would gain and lose against it.
    // A question: plain "Left card" and "Right card", no green.
    void DrawTag(Graphics g,Rectangle box,int side){
        bool win=!Verdict.Question && !Verdict.Checking && Verdict.Winner==side;
        var parts=TagParts(side);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using(var bg=new SolidBrush(win?Color.FromArgb(246,13,34,22):Color.FromArgb(238,12,11,12)))
        using(var edge=new Pen(win?VerdictBanner.Green:Color.FromArgb(93,83,69),win?2:1))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic){FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces}){
            g.FillRectangle(bg,box);
            g.DrawRectangle(edge,box.X+(win?1:0),box.Y+(win?1:0),box.Width-(win?2:1),box.Height-(win?2:1));
            float size=Math.Max(12,box.Height*.5f);
            float tick=win?box.Height*.75f:0;
            Func<float,float> measure=sz=>{
                float total=tick;
                using(var f=new Font("Cambria",sz,win?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                    foreach(var part in parts)total+=g.MeasureString(part.Key,f,10000,fmt).Width;
                return total;
            };
            float room=box.Width-box.Height*.5f;
            while(size>12 && measure(size)>room)size-=1;
            // Still too wide: drop the last change, never cut a number, and
            // never the first part (the answer, or "Spare" / "Yours").
            while(parts.Count>1 && measure(size)>room){
                parts.RemoveAt(parts.Count-1);
                if(parts.Count>1 && parts[parts.Count-1].Key==" · ")parts.RemoveAt(parts.Count-1);
            }
            float x=box.X+(box.Width-measure(size))/2;
            float mid=box.Y+box.Height/2f;
            if(win){
                VerdictBanner.Symbol(g,VerdictBanner.Green,x+tick*.45f,mid,true,box.Height/40f);
                x+=tick;
            }
            using(var f=new Font("Cambria",size,win?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                foreach(var part in parts){
                    using(var ink=new SolidBrush(part.Value))
                        g.DrawString(part.Key,f,ink,x,mid-f.GetHeight(g)/2,fmt);
                    x+=g.MeasureString(part.Key,f,10000,fmt).Width;
                }
        }
    }
    internal List<KeyValuePair<string,Color>> TagParts(int side){
        var parts=new List<KeyValuePair<string,Color>>();
        Action<string,Color> add=(t,c)=>parts.Add(new KeyValuePair<string,Color>(t,c));
        if(Verdict.Question){
            add(side<0?"Left card":"Right card",VerdictBanner.Ivory);
            return parts;
        }
        // Checking with the character: no answer on the cards yet, only
        // which one is yours and what the spare would change.
        if(Verdict.Checking){
            if(side==equipped){add("Yours",VerdictBanner.Ivory);return parts;}
            add("Spare",VerdictBanner.Muted);
            string up,down;
            TagChange(side<0?left:right,side<0?right:left,out up,out down);
            if(up!=null){add(" · ",VerdictBanner.Muted);add(up,VerdictBanner.Green);}
            if(down!=null){add(" · ",VerdictBanner.Muted);add(down,VerdictBanner.Minus);}
            return parts;
        }
        bool swap=Verdict.Kind==GearVerdict.Replace;
        if(Verdict.Winner==side){
            add((swap?"SWAP TO THIS":"KEEP WEARING")+(Verdict.Kind!=GearVerdict.CheckFirst?" · BETTER":""),VerdictBanner.Green);
            if(!swap && SideGuessed)add(" · taken as yours",VerdictBanner.Green);
            return parts;
        }
        var other=side<0?left:right;
        var winner=side<0?right:left;
        add(swap?(SideGuessed?"Taken as yours":"Yours"):"Spare",VerdictBanner.Muted);
        string gain,loss;
        TagChange(other,winner,out gain,out loss);
        if(gain==null && loss==null && other.MultiplePhysical)add(" · physical damage total unclear",VerdictBanner.Muted);
        if(gain!=null){add(" · ",VerdictBanner.Muted);add(gain,VerdictBanner.Green);}
        if(loss!=null){add(" · ",VerdictBanner.Muted);add(loss,VerdictBanner.Minus);}
        return parts;
    }
    // The first gain and the first loss of one card against the other, in
    // this order. Both values must be read, except for the resistances and
    // attributes that GearPick also counts as lost when missing.
    static readonly string[] TagKeys={"Physical damage/sec","Elemental damage/sec","Projectile levels","Bow damage","Move speed",
        "Attack speed","Life","Energy shield","Evasion","Armour","Fire resist","Cold resist","Lightning resist","All elemental resists",
        "Chaos resist","Spirit","Accuracy","Dexterity","Strength","Intelligence","All attributes"};
    static readonly string[] Countable={"Fire resist","Cold resist","Lightning resist","All elemental resists","Chaos resist",
        "Spirit","Dexterity","Strength","Intelligence","All attributes"};
    internal static void TagChange(Reference item,Reference against,out string gain,out string loss){
        gain=loss=null;
        foreach(var key in TagKeys){
            string x=item.Get(key),y=against.Get(key);
            if(x==null && y==null || (x==null || y==null) && !Countable.Contains(key))continue;
            decimal a=0,b=0;
            if(x!=null && !decimal.TryParse(x.TrimEnd('%'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out a))continue;
            if(y!=null && !decimal.TryParse(y.TrimEnd('%'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out b))continue;
            decimal diff=a-b;
            if(diff==0)continue;
            string name=key=="Physical damage/sec"?"physical DPS":key=="Elemental damage/sec"?"elemental DPS":
                key=="Projectile levels"?"projectile skill levels":key.ToLowerInvariant();
            string pct=(x ?? y).EndsWith("%")?"%":"";
            string text=diff.ToString("+0.##;−0.##",CultureInfo.InvariantCulture)+pct+" "+name;
            if(diff>0 && gain==null)gain=text;
            if(diff<0 && loss==null)loss=text;
            if(gain!=null && loss!=null)return;
        }
    }

    Bitmap RenderBanner(Size size){
        var layer=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(layer))
        using(var border=new Pen(Color.FromArgb(107,90,65),1))
        using(var inset=new Pen(Color.FromArgb(60,Brass)))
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
            if(Verdict!=null)Verdict.Draw(g);
            if(Checklist.Simulation!=null)
                DrawSimulation(g,Checklist.Simulation,offset-SimulationHeight);
            g.DrawRectangle(border,1,1,498,h-2);
            if(onlyVerdict)return layer;
            g.DrawLine(border,6,banner,494,banner);
            Action<string,Font,Color,float,float,float> label=(text,f,c,x,y,w)=>{
                if(g.MeasureString(text,f,1000,fmt).Width>w)f=small;
                using(var ink=new SolidBrush(c))g.DrawString(text,f,ink,new RectangleF(x-w/2,y-14,w,28),fmt);
            };
            // The note above says how the worn side was known.
            const string worn="Yours";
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
// Two answers and two questions (owner, 15 Dec 2026): "Swap to this" needs
// GearPick's proof, unchanged. Anything not proven better is "Keep yours",
// because keeping what you wear costs nothing. FrostLens asks only when it
// has not seen the worn item or could not read it. Green answers, amber
// questions; red is kept for minus numbers on the card tags.
sealed class VerdictBanner {
    public const string Swap="Swap to this",Keep="Keep yours",Which="Which one do you wear?",Again="Read your worn item again";
    public GearVerdict Kind {get;private set;}
    public string Title {get;private set;}
    // The one plain reason (an answer) or the one step (a question).
    public string Detail {get;private set;}
    public string Condition {get;private set;}
    public string Requirement {get;private set;}
    public string Eligibility {get;private set;}
    public string Next {get;private set;}
    // A small line: how the worn side was known, or why FrostLens asks.
    public string Note {get;internal set;}
    public readonly bool Question;
    // The card to wear: -1 left, +1 right, 0 none.
    public int Winner {get;private set;}
    // Plain Shift: what judged it ("Judged by Path of Building with your character · …").
    public string Basis {get;internal set;}
    // Keep room for Path of Building's answer, so the layer keeps its size.
    internal bool Reserve;
    // Plain Shift waiting for the character: the headline says so and the
    // priority answer is not shown as one (no tick, no winner tag).
    public bool Checking {get;private set;}
    // The character did not judge this pair: Basis says why, in gold, not grey.
    public bool Unjudged {get;private set;}
    internal void Wait(string basis){Checking=true;Reserve=true;Unjudged=false;Basis=basis;}
    internal void NotJudged(string basis){Checking=false;Unjudged=true;Basis=basis;}
    readonly bool detailed,rings;
    // Rings keep the wording from before 15 Dec until the owner's ring
    // recording proves the three-card layout. Only these use the facts.
    public string Benefit {get;private set;}
    public string LeftFact {get;private set;}
    public string RightFact {get;private set;}
    readonly int wornSide;
    // Set by Comparison.Place: with tags on the cards the headline needs no
    // "left" or "right"; without them the words name the card.
    internal bool Tagged;
    // Set by Comparison.Place when space is tight: the note goes first.
    internal bool Compact;

    public const string RecheckIcon="Press I to check your saved gear.";
    public VerdictBanner(GearPick pick,int equipped,string slot,bool altEnabled,bool incomplete,Reference leftItem,Reference rightItem,
        string altProblem=null,bool detailed=true,string stage=null){
        wornSide=equipped;
        this.detailed=detailed;
        Eligibility=pick==null?null:pick.Eligibility;
        Kind=pick==null?GearVerdict.CheckFirst:pick.Verdict;
        string name=Reference.Label(slot);
        if(slot=="rings"){
            rings=true;
            Question=incomplete || pick==null;
            Winner=Question?0:Kind==GearVerdict.Replace?-equipped:Kind==GearVerdict.Keep?equipped:0;
            Ring(pick,equipped,incomplete,leftItem,rightItem);
            return;
        }
        if(incomplete || pick==null){
            Question=true;
            string alt="Hold Alt on your worn "+name+" until it says Saved.";
            bool unreadable=incomplete || altProblem!=null && (altProblem.StartsWith("Alt couldn't") ||
                altProblem.StartsWith("Alt saved partial") || altProblem.StartsWith("Alt needs"));
            Title=unreadable?Again:Which;
            if(altProblem==RecheckIcon){
                Detail="Press I once, then Shift again.";
                Note="FrostLens hasn't checked your saved gear since it started.";
            }else if(altProblem=="Both items have the same name." || altProblem=="Some rolls overlap on these items."){
                Detail=altProblem=="Both items have the same name."?"Both items have the same name, so FrostLens can't tell which is yours.":
                    "Some rolls overlap, so FrostLens can't match your saved "+name+".";
            }else if(altEnabled){
                Detail=alt+(unreadable?"":" Then Shift answers by itself.");
                Note=incomplete?"Part of your worn "+name+" was unreadable, so FrostLens won't pick.":
                    altProblem ?? "FrostLens hasn't seen your worn "+name+" yet, so it won't pick a side.";
            }else{
                Detail=incomplete?"Part of your worn "+name+" was unreadable, so FrostLens won't pick.":
                    "The two cards can switch sides, so FrostLens won't guess which is yours.";
            }
            return;
        }
        Winner=Kind==GearVerdict.Replace?-equipped:equipped;
        Title=Kind==GearVerdict.Replace?Swap:Keep;
        Detail=Kind==GearVerdict.CheckFirst?Unproven(pick,leftItem,rightItem,equipped,stage):Sentence(pick.Reason);
        if(pick.Drawback!=null)Condition="Drawback: "+pick.Drawback.Replace("  ·  "," · ");
        Requirement=pick.Requirement;
    }

    // Path of Building's answer replaces the priority answer, same layer.
    internal void Judged(GearVerdict kind,int equipped,string detail,string basis){
        Kind=kind;
        Winner=kind==GearVerdict.Replace?-equipped:equipped;
        if(!rings)Title=kind==GearVerdict.Replace?Swap:Keep;
        else{
            Title=kind==GearVerdict.Replace?"REPLACE":"KEEP";
            Benefit=LeftFact=RightFact=Next=null;
        }
        Detail=detail;
        Condition=null;
        Basis=basis;
        Checking=Unjudged=false;
    }
    static string Sentence(string text){
        text=text.Replace("  ·  ",", ").Trim();
        if(text.Length>0 && char.IsLower(text[0]))text=char.ToUpperInvariant(text[0])+text.Substring(1);
        return text.EndsWith(".")?text:text+".";
    }
    static string Lower(string key){
        return key=="Physical damage/sec"?"physical DPS":key=="Elemental damage/sec"?"elemental DPS":key.ToLowerInvariant();
    }
    // Why the spare is not proven better, as a fact, never a chore.
    static string Unproven(GearPick pick,Reference leftItem,Reference rightItem,int equipped,string stage){
        string r=pick.Reason,a=pick.Action;
        var spare=equipped<0?rightItem:leftItem;
        if(pick.Before!=null){
            string setup=stage ?? "next";
            if(a.StartsWith("Use candidate"))
                return "The spare is better only "+(a.Contains(" for ")?"for your "+setup+" setup":"until your "+setup+" switch")+", so it isn't a sure upgrade.";
            int dot=pick.Before.IndexOf("  ·  ",StringComparison.Ordinal);
            string kept=dot<0?null:pick.Before.Substring(dot+5);
            // "Life  90" or "90 Life": the number first, the stat in lower case.
            var pairText=kept==null?null:Regex.Match(kept,@"^(.+?)  (\S+)$");
            if(pairText!=null && pairText.Success)kept=pairText.Groups[2].Value+" "+pairText.Groups[1].Value;
            if(kept!=null)kept=Regex.Replace(kept,@"[A-Z][a-z]+( [a-z]+)*$",m=>m.Value.Length>3?m.Value.ToLowerInvariant():m.Value);
            return kept!=null && pick.Before.StartsWith("Equipped")?"The spare would give up the "+kept+" your current setup uses.":
                "The spare isn't better for your current setup.";
        }
        if(a=="Check candidate requirements first"){
            string needs=pick.Eligibility==null?null:pick.Eligibility.Replace("  ·  Eligibility unknown","").Replace("  ·  ",", ");
            return "You may not be able to wear the spare yet"+(string.IsNullOrEmpty(needs)?".":" ("+needs+").");
        }
        var trade=Regex.Match(r,@"^Gain (.+?)  ·  Give up (.+)$");
        if(trade.Success)return "A trade, not an upgrade: more "+Lower(trade.Groups[1].Value)+", but less "+Lower(trade.Groups[2].Value)+".";
        if(r.StartsWith("−") || r.Contains(" on equipped"))
            return "Not an upgrade: swapping loses "+Regex.Replace(r.Replace("−","").Replace(" on equipped","").Replace("  ·  ",", ").Replace(" · ",", "),
                @"\b(Fire|Cold|Lightning|Chaos|All elemental|Spirit|Accuracy|Projectile levels|resist)\b",m=>m.Value.ToLowerInvariant())+".";
        if(r=="Overlapping or combined rolls"){
            if(spare.MultiplePhysical)return "The spare shows two physical damage lines, so its total can't be trusted.";
            if(leftItem.MultiplePhysical || rightItem.MultiplePhysical)return "Yours shows two physical damage lines, so the totals can't be compared.";
            return "Some bonuses overlap, so the totals can't be compared.";
        }
        if(r=="No advantage on readable build stats")return "The spare has nothing better for your build.";
        if(r.StartsWith("Charm slots"))return "The spare has fewer charm slots ("+r.Substring(11).Trim()+").";
        var unclear=Regex.Match(r,@"^Recheck (.+) on both quivers$");
        if(unclear.Success)return "The "+unclear.Groups[1].Value+" roll is unclear, so the spare isn't proven better.";
        var compare=Regex.Match(r,@"^Compare (.+) on both items$");
        if(compare.Success)return Sentence(Lower(compare.Groups[1].Value))+" can't be compared on both items, so the spare isn't proven better.";
        if(r=="Only one bow shows elemental damage")return r+", so the spare isn't proven better.";
        if(r=="Check range, accuracy and skill levels")return "Range, accuracy or skill levels are unclear, so the spare isn't proven better.";
        if(r=="Cannot compare Accuracy on both bows")return "Accuracy can't be compared on both bows, so the spare isn't proven better.";
        if(r=="Too much accuracy lost")return "The spare loses too much accuracy.";
        if(r=="Too little gain")return "The spare's gain is too small to be worth a swap.";
        if(r=="Several penalties could offset the gain")return "The spare's penalties could cancel its gain.";
        if(r.StartsWith("Check ") || r.StartsWith("Review "))return "The spare loses stats or adds penalties, so it isn't a sure upgrade.";
        return "The spare has a drawback: "+r.TrimEnd('.')+".";
    }

    // Rings: the wording from before 15 Dec, unchanged.
    void Ring(GearPick pick,int equipped,bool incomplete,Reference leftItem,Reference rightItem){
        if(incomplete || pick==null){
            Title=incomplete?"CHECK FIRST":"WORN ITEM UNKNOWN";
            if(!incomplete){
                LeftFact=Fact(leftItem,rightItem);
                RightFact=Fact(rightItem,leftItem);
            }else Condition="Part of the equipped item was unreadable";
            Detail="Match the ring name to the one you wear.";
            Next="Check both ring slots before swapping.";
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
            Title="CHECK FIRST";
            Detail=pick.Reason;
            if(pick.Before!=null)Condition=pick.Action;
            else if(Detail.StartsWith("−"))Detail="Lose   "+Detail;
            else if(pick.Action=="Check candidate requirements first")Title="CHECK REQUIREMENTS";
            else if(Detail=="Overlapping or combined rolls"){
                Title="KEEP FOR NOW";
                Detail="Some bonuses overlap. Check their totals.";
            }else if(Detail=="No advantage on readable build stats")
                Detail="Keep yours for now. No clear improvement.";
            return;
        }
        bool replace=Kind==GearVerdict.Replace;
        Title=replace?"REPLACE":"KEEP";
        bool useLeft=replace?equipped>0:equipped<0;
        Detail=(replace?"Equip the ":"Keep the ")+(useLeft?"left":"right")+" item   ·   "+pick.Reason;
    }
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

    // The headline the player reads. Without card tags the words say which card.
    public string Headline {get{
        if(Checking)return PobJudge.Checking;
        if(rings || Question || Tagged || Winner==0)return Title;
        string side=Winner<0?"left":"right";
        return Kind==GearVerdict.Replace?"Swap to the "+side+" card":"Keep yours: the "+side+" card";
    }}

    enum Style { Body, Small, Muted }
    List<KeyValuePair<string,Style>> Lines(){
        var lines=new List<KeyValuePair<string,Style>>();
        Action<string,Style> add=(t,s)=>{if(!string.IsNullOrEmpty(t))lines.Add(new KeyValuePair<string,Style>(t,s));};
        if(rings){
            if(Benefit!=null)add(Benefit,Style.Small);
            else if(LeftFact!=null || RightFact!=null){
                var leftLabel=wornSide==0?"Left":wornSide<0?"Worn":"Spare";
                var rightLabel=wornSide==0?"Right":wornSide>0?"Worn":"Spare";
                add(leftLabel+"  "+(LeftFact??"See tooltip")+"   |   "+rightLabel+"  "+(RightFact??"See tooltip"),Style.Small);
            }
            add(Condition,Style.Small);
            add(Detail,Style.Body);
            add(Next,Style.Body);
            add(Requirement,Style.Small);
            if(Eligibility!=null)add(Eligibility.Replace("Eligibility unknown","Check requirements"),Style.Muted);
            add(Basis,Unjudged?Style.Small:Style.Muted);
            return lines;
        }
        add(Detail,Style.Body);
        add(Requirement,Style.Small);
        add(Condition,Style.Small);
        // Requirements stay with the detailed comparison unless they are the reason.
        if(detailed && Eligibility!=null && !Question && Detail!=null && !Detail.StartsWith("You may not be able"))
            add("Needs "+Eligibility.Replace("  ·  "," · ").Replace("Eligibility unknown","your totals unknown"),Style.Muted);
        if(!Compact)add(Note,Style.Muted);
        add(Basis,Unjudged?Style.Small:Style.Muted);
        return lines;
    }
    const float Pad=9,Head=30,BodyRow=22,SmallRow=19,TextLeft=22,TextWidth=464;
    static Font Face(Style s){return new Font("Cambria",s==Style.Body?18f:15f,GraphicsUnit.Pixel);}
    // Typographic measuring: Windows adds padding to the default format,
    // which wrapped a line that fits (CI, 15 Dec 2026).
    static int Wraps(Graphics g,string text,Font font){
        float h;
        using(var fmt=new StringFormat(StringFormat.GenericTypographic))h=g.MeasureString(text,font,(int)TextWidth,fmt).Height;
        return Math.Max(1,Math.Min(2,(int)Math.Round(h/font.GetHeight(g))));
    }
    // Logical height at a width of 500. A reason may wrap once.
    public int Height {get{
        using(var probe=new Bitmap(1,1))
        using(var g=Graphics.FromImage(probe)){
            float y=Pad+Head;
            foreach(var line in Lines())
                using(var font=Face(line.Value))
                    y+=(line.Value==Style.Body?BodyRow:SmallRow)*Wraps(g,line.Key,font);
            if(Reserve){
                // The judged banner: a reason of up to two lines, the lines
                // that stay (requirement, the side note or ring needs) and a
                // "Judged by" line of up to two lines.
                float judged=Pad+Head+2*BodyRow+2*SmallRow;
                using(var small=Face(Style.Small)){
                    if(!string.IsNullOrEmpty(Requirement))judged+=SmallRow*Wraps(g,Requirement,small);
                    string kept=rings?(Eligibility==null?null:Eligibility.Replace("Eligibility unknown","Check requirements")):Compact?null:Note;
                    if(!string.IsNullOrEmpty(kept))judged+=SmallRow*Wraps(g,kept,small);
                }
                y=Math.Max(y,judged);
            }
            return (int)Math.Ceiling(y+Pad);
        }
    }}
    public static readonly Color Green=Color.FromArgb(143,224,167),Amber=Color.FromArgb(255,209,112),
        Minus=Color.FromArgb(244,153,130),Ivory=Color.FromArgb(240,228,204),Muted=Color.FromArgb(185,178,164),Gold=Color.FromArgb(232,200,140);
    public Color Tone {get{return Question || Checking || rings && Kind==GearVerdict.CheckFirst?Amber:Green;}}

    // Left-aligned: a colour bar, the headline, one reason and one note.
    public void Draw(Graphics g){
        int height=Height;
        using(var bar=new SolidBrush(Tone))
        using(var title=new Font("Cambria",25f,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic){Trimming=StringTrimming.EllipsisCharacter})
        using(var one=new StringFormat(fmt){FormatFlags=StringFormatFlags.NoWrap}){
            g.FillRectangle(bar,2,2,6,height-2);
            Symbol(g,Tone,TextLeft+9,Pad+Head/2-1,!Question && !Checking && !(rings && Kind==GearVerdict.CheckFirst));
            g.DrawString(Headline,title,bar,new RectangleF(TextLeft+24,Pad,TextWidth-24,Head),one);
            float y=Pad+Head;
            foreach(var line in Lines())
            using(var font=Face(line.Value))
            using(var ink=new SolidBrush(line.Value==Style.Body?Ivory:line.Value==Style.Small?Gold:Muted)){
                float row=line.Value==Style.Body?BodyRow:SmallRow;
                int n=Wraps(g,line.Key,font);
                g.DrawString(line.Key,font,ink,new RectangleF(TextLeft,y,TextWidth,row*n+2),n==1?one:fmt);
                y+=row*n;
            }
        }
    }
    // A tick for an answer, a question mark in a ring for a question.
    internal static void Symbol(Graphics g,Color color,float x,float y,bool answer,float size=1f){
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(size,size);
        using(var pen=new Pen(color,2.6f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
            if(answer)g.DrawLines(pen,new[]{new PointF(-7,0),new PointF(-2,6),new PointF(8,-7)});
            else{
                g.DrawEllipse(pen,-9,-9,18,18);
                using(var ink=new SolidBrush(color))
                using(var f=new Font("Cambria",14f,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var c=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                    g.DrawString("?",f,ink,new RectangleF(-9,-9,18,18),c);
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
