using System;
using System.Linq;
using System.Text.RegularExpressions;

// A Shift compare against a saved worn item, for every slot type: Alt saves
// the worn item from its advanced card, then Shift reads the plain pair and
// must name the worn side from that save, whichever side the game draws it on.
// No OCR, so it runs in the build job; drawn frames at 1920 x 1080 and
// 2560 x 1369 are in Check.exe replay-cards (stash-*-worn-right).
static class StashWornChecks {
    // Advanced view: each roll followed by an invented range around it.
    static string Advanced(string row){
        return Regex.Replace(row,@"(?<![\d.])(\d+)(?![\d.:%])",m=>{int v=int.Parse(m.Value);return m.Value+"("+Math.Max(1,v*9/10)+"-"+(v*11/10+1)+")";});
    }
    static readonly string[][] Worn={
        // The owner's case: a Broadhead Quiver's implicit plus a physical prefix.
        new[]{"Bramble Tip","Broadhead Quiver","Quiver","Adds 1 to 3 Physical Damage to Attacks","Adds 2 to 5 Physical Damage to Attacks",
            "Adds 8 to 11 Fire Damage to Attacks","20% increased Critical Hit Chance for Attacks"},
        new[]{"Dread Sting","Volant Quiver","Quiver","22% increased Arrow Speed","Adds 10 to 16 Cold Damage to Attacks","10% increased Critical Hit Chance for Attacks"},
        new[]{"Winter Crown","Ancestral Tiara","Helmet","Energy Shield: 212","+48 to maximum Energy Shield","+22 to Intelligence","+34% to Fire Resistance"},
        new[]{"North Stride","Bound Boots","Boots","30% increased Movement Speed","+85 to maximum Life","+30% to Lightning Resistance","+29 to Dexterity"},
        new[]{"Frost Gaze","Gold Amulet","Amulet","+28 to Dexterity","+70 to maximum Life","+31% to Cold Resistance"},
        new[]{"Storm Hide","Quilted Vest","Body Armour","Evasion Rating: 412","+92 to maximum Life","+36% to Cold Resistance","+20 to Dexterity"},
        new[]{"Rime Grip","Suede Bracers","Gloves","Evasion Rating: 98","+60 to maximum Life","+28% to Fire Resistance","+18 to Dexterity"},
        new[]{"Gale Cord","Utility Belt","Belt","+75 to maximum Life","+33% to Lightning Resistance","+30 to Strength"},
    };
    public static void Run(Model model,Action<bool,string> expect){
        foreach(var rows in Worn.Concat(new[]{Examples.Items[5]})){
            foreach(int worn in new[]{1,-1}){
                var build=Build.Defaults()[0];
                var advanced=rows.Take(3).Concat(rows.Skip(3).Select(row=>row.Contains(": ")?row:Advanced(row))).ToArray();
                var item=model.Read(advanced,build);
                string label=rows[1]+(worn>0?" worn right":" worn left");
                if(item==null){expect(false,label+": Alt read");continue;}
                expect(build.Inspect(item.Slot,item),label+": Alt saves it");
                var spareRows=(string[])rows.Clone();spareRows[0]="Storm Veil";
                if(spareRows.Length>4)spareRows=spareRows.Take(spareRows.Length-1).ToArray();
                var wornItem=model.Read(rows,build);var spare=model.Read(spareRows,build);
                var l=worn<0?wornItem:spare;var r=worn<0?spare:wornItem;
                // The usual side points the other way: only the Alt save may decide.
                var c=Comparison.Match(l,r,false,false,build,System.Drawing.Rectangle.Empty,true,false,-worn);
                expect(c!=null && c.Side==worn && !c.SideGuessed,label+": the Alt save names the worn side (side "+(c==null?"none":c.Side.ToString())+")");
            }
        }
        // The partial quiver match stays exact.
        {
            var rows=Worn[0];
            var build=Build.Defaults()[0];
            var item=model.Read(rows.Take(3).Concat(rows.Skip(3).Select(Advanced)).ToArray(),build);
            expect(item!=null && build.Inspect("quivers",item) && build.Saved("quivers").Partial,"Broadhead quiver with two physical lines saves partial");
            var other=(string[])rows.Clone();other[0]="Storm Veil";
            var changed=(string[])rows.Clone();changed[6]="21% increased Critical Hit Chance for Attacks";
            var c=Comparison.Match(model.Read(other,build),model.Read(changed,build),false,false,build,System.Drawing.Rectangle.Empty,true,false,0);
            expect(c==null || c.Side==0,"a quiver with the same name and one different roll is not the worn one");
            var missing=rows.Take(6).ToArray();
            c=Comparison.Match(model.Read(other,build),model.Read(missing,build),false,false,build,System.Drawing.Rectangle.Empty,true,false,0);
            expect(c==null || c.Side==0,"a quiver missing a saved roll is not the worn one");
            build.Inventory.AwaitingIcon.Add("quivers");
            c=Comparison.Match(model.Read(other,build),model.Read(rows,build),false,false,build,System.Drawing.Rectangle.Empty,true,false,0);
            expect(c==null || c.Side==0,"a partial quiver restored from the last session does not mark a side");
        }
    }
}
