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
    public static double PhysicalDps(Item item){
        var physical=item.Properties.Where(s=>s.StartsWith("Physical Damage",StringComparison.OrdinalIgnoreCase)).ToArray();
        var rates=item.Properties.Where(s=>s.StartsWith("Attacks Per Second",StringComparison.OrdinalIgnoreCase)).ToArray();
        if(physical.Length!=1 || rates.Length!=1)return 0;
        var m=Regex.Match(physical[0],@"^Physical Damage\s*:?\s*(\d{1,4})\s*[-–]\s*(\d{1,4})$",RegexOptions.IgnoreCase);
        var speed=Regex.Match(rates[0],@"^Attacks Per Second\s*:?\s*(\d[.,]\d{1,2})$",RegexOptions.IgnoreCase);
        double a,b,aps;
        if(!m.Success || !speed.Success || !double.TryParse(m.Groups[1].Value,out a) ||
            !double.TryParse(m.Groups[2].Value,out b) ||
            !double.TryParse(speed.Groups[1].Value.Replace(',','.'),NumberStyles.Number,CultureInfo.InvariantCulture,out aps) ||
            a<=0 || b<a || aps<.5 || aps>5)return 0;
        return (a+b)*aps/2;
    }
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
