using System;
using System.IO;
using System.IO.Ports;
using System.Threading;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;

namespace Mbc {
    interface ITransferSession : IWire {
        void Transfer(CancellationToken ct,Action<IWire> task);
    }
    // All reads, writes and transfers are serialized on one worker.
    sealed class Session : ITransferSession {
        readonly SerialPort port;
        readonly byte[] buffer=new byte[8192];
        readonly ConcurrentQueue<Action> jobs=new ConcurrentQueue<Action>();
        volatile bool stop;
        CancellationToken token;
        public Action<byte[]> Data;
        public Action<int> Sent;
        public Action<Exception> Ended;
        public Action Opened;
        public static string[] Names() {
            try { return SerialPort.GetPortNames().Distinct().OrderBy(s=>s.Length).ThenBy(s=>s).ToArray(); }
            catch { return new string[0]; }
        }
        public Session(Profile p) {
            port=new SerialPort(p.Port,p.Baud,p.Parity,p.Bits,p.Stop);
            port.Handshake=p.Flow; port.DtrEnable=p.Dtr;
            if(p.Flow!=Handshake.RequestToSend && p.Flow!=Handshake.RequestToSendXOnXOff) port.RtsEnable=p.Rts;
            port.ReadTimeout=40;
            port.WriteTimeout=Math.Max(5000,12000000/p.Baud);
            port.ReadBufferSize=65536;
        }
        public void Start() { new Thread(Run){IsBackground=true,Name="MBC COM"}.Start(); }
        public void Close() { stop=true; }
        void Run() {
            Exception failure=null;
            try {
                port.Open(); Opened();
                while(!stop) {
                    if(!port.IsOpen) throw new IOException();
                    Action action;
                    if(jobs.TryDequeue(out action)) { action(); continue; }
                    ReadChunk();
                }
            } catch(Exception e) { failure=e; }
            finally {
                try { port.Dispose(); } catch(Exception e) { failure=e; }
                Ended(stop?null:failure);
            }
        }
        void ReadChunk() {
            int count;
            try { count=port.Read(buffer,0,buffer.Length); }
            catch(TimeoutException) { return; }
            if(count==0) throw new IOException();
            var chunk=new byte[count];
            Buffer.BlockCopy(buffer,0,chunk,0,count);
            Data(chunk);
        }
        public void Paste(PasteJob job, Action<byte[]> echo, Action finished) {
            jobs.Enqueue(delegate {
                using(var clock=new PasteClock(()=>stop || job.Cancelled,delegate {
                    if(port.BytesToRead>0) ReadChunk();
                })) {
                    Func<bool> queued=()=>port.BytesToWrite>0;
                    job.Run(delegate(byte[] data,int offset,int count) {
                        port.Write(data,offset,count);
                        Sent(count);
                        if(job.Echo) {
                            var copy=new byte[count];
                            Buffer.BlockCopy(data,offset,copy,0,count);
                            echo(copy);
                        }
                    },delay=>clock.WaitAfterWrite(delay,queued,port.WriteTimeout));
                }
                finished();
            });
        }
        public void Enqueue(byte[] data) {
            jobs.Enqueue(delegate { Send(data); Sent(data.Length); });
        }
        public void Transfer(CancellationToken ct,Action<IWire> task) {
            jobs.Enqueue(delegate {
                token=ct;
                try { task(this); }
                finally { token=CancellationToken.None; }
            });
        }
        public void Send(byte[] packet) { port.Write(packet,0,packet.Length); }
        public int Read(int timeout) {
            var watch=Stopwatch.StartNew();
            while(!stop && watch.ElapsedMilliseconds<timeout) {
                token.ThrowIfCancellationRequested();
                if(!port.IsOpen) throw new IOException();
                try { return port.ReadByte(); }
                catch(TimeoutException) { }
            }
            if(stop) throw new OperationCanceledException();
            return -1;
        }
    }
}
