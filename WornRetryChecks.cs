using System;
using System.Drawing;
using System.Linq;

static class WornRetryChecks {
    // On failure, show what Windows OCR read so a runner-only difference
    // can be diagnosed from the log alone.
    static void Explain(Bitmap screen,Model model,Build build,Item initial,Item full){
        Console.WriteLine("  first read: "+initial.State);
        foreach(var s in initial.Stats)Console.WriteLine("    ["+s.Text+"] "+s.Detail+" "+s.Box);
        var gaps=initial.Stats.Where(s=>s.Detail=="value unclear").ToArray();
        Console.WriteLine("  check image hash "+Hash(screen));
        for(int k=0;k<3;k++){
            Reader.TestReset();
            using(var again=screen.Clone(new Rectangle(Point.Empty,screen.Size),System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                Console.WriteLine("  fresh OCR "+k+": "+string.Join(" | ",Reader.Advanced(again,gaps).Result.Skip(3).Select(f=>f.Text)));
        }
        using(var roi=screen.Clone(new Rectangle(Point.Empty,screen.Size),System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
            Console.WriteLine("  advanced OCR:");
            foreach(var f in Reader.Advanced(roi,gaps).Result)Console.WriteLine("    ["+f.Text+"] "+f.Box);
        }
        var next=full==initial?null:full;
        Console.WriteLine("  retry "+(next==null?"rejected":"accepted: "+next.State));
        if(next!=null)foreach(var s in next.Stats)Console.WriteLine("    ["+s.Text+"] "+s.Detail);
    }
    static Bitmap First;
    static string Hash(Bitmap b){
        using(var ms=new System.IO.MemoryStream()){
            b.Save(ms,System.Drawing.Imaging.ImageFormat.Bmp);
            using(var sha=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(ms.ToArray())).Substring(0,12);
        }
    }
    // TEMPORARY diagnosis: what this OCR engine reads at nearby sizes.
    static void Sweep(string[] rows,Item initial,bool belt){
        var gaps=initial.Stats.Where(s=>s.Detail=="value unclear").ToArray();
        for(int k=0;k<3;k++)
        using(var again=new Bitmap(692,390))
        using(var font=new Font("Georgia",belt?21:22,GraphicsUnit.Pixel))
        using(var blue=new SolidBrush(Color.FromArgb(152,152,255)))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            using(var g=Graphics.FromImage(again)){
                g.Clear(Color.Black);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for(int j=0;j<rows.Length;j++)g.DrawString(rows[j],font,j<2?Brushes.Gold:blue,346,65+j*44,fmt);
            }
            Console.WriteLine("  re-render "+k+" hash "+Hash(again)+" font "+font.Name+" "+font.Size+" "+font.Unit);
            if(k==0 && First!=null){
                int n=0,maxd=0;var box=Rectangle.Empty;
                for(int y=0;y<again.Height;y++)for(int x=0;x<again.Width;x++){
                    var a=First.GetPixel(x,y);var c=again.GetPixel(x,y);
                    int d=Math.Max(Math.Abs(a.R-c.R),Math.Max(Math.Abs(a.G-c.G),Math.Abs(a.B-c.B)));
                    if(d==0)continue;n++;maxd=Math.Max(maxd,d);
                    var r=new Rectangle(x,y,1,1);box=box.IsEmpty?r:Rectangle.Union(box,r);
                }
                Console.WriteLine("  first render differs in "+n+" pixels, max "+maxd+", within "+box);
                for(int j=0;j<5;j++){int m=0;for(int y=65+j*44-15;y<65+j*44+15;y++)for(int x=0;x<again.Width;x++)if(First.GetPixel(x,y)!=again.GetPixel(x,y))m++;Console.WriteLine("    row "+j+": "+m);}
            }
        }
        foreach(string face in new[]{"Georgia","Palatino Linotype","Times New Roman"})
        foreach(int size in new[]{19,20,21,22,23,24})
        using(var screen=new Bitmap(692,390))
        using(var font=new Font(face,size,GraphicsUnit.Pixel))
        using(var blue=new SolidBrush(Color.FromArgb(152,152,255)))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            using(var g=Graphics.FromImage(screen)){
                g.Clear(Color.Black);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for(int j=0;j<rows.Length;j++)g.DrawString(rows[j],font,j<2?Brushes.Gold:blue,346,65+j*44,fmt);
            }
            if(face=="Georgia" && size==21)Console.WriteLine("  sweep image hash "+Hash(screen));
            var read=Reader.Advanced(screen,gaps).Result;
            Console.WriteLine("  sweep "+face+" "+size+": "+string.Join(" | ",read.Skip(3).Select(f=>f.Text)));
        }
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
            using(var font=new Font("Georgia",belt?21:22,GraphicsUnit.Pixel))
            using(var blue=new SolidBrush(Color.FromArgb(152,152,255)))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                var fragments=new Fragment[rows.Length];
                using(var g=Graphics.FromImage(screen)){
                    g.Clear(Color.Black);
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    for(int j=0;j<rows.Length;j++){
                        int y=65+j*44;
                        string text=rows[j];
                        g.DrawString(text,font,j<2?Brushes.Gold:blue,346,y,fmt);
                        if(j==4 || belt && j==3)text=text.Substring(text.IndexOf(' ')+1);
                        fragments[j]=new Fragment{Text=text,Box=new Rectangle(90,y-10,belt?290:435,20)};
                    }
                }
                var initial=model.Read(fragments,build);
                string before=Hash(screen);
                if(belt)First=(Bitmap)screen.Clone();
                var full=Lens.WornRead(screen,new Rectangle(Point.Empty,screen.Size),model,build,initial).Result;
                var saved=Reference.Read(full,true);
                bool ok=initial.State=="Check reading" && saved!=null && !saved.Ambiguous &&
                    (belt?saved.Get("Life")=="90" && saved.Get("Fire resist")=="31%":saved.Get("Attack crit increase")=="10%");
                if(!ok)Console.WriteLine("  image hash before WornRead "+before+", after "+Hash(screen));
                if(!ok){Explain(screen,model,build,initial,full);Sweep(rows,initial,belt);}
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
        expect(Lens.RequirementsAgree(unknown,level,level) && !Lens.RequirementsAgree(unknown,otherLevel,level) &&
            !Lens.RequirementsAgree(level,otherLevel,otherLevel) && !Lens.RequirementsAgree(level,null,level),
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
        expect(Lens.CompleteRetry(belt,better),"belt retry restores both a flat amount and resistance percentage");
        var gloves=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","increased Critical Hit Chance for Attacks"});
        var full=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","10(10-14)% increased Critical Hit Chance for Attacks"});
        expect(Lens.CompleteRetry(gloves,full),"gloves retry restores attack crit without changing armour or life");
        var critical=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","to Critical Hit Chance"});
        var criticalFull=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","+2(1-4)% to Critical Hit Chance"});
        expect(Lens.CompleteRetry(critical,criticalFull),"flat added crit chance needs its percent sign");
        var critLost=read(new[]{"Frost Grip","Bound Cuffs","Armour: 89","+95 to maximum Life","+2 to Critical Hit Chance"});
        expect(!Lens.CompleteRetry(critical,critLost),"reject a missing percent on added crit chance");
        Func<string,string,string,Item> body=(defence,requires,roll)=>model.Read(new[]{
            "Storm Guard","Gladiator Armour",defence,requires,"+32 to Armour",roll+"to Lightning Resistance"},build);
        var first=body("Armour: 363","Requires: Level 58","");
        var complete=body("Armour: 363","Requires: Level 58","+10(6-10)% ");
        expect(Lens.CompleteRetry(first,complete),"advanced percentage with a verified range restores the missing prefix");
        expect(!Lens.CompleteRetry(first,body("Armour: 368","Requires: Level 58","+10(6-10)% ")),"retry cannot change the armour total");
        expect(!Lens.CompleteRetry(first,body("Armour: 363","Requires: Level 55","+10(6-10)% ")),"retry cannot change the level");
        expect(!Lens.CompleteRetry(first,body("Armour: 363","Requires: Level 58","+18(6-10)% ")),"an out-of-range resistance cannot repair an unclear row");
        expect(!Lens.CompleteRetry(first,body("Armour: 363","Requires: Level 58","+10 ")),"resistance needs a percent sign");
        expect(!Lens.CompleteRetry(first,body("Armour: 363","Requires: Level 58","While moving +10% ")),"do not infer unconditional resistance from a conditional line");
        complete.ExactBase=false;
        expect(!Lens.CompleteRetry(first,complete),"retry needs the same exact base");
        complete.ExactBase=true;
        first.Stats.Last().Box=new Rectangle(240,347,252,21);
        complete.Stats.Last().Box=new Rectangle(131,348,361,21);
        expect(Lens.CompleteRetry(first,complete),"recovered value may extend the same line");
        complete.Stats.Last().Box=new Rectangle(131,376,361,21);
        expect(!Lens.CompleteRetry(first,complete),"a similar row below cannot replace missing digits");
    }
}
