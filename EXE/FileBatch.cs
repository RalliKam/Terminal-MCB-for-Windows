using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Mbc {
    enum SendMode { Add, Update, Replace, EmptyDrive }

    // One plan owns the exact data and directory entries the user reviewed.
    sealed class FileBatch {
        readonly MbcClient board;
        readonly Action<string> notify;
        readonly Dictionary<int,BoardEntry[]> original=new Dictionary<int,BoardEntry[]>();
        readonly List<KeyValuePair<string,byte[]>> pending=new List<KeyValuePair<string,byte[]>>();
        readonly List<string> overwrite=new List<string>();
        bool stageTogether;
        public readonly int Disk,Area;
        public readonly SendMode Mode;
        public int Count { get {return original.Values.Sum(x=>x.Length);} }
        public long Used {get {return original.Values.Sum(x=>x.Sum(e=>(long)e.Blocks*board.Cluster));}}
        public int Incoming {get {return pending.Count;}}
        public int Skipped {get;private set;}
        public bool Destructive {get {return Mode==SendMode.Replace||Mode==SendMode.EmptyDrive;}}
        public string[] Overwrites {get {return overwrite.ToArray();}}
        public string Drive {get {return ((char)(65+Disk))+":";}}
        public string Challenge {get {return "DELETE "+Drive+(Mode==SendMode.Replace?" USER "+Area:"");}}
        public string Version {get {return board.Version==0x22?"2.2":"3";}}
        public string BackupPath;
        public string Approval;
        public bool BackupRequired=true;
        public bool DeletionStarted {get;private set;}

        public FileBatch(MbcClient client,SendMode mode,Action<string> progress) {
            board=client; Mode=mode; Disk=board.Drive; Area=board.User; notify=progress;
        }
        static void Guard(BoardEntry entry) {
            if(entry.Unsupported) throw new BoardError(8);
            if(entry.ReadOnly||entry.SystemFile) throw new BoardError(6);
        }
        void Select(int user) {
            board.Cancel.ThrowIfCancellationRequested();
            board.Select(Disk,user);
        }
        void CheckCapacity() {
            if(pending.Count==0) return;
            long bytes=board.Free;
            long total=pending.Sum(p=>(long)((p.Value.Length+board.Cluster-1)/board.Cluster)*board.Cluster);
            // When all copies fit, let actual BDOS file creation and writes establish
            // directory capacity. The raw search can underreport unused entries.
            // When overwriting, old directory entries may need to be reused in
            // sequence even when there are enough free data blocks.
            stageTogether=total<=bytes && overwrite.Count==0 && (!Destructive||Count==0);
            if(stageTogether) return;
            int slots=board.FreeSlots();
            var existing=original[Area].ToDictionary(x=>x.Name);
            if(Mode==SendMode.Replace) {
                bytes+=Used;
                slots+=existing.Values.Sum(e=>e.Slots);
                existing.Clear();
            }
            foreach(var pair in pending) {
                int n=pair.Value.Length;
                bytes-=(n+board.Cluster-1)/board.Cluster*board.Cluster;
                slots-=Math.Max(1,(n+board.ExtentBytes-1)/board.ExtentBytes);
                if(bytes<0) throw new BoardError(10);
                if(slots<0) {
                    if(total<=board.Free) {stageTogether=true;return;}
                    throw new BoardError(14);
                }
                BoardEntry old;
                if(existing.TryGetValue(pair.Key,out old)) {
                    // In update mode the original stays until the new copy is verified.
                    bytes+=old.Blocks*board.Cluster;
                    slots+=old.Slots;
                }
            }
        }
        void Prepare(LocalEntry[] source,bool compare) {
            if(Destructive && Disk==0) throw new BoardError(6);
            if(!Enum.IsDefined(typeof(SendMode),Mode) || (Mode==SendMode.EmptyDrive)!=(source.Length==0)) throw new BoardError(8);
            foreach(int u in Mode==SendMode.EmptyDrive?Enumerable.Range(0,16):new[]{Area}) {
                Select(u);
                var rows=board.List();
                if(Destructive) foreach(var entry in rows) {notify("U"+u+" / "+entry.Name);Guard(entry);}
                original.Add(u,rows);
            }
            if(Mode==SendMode.EmptyDrive) return;
            var old=original[Area].ToDictionary(x=>x.Name);
            var names=new HashSet<string>();
            long remaining=CpmName.Limit;
            foreach(var f in source) {
                board.Cancel.ThrowIfCancellationRequested();
                notify(f.Name);
                string name=CpmName.Map(f.Name);
                if(name==null || name!=f.Target) throw new BoardError(8);
                if(!names.Add(name)) throw new BoardError(3);
                BoardEntry found;
                old.TryGetValue(name,out found);
                if(found!=null && Mode==SendMode.Add) {Skipped++; continue;}
                byte[] bytes=f.Read();
                if(found!=null && Mode==SendMode.Update) {
                    if(compare&&board.Same(found,bytes)) {Skipped++;continue;}
                    Guard(found); overwrite.Add(name);
                }
                remaining-=bytes.Length;
                if(remaining<0) throw new BoardError(15);
                pending.Add(new KeyValuePair<string,byte[]>(name,bytes));
            }
            notify("");
            CheckCapacity();
        }
        void VerifyListing() {
            foreach(var group in original) {
                Select(group.Key);
                var rows=board.List();
                if(rows.Length!=group.Value.Length) throw new BoardError(11);
                for(int i=0;i<rows.Length;i++) {
                    var a=group.Value[i]; var b=rows[i];
                    if(a.Name!=b.Name||a.Size!=b.Size||a.Blocks!=b.Blocks||a.Slots!=b.Slots||
                        a.ReadOnly!=b.ReadOnly||a.SystemFile!=b.SystemFile) throw new BoardError(11);
                }
            }
            notify("");
            CheckCapacity();
        }
        void SaveAndVerify() {
            if(String.IsNullOrEmpty(BackupPath)) throw new OperationCanceledException();
            FileTransfer.Receive(BackupPath,false,stream=>DriveBackup.Save(board,stream,notify));
            using(var stream=File.OpenRead(BackupPath)) {
                var files=DriveBackup.Load(stream);
                foreach(var group in original) {
                    Select(group.Key);
                    foreach(var entry in group.Value) {
                        board.Cancel.ThrowIfCancellationRequested();
                        notify("U"+group.Key+" / "+entry.Name);
                        Dictionary<string,byte[]> saved;
                        byte[] data;
                        if(!files.TryGetValue(group.Key,out saved)||!saved.TryGetValue(entry.Name,out data)
                            ||!board.Same(entry,data)) throw new InvalidDataException();
                    }
                }
            }
        }
        public void Execute(LocalEntry[] source,bool compare,Func<FileBatch,bool> confirm) {
            Prepare(source,compare);
            board.Cancel.ThrowIfCancellationRequested();
            if((Destructive || overwrite.Count!=0) && !confirm(this)) throw new OperationCanceledException();
            if(Destructive) {
                if(Approval!=Challenge||Disk==0) throw new BoardError(6);
                if(BackupRequired && Count>0) SaveAndVerify();
            }
            if(Destructive || overwrite.Count!=0) VerifyListing();
            var staged=new Queue<string>();
            try {
                if(stageTogether) {
                    var targets=new HashSet<string>(pending.Select(p=>p.Key));
                    foreach(var item in pending) {
                        notify((staged.Count+1)+" / "+pending.Count+"   "+item.Key);
                        staged.Enqueue(board.Stage(item.Value,targets));
                    }
                }
                Apply(staged);
            } finally {
                // Never delete by an unconfirmed name or on a different drive/user.
                while(staged.Count>0 && board.Connected && board.Drive==Disk && board.User==Area)
                    board.Discard(staged.Dequeue());
            }
        }
        void Apply(Queue<string> staged) {
            if(Destructive) {
                foreach(var group in original.OrderBy(p=>p.Key)) {
                    Select(group.Key);
                    foreach(var entry in group.Value) {
                        notify("U"+group.Key+" / "+entry.Name);
                        board.Cancel.ThrowIfCancellationRequested();
                        DeletionStarted=true;
                        board.RemoveFromArea(Disk,group.Key,entry.Name);
                    }
                    var remaining=board.List();
                    if(remaining.Length!=staged.Count || !new HashSet<string>(staged).SetEquals(remaining.Select(e=>e.Name)))
                        throw new BoardError(11);
                }
            }
            board.Skipped+=Skipped;
            int index=0;
            foreach(var item in pending) {
                board.Cancel.ThrowIfCancellationRequested();
                notify((++index)+" / "+pending.Count+"   "+item.Key);
                if(stageTogether) board.Publish(staged.Dequeue(),item.Key,overwrite.Contains(item.Key));
                else board.Upload(item.Key,item.Value,overwrite.Contains(item.Key));
            }
        }
    }
}
