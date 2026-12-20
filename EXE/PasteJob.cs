using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mbc {
    // Capture the active profile once so a settings change cannot split a paste.
    sealed class PasteJob {
        readonly byte[] data;
        readonly int characterMs, lineMs;
        public readonly bool Echo;
        public volatile bool Cancelled;

        public static string Normalize(string text,string enter) {
            return text.Replace("\r\n","\n").Replace('\r','\n').Replace("\n",enter);
        }

        public PasteJob(string normalized,Profile profile) {
            data=Terminal.OEM.GetBytes(normalized);
            characterMs=profile.PasteCharDelayMs;
            lineMs=profile.PasteLineDelayMs;
            Echo=profile.Echo;
        }

        // A zero character delay allows whole lines to be written in one operation.
        // A CR followed by LF gets its line delay only after the LF.
        public void Run(Action<byte[],int,int> write,Func<int,bool> wait) {
            int start=0;
            for(int i=0;i<data.Length && !Cancelled;i++) {
                bool end=data[i]=='\n' || (data[i]=='\r' && (i+1==data.Length || data[i+1]!='\n'));
                int pause=characterMs+(end?lineMs:0);
                if(pause==0 && i+1<data.Length && i-start<511) continue;
                write(data,start,i+1-start);
                start=i+1;
                if(!wait(pause)) break;
            }
        }
    }

    // A private one-shot timer avoids changing the machine-wide timer resolution.
    // On systems without high-resolution timers, keep the same minimum delay.
    sealed class PasteClock : WaitHandle {
        const uint HighResolution=2, ModifyAndSynchronize=0x00100002;
        readonly Stopwatch elapsed=new Stopwatch();
        readonly Func<bool> stopping;
        readonly Action poll;

        [DllImport("kernel32.dll",ExactSpelling=true)]
        static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes,IntPtr name,uint flags,uint access);
        [DllImport("kernel32.dll",ExactSpelling=true)]
        static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int period,IntPtr callback,IntPtr arg,bool resume);

        public PasteClock(Func<bool> stopping,Action poll) {
            this.stopping=stopping;
            this.poll=poll;
            SafeWaitHandle=CreateWaitableTimerExW(IntPtr.Zero,IntPtr.Zero,HighResolution,ModifyAndSynchronize);
        }
        public bool WaitAfterWrite(int milliseconds,Func<bool> queued,int timeout) {
            // A slow COM port can still be sending the previous line when Write returns.
            if(milliseconds>0 && queued()) {
                var drain=Stopwatch.StartNew();
                do {
                    if(!Wait(1)) return false;
                    if(drain.ElapsedMilliseconds>timeout) throw new TimeoutException();
                } while(queued());
            }
            return Wait(milliseconds);
        }
        public bool Wait(int milliseconds) {
            elapsed.Restart();
            long target=milliseconds*TimeSpan.TicksPerMillisecond;
            while(!stopping()) {
                poll();
                long remaining=target-elapsed.Elapsed.Ticks;
                if(remaining<=0) return !stopping();
                // Negative due times are relative, in 100 ns units. Poll at least every 10 ms.
                long due=-Math.Min(remaining,10*TimeSpan.TicksPerMillisecond);
                if(!SafeWaitHandle.IsInvalid && SetWaitableTimer(SafeWaitHandle,ref due,0,IntPtr.Zero,IntPtr.Zero,false))
                    WaitOne();
                else Thread.Sleep((int)Math.Ceiling(-due/(double)TimeSpan.TicksPerMillisecond));
            }
            return false;
        }
    }
}
