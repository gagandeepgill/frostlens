using System;
using System.Diagnostics;
using System.Drawing;
using System.Security.Cryptography;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

static class PobSwap {
    public const string Release="ExileLens-26968f47dadf71fa1e5055be8459dc069c9a4d22";
    // Work solely on the captured card. Reject clipped rows, missing text
    // between rows (including quality), and non-rare title colours.
    public static bool Covered(Bitmap frame,Rectangle crop,Fragment[] rows){
        if(!new Rectangle(Point.Empty,frame.Size).Contains(crop) || crop.Top==0 ||
            crop.Bottom==frame.Height || rows.Length<10)return false;
        int previous=0;
        foreach(var row in rows){
            Rectangle box=row.Box;
            if(box.Height<6 || box.Width<12 || box.Left<2 || box.Right>=crop.Width-2 ||
                box.Top<=previous || box.Bottom>=crop.Height-2)return false;
            int ink=0,rare=0;
            for(int y=box.Top;y<box.Bottom;y+=2)
                for(int x=box.Left;x<box.Right;x+=2){
                    var c=frame.GetPixel(crop.Left+x,crop.Top+y);
                    if(Math.Max(c.R,Math.Max(c.G,c.B))>=140)ink++;
                    if(c.R>165 && c.G>155 && c.B+35<c.G && Math.Abs(c.R-c.G)<45)rare++;
                }
            if(ink<6 || (row==rows[0] && rare*2<=ink))return false;
            previous=box.Bottom;
        }
        var title=rows[0].Box;
        int first=title.Top,last=rows.Last().Box.Bottom;
        int margin=crop.Width/10;
        for(int y=first;y<Math.Min(crop.Height,last+title.Height*2);y++){
            if(rows.Any(r=>y>=r.Box.Top-2 && y<=r.Box.Bottom+1))continue;
            int bright=0;
            bool rule=true;
            for(int x=margin;x<crop.Width-margin;x+=2){
                var c=frame.GetPixel(crop.Left+x,crop.Top+y);
                if(Math.Max(c.R,Math.Max(c.G,c.B))>=140)bright++;
                if(c.R<140 || c.R<c.G+15 || c.G<c.B+15)rule=false;
            }
            // A continuous brass separator spans the card. Text has spaces.
            if(bright>=4 && !rule)return false;
        }
        return true;
    }
    static string[] Evidence(Item item){
        return new[]{item.Name,item.Base}.Concat(item.Stats.Select(s=>s.Text)).ToArray();
    }
    public static string Request(string path,Item worn,Item candidate){
        using(var memory=new MemoryStream()){
            var rows=new[]{Evidence(worn),Evidence(candidate)};
            if(candidate.VerifiedRingLevel!=null)
                rows=new[]{rows[0],rows[1],new[]{"ring-v1",candidate.VerifiedRingLevel}};
            new DataContractJsonSerializer(typeof(string[][])).WriteObject(memory,rows);
            return path+Environment.NewLine+Encoding.UTF8.GetString(memory.ToArray());
        }
    }
    public static string Fingerprint(string path){
        using(var stream=File.OpenRead(path))
        using(var hash=SHA256.Create()){
            if(stream.Length>16777216)throw new InvalidDataException();
            return Convert.ToBase64String(hash.ComputeHash(stream));
        }
    }
    public static string Run(string input,CancellationToken cancel){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        var start=new ProcessStartInfo("python.exe","-I -B pob_swap.py"){
            WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        using(var worker=new Process{StartInfo=start}){
            string answer=null;
            worker.OutputDataReceived+=(s,e)=>{
                if(e.Data!=null && e.Data.StartsWith("FROST_RESULT ",StringComparison.Ordinal))
                    answer=e.Data.Substring(13);
            };
            cancel.ThrowIfCancellationRequested();
            worker.Start();
            try{
                worker.BeginOutputReadLine();
                worker.BeginErrorReadLine();
                using(var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
                    limit.CancelAfter(60000);
                    using(limit.Token.Register(()=>{
                        try{if(!worker.HasExited)worker.Kill();}
                        catch(InvalidOperationException){}
                        catch(System.ComponentModel.Win32Exception){}
                    })){
                        var data=Encoding.UTF8.GetBytes(input);
                        using(var pipe=worker.StandardInput.BaseStream)pipe.Write(data,0,data.Length);
                        worker.WaitForExit();
                        cancel.ThrowIfCancellationRequested();
                        if(limit.IsCancellationRequested)return "PoB timed out. Try a smaller build.";
                    }
                }
                if(worker.ExitCode!=0 || string.IsNullOrEmpty(answer))return "PoB failed. Check Python and run bash setup-pob.sh.";
                using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(answer)))
                    return (string)new DataContractJsonSerializer(typeof(string)).ReadObject(stream);
            }finally{
                if(!worker.HasExited)worker.Kill();
            }
        }
    }
}
