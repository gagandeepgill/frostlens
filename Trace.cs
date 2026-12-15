using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

// The --check-hover trace. It writes its own file, so it works however
// FrostLens was started, and it stays silent unless the switch is given.
// Lines hold fixed words and counts only: no window titles, item names or rolls.
sealed class HoverTrace : IDisposable {
    public static readonly string DefaultPath=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrostLens","check-hover.txt");
    readonly TextWriter writer;
    readonly Stream file;
    readonly Dictionary<string,string> last=new Dictionary<string,string>();
    bool broken;
    public HoverTrace(TextWriter writer,Stream file=null){this.writer=writer;this.file=file;}
    // Replace the file on each start. Others may read it while FrostLens runs.
    public static HoverTrace Open(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var stream=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.ReadWrite|FileShare.Delete);
        return new HoverTrace(new StreamWriter(stream,new UTF8Encoding(false)){AutoFlush=true},stream);
    }
    // A second start leaves the running copy's trace in place and adds one line.
    public static void Append(string path,string line){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var stream=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite|FileShare.Delete))
            using(var w=new StreamWriter(stream,new UTF8Encoding(false)))w.WriteLine(line);
        }catch(IOException){}
        catch(UnauthorizedAccessException){}
    }
    public void Write(long ms,string state){
        if(broken)return;
        // Each line is flushed, so moving to the end keeps a line that a
        // second start appended through its own handle.
        try{if(file!=null)file.Seek(0,SeekOrigin.End);writer.WriteLine(ms+" ms   "+state);}
        catch(IOException){broken=true;}
        catch(ObjectDisposedException){broken=true;}
    }
    // Set what a topic starts as, without writing it.
    public void Seed(string topic,string state){last[topic]=state;}
    // Write only when a topic's state differs from the last one written.
    public void Change(long ms,string topic,string state){
        string before;
        if(last.TryGetValue(topic,out before) && before==state)return;
        last[topic]=state;
        Write(ms,state);
    }
    public void Dispose(){try{writer.Dispose();}catch(IOException){}}

    public static string Key(Hold down){
        switch(down){
            case Hold.None:return "Keys up";
            case Hold.Detail:return "Key Shift + Alt";
            case Hold.Inventory:return "Key I";
            case Hold.Blocked:return "Key blocked (Ctrl, Win, Tab, Esc, Space, Enter, F4, Print Screen, I with a modifier, or a click with Alt)";
            default:return "Key "+down;
        }
    }

    [DllImport("user32.dll")] static extern IntPtr GetProcessWindowStation();
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr obj,int index,StringBuilder info,int length,out int needed);
    static string Name(IntPtr handle){
        if(handle==IntPtr.Zero)return "?";
        var name=new StringBuilder(256);
        int needed;
        return GetUserObjectInformation(handle,2,name,name.Capacity*2,out needed)?name.ToString():"?";
    }
    // Where this process runs. A desktop other than the input desktop reads
    // every key as up, and a different session sees none of the game.
    public static string Context(bool dpi){
        string station="?",desktop="?",input="unreadable";
        try{
            station=Name(GetProcessWindowStation());
            desktop=Name(GetThreadDesktop(GetCurrentThreadId()));
            var active=OpenInputDesktop(0,false,1);
            if(active!=IntPtr.Zero){input=Name(active);CloseDesktop(active);}
        }catch(EntryPointNotFoundException){}
        bool elevated=false;
        try{using(var id=WindowsIdentity.GetCurrent())elevated=new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);}
        catch(Exception){}
        int session=-1;
        try{using(var self=Process.GetCurrentProcess())session=self.SessionId;}catch(Exception){}
        return "Start: session "+session+", desktop "+station+"\\"+desktop+", input desktop "+input+
            ", "+(elevated?"elevated":"not elevated")+", per-monitor DPI "+(dpi?"set":"not set");
    }
}
