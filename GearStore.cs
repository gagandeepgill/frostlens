using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// Only accepted comparison values cross the restart boundary. No Item,
// OCR rows, XML paths, screen pixels or executable object graphs.
sealed partial class Reference {
    public static void WriteSaved(BinaryWriter writer,Reference value,bool v2){
        writer.Write(value!=null);
        if(value==null)return;
        if(v2)writer.Write(value.Partial);
        // A null name must not throw on every later save: the read-back
        // check in SaveGear refuses the empty name instead.
        writer.Write(value.Name??"");
        writer.Write(value.baseName??"");
        writer.Write(value.Needs==null?"":value.Needs.Summary);
        writer.Write(value.accuracyPart);
        writer.Write(value.numbers.Count);
        foreach(var pair in value.numbers.OrderBy(p=>p.Key,StringComparer.Ordinal)){
            writer.Write(pair.Key);
            writer.Write(pair.Value);
        }
        writer.Write(value.ambiguous.Count);
        foreach(var key in value.ambiguous.OrderBy(k=>k,StringComparer.Ordinal))writer.Write(key);
    }
    public static Reference ReadSaved(BinaryReader reader,string position,bool v2){
        if(!reader.ReadBoolean())return null;
        bool partial=v2 && reader.ReadBoolean();
        var item=new Item{Name=reader.ReadString(),Base=reader.ReadString(),Slot=position=="rings2"?"rings":position};
        var needs=reader.ReadString();
        if(needs!="")item.Needs=Requirements.Parse(new[]{needs});
        var value=new Reference(item){Partial=partial,accuracyPart=reader.ReadInt32()};
        int count=reader.ReadInt32();
        if(count<1 || count>64 || item.Name=="" || item.Base=="")throw new InvalidDataException();
        for(int i=0;i<count;i++)value.numbers.Add(reader.ReadString(),reader.ReadString());
        count=reader.ReadInt32();
        if(count<0 || count>64)throw new InvalidDataException();
        for(int i=0;i<count;i++)value.ambiguous.Add(reader.ReadString());
        return value;
    }
}

sealed partial class Inventory {
    public static IEnumerable<string> Positions {get{return slots.Keys.OrderBy(k=>k,StringComparer.Ordinal);}}
    public void WriteSlot(BinaryWriter writer,string key){
        writer.Write(Pending.Contains(key));
        writer.Write(Inspected.Contains(key));
        Icon icon;
        bool found=icons.TryGetValue(key,out icon);
        writer.Write(found);
        if(found){writer.Write(icon.Shape);writer.Write(icon.Dim);}
    }
    public void ReadSlot(BinaryReader reader,string key){
        if(reader.ReadBoolean())Pending.Add(key);
        AwaitingIcon.Add(key);
        if(reader.ReadBoolean())Inspected.Add(key);
        if(reader.ReadBoolean())icons.Add(key,new Icon{Shape=reader.ReadUInt64(),Dim=reader.ReadUInt64()});
    }
}

partial class Build {
    public bool HasPartial {get{return tracked.Values.Any(v=>v.Partial);}}
    public void WriteGear(BinaryWriter writer,bool v2){
        writer.Write(Name);
        writer.Write(Ring);
        writer.Write(sourceKey??"");
        writer.Write(LastImportKey??"");
        foreach(string key in Inventory.Positions){
            if(Stored(key)==null)continue;
            writer.Write(key);
            Reference value;
            references.TryGetValue(key,out value);
            Reference.WriteSaved(writer,value,v2);
            tracked.TryGetValue(key,out value);
            Reference.WriteSaved(writer,value,v2);
            writer.Write(stale.Contains(key));
            Inventory.WriteSlot(writer,key);
        }
        writer.Write("");
    }
    public void ReadGear(BinaryReader reader,bool v2=false){
        if(reader.ReadString()!=Name)throw new InvalidDataException();
        Ring=reader.ReadInt32();
        if(Ring!=1 && Ring!=2)throw new InvalidDataException();
        sourceKey=reader.ReadString();
        if(sourceKey=="")sourceKey=null;
        LastImportKey=reader.ReadString();
        if(LastImportKey=="")LastImportKey=null;
        for(string key=reader.ReadString();key!="";key=reader.ReadString()){
            if(!Inventory.Positions.Contains(key) || Stored(key)!=null)throw new InvalidDataException();
            var manual=Reference.ReadSaved(reader,key,v2);
            var automatic=Reference.ReadSaved(reader,key,v2);
            if(manual==null && automatic==null || manual!=null && manual.Partial || automatic!=null && automatic.Ambiguous && !automatic.Partial)throw new InvalidDataException();
            if(manual!=null)references.Add(key,manual);
            if(automatic!=null)tracked.Add(key,automatic);
            if(reader.ReadBoolean())stale.Add(key);
            Inventory.ReadSlot(reader,key);
            if(Inventory.Inspected.Contains(key) && (automatic==null || automatic.Partial))throw new InvalidDataException();
        }
    }
    public void ClearGear(){
        ReplaceGear(new Reference[0],null,null);
        LastImportKey=null;
        Ring=1;
        PobPath=PobRevision=null;
    }
}

// The UI thread commits only after validating the hold. Avoid re-encrypting
// unchanged gear, and never replace a damaged or externally changed file.
partial class Profiles {
    static readonly byte[] purpose=Encoding.UTF8.GetBytes("FrostLens.Equipment");
    const int limit=512*1024;
    string GearPath {get{return Path.ChangeExtension(path,"gear");}}
    byte[] previous,protectedFile;
    bool blocked;
    public bool GearError {get;private set;}
    byte[] Encode(){
        using(var data=new MemoryStream())
        using(var writer=new BinaryWriter(data)){
            bool v2=All.Any(b=>!b.Custom && b.HasPartial);
            writer.Write(v2?"FrostLens gear 2":"FrostLens gear 1");
            foreach(var b in All.Where(b=>!b.Custom))b.WriteGear(writer,v2);
            return data.ToArray();
        }
    }
    byte[] ReadFile(){
        using(var file=File.OpenRead(GearPath)){
            if(file.Length<=0 || file.Length>limit)throw new InvalidDataException();
            using(var reader=new BinaryReader(file))return reader.ReadBytes((int)file.Length);
        }
    }
    // The one reader for saved gear: load and the pre-write check share it.
    static List<Build> Decode(byte[] bytes){
        var restored=Build.Defaults();
        using(var data=new MemoryStream(bytes))
        using(var reader=new BinaryReader(data)){
            string header=reader.ReadString();
            if(header!="FrostLens gear 1" && header!="FrostLens gear 2")throw new InvalidDataException();
            foreach(var build in restored)build.ReadGear(reader,header=="FrostLens gear 2");
            if(data.Position!=data.Length)throw new InvalidDataException();
        }
        return restored;
    }
    void LoadGear(){
        if(path==null)return;
        previous=Encode();
        if(!File.Exists(GearPath))return;
        try{
            protectedFile=ReadFile();
            var bytes=ProtectedData.Unprotect(protectedFile,purpose,DataProtectionScope.CurrentUser);
            All=Decode(bytes);
            previous=bytes;
        }catch(Exception){blocked=GearError=true;}
    }
    public void SaveGear(){
        if(path==null || blocked)return;
        try{
            var bytes=Encode();
            if(bytes.SequenceEqual(previous)){GearError=false;return;}
            // Never write a file the reader would reject: that would block
            // every preset's gear after the next start. Keep the old file.
            Decode(bytes);
            var encrypted=ProtectedData.Protect(bytes,purpose,DataProtectionScope.CurrentUser);
            if(encrypted.Length>limit)throw new InvalidDataException();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(File.Open(GearPath+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
                if(protectedFile!=null && !ReadFile().SequenceEqual(protectedFile))throw new IOException();
                string tmp=GearPath+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    using(var file=File.Open(tmp,FileMode.CreateNew,FileAccess.Write)){
                        file.Write(encrypted,0,encrypted.Length);
                        file.Flush(true);
                    }
                    if(protectedFile==null)File.Move(tmp,GearPath);
                    else File.Replace(tmp,GearPath,null);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
            protectedFile=encrypted;
            previous=bytes;
            GearError=false;
        }catch(Exception){GearError=true;}
    }
}
