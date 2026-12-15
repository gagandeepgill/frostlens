using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Always on: one short text line per I, Alt or Shift press, read or not, in
// %LOCALAPPDATA%\FrostLens\log\presses.log, so a miss reports itself. Lines are
// queued and written by a background task (the SavedReads.Save pattern): the key
// path never waits for disk and a locked or missing folder never breaks a read.
// At 1 MB the file becomes presses.1.log (replacing the old one) and a new one
// starts, so the log never passes 2 MB. Fixed words, slot names, counts and
// times only: no item names, roll numbers or window titles. Format and cost in
// docs/testing/2026-12-15-press-log.md.
sealed class PressLog {
    public const long Roll=1<<20;
    public const string Name="presses.log",Old="presses.1.log";
    public static readonly string DefaultRoot=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrostLens","log");
    readonly string root;
    readonly object gate=new object();
    Task last=Task.FromResult(0);
    public PressLog(string root){this.root=root;}
    public string Root {get{return root;}}
    public string File {get{return Path.Combine(root,Name);}}

    // Never throws and never waits for disk.
    public void Write(DateTime at,string text){
        string line;
        try{line=Format(at,text);}catch(Exception){return;}
        lock(gate){
            last=last.ContinueWith(t=>{try{Append(line);}catch(Exception){}},TaskScheduler.Default);
        }
    }
    // For checks and exit: wait until every queued line is written.
    public void Flush(){Flush(Timeout.Infinite);}
    public bool Flush(int ms){Task t;lock(gate)t=last;try{return t.Wait(ms);}catch(Exception){return false;}}

    internal static string Format(DateTime at,string text){
        return at.ToString("yyyy-MM-dd HH:mm:ss.fff")+" "+Regex.Replace((text??"").Trim(),@"[\r\n\t]+"," ");
    }
    internal void Append(string line){
        Directory.CreateDirectory(root);
        string path=File;
        var info=new FileInfo(path);
        if(info.Exists && info.Length>=Roll){
            string old=Path.Combine(root,Old);
            if(System.IO.File.Exists(old))System.IO.File.Delete(old);
            System.IO.File.Move(path,old);
        }
        System.IO.File.AppendAllText(path,line+"\r\n",new UTF8Encoding(false));
    }

    // Shared wording, so the log and the --check-hover trace read alike.
    internal static string Key(Hold h){
        return h==Hold.Inventory?"I":h==Hold.Detail?"Shift+Alt":h==Hold.Shift?"Shift":h==Hold.Alt?"Alt":h==Hold.Blocked?"Blocked":"None";
    }
    internal static int DelayMs(Hold h){
        return h==Hold.Inventory?200:h==Hold.Alt?125:h==Hold.Detail?165:h==Hold.Shift?110:0;
    }
}
