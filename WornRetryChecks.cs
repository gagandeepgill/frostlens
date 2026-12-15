using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

static class WornRetryChecks {
    // On failure, show what Windows OCR read, so a difference on another
    // machine can be diagnosed from the log alone.
    static void Explain(Bitmap screen,Item initial,Item full){
        Console.WriteLine("  first read: "+initial.State);
        foreach(var s in initial.Stats)Console.WriteLine("    ["+s.Text+"] "+s.Detail);
        var gaps=initial.Stats.Where(s=>s.Detail=="value unclear").ToArray();
        using(var roi=screen.Clone(new Rectangle(Point.Empty,screen.Size),System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            foreach(var f in Reader.Advanced(roi,gaps).Result)Console.WriteLine("  advanced OCR: ["+f.Text+"]");
        Console.WriteLine("  retry "+(full==initial?"rejected":"accepted: "+full.State));
    }
    static void NumberColumns(Model model,Build build,Action<bool,string> expect){
        const string label="TO FIRE RESISTANCE";
        expect(Reader.RangePrefix("+31(30-35) "+label,label)=="+31(30-35)" &&
            Reader.RangePrefix("10(10-14)",label)=="10(10-14)","same-line and detached range tokens");
        foreach(var bad in new[]{"+31(32-35)","+31(20-30)","+31(35-30)","(30-35)","31%","31(30-35) TO COLD RESISTANCE"})
            expect(Reader.RangePrefix(bad,label)==null,"reject unsupported prefix "+bad);
        // Exercise Windows OCR with a missing leading value on the first
        // read. The two text widths exercise single and split columns.
        foreach(bool belt in new[]{true,false}){
            var rows=belt?new[]{"IRON KNOT","DOUBLE BELT","+24 TO STRENGTH","+90(85-94) TO MAXIMUM LIFE","+31(30-35)% TO FIRE RESISTANCE"}:
                new[]{"FROST GRIP","BOUND CUFFS","ARMOUR: 89","+95 TO MAXIMUM LIFE","10(10-14)% INCREASED CRITICAL HIT CHANCE FOR ATTACKS"};
            using(var screen=new Bitmap(692,390))
            using(var family=new FontFamily("Georgia"))
            using(var blue=new SolidBrush(Color.FromArgb(152,152,255)))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                var fragments=new Fragment[rows.Length];
                using(var g=Graphics.FromImage(screen)){
                    g.Clear(Color.Black);
                    // Fill glyph outlines rather than DrawString. A DrawString
                    // card's pixels can depend on earlier drawing in the process:
                    // on the GitHub runner the first draw differed from identical
                    // later draws in 67 pixels, and OCR read MXXIMUM from it.
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    for(int j=0;j<rows.Length;j++){
                        int y=65+j*44;
                        string text=rows[j];
                        using(var path=new GraphicsPath()){
                            path.AddString(text,family,(int)FontStyle.Regular,belt?21:22,new PointF(346,y),fmt);
                            g.FillPath(j<2?Brushes.Gold:blue,path);
                        }
                        if(j==4 || belt && j==3)text=text.Substring(text.IndexOf(' ')+1);
                        fragments[j]=new Fragment{Text=text,Box=new Rectangle(90,y-10,belt?290:435,20)};
                    }
                }
                var initial=model.Read(fragments,build);
                var full=WornReader.WornRead(screen,new Rectangle(Point.Empty,screen.Size),model,build,initial).Result;
                var saved=Reference.Read(full,true);
                bool ok=initial.State=="Check reading" && saved!=null && !saved.Ambiguous &&
                    (belt?saved.Get("Life")=="90" && saved.Get("Fire resist")=="31%":saved.Get("Attack crit increase")=="10%");
                if(!ok)Explain(screen,initial,full);
                expect(ok,"advanced ranged percent recovery for "+(belt?"belt":"gloves"));
            }
        }
    }
    public static void Run(Model model,Action<bool,string> expect){
        var build=Build.Defaults()[0];
        Func<string,string,string,Item> boots=(name,speed,life)=>model.Read(new[]{name,"Bound Boots",
            speed+"% increased Movement Speed",life,"+30% to Fire Resistance"},build);
        var unknown=Requirements.Parse(new[]{"unclear"});
        var level=Requirements.Parse(new[]{"Level 36"});
        var otherLevel=Requirements.Parse(new[]{"Level 35"});
        expect(WornReader.RequirementsAgree(unknown,level,level) && !WornReader.RequirementsAgree(unknown,otherLevel,level) &&
            !WornReader.RequirementsAgree(level,otherLevel,otherLevel) && !WornReader.RequirementsAgree(level,null,level),
            "a newly read level must agree with the saved requirement when the first is unclear");
        var knownBoots=boots("Stone Sole","30","+70 to maximum Life");
        var prior=Reference.ReadWorn(knownBoots);
        expect(prior.MissingFrom(boots("Stone Sole","30","")) && prior.RecoveredBy(knownBoots),
            "retry a missing line only on an otherwise matching item");
        expect(!prior.MissingFrom(boots("Cold Sole","30","")) && !prior.MissingFrom(boots("Stone Sole","20","")) &&
            !prior.RecoveredBy(boots("Stone Sole","30","+71 to maximum Life")) &&
            !prior.RecoveredBy(boots("Stone Sole","30","")),"never reuse remembered rolls on changed equipment");
        NumberColumns(model,build,expect);
        Func<string[],Item> read=rows=>model.Read(rows,build);
        var belt=read(new[]{"Iron Knot","Double Belt","+24 to Strength","to maximum Life","to Fire Resistance"});
        var better=read(new[]{"Iron Knot","Double Belt","+24 to Strength","+90(85-94) to maximum Life","+31(30-35)% to Fire Resistance"});
        expect(WornReader.CompleteRetry(belt,better),"belt retry restores both a flat amount and resistance percentage");
        var gloves=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","increased Critical Hit Chance for Attacks"});
        var full=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","10(10-14)% increased Critical Hit Chance for Attacks"});
        expect(WornReader.CompleteRetry(gloves,full),"gloves retry restores attack crit without changing armour or life");
        var critical=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","to Critical Hit Chance"});
        var criticalFull=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","+2(1-4)% to Critical Hit Chance"});
        expect(WornReader.CompleteRetry(critical,criticalFull),"flat added crit chance needs its percent sign");
        var critLost=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","+2 to Critical Hit Chance"});
        expect(!WornReader.CompleteRetry(critical,critLost),"reject a missing percent on added crit chance");
        Func<string,string,string,Item> body=(defence,requires,roll)=>model.Read(new[]{
            "Storm Guard","Gladiator Armour",defence,requires,"+32 to Armour",roll+"to Lightning Resistance"},build);
        var first=body("Armour: 363","Requires: Level 58","");
        var complete=body("Armour: 363","Requires: Level 58","+10(6-10)% ");
        expect(WornReader.CompleteRetry(first,complete),"advanced percentage with a verified range restores the missing prefix");
        expect(!WornReader.CompleteRetry(first,body("Armour: 368","Requires: Level 58","+10(6-10)% ")),"retry cannot change the armour total");
        expect(!WornReader.CompleteRetry(first,body("Armour: 363","Requires: Level 55","+10(6-10)% ")),"retry cannot change the level");
        expect(!WornReader.CompleteRetry(first,body("Armour: 363","Requires: Level 58","+18(6-10)% ")),"an out-of-range resistance cannot repair an unclear row");
        expect(!WornReader.CompleteRetry(first,body("Armour: 363","Requires: Level 58","+10 ")),"resistance needs a percent sign");
        expect(!WornReader.CompleteRetry(first,body("Armour: 363","Requires: Level 58","While moving +10% ")),"do not infer unconditional resistance from a conditional line");
        complete.ExactBase=false;
        expect(!WornReader.CompleteRetry(first,complete),"retry needs the same exact base");
        complete.ExactBase=true;
        first.Stats.Last().Box=new Rectangle(240,347,252,21);
        complete.Stats.Last().Box=new Rectangle(131,348,361,21);
        expect(WornReader.CompleteRetry(first,complete),"recovered value may extend the same line");
        complete.Stats.Last().Box=new Rectangle(131,376,361,21);
        expect(!WornReader.CompleteRetry(first,complete),"a similar row below cannot replace missing digits");
    }
}
