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
    // expected is the row count the card grammar accounted for. With 1 to 6
    // modifiers a dropped row is caught here and by the PoB round trip.
    public static bool Covered(Bitmap frame,Rectangle crop,Fragment[] rows,int expected){
        if(frame==null || !new Rectangle(Point.Empty,frame.Size).Contains(crop) || crop.Top==0 ||
            crop.Bottom==frame.Height || rows.Length<4 || rows.Length!=expected)return false;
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
        var head=new[]{item.Name,item.Base};
        // Saved worn armour carries its quality. A card-v1 proof carries it in the proof instead;
        // a card-plain item sends both, so a saved copy still matches (the worker checks they agree).
        if(item.Quality!=null && (item.CardProof==null || item.CardProof[0]=="card-plain") && item.Slot!="bows")
            head=head.Concat(new[]{"Quality: +"+item.Quality+"%"}).ToArray();
        var rolls=item.Stats.Select(s=>s.Text);
        // A card proof carries quality and the printed properties itself.
        if(item.Base=="Greatbow" && item.CardProof==null){
            if(item.GreatbowQuality==null || !item.ExactBase)return head;
            var evidence=item.Properties.Where(p=>p.StartsWith("Physical Damage",StringComparison.OrdinalIgnoreCase) ||
                p.StartsWith("Attacks per Second",StringComparison.OrdinalIgnoreCase));
            head=head.Concat(new[]{"Quality: "+item.GreatbowQuality}).Concat(evidence).ToArray();
        }
        if(item.Slot=="bows")
            rolls=rolls.Where(s=>!System.Text.RegularExpressions.Regex.IsMatch(s,@"^Bow: Item Level [0-9]+$"));
        return head.Concat(rolls).ToArray();
    }
    // plain: a plain Shift pair. The third row always says so ("card-plain" with
    // its proof, or "card-plain-none"), so the worker names why the character
    // could not judge instead of the Shift + Alt line. The fourth row is the
    // worn card's own proof: when the worn item isn't in the save (a gear
    // change since), PoB wears the item from this card instead.
    public static string Request(string path,Item worn,Item candidate,bool plain=false){
        using(var memory=new MemoryStream()){
            var rows=new[]{Evidence(worn),Evidence(candidate)};
            if(plain)
                rows=new[]{rows[0],rows[1],PlainProof(candidate),PlainProof(worn)};
            else if(candidate.CardProof!=null)
                rows=new[]{rows[0],rows[1],candidate.CardProof};
            else if(candidate.CardRefusal!=null)
                rows=new[]{rows[0],rows[1],new[]{"card-none",candidate.CardRefusal}};
            new DataContractJsonSerializer(typeof(string[][])).WriteObject(memory,rows);
            return path+Environment.NewLine+Encoding.UTF8.GetString(memory.ToArray());
        }
    }
    static string[] PlainProof(Item item){
        return item.CardProof!=null && item.CardProof[0]=="card-plain"?item.CardProof:
            new[]{"card-plain-none",item.CardRefusal ?? "unsupported item"};
    }
    public static string Fingerprint(string path){
        using(var stream=File.OpenRead(path))
        using(var hash=SHA256.Create()){
            if(stream.Length>16777216)throw new InvalidDataException();
            return Convert.ToBase64String(hash.ComputeHash(stream));
        }
    }
    public static string Run(string input,CancellationToken cancel){
        string path=input.Split('\n')[0].TrimEnd('\r');
        using(var session=new PobSession(path,Fingerprint(path)))return session.Run(input,cancel);
    }
}

// One linked revision, one engine, one request in flight. A canceled waiter
// cannot stop another request. Only an active exchange owns the worker.
sealed class PobSession : IDisposable {
    public readonly string Path,Revision;
    readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
    readonly CancellationTokenSource closed=new CancellationTokenSource();
    Process worker;
    // ExileLens writes a temporary XML during loading. Keep it separate so
    // canceling a load cannot leave that snapshot in the shared temp folder.
    string scratch;
#if TEST
    public string TestScratch {get{return scratch;}}
#endif
    internal const string Changed="PoB build changed · Relink XML";
    const string Missing="PoB unavailable · Local engine missing";
    public PobSession(string path,string revision){Path=path;Revision=revision;}

    static void Stop(Process p){
        try{if(p!=null && !p.HasExited)p.Kill();}
        catch(InvalidOperationException){}
        catch(System.ComponentModel.Win32Exception){}
    }
    void Retire(){
        if(worker==null)return;
        Stop(worker);
        try{
            if(worker.WaitForExit(1000))CleanScratch();
        }finally{worker.Dispose();worker=null;}
    }
    void CleanScratch(){
        string dir=scratch;
        scratch=null;
        if(dir==null)return;
        try{
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
            foreach(string file in Directory.GetFiles(dir,"exilelens-build-*.xml"))File.Delete(file);
            Directory.Delete(dir,false);
        }catch(IOException){}
        catch(UnauthorizedAccessException){}
    }
    public void Dispose(){
        closed.Cancel();
        TryRetire();
    }
    void TryRetire(){
        if(gate.Wait(0)){
            try{Retire();}finally{gate.Release();}
        }
    }
    Process Start(){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        if(!Directory.Exists(System.IO.Path.Combine(root,PobSwap.Release,"src")) ||
           !Directory.Exists(System.IO.Path.Combine(root,"PathOfBuilding-PoE2-0.26.0")) ||
           !File.Exists(System.IO.Path.Combine(root,"pob_swap.py")) ||
           !File.Exists(System.IO.Path.Combine(root,"pob_range.lua")))return null;
        var start=new ProcessStartInfo("python.exe","-I -B -u pob_swap.py --session"){
            WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8
        };
        scratch=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"FrostLens-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        start.EnvironmentVariables["TMPDIR"]=scratch;
        start.EnvironmentVariables["TEMP"]=scratch;
        start.EnvironmentVariables["TMP"]=scratch;
        var p=new Process{StartInfo=start};
        try{
            p.Start();
            p.BeginErrorReadLine();
            return p;
        }catch{Stop(p);p.Dispose();CleanScratch();throw;}
    }
    public string Warm(){return Exchange(Path,CancellationToken.None);}
    public string Run(string input,CancellationToken cancel){
        if(!input.StartsWith(Path+Environment.NewLine,StringComparison.Ordinal))return Changed;
        return Exchange(input,cancel);
    }
    string Exchange(string input,CancellationToken cancel){
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel,closed.Token)){
            limit.CancelAfter(60000);
            gate.Wait(limit.Token);
            try{
                limit.Token.ThrowIfCancellationRequested();
                if(PobSwap.Fingerprint(Path)!=Revision){Retire();return Changed;}
                if(worker!=null && worker.HasExited)Retire();
                if(worker==null)worker=Start();
                var current=worker;
                if(current==null)return Missing;
                string nonce=Guid.NewGuid().ToString("N");
                string prefix="FROST_REPLY "+nonce+" ";
                string reply=null;
                using(limit.Token.Register(()=>Stop(current))){
                    var bytes=Encoding.ASCII.GetBytes(nonce+" "+Revision+" "+
                        Convert.ToBase64String(Encoding.UTF8.GetBytes(input))+"\n");
                    var pipe=current.StandardInput.BaseStream;
                    pipe.Write(bytes,0,bytes.Length);
                    pipe.Flush();
                    string line;
                    while((line=current.StandardOutput.ReadLine())!=null){
                        if(!line.StartsWith(prefix,StringComparison.Ordinal))continue;
                        using(var memory=new MemoryStream(Encoding.UTF8.GetBytes(line.Substring(prefix.Length))))
                            reply=(string)new DataContractJsonSerializer(typeof(string)).ReadObject(memory);
                        break;
                    }
                }
                limit.Token.ThrowIfCancellationRequested();
                if(reply==null)throw new IOException("PoB closed without a result.");
                if(reply==Changed || PobSwap.Fingerprint(Path)!=Revision){Retire();return Changed;}
                return reply;
            }catch{
                Retire();
                limit.Token.ThrowIfCancellationRequested();
                throw;
            }finally{
                gate.Release();
                if(closed.IsCancellationRequested)TryRetire();
            }
        }
    }
}
