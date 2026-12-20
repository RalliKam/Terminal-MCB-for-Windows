using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

namespace Mbc {
    interface IWire {
        int Read(int timeout);
        void Send(byte[] packet);
    }
    enum Protocol { Auto, Checksum, CRC, OneK }
    sealed class PeerCancel : Exception {}
    sealed class NegotiationError : Exception {}
    sealed class XModem {
        const int SOH=1, STX=2, EOT=4, ACK=6, NAK=21, CAN=24, C=67;
        readonly IWire wire;
        readonly Protocol mode;
        readonly CancellationToken cancel;
        readonly int timeout, retries;
        public long Bytes;
        public int Blocks, Repeats, Size;
        public bool Crc;
        public Action<XModem> Progress;
        public XModem(IWire io,Protocol protocol,CancellationToken token,int seconds,int attempts) {
            wire=io; mode=protocol; cancel=token; timeout=seconds*1000; retries=attempts;
        }
        public static int Check(byte[] buffer,int offset,int size,bool crc,int v=0) {
            for(int i=offset;i<offset+size;i++) {
                if(!crc) { v=(v+buffer[i])&255; continue; }
                v^=buffer[i]<<8;
                for(int bit=0;bit<8;bit++) v=((v<<1)^((v&32768)!=0?0x1021:0))&65535;
            }
            return v;
        }
        void Report() { if(Progress!=null) Progress(this); }
        void Control(int b) { wire.Send(new[]{(byte)b}); }
        public void Abort() { wire.Send(new byte[]{CAN,CAN,CAN}); }
        // Only recognize cancellation outside a packet. Two CAN bytes are legal payload.
        int Header(bool sending,bool start) {
            var timer=Stopwatch.StartNew();
            bool can=false;
            while(timer.ElapsedMilliseconds<timeout) {
                cancel.ThrowIfCancellationRequested();
                int b=wire.Read(Math.Max(1,timeout-(int)timer.ElapsedMilliseconds));
                if(b<0) return -1;
                if(can && b==CAN) throw new PeerCancel();
                can=b==CAN;
                if(sending ? (start ? b==C||b==NAK : b==ACK||b==NAK)
                           : b==SOH||b==STX||b==EOT) return b;
            }
            return -1;
        }
        void Confirm(byte[] packet) {
            for(int i=0;i<=retries;i++) {
                cancel.ThrowIfCancellationRequested();
                wire.Send(packet);
                if(Header(true,false)==ACK) return;
                Repeats++; Report();
            }
            throw new TimeoutException();
        }
        public void Send(Stream file) {
            int h=-1;
            for(int i=0;i<=retries && h<0;i++) h=Header(true,true);
            if(h<0) throw new TimeoutException();
            Crc=h==C;
            if(mode!=Protocol.Auto && (mode==Protocol.Checksum)==Crc) throw new NegotiationError();
            while(Bytes<file.Length) {
                Size=mode==Protocol.OneK && file.Length-Bytes>=1024?1024:128;
                byte[] p=new byte[3+Size+(Crc?2:1)];
                p[0]=(byte)(Size==1024?STX:SOH);
                p[1]=(byte)(Blocks+1); p[2]=(byte)(255-p[1]);
                int n=0;
                while(n<Size) {
                    int r=file.Read(p,3+n,Size-n);
                    if(r==0) break;
                    n+=r;
                }
                if(n==0) throw new EndOfStreamException();
                for(int i=n;i<Size;i++) p[3+i]=26;
                int v=Check(p,3,Size,Crc);
                if(Crc) p[3+Size]=(byte)(v>>8);
                p[p.Length-1]=(byte)v;
                Confirm(p);
                Bytes+=n; Blocks++; Report();
            }
            Confirm(new byte[]{EOT});
        }
        public void Receive(Stream file) {
            Crc=mode!=Protocol.Checksum;
            int faults=0;
            bool started=false;
            int response=Crc?C:NAK;
            while(true) {
                cancel.ThrowIfCancellationRequested();
                Control(response);
                int h=Header(false,false);
                if(h==EOT) { file.Flush(); Control(ACK); return; }
                if(h==SOH||h==STX) {
                    started=true;
                    Size=h==STX?1024:128;
                    byte[] data=new byte[Size+2+(Crc?2:1)];
                    int i=0;
                    while(i<data.Length) {
                        cancel.ThrowIfCancellationRequested();
                        int v=wire.Read(timeout);
                        if(v<0) break;
                        data[i++]=(byte)v;
                    }
                    int check=data[data.Length-1]+(Crc?data[data.Length-2]*256:0);
                    if(i==data.Length && data[0]+data[1]==255 && check==Check(data,2,Size,Crc)) {
                        if(data[0]==(byte)(Blocks+1)) {
                            file.Write(data,2,Size);
                            Bytes+=Size; Blocks++; faults=0; response=ACK; Report(); continue;
                        }
                        if(Blocks!=0 && data[0]==(byte)Blocks) {
                            if(++faults>retries) throw new TimeoutException();
                            Repeats++; response=ACK; Report(); continue;
                        }
                        throw new InvalidDataException();
                    }
                }
                if(++faults>retries) throw new TimeoutException();
                Repeats++; Report();
                if(!started && mode==Protocol.Auto && faults>=3) Crc=false;
                response=!started && Crc ? C:NAK;
            }
        }
    }

    static class FileTransfer {
        public static void Receive(string path, bool replace, Action<Stream> receive) {
            string temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),Guid.NewGuid().ToString("N")+".part");
            bool created=false;
            try {
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    created=true;
                    receive(output);
                    output.Flush(true);
                }
                if(replace && File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
                created=false;
            } finally { if(created) File.Delete(temp); }
        }
    }
}
