using System;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

// Manually checked asks in Conquerors of Wraeclast, Dec 14 2026. Never treat these as sales.
static class Market {
    public const string Greatbows="https://pathofexile2.com/trade/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACl1QW2rDMBC8y3yLoNhJ6-oCPUQJYRNtikCWVGuVB0Z3L66bYne_dhnmtSOykJQMMyImcTHAgK7kPJ08oyrIIzEM3gcmOcUb1A8jw3yMT4yChcLFeeFhBpyFAd-Td2cnm4lw3Da6afX25bWFwpV84cmzdwGmVejpDtNWBevy5GxhLuQzV_UrNpTAs1Dbdfud3jd6txBaMWUoXA_1sMg0Zz0u7sV6JuHPODxWT7gxpRg2U-VaqwJ_FZd6DrIU-Zd2ZZhsyn8Vmzf9LNnpOs03Jq-2hXoBAAA";
    public const string ArrowBows="https://pathofexile2.com/trade/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACl2P3arCMBCE32Wug6SN9UheRUSiWWUhTWKT-kPJu0vsOVjPXu0y7HwzE1I2eUzQE0LMHDw0zM2wM0dHKOKtJ-jdhPyMVFVvIXBml2mYBbbQoEd0fOK8qg-HppWtks3mR0HgZtxIldCzh1YCvXlAqyJgOVWOhT4bl6iIX7Nh9DQbqe22W8uulWuUfdkvwHOgw-JerCeT6RKG51evO5kY_OoY7iilCNB15NiTz0uTf5G-gNHG9OnRyL8mm67UeQHtdwx5TQEAAA";
    public static readonly DateTime Checked=new DateTime(2026,12,14,13,25,0,DateTimeKind.Local);
    static string Key(string s){return Regex.Replace(s.ToLowerInvariant(),"[^a-z0-9]","");}
    static double Rate(Item item){
        var rates=item.Properties.Where(s=>s.StartsWith("Attacks Per Second",StringComparison.OrdinalIgnoreCase)).ToArray();
        if(rates.Length!=1)return 0;
        var speed=Regex.Match(rates[0],@"^Attacks Per Second\s*:?\s*(\d[.,]\d{1,2})$",RegexOptions.IgnoreCase);
        double aps;
        return speed.Success && double.TryParse(speed.Groups[1].Value.Replace(',','.'),NumberStyles.Number,CultureInfo.InvariantCulture,out aps) &&
            aps>=.5 && aps<=5?aps:0;
    }
    static double Dps(Item item,string kind,int limit){
        var rows=item.Properties.Where(s=>s.StartsWith(kind,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(rows.Length!=1)return 0;
        string raw=rows[0].Substring(kind.Length).TrimStart(' ',':');
        var ranges=raw.Split(',');
        if(ranges.Length>limit)return 0;
        double amount=0;
        foreach(var part in ranges){
            var m=Regex.Match(part.Trim(),@"^([0-9]{1,4})\s*[-–]\s*([0-9]{1,4})$");
            if(!m.Success)return 0;
            int a=int.Parse(m.Groups[1].Value),b=int.Parse(m.Groups[2].Value);
            if(a<=0 || b<a)return 0;
            amount+=(a+b)/2.0;
        }
        return amount*Rate(item);
    }
    public static double PhysicalDps(Item item){return Dps(item,"Physical Damage",1);}
    public static double ElementalDps(Item item){return Dps(item,"Elemental Damage",3);}
    public const string Range="12–15";
    public static readonly string DateLabel=Checked.ToString("MMM d",CultureInfo.InvariantCulture);
    public static string Estimate(Item item,DateTime now){
        bool current;
        return Estimate(item,now,out current);
    }
    public static string Estimate(Item item,DateTime now,out bool current){
        current=false;
        if(item.Slot!="bows"||Key(item.Base)!="greatbow")return "";
        var mods=item.Stats.Select(s=>Key(s.Text)).ToArray();
        var dps=PhysicalDps(item);
        if(dps<310||dps>365||!mods.Contains("3tolevelofallprojectileskills")||
            !mods.Any(x=>x.StartsWith("bow")&&x.EndsWith("fireanadditionalarrow"))||
            !mods.Contains("50reducedprojectilerange")||!mods.Contains("20tomaximumquality"))return "";
        string label=dps.ToString("0",CultureInfo.InvariantCulture)+" pDPS";
        if(now<Checked.Date||now>Checked.AddHours(24))return label+"   ·   Recheck Greatbow asks in tray";
        current=true;
        return label+"   ·   "+AskingPrice;
    }
    public static string AskingPrice {
        get{return "Est. "+Range+" div   ·   "+DateLabel;}
    }
}
