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
        using(var roi=screen.Clone(card,PixelFormat.Format32bppArgb)){
            var lines=await Reader.Scan(roi).ConfigureAwait(false);
            return model.Read(lines,build);
        }
    }
}
