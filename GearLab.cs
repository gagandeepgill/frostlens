using System;
using System.Diagnostics;
using System.Security.Cryptography;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

static class PobSwap {
    public const string Release="ExileLens-26968f47dadf71fa1e5055be8459dc069c9a4d22";
    static string[] Evidence(Item item){
        return new[]{item.Name,item.Base}.Concat(item.Stats.Select(s=>s.Text)).ToArray();
    }
    public static string Request(string path,Item worn,Item candidate){
        using(var memory=new MemoryStream()){
            var rows=new[]{Evidence(worn),Evidence(candidate)};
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
