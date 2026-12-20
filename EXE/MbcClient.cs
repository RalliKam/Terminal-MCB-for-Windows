using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Mbc {
    sealed class BoardError : IOException {
        public readonly int Code;
        public BoardError(int code):base("MBCFILE "+code) { Code=code; }
    }

    sealed class BoardEntry {
        public string Name { get; set; }
        public long Size { get; set; }
        public bool ReadOnly, SystemFile, Unsupported;
        public int Slots,Blocks;
        public string Flags { get {return Unsupported?"! 8.3":(ReadOnly?"R ":"")+(SystemFile?"SYS":"");} }
        public string DisplaySize { get {return Size.ToString("N0");} }
    }

    static class CpmName {
        public const int Limit=8388608;
        // A common subset safe for CCP, Windows and a flat CP/M directory.
        const string Allowed="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!#$%&'()+-@^_`{}~";
        public static string Map(string value) {
            if(String.IsNullOrEmpty(value) || value.Any(c=>c>127)) return null;
            string name=value.ToUpperInvariant();
            string[] parts=name.Split('.');
            if(parts.Length>2||parts[0].Length<1||parts[0].Length>8||
                (parts.Length==2 && (parts[1].Length<1||parts[1].Length>3))||
                parts.Any(s=>s.Any(c=>Allowed.IndexOf(c)<0))) return null;
            return name;
        }
        public static string Local(string name) {
            if(Map(name)!=name) throw new BoardError(8);
            string stem=name.Split('.')[0];
            if(new[]{"NUL","CON","AUX","PRN"}.Contains(stem)||
                (stem.Length==4 && (stem.StartsWith("COM")||stem.StartsWith("LPT"))&&Char.IsDigit(stem[3])))
                throw new BoardError(8);
            return name;
        }
        public static byte[] Pack(string name) {
            var mapped=Map(name);
            if(mapped==null) throw new BoardError(8);
            string[] parts=mapped.Split('.');
            return Encoding.ASCII.GetBytes(parts[0].PadRight(8)+(parts.Length==1?"":parts[1]).PadRight(3));
        }
        public static string Decode(byte[] row) {
            byte[] raw=row.Skip(1).Take(11).Select(b=>(byte)(b&127)).ToArray();
            string ext=Encoding.ASCII.GetString(raw,8,3).TrimEnd(' ');
            string name=Encoding.ASCII.GetString(raw,0,8).TrimEnd(' ')+(ext==""?"":"."+ext);
            if(Map(name)!=name || !raw.SequenceEqual(Pack(name))) throw new BoardError(8);
            return name;
        }
    }

    // One session worker owns the wire. Sequence numbers make retries idempotent.
    sealed class MbcClient {
        readonly IWire wire;
        readonly int timeout;
        byte seq;
        public bool Connected { get; private set; }
        public int Version { get; private set; }
        public int Drive { get; private set; }
        public int User { get; private set; }
        public long Free { get; private set; }
        public int Cluster { get; private set; }
        public int ExtentBytes { get; private set; }
        bool wideBlocks;
        public int Received,Sent,Deleted,Skipped,Errors;
        public CancellationToken Cancel;
        public Action<long,long> Progress;
        public MbcClient(IWire connection,int baud) {
            wire=connection;
            timeout=4000+4000000/Math.Max(50,baud);
        }
        static readonly byte[] None=new byte[0];
        static readonly char[] Digits="0123456789ABCDEF".ToCharArray();
        internal static byte[] Frame(byte id,byte type,byte[] body) {
            byte[] b=new byte[body.Length+4]; b[0]=id; b[1]=type;
            Buffer.BlockCopy(body,0,b,2,body.Length);
            int crc=XModem.Check(b,0,b.Length-2,true);
            b[b.Length-2]=(byte)(crc>>8); b[b.Length-1]=(byte)crc;
            byte[] frame=new byte[2*b.Length+2]; frame[0]=58; frame[frame.Length-1]=33;
            for(int i=0;i<b.Length;i++) {
                frame[1+2*i]=(byte)Digits[b[i]>>4]; frame[2+2*i]=(byte)Digits[b[i]&15];
            }
            return frame;
        }
        byte[] Answer() {
            var clock=Stopwatch.StartNew();
            byte[] data=new byte[132];
            int pos=-1;
            while(clock.ElapsedMilliseconds<timeout) {
                int b=wire.Read(Math.Max(1,timeout-(int)clock.ElapsedMilliseconds));
                if(b<0) return null;
                if(b=='=') {pos=0;continue;}
                if(pos<0) continue;
                if(b=='!') {
                    if(pos>=8 && pos%2==0 && data[0]==seq && XModem.Check(data,0,pos/2,true)==0)
                        return data.Skip(1).Take(pos/2-3).ToArray();
                    pos=-1;continue;
                }
                int digit=b>='0'&&b<='9'?b-48:b>='A'&&b<='F'?b-55:-1;
                if(digit<0||pos>=264) { pos=-1;continue; }
                if(pos%2==0) data[pos/2]=(byte)(digit<<4);
                else data[pos/2]|=(byte)digit;
                pos++;
            }
            return null;
        }
        byte[] Call(char command,byte[] body=null,int length=0,bool allowEnd=false) {
            if(!Connected && command!='H') throw new BoardError(7);
            seq=unchecked((byte)(seq+1));
            byte[] frame=Frame(seq,(byte)command,body??None);
            for(int i=0;i<(command=='Q'||command=='X'||command=='D'?1:3);i++) {
                byte[] answer;
                try { wire.Send(frame); answer=Answer(); }
                catch { Connected=false;throw; }
                if(answer==null) continue;
                if(answer[0]==1 && allowEnd) return null;
                if(answer[0]!=0) throw new BoardError(answer[0]);
                if(answer.Length!=length+1) throw new BoardError(2);
                return answer.Skip(1).ToArray();
            }
            Connected=false;
            throw new TimeoutException();
        }
        public void Connect() {
            Connected=false;
            byte[] hello=Call('H',null,7);
            if(Encoding.ASCII.GetString(hello,0,4)!="MBC2" || (hello[4]!=0x22 && (hello[4]&240)!=0x30))
                throw new BoardError(2);
            Received=Sent=Deleted=Skipped=Errors=0;
            Version=hello[4]; Connected=true;
        }
        public void Quit() {
            if(Connected) {
                var totals=new[]{Received,Sent,Deleted,Skipped,Errors};
                var fields=String.Concat(totals.Select(n=>n>99999?"+++++":n.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(5)));
                Call('Q',Encoding.ASCII.GetBytes(fields));
            }
            Connected=false;
        }
        public void Select(int drive,int user) {
            if(drive<0||drive>15||user<0||user>15) throw new ArgumentOutOfRangeException();
            byte[] b=Call('S',new[]{(byte)drive,(byte)user},7);
            if(b[3]<3 || b[3]>7 || b[4]>15 || (b[4]&(b[4]+1))!=0) throw new BoardError(2);
            Drive=drive; User=user;
            Free=(b[0]+256L*b[1]+65536L*b[2])*128;
            Cluster=128<<b[3];
            ExtentBytes=16384*(b[4]+1);
            wideBlocks=b[6]!=0;
        }
        public int FreeSlots() {
            var data=Call('G',null,2);
            return data[0]+256*data[1];
        }
        public BoardEntry[] List() {
            var entries=new Dictionary<string,BoardEntry>();
            for(int i=0;i<65536;i++) {
                Cancel.ThrowIfCancellationRequested();
                byte[] row=Call(i==0?'L':'N',null,32,true);
                if(row==null) return entries.Values.OrderBy(e=>e.Name,StringComparer.Ordinal).ToArray();
                if(row[0]!=User || row[15]>128) throw new BoardError(2);
                string name;
                bool unsupported=false;
                try {name=CpmName.Decode(row);}
                catch(BoardError) {
                    // Keep the remaining directory usable without aliasing a nonstandard FCB.
                    unsupported=true;
                    name="["+BitConverter.ToString(row,1,11).Replace("-","")+"]";
                }
                BoardEntry entry;
                if(!entries.TryGetValue(name,out entry)) {
                    entry=new BoardEntry{Name=name,ReadOnly=(row[9]&128)!=0,SystemFile=(row[10]&128)!=0,Unsupported=unsupported};
                    entries.Add(name,entry);
                }
                int extent=(row[12]&31)+32*(row[14]&63);
                entry.ReadOnly|=(row[9]&128)!=0;
                entry.SystemFile|=(row[10]&128)!=0;
                entry.Slots++;
                for(int p=16;p<32;p+=wideBlocks?2:1)
                    if(row[p]!=0 || (wideBlocks&&row[p+1]!=0)) entry.Blocks++;
                entry.Size=Math.Max(entry.Size,16384L*extent+128L*row[15]);
            }
            throw new BoardError(2);
        }
        public void Rename(string oldName,string newName) {
            Call('M',CpmName.Pack(oldName).Concat(CpmName.Pack(newName)).ToArray());
        }
        public void Delete(string name) { Cancel.ThrowIfCancellationRequested();Call('D',CpmName.Pack(name));Deleted++; }
        public void DeleteSelection(BoardEntry[] selected,Action<string> notify) {
            if(Drive==0) {
                int area=User;
                var removing=new HashSet<string>(selected.Select(x=>x.Name));
                bool remaining=List().Any(e=>!removing.Contains(e.Name));
                for(int u=0;!remaining && u<16;u++) {
                    if(u==area) continue;
                    Cancel.ThrowIfCancellationRequested();
                    Select(0,u);
                    remaining=List().Length!=0;
                }
                if(User!=area) Select(0,area);
                if(!remaining) throw new BoardError(12);
            }
            foreach(var item in selected) {notify(item.Name);Delete(item.Name);}
        }
        internal void RemoveFromArea(int drive,int user,string name) {
            Cancel.ThrowIfCancellationRequested();
            if(drive==0||Drive!=drive||User!=user) throw new BoardError(6);
            Call('X',CpmName.Pack(name).Concat(new[]{(byte)drive,(byte)user}).ToArray());
            Deleted++;
        }
        public int RemoteCrc(string name,long length) {
            Call('O',CpmName.Pack(name));
            try {
                long n=0;
                for(;;) {
                    Cancel.ThrowIfCancellationRequested();
                    var b=Call('K',null,3);
                    n+=128*b[2];
                    if(n>length||b[2]>16) throw new BoardError(9);
                    if(b[2]<16) {
                        if(n!=length) throw new BoardError(9);
                        return b[0]*256+b[1];
                    }
                }
            } finally { if(Connected) Call('A'); }
        }
        public static byte[] Padded(byte[] data) {
            if(data.Length>CpmName.Limit) throw new BoardError(5);
            int size=(data.Length+127)/128*128;
            if(size==data.Length) return data;
            int n=data.Length;
            Array.Resize(ref data,size);
            while(n<size) data[n++]=26;
            return data;
        }
        public bool Same(BoardEntry entry,byte[] local) {
            if(entry==null || entry.Size!=local.Length) return false;
            return RemoteCrc(entry.Name,entry.Size)==XModem.Check(local,0,local.Length,true);
        }
        static string Temporary(string ext) {
            return "MF"+Guid.NewGuid().ToString("N").Substring(0,6).ToUpperInvariant()+"."+ext;
        }
        // Keep verified temporary files until the entire batch has room.
        internal string Stage(byte[] data,ICollection<string> targets) {
            data=Padded(data);
            Cancel.ThrowIfCancellationRequested();
            string temp;
            do {temp=Temporary("$$$");} while(targets.Contains(temp));
            try {Call('W',CpmName.Pack(temp));}
            catch(BoardError e) {if(e.Code==5) throw new BoardError(13);throw;}
            bool writing=true;
            try {
                var chunk=new byte[16];
                for(int pos=0;pos<data.Length;pos+=chunk.Length) {
                    Cancel.ThrowIfCancellationRequested();
                    Buffer.BlockCopy(data,pos,chunk,0,chunk.Length);
                    Call('P',chunk);
                    if(Progress!=null) Progress(pos+chunk.Length,data.Length);
                }
                Call('F'); writing=false;
                if(RemoteCrc(temp,data.Length)!=XModem.Check(data,0,data.Length,true)) throw new BoardError(9);
                Cancel.ThrowIfCancellationRequested();
                return temp;
            } catch {
                if(Connected) {
                    if(writing) Call('A');
                    Discard(temp);
                }
                throw;
            }
        }
        internal void Discard(string temp) {
            if(Connected) Call('D',CpmName.Pack(temp));
        }
        internal void Publish(string temp,string name,bool replace) {
            bool staged=true;
            try {
                Cancel.ThrowIfCancellationRequested();
                string backup=Temporary("BAK");
                if(replace) Rename(name,backup);
                try { Rename(temp,name); staged=false; }
                catch {
                    if(replace && Connected) Rename(backup,name);
                    throw;
                }
                Received++;
                if(replace) Call('D',CpmName.Pack(backup));
            } finally {
                // A timeout leaves the transaction outcome unknown. Never erase by guesswork.
                if(staged) Discard(temp);
            }
        }
        public void Upload(string name,byte[] data,bool replace) {
            CpmName.Pack(name);
            Publish(Stage(data,new[]{name}),name,replace);
        }
        public void Download(BoardEntry entry,Stream file) {
            Call('O',CpmName.Pack(entry.Name));
            long n=0; int crc=0;
            try {
                for(;;) {
                    Cancel.ThrowIfCancellationRequested();
                    var b=Call('R',null,128,true);
                    if(b==null) break;
                    n+=128;
                    if(n>entry.Size) throw new BoardError(9);
                    file.Write(b,0,128);
                    crc=XModem.Check(b,0,128,true,crc);
                    if(Progress!=null) Progress(n,entry.Size);
                }
            } finally { if(Connected) Call('A'); }
            if(n!=entry.Size || RemoteCrc(entry.Name,n)!=crc) throw new BoardError(9);
        }
    }
}
