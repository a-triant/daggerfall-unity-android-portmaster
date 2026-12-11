#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    // Opaque, existing validated Array envelopes. FAR geometry/color formats and
    // checkpoints are deliberately not involved in this store.
    public static class PortableRuntimeV2ArrayPackStore
    {
        public const string PackName="array-pack-0000.pak", IndexName="array-index-00.idx";
        public const int MaximumRecords=16384, MaximumEnvelopeBytes=4*1024*1024+1024;
        const int HeaderBytes=56, IndexBytes=256;
        const long MaximumPackBytes=256L*1024*1024;
        static readonly byte[] PackMagic=Encoding.ASCII.GetBytes("PRV2APAK"),IndexMagic=Encoding.ASCII.GetBytes("PRV2AIDX");
        static readonly object Gate=new object();
        static string cachedRoot;
        sealed class SelectorSnapshot { public long Length,Ticks;public string Id; }
        static readonly Dictionary<string,SelectorSnapshot> selectors=new Dictionary<string,SelectorSnapshot>(StringComparer.Ordinal);
        static readonly Dictionary<string,Generation> cached=new Dictionary<string,Generation>(StringComparer.Ordinal);
#if UNITY_EDITOR
        public static Action<string> TestBoundary;
        public static long IndexLoads;
#endif
        public static void InvalidateReadCache(){lock(Gate){cached.Clear();selectors.Clear();cachedRoot=null;}}
        public delegate bool EnvelopeValidator(string job,string key,ulong input,byte[] envelope,out string error);
        public sealed class Statistics { public int LogicalRecords,CanonicalDataFiles; public long Bytes; public string Generation,Error; }
        sealed class Entry { public string Job,Key;public ulong Input;public long Offset;public int Length;public byte[] Sha;public string Id=>Identity(Job,Key,Input); }
        sealed class Generation { public string Directory,Stamp;public Dictionary<string,Entry> Entries; }
        static string Base(string root)=>Path.Combine(Path.GetFullPath(root),"array-v2");
        public static bool IsArray(string job)=>job=="array"||job=="rdbarray"||job=="actionarray";
        static byte Kind(string job)=>job=="array"?(byte)1:job=="rdbarray"?(byte)2:job=="actionarray"?(byte)3:throw new InvalidDataException("Unknown Array category");
        static string Job(byte kind)=>kind==1?"array":kind==2?"rdbarray":kind==3?"actionarray":throw new InvalidDataException("Unknown Array category");
        static string Identity(string job,string key,ulong input)
        {
            Kind(job);if(string.IsNullOrEmpty(key)||key.Length>96)throw new InvalidDataException("Invalid Array key length");
            foreach(char c in key)if(!(c>='A'&&c<='Z'||c>='a'&&c<='z'||c>='0'&&c<='9'||c=='_'))throw new InvalidDataException("Unsafe Array key");
            return ((int)Kind(job)).ToString(CultureInfo.InvariantCulture)+"/"+key+"/"+input.ToString("X16",CultureInfo.InvariantCulture);
        }
        static byte[] Sha(byte[] bytes){using(var h=SHA256.Create())return h.ComputeHash(bytes);}
        static string Hex(byte[] bytes)=>BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
        static bool Equal(byte[] a,byte[] b){if(a==null||b==null||a.Length!=b.Length)return false;int n=0;for(int i=0;i<a.Length;i++)n|=a[i]^b[i];return n==0;}
        static uint Crc(byte[] data,int length){uint crc=0xffffffff;for(int i=0;i<length;i++){crc^=data[i];for(int b=0;b<8;b++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0u);}return ~crc;}
        static byte[] ReadExact(BinaryReader r,int count){byte[] b=r.ReadBytes(count);if(b.Length!=count)throw new EndOfStreamException("Truncated Array data");return b;}
        static void Boundary(string name)
        {
#if UNITY_EDITOR
            TestBoundary?.Invoke(name);
#endif
        }
        static void Header(BinaryWriter w,byte[] magic,byte[] generation,int count,long bytes){w.Write(magic);w.Write(2);w.Write(generation);w.Write(count);w.Write(bytes);}
        static void CheckHeader(BinaryReader r,byte[] magic,byte[] generation,int count,long bytes)
        {if(!Equal(ReadExact(r,8),magic)||r.ReadInt32()!=2||!Equal(ReadExact(r,32),generation)||r.ReadInt32()!=count||r.ReadInt64()!=bytes)throw new InvalidDataException("Array generation/header mismatch");}
        static byte[] Encode(Entry e)
        {
            var b=new byte[IndexBytes];using(var m=new MemoryStream(b,true))using(var w=new BinaryWriter(m)){
                w.Write(Kind(e.Job));w.Write((byte)e.Key.Length);w.Write(Encoding.ASCII.GetBytes(e.Key));m.Position=98;w.Write(e.Input);w.Write(e.Offset);w.Write(e.Length);w.Write(e.Sha);m.Position=252;w.Write(Crc(b,252));}return b;
        }
        static Entry Decode(byte[] b)
        {
            using(var m=new MemoryStream(b,false))using(var r=new BinaryReader(m)){
                if(b.Length!=IndexBytes||Crc(b,252)!=BitConverter.ToUInt32(b,252))throw new InvalidDataException("Array index CRC mismatch");
                var e=new Entry{Job=Job(r.ReadByte())};int n=r.ReadByte();if(n<1||n>96)throw new InvalidDataException("Array key length");e.Key=Encoding.ASCII.GetString(ReadExact(r,n));
                for(int i=2+n;i<98;i++)if(b[i]!=0)throw new InvalidDataException("Array index padding");m.Position=98;e.Input=r.ReadUInt64();e.Offset=r.ReadInt64();e.Length=r.ReadInt32();e.Sha=ReadExact(r,32);
                for(int i=150;i<252;i++)if(b[i]!=0)throw new InvalidDataException("Array index padding");
                Identity(e.Job,e.Key,e.Input);if(e.Offset<HeaderBytes||e.Length<1||e.Length>MaximumEnvelopeBytes||e.Offset>MaximumPackBytes-e.Length)throw new InvalidDataException("Array payload bounds");return e;}
        }
        static string ReadSmall(string path,int maximum)
        {var f=new FileInfo(path);if(!f.Exists)return null;if(f.Length<1||f.Length>maximum)throw new InvalidDataException("Array state length");string text=File.ReadAllText(path,Encoding.UTF8);int last=text.LastIndexOf("sha=");if(last<0||text.Substring(last+4).Trim()!=Hex(Sha(Encoding.UTF8.GetBytes(text.Substring(0,last)))))throw new InvalidDataException("Array state checksum");return text.Substring(0,last);}
        static void AtomicText(string path,string body)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));byte[] bytes=Encoding.UTF8.GetBytes(body+"sha="+Hex(Sha(Encoding.UTF8.GetBytes(body)))+"\n");string temporary=path+".tmp",backup=path+".bak";
            using(var f=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}Boundary("state-temp-durable");
            if(!File.Exists(path)){File.Move(temporary,path);return;}
            try{File.Replace(temporary,path,backup);}catch(PlatformNotSupportedException){if(File.Exists(backup))File.Delete(backup);File.Move(path,backup);Boundary("state-backup");File.Move(temporary,path);}
        }
        static string Pointer(string path)
        {
            var info=new FileInfo(path);if(!info.Exists)return null;
            SelectorSnapshot hit;if(selectors.TryGetValue(path,out hit)&&hit.Length==info.Length&&hit.Ticks==info.LastWriteTimeUtc.Ticks)return hit.Id;
            string s=ReadSmall(path,256);if(s==null)return null;string[] lines=s.Split('\n');if(lines.Length!=3||lines[0]!="array-v2"||lines[1].Length!=64)throw new InvalidDataException("Array generation pointer");foreach(char c in lines[1])if(!(c>='0'&&c<='9'||c>='a'&&c<='f'))throw new InvalidDataException("Array generation path");
            if(selectors.Count>=2)selectors.Clear();selectors[path]=new SelectorSnapshot{Length=info.Length,Ticks=info.LastWriteTimeUtc.Ticks,Id=lines[1]};return lines[1];
        }
        static Generation LoadGeneration(string basePath,string id)
        {
            string dir=Path.Combine(basePath,"g_"+id),ip=Path.Combine(dir,IndexName),pp=Path.Combine(dir,PackName);var index=new FileInfo(ip);var pack=new FileInfo(pp);
            if(!index.Exists||!pack.Exists||index.Length<HeaderBytes||index.Length>HeaderBytes+(long)MaximumRecords*IndexBytes||pack.Length<HeaderBytes||pack.Length>MaximumPackBytes)throw new InvalidDataException("Missing or oversized Array pair");
            string stamp=index.Length+"/"+index.LastWriteTimeUtc.Ticks+"/"+pack.Length+"/"+pack.LastWriteTimeUtc.Ticks;
            Generation hit;if(cached.TryGetValue(id,out hit)&&hit.Stamp==stamp)return hit;
#if UNITY_EDITOR
            IndexLoads++;
#endif
            byte[] bytes=File.ReadAllBytes(ip);int count=(bytes.Length-HeaderBytes)/IndexBytes;if(count<1||bytes.Length!=HeaderBytes+count*IndexBytes)throw new InvalidDataException("Truncated Array index");
            byte[] body=new byte[bytes.Length-HeaderBytes];Buffer.BlockCopy(bytes,HeaderBytes,body,0,body.Length);byte[] digest=Sha(body);if(Hex(digest)!=id)throw new InvalidDataException("Array index generation digest");
            using(var m=new MemoryStream(bytes,false))using(var r=new BinaryReader(m))CheckHeader(r,IndexMagic,digest,count,body.Length);
            using(var f=File.OpenRead(pp))using(var r=new BinaryReader(f))CheckHeader(r,PackMagic,digest,count,pack.Length-HeaderBytes);
            var entries=new Dictionary<string,Entry>(count,StringComparer.Ordinal);long end=HeaderBytes;string previous=null;
            for(int i=0;i<count;i++){var row=new byte[IndexBytes];Buffer.BlockCopy(body,i*IndexBytes,row,0,IndexBytes);Entry e=Decode(row);if(e.Offset!=end||e.Offset+e.Length>pack.Length||previous!=null&&string.CompareOrdinal(previous,e.Id)>=0)throw new InvalidDataException("Array index overlap/order/duplicate");entries.Add(e.Id,e);previous=e.Id;end+=e.Length;}
            if(end!=pack.Length)throw new InvalidDataException("Unindexed Array tail");var generation=new Generation{Directory=dir,Stamp=stamp,Entries=entries};if(cached.Count>=2)cached.Clear();cached[id]=generation;return generation;
        }
        static byte[] ReadEntry(string packPath,Entry e)
        {
            using(var f=new FileStream(packPath,FileMode.Open,FileAccess.Read,FileShare.Read))using(var r=new BinaryReader(f)){
                if(e.Offset>f.Length-e.Length)throw new InvalidDataException("Truncated Array payload");f.Position=e.Offset;byte[] bytes=ReadExact(r,e.Length);if(!Equal(Sha(bytes),e.Sha))throw new InvalidDataException("Array payload SHA mismatch");return bytes;}
        }
        public static bool TryRead(string root,string job,string key,ulong input,out byte[] envelope,out string error)
        {
            envelope=null;error=null;
            lock(Gate){try{string basis=Base(root);if(cachedRoot!=basis){cached.Clear();selectors.Clear();cachedRoot=basis;}string identity=Identity(job,key,input);
                foreach(string suffix in new[]{"",".bak"})try{string id=Pointer(Path.Combine(basis,"current.txt")+suffix);if(id==null)continue;var g=LoadGeneration(basis,id);Entry e;if(!g.Entries.TryGetValue(identity,out e))continue;envelope=ReadEntry(Path.Combine(g.Directory,PackName),e);return true;}catch(Exception ex){error=ex.Message;}
            }catch(Exception ex){error=ex.Message;}return false;}
        }
        public static Statistics GetStatistics(string root)
        {
            lock(Gate){var result=new Statistics();try{string basis=Base(root);if(cachedRoot!=basis){cached.Clear();selectors.Clear();cachedRoot=basis;}foreach(string suffix in new[]{"",".bak"})try{string id=Pointer(Path.Combine(basis,"current.txt")+suffix);if(id==null)continue;var g=LoadGeneration(basis,id);result.Generation=id;result.LogicalRecords=g.Entries.Count;result.CanonicalDataFiles=2;result.Bytes=new FileInfo(Path.Combine(g.Directory,PackName)).Length+new FileInfo(Path.Combine(g.Directory,IndexName)).Length;return result;}catch(Exception ex){result.Error=ex.Message;}}catch(Exception ex){result.Error=ex.Message;}return result;}
        }
        public sealed class Builder:IDisposable
        {
            readonly string basis,statePath,stage;readonly bool fresh;readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>(StringComparer.Ordinal);readonly HashSet<string> touched=new HashSet<string>(StringComparer.Ordinal);
            FileStream pack,index;public double PriorActiveSeconds{get;private set;}public int RetainedRecords=>entries.Count;public long StoredBytes=>pack.Length+index.Length;public bool WasTouched(string job,string key,ulong input)=>touched.Contains(Identity(job,key,input));public int CurrentRecords=>touched.Count;
            public Builder(string root,bool fresh,bool resume)
            {
                basis=Base(root);this.fresh=fresh;Directory.CreateDirectory(basis);statePath=Path.Combine(basis,fresh?"fresh-state.txt":"prepare-state.txt");string pending=null;
                if(resume){foreach(string suffix in new[]{"",".bak"})try{string text=ReadSmall(statePath+suffix,2048);if(text==null)continue;var values=new Dictionary<string,string>();foreach(string line in text.Split('\n')){int eq=line.IndexOf('=');if(eq>0)values.Add(line.Substring(0,eq),line.Substring(eq+1));}if(values["schema"]!="2"||values["fresh"]!=(fresh?"1":"0"))throw new InvalidDataException("Array checkpoint mode");if(values["state"]=="complete")break;pending=values["stage"];PriorActiveSeconds=double.Parse(values["activeSeconds"],CultureInfo.InvariantCulture);if(double.IsNaN(PriorActiveSeconds)||double.IsInfinity(PriorActiveSeconds)||PriorActiveSeconds<0)throw new InvalidDataException("Array elapsed time");break;}catch{pending=null;PriorActiveSeconds=0;}}
                if(fresh&&resume&&pending==null)throw new InvalidDataException("No resumable Fresh Array generation");
                if(pending!=null&&(pending.Length!=34||!pending.StartsWith("s_",StringComparison.Ordinal)))throw new InvalidDataException("Unsafe Array staging identity");
                if(pending!=null)foreach(char c in pending.Substring(2))if(!(c>='0'&&c<='9'||c>='a'&&c<='f'))throw new InvalidDataException("Unsafe Array staging identity");
                stage=pending??"s_"+Guid.NewGuid().ToString("N");string dir=Path.Combine(basis,stage);Directory.CreateDirectory(dir);
                pack=new FileStream(Path.Combine(dir,PackName),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read);index=new FileStream(Path.Combine(dir,IndexName),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read);
                try{if(pack.Length==0&&index.Length==0){using(var w=new BinaryWriter(pack,Encoding.UTF8,true))Header(w,PackMagic,new byte[32],0,0);using(var w=new BinaryWriter(index,Encoding.UTF8,true))Header(w,IndexMagic,new byte[32],0,0);pack.Flush(true);index.Flush(true);}Recover();SaveState("running",PriorActiveSeconds);}catch{Dispose();throw;}
            }
            void Recover()
            {
                if(pack.Length<HeaderBytes||index.Length<HeaderBytes||pack.Length>MaximumPackBytes||index.Length>HeaderBytes+(long)MaximumRecords*2*IndexBytes)throw new InvalidDataException("Invalid Array staging lengths");
                pack.Position=index.Position=0;using(var r=new BinaryReader(pack,Encoding.UTF8,true))CheckHeader(r,PackMagic,new byte[32],0,0);using(var r=new BinaryReader(index,Encoding.UTF8,true))CheckHeader(r,IndexMagic,new byte[32],0,0);
                long valid=HeaderBytes,end=HeaderBytes;
                using(var r=new BinaryReader(index,Encoding.UTF8,true))while(index.Length-index.Position>=IndexBytes){Entry e;try{e=Decode(ReadExact(r,IndexBytes));if(e.Offset!=end||e.Offset+e.Length>pack.Length)break;ReadStagedEntry(e);}catch{break;}entries[e.Id]=e;end=e.Offset+e.Length;valid=index.Position;if(entries.Count>MaximumRecords)throw new InvalidDataException("Array staging count bound");}
                // Only this uncommitted staging prefix is repaired. Canonical
                // generations, legacy files and FAR data are never truncated.
                index.SetLength(valid);pack.SetLength(end);index.Position=valid;pack.Position=end;
            }
            byte[] ReadStagedEntry(Entry e)
            {
                if(e.Offset>pack.Length-e.Length)throw new InvalidDataException("Truncated staged Array payload");
                long previous=pack.Position;try{pack.Position=e.Offset;using(var r=new BinaryReader(pack,Encoding.UTF8,true)){byte[] bytes=ReadExact(r,e.Length);if(!Equal(Sha(bytes),e.Sha))throw new InvalidDataException("Staged Array payload SHA mismatch");return bytes;}}finally{pack.Position=previous;}
            }
            public bool TryRead(string job,string key,ulong input,out byte[] envelope)
            {envelope=null;Entry e;if(!entries.TryGetValue(Identity(job,key,input),out e))return false;try{envelope=ReadStagedEntry(e);return true;}catch{return false;}}
            public void Append(string job,string key,ulong input,byte[] envelope)
            {
                string identity=Identity(job,key,input);if(envelope==null||envelope.Length<1||envelope.Length>MaximumEnvelopeBytes)throw new InvalidDataException("Array envelope bounds");byte[] sha=Sha(envelope);Entry old;
                if(entries.TryGetValue(identity,out old)&&Equal(old.Sha,sha)){ReadStagedEntry(old);touched.Add(identity);return;}
                if(entries.Count>=MaximumRecords&&!entries.ContainsKey(identity)||pack.Length>MaximumPackBytes-envelope.Length||index.Length>HeaderBytes+(long)MaximumRecords*2*IndexBytes-IndexBytes)throw new InvalidDataException("Array staging bound exceeded");
                var e=new Entry{Job=job,Key=key,Input=input,Offset=pack.Length,Length=envelope.Length,Sha=sha};pack.Position=e.Offset;pack.Write(envelope,0,envelope.Length);pack.Flush(true);Boundary("pack-record-durable");byte[] row=Encode(e);index.Position=index.Length;index.Write(row,0,row.Length);index.Flush(true);Boundary("index-record-durable");entries[identity]=e;touched.Add(identity);
            }
            public void SaveState(string state,double activeSeconds)
            {AtomicText(statePath,"schema=2\nstage="+stage+"\nfresh="+(fresh?"1":"0")+"\nstate="+state+"\nactiveSeconds="+activeSeconds.ToString("R",CultureInfo.InvariantCulture)+"\nretained="+entries.Count+"\n");}
                        public Statistics Completion {get;private set;}
            public Statistics Commit(int expectedRecords,EnvelopeValidator validator,double activeSeconds,Func<bool> cancelled=null)
            {using(var steps=Seal(expectedRecords,validator,activeSeconds,cancelled))while(steps.MoveNext()){}return Completion;}
public IEnumerator<int> Seal(int expectedRecords,EnvelopeValidator validator,double activeSeconds,Func<bool> cancelled=null)
            {
                if(expectedRecords<1||expectedRecords>MaximumRecords||touched.Count!=expectedRecords)throw new InvalidDataException("Incomplete Array inventory cannot commit");
                var selected=new List<Entry>();foreach(string key in touched)selected.Add(entries[key]);selected.Sort((a,b)=>string.CompareOrdinal(a.Id,b.Id));
                byte[] body=new byte[selected.Count*IndexBytes];long offset=HeaderBytes;
                for(int i=0;i<selected.Count;i++){Entry a=selected[i];var e=new Entry{Job=a.Job,Key=a.Key,Input=a.Input,Offset=offset,Length=a.Length,Sha=a.Sha};Buffer.BlockCopy(Encode(e),0,body,i*IndexBytes,IndexBytes);offset+=a.Length;}
                byte[] id=Sha(body);string identity=Hex(id),destination=Path.Combine(basis,"g_"+identity),temporary=Path.Combine(basis,"seal_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temporary);
                using(var p=new FileStream(Path.Combine(temporary,PackName),FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var i=new FileStream(Path.Combine(temporary,IndexName),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    using(var w=new BinaryWriter(p,Encoding.UTF8,true))Header(w,PackMagic,id,selected.Count,offset-HeaderBytes);
                    int sealedRecords=0;foreach(var e in selected){if(cancelled!=null&&cancelled())throw new OperationCanceledException("Array promotion cancelled");byte[] bytes=ReadStagedEntry(e);string error;if(validator==null||!validator(e.Job,e.Key,e.Input,bytes,out error))throw new InvalidDataException("Array full validation failed");p.Write(bytes,0,bytes.Length);yield return ++sealedRecords;}p.Flush(true);Boundary("sealed-pack-durable");
                    using(var w=new BinaryWriter(i,Encoding.UTF8,true))Header(w,IndexMagic,id,selected.Count,body.Length);i.Write(body,0,body.Length);i.Flush(true);Boundary("sealed-index-durable");}
                if(cancelled!=null&&cancelled())throw new OperationCanceledException("Array promotion cancelled");
                lock(Gate){if(!Directory.Exists(destination))Directory.Move(temporary,destination);else Directory.Delete(temporary,true);cachedRoot=basis;cached.Clear();var g=LoadGeneration(basis,identity);foreach(var e in g.Entries.Values)ReadEntry(Path.Combine(g.Directory,PackName),e);Boundary("before-promotion");AtomicText(Path.Combine(basis,"current.txt"),"array-v2\n"+identity+"\n");selectors.Clear();}
                Completion=GetStatistics(Path.GetDirectoryName(basis));
                try{Boundary("after-promotion");SaveState("complete",activeSeconds);}catch(Exception ex){Completion.Error="Committed Array pair; metadata update failed: "+ex.Message;}
            }
            public void Dispose(){index?.Dispose();index=null;pack?.Dispose();pack=null;}
        }
    }
}
#endif
