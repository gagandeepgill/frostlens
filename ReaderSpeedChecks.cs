using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;

static class ReaderSpeedChecks {
    static Bitmap Card(int value,int x=48,int width=600,int height=80){
        var b=new Bitmap(width,height);
        using(var g=Graphics.FromImage(b))
        using(var font=new Font("Georgia",26,GraphicsUnit.Pixel)){
            g.Clear(Color.Black);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString("+"+value+" TO MAXIMUM LIFE",font,Brushes.White,x,20);
        }
        return b;
    }
    public static void Run(Model model,Bitmap pair,Action<bool,string> expect){
        Reader.TestReset();
        try{
            using(var first=Card(105))
            using(var next=Card(106))
            using(var moved=Card(105,91)){
                var rows=Reader.Scan(first).Result;
                expect(rows.Length>0 && rows[0].Text.Contains("105"),"read the original life roll");
                var original=rows[0].Box;
                rows[0].Text="stale";
                rows[0].Box=Rectangle.Empty;
                var again=Reader.Scan(first).Result;
                expect(Reader.TestHits==1 && again[0].Text.Contains("105") && again[0].Box==original,
                    "the first caller cannot mutate cached OCR rows");
                again[0]=null;
                expect(Reader.Scan(first).Result[0]!=null && Reader.TestHits==2,"hits return independent arrays");
                first.SetPixel(0,0,Color.FromArgb(1,1,1));
                Reader.Scan(first).Wait();
                expect(Reader.TestHits==2,"a single pre-threshold pixel invalidates a prior read");
                var digit=Reader.Scan(next).Result;
                var shifted=Reader.Scan(moved).Result;
                expect(Reader.TestHits==2 && digit[0].Text.Contains("106") && shifted[0].Box.Left>original.Left+25,
                    "a changed digit and shifted labels must both be read again");
                Reader.Heading(next).Wait();
                expect(Reader.TestHits==2 && Reader.TestCount==4,"heading options are separate and retention is bounded");
                using(var initial=Card(105)){
                    Reader.Scan(initial).Wait();
                    expect(Reader.TestHits==2,"the fifth distinct result evicts the oldest entry");
                }
            }
            Reader.TestReset();
            using(var blank=new Bitmap(400,80)){
                Reader.Scan(blank).Wait();
                Reader.Scan(blank).Wait();
                expect(Reader.TestCount==0 && Reader.TestHits==0,"empty reads never suppress a retry");
            }
            var pointer=new Point(1550,636);
            var initialBuild=Build.Defaults()[0];
            var a=Comparison.Read(pair,pointer,model,initialBuild).Result;
            expect(a!=null && a.Delta("Life")=="+42" && Reader.TestRight==1,"independent Shift readers preserve left and right");
            var detail=Comparison.Read(pair,pointer,model,initialBuild,true,true).Result;
            expect(Reader.TestHits==2 && detail.Delta("Life")=="+42" && detail.Checklist.Reasons.Count>0 &&
                a.Checklist.Reasons.Count==0,"reuse exact rows while rebuilding the detailed comparison");
            Reader.TestReset();
            Reader.TestFailure=true;
            var retry=Comparison.Read(pair,pointer,model,initialBuild).Result;
            expect(Reader.TestRight==1 && retry!=null && retry.Delta("Life")=="+42",
                "secondary failure retries on the primary engine from the same crop");
            Reader.TestReset();
            using(var first=Card(105))
            using(var next=Card(106)){
                var both=Task.WhenAll(Reader.Scan(first),Reader.Scan(next)).Result;
                expect(both[0][0].Text.Contains("105") && both[1][0].Text.Contains("106"),
                    "concurrent requests never overlap on the same engine");
            }
        }finally{pair.Dispose();Reader.TestReset();}
    }
}
