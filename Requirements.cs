using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// Requirements describe the item. They are never rolls, item level or character totals.
sealed class Requirements {
    static readonly string[] names={"Level","Strength","Dexterity","Intelligence"};
    static readonly string[] labels={"Level","Str","Dex","Int"};
    readonly int[] values=new int[4];
    bool unclear;
    public string Summary {
        get {
            var parts=labels.Select((label,i)=>values[i]==0?null:label+" "+values[i]).Where(s=>s!=null);
            return string.Join(", ",unclear?parts.Concat(new[]{"unclear"}):parts);
        }
    }
    // The export uses "Dex: 100". The English tooltip uses "100 Dex".
    public static Requirements Parse(IEnumerable<string> rows){
        var result=new Requirements();
        foreach(string row in rows){
            foreach(string part in row.Split(',')){
                var match=Regex.Match(part.Trim(),@"^(?:(?<key>Level|Str(?:ength)?|Dex(?:terity)?|Int(?:elligence)?)\s*:?\s+(?<n>[1-9][0-9]{0,3})|(?<n>[1-9][0-9]{0,3})\s+(?<key>Str(?:ength)?|Dex(?:terity)?|Int(?:elligence)?))$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                if(!match.Success){result.unclear=true;continue;}
                int i=Array.FindIndex(labels,k=>match.Groups["key"].Value.StartsWith(k,StringComparison.OrdinalIgnoreCase));
                int n=int.Parse(match.Groups["n"].Value);
                if(result.values[i]!=0 || (i==0 && n>100)){result.unclear=true;continue;}
                result.values[i]=n;
            }
        }
        return result;
    }
    public static Requirements Tooltip(IEnumerable<string> lines){
        var rows=lines.Where(s=>Regex.IsMatch(s,@"^(?:Requires?|Requirements?)\b",RegexOptions.IgnoreCase))
            .Select(s=>Regex.Replace(s,@"^(?:Requires?|Requirements?)\s*:?\s*","",RegexOptions.IgnoreCase)).ToArray();
        return rows.Length==0?null:Parse(rows);
    }

    // Only subtract unambiguous flat bonuses. Scaling or conditional modifiers
    // on the worn item make this check inconclusive. Never credit the candidate.
    static int? FlatBonus(Item worn,Reference current,int i){
        if(i==0)return 0;
        if(current.Ambiguous)return null;
        int bonus=0;
        foreach(var stat in worn.Stats){
            if(!Regex.IsMatch(stat.Text,@"\b("+names[i]+@"|attributes?)\b",RegexOptions.IgnoreCase))continue;
            var match=Regex.Match(stat.Text,@"^\+?([1-9][0-9]{0,3}) to ("+names[i]+"|all attributes)$",RegexOptions.IgnoreCase);
            if(!match.Success)return null;
            bonus+=int.Parse(match.Groups[1].Value);
        }
        return bonus;
    }
    public static string Check(Item worn,Reference current,Reference candidate,Build build,out bool block){
        var old=current.Needs;
        var next=candidate.Needs;
        block=false;
        if(next==null){
            block=old!=null;
            return block?"Candidate requirements unreadable":null;
        }
        block=next.unclear;
        string status="Meets entered totals";
        var totals=build.ConfirmedStats;
        if(build.Inventory.Pending.Count>0 || (totals!=null && totals.unclear))totals=null;
        for(int i=0;i<names.Length;i++){
            int need=next.values[i];
            if(need==0)continue;
            int? bonus=FlatBonus(worn,current,i);
            int? available=totals==null?null:totals.values[i]-bonus;
            if(available<0)available=null;
            if(!available.HasValue){
                status="Eligibility unknown";
                if(old==null || old.unclear || old.values[i]<need ||
                    bonus!=0)block=true;
            }else if(available.Value<need){
                block=true;
                status=labels[i]+" "+available.Value+" after removal";
                break;
            }
        }
        if(next.unclear)status="Eligibility unknown";
        return next.Summary+"  ·  "+status;
    }

    // Confirm all four current totals for one comparison, never persist them.
    public static void Confirm(Build build){
        using(var f=new Form{Text="FrostLens  /  "+build.Name,ClientSize=new Size(420,256),TopMost=true,
            StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            f.Controls.Add(new Label{Text="Enter your current totals with the old item equipped. These apply only to the next Shift or Shift + Alt comparison. Flat bonuses on the old item will be subtracted.",Bounds=new Rectangle(16,12,388,58)});
            var fields=new TextBox[names.Length];
            for(int i=0;i<names.Length;i++){
                int y=74+31*i;
                f.Controls.Add(new Label{Text=names[i],Bounds=new Rectangle(16,y+3,140,23)});
                fields[i]=new TextBox{AccessibleName=names[i],Bounds=new Rectangle(170,y,100,24),MaxLength=10};
                f.Controls.Add(fields[i]);
            }
            var apply=new Button{Text="Confirm totals",Bounds=new Rectangle(155,210,124,30)};
            var cancel=new Button{Text="Cancel",Bounds=new Rectangle(288,210,116,30),DialogResult=DialogResult.Cancel};
            f.Controls.Add(apply);f.Controls.Add(cancel);f.AcceptButton=apply;f.CancelButton=cancel;
            apply.Click+=(s,e)=>{
                var totals=Parse(names.Select((n,i)=>n+" "+fields[i].Text));
                if(totals.unclear){
                    MessageBox.Show(f,"Enter a level from 1 to 100 and positive whole numbers for all three attributes.","FrostLens");
                    return;
                }
                build.ConfirmedStats=totals;
                f.DialogResult=DialogResult.OK;
            };
            f.ShowDialog();
        }
    }
}
