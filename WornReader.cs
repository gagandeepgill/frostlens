using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading.Tasks;

static class WornReader {
    public static async Task<Item> WornRead(Bitmap screen,Rectangle card,Model model,Build build,Item first){
        if(first==null || first.State!="Check reading" || !first.ExactBase)return first;
        using(var roi=screen.Clone(card,PixelFormat.Format32bppArgb)){
            var gaps=first.Stats.Where(s=>s.Detail=="value unclear").ToArray();
            var rows=await Reader.Advanced(roi,gaps).ConfigureAwait(false);
            var next=model.Read(rows,build);
            return CompleteRetry(first,next)?next:first;
        }
    }
    // Re-read only a failed, previously saved slot, from the same capture.
    // A few pixels of padding can change how Windows groups words. Accept a
    // whole independent reading only if it agrees with every stored value.
    public static async Task<Item> WornSlot(Bitmap screen,Rectangle card,Model model,Build build,Item first,string slot){
        var item=await WornRead(screen,card,model,build,first).ConfigureAwait(false);
        var prior=build.AtPosition(slot);
        if(prior==null || !prior.MissingFrom(item))return item;
        int pad=Math.Max(2,screen.Height/400);
        foreach(int shift in new[]{pad,-pad}){
            var bounds=card;
            bounds.Offset(shift,0);
            bounds.Intersect(new Rectangle(Point.Empty,screen.Size));
            if(bounds.Width<=0)continue;
            var retry=await Read(screen,bounds,model,build).ConfigureAwait(false);
            if(retry==null || retry.Slot!=item.Slot)continue;
            retry=await WornRead(screen,bounds,model,build,retry).ConfigureAwait(false);
            if(!prior.RecoveredBy(retry) || !RequirementsAgree(item.Needs,retry.Needs,prior.Needs))continue;
            int dx=bounds.X-card.X;
            foreach(var row in retry.Stats)row.Box.Offset(dx,0);
            for(int i=0;i<retry.TextBoxes.Length;i++)retry.TextBoxes[i].Offset(dx,0);
            retry.BaseBox.Offset(dx,0);
            retry.TitleBox.Offset(dx,0);
            return retry;
        }
        return item;
    }
    internal static bool RequirementsAgree(Requirements first,Requirements retry,Requirements saved){
        if(first==null)return saved==null || retry!=null && retry.Summary==saved.Summary;
        if(retry==null)return false;
        if(retry.Summary==first.Summary)return true;
        return first.Summary=="unclear" && saved!=null && retry.Summary==saved.Summary;
    }
    static bool PercentageRow(Stat stat){
        return System.Text.RegularExpressions.Regex.IsMatch(stat.Text,@"(?i)^(?:increased |reduced |to critical (?:hit chance|damage bonus)|to (?:fire|cold|lightning|chaos|all elemental) resistance)");
    }
    public static bool CompleteRetry(Item first,Item next){
        if(first==null || next==null || !first.ExactBase || !next.ExactBase ||
            next.Name!=first.Name || next.Base!=first.Base || next.Slot!=first.Slot ||
            !first.Properties.SequenceEqual(next.Properties) ||
            (first.Needs==null?"":first.Needs.Summary)!=(next.Needs==null?"":next.Needs.Summary) ||
            next.State=="Check reading" || next.Stats.Count!=first.Stats.Count)return false;
        // Accept only a numeric prefix on the same line. A range that failed
        // validation in Model still has parentheses and cannot qualify here.
        for(int i=0;i<first.Stats.Count;i++){
            var prior=first.Stats[i];
            var after=next.Stats[i];
            if(after.Text==prior.Text)continue;
            if(prior.Detail!="value unclear" || !after.Text.EndsWith(" "+prior.Text,StringComparison.OrdinalIgnoreCase) ||
                !prior.Box.IsEmpty && !prior.Box.IntersectsWith(after.Box))return false;
            string prefix=after.Text.Substring(0,after.Text.Length-prior.Text.Length-1);
            if(!System.Text.RegularExpressions.Regex.IsMatch(prefix,PercentageRow(prior)?
                @"^\+?[0-9]{1,3}(?:[.,][0-9]{1,2})?%$":@"^\+?[1-9][0-9]{0,3}$"))return false;
        }
        return true;
    }
    public static async Task<Item> Read(Bitmap screen,Rectangle card,Model model,Build build){
        Fragment[] lines;
        using(var roi=screen.Clone(card,PixelFormat.Format32bppArgb))
            lines=await Reader.Scan(roi).ConfigureAwait(false);
        return await Wide(screen,card,lines,model,build).ConfigureAwait(false);
    }
    // Read rows from a single card, re-reading lines cut by the crop from
    // the card's measured width on the same capture.
    public static async Task<Item> Wide(Bitmap screen,Rectangle card,Fragment[] lines,Model model,Build build){
        var item=model.Read(lines,build);
        var body=Detect.Body(screen,card);
        return await Edges(screen,card,body,0,screen.Width,lines,item,model,build,f=>true).ConfigureAwait(false);
    }
    // The game sizes a card to its longest line, so a long line can run past
    // a crop of Detect's fixed width. Re-scan once, from the same pixels,
    // widened to the measured body (within lo..hi), only when a read row
    // touches the crop edge.
    // A patched row must contain the original text, and the item must keep
    // its name, base and stat count. Boxes stay those of the original rows.
    public static async Task<Item> Edges(Bitmap frame,Rectangle crop,Rectangle body,int lo,int hi,Fragment[] rows,Item item,Model model,Build build,Func<Fragment,bool> keep){
        if(item==null || rows==null)return item;
        var clipped=rows.Where(f=>f.Box.Width>crop.Width*.90 &&
            (f.Box.Left<f.Box.Height/2 || f.Box.Right>crop.Width-f.Box.Height/2)).ToArray();
        if(clipped.Length==0)return item;
        int pad=Math.Max(10,frame.Height/90);
        int left=Math.Max(Math.Max(0,lo),Math.Min(crop.Left,body.Left-pad));
        int right=Math.Min(Math.Min(frame.Width,hi),Math.Max(crop.Right,body.Right+pad));
        // Never narrower than the original crop.
        left=Math.Min(left,crop.Left);right=Math.Max(right,crop.Right);
        var wider=Rectangle.FromLTRB(left,crop.Top,right,crop.Bottom);
        if(wider==crop)return item;
        Fragment[] retry;
        using(var image=frame.Clone(wider,PixelFormat.Format32bppArgb))
            retry=await Reader.Scan(image).ConfigureAwait(false);
        var patched=rows.ToArray();
        foreach(var line in clipped){
            var found=retry.Where(f=>Math.Abs(f.Box.Top-line.Box.Top)<line.Box.Height/3 &&
                f.Box.Left>2 && f.Box.Right<wider.Width-2 && f.Text.Length>line.Text.Length &&
                f.Text.IndexOf(line.Text,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            if(found.Length!=1)continue;
            patched[Array.IndexOf(rows,line)]=new Fragment{Text=found[0].Text,Box=line.Box};
        }
        var next=model.Read(patched.Where(keep),build);
        return next!=null && next.Name==item.Name && next.Base==item.Base && next.Stats.Count==item.Stats.Count?next:item;
    }
}
