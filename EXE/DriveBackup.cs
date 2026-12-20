using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;

namespace Mbc {
    // File-level snapshots include all user areas; no boot sectors or raw disk access.
    static class DriveBackup {
        const string Index="MBCFILE.MF";
        const string Magic="MBCFILE/1";
        static string Hash(byte[] bytes) {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        }
        static string Key(int user,string name) { return "U"+user.ToString("00")+"/"+name; }
        static void Add(ZipArchive zip,string key,byte[] data) {
            var entry=zip.CreateEntry(key,CompressionLevel.Optimal);
            using(var stream=entry.Open()) stream.Write(data,0,data.Length);
        }
        public static void Save(MbcClient board,Stream output,Action<string> notify) {
            var lines=new List<string>{Magic};
            int drive=board.Drive;
            long remaining=CpmName.Limit;
            using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)) {
                for(int u=0;u<16;u++) {
                    board.Cancel.ThrowIfCancellationRequested();
                    board.Select(drive,u);
                    foreach(var entry in board.List()) {
                        var key=Key(u,entry.Name); notify(key);
                        if(entry.Unsupported) throw new BoardError(8);
                        if(entry.Size>remaining || lines.Count>8192) throw new BoardError(5);
                        remaining-=entry.Size;
                        var buffer=new MemoryStream();
                        board.Download(entry,buffer);
                        byte[] bytes=buffer.ToArray();
                        Add(zip,key,bytes);
                        board.Sent++;
                        lines.Add(Hash(bytes)+" "+key);
                    }
                }
                Add(zip,Index,Encoding.ASCII.GetBytes(String.Join("\n",lines)));
            }
        }
        static byte[] Read(ZipArchiveEntry entry,long max) {
            if(entry==null||entry.Length>max) throw new InvalidDataException();
            byte[] data=new byte[(int)entry.Length];
            using(var stream=entry.Open()) {
                for(int n=0;n<data.Length;) {
                    int r=stream.Read(data,n,data.Length-n);
                    if(r==0) throw new InvalidDataException();
                    n+=r;
                }
                if(stream.ReadByte()!=-1) throw new InvalidDataException();
            }
            return data;
        }
        // Validate every member before starting writes. Never extract paths to Windows.
        public static Dictionary<int,Dictionary<string,byte[]>> Load(Stream input) {
            var result=new Dictionary<int,Dictionary<string,byte[]>>();
            using(var zip=new ZipArchive(input,ZipArchiveMode.Read,true)) {
                if(zip.Entries.Count>8193) throw new InvalidDataException();
                string[] lines=Encoding.ASCII.GetString(Read(zip.GetEntry(Index),1048576)).Split('\n');
                if(lines.Length!=zip.Entries.Count||lines[0]!=Magic) throw new InvalidDataException();
                long remaining=CpmName.Limit;
                foreach(string line in lines.Skip(1)) {
                    if(line.Length<70 || line[64]!=' ') throw new InvalidDataException();
                    string key=line.Substring(65), name=key.Substring(4);
                    int user;
                    if(!int.TryParse(key.Substring(1,2),out user)||user<0||user>15||key!=Key(user,name)||CpmName.Map(name)!=name)
                        throw new InvalidDataException();
                    var bytes=Read(zip.GetEntry(key),remaining);
                    if(bytes.Length%128!=0||Hash(bytes)!=line.Substring(0,64)) throw new InvalidDataException();
                    remaining-=bytes.Length;
                    if(!result.ContainsKey(user)) result.Add(user,new Dictionary<string,byte[]>());
                    if(result[user].ContainsKey(name)) throw new InvalidDataException();
                    result[user].Add(name,bytes);
                }
            }
            return result;
        }
        public static int Restore(MbcClient board,Stream input,Action<string> notify) {
            var groups=Load(input);
            int drive=board.Drive,added=0,matched=0;
            // Conflicts fail before writing anything. Matching files can be skipped on resume.
            var pending=new List<Tuple<int,string,byte[]>>();
            long needed=0;
            foreach(var group in groups) {
                board.Select(drive,group.Key);
                var existing=board.List().ToDictionary(x=>x.Name);
                foreach(var f in group.Value) {
                    notify(Key(group.Key,f.Key));
                    BoardEntry found;
                    if(existing.TryGetValue(f.Key,out found)) {
                        if(found.Size==f.Value.Length) {
                            using(var copy=new MemoryStream()) {
                                board.Download(found,copy);
                                if(copy.ToArray().SequenceEqual(f.Value)) {matched++; continue;}
                            }
                        }
                        throw new BoardError(3);
                    }
                    needed+=(f.Value.Length+board.Cluster-1)/board.Cluster*board.Cluster;
                    pending.Add(Tuple.Create(group.Key,f.Key,f.Value));
                }
            }
            if(needed>board.Free) throw new BoardError(5);
            board.Skipped+=matched;
            foreach(var item in pending) {
                board.Cancel.ThrowIfCancellationRequested();
                if(board.User!=item.Item1) board.Select(drive,item.Item1);
                notify(Key(item.Item1,item.Item2));
                board.Upload(item.Item2,item.Item3,false);
                added++;
            }
            return added;
        }
    }
}
