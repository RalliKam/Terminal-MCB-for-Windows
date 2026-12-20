using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;

namespace Mbc {
    sealed class LocalEntry {
        public string Name { get; set; }
        public string Target { get; set; }
        public long Size { get; set; }
        public string DisplaySize { get {return Size.ToString("N0");} }
        public string Path;
        public byte[] Read() {
            if(new FileInfo(Path).Length>CpmName.Limit) throw new BoardError(5);
            return MbcClient.Padded(File.ReadAllBytes(Path));
        }
    }

    sealed class FileManager : Ui {
        readonly ITransferSession link;
        readonly MbcClient board;
        readonly ListView local,remote;
        readonly Border folderPane;
        readonly TextBlock dropHint,remoteHint;
        readonly ComboBox drive,user,mode;
        readonly Button empty;
        readonly Button open,refresh,send,get,rename,delete,backup,restore,cancel,choose;
        readonly CheckBox changed;
        readonly TextBlock location,info,status,localInfo,remoteInfo;
        readonly ProgressBar progress;
        readonly Stopwatch monitor=Stopwatch.StartNew();
        CancellationTokenSource stop;
        string folder="",current="";
        bool busy,lost,exiting;
        BoardEntry[] entries=new BoardEntry[0];
        LocalEntry[] files=new LocalEntry[0];

        string Destination { get { return drive.Text+"  ·  User "+user.Text; } }
        public FileManager(Config config,ITransferSession session,Profile active) : base(config) {
            link=session;
            if(link!=null) board=new MbcClient(link,active.Baud);
            Title=Product.Name+"  –  "+T("Dateimanager","File manager");
            Width=Math.Min(1100,SystemParameters.WorkArea.Width-24);
            Height=Math.Min(710,SystemParameters.WorkArea.Height-35);
            MinWidth=890; MinHeight=520;
            var root=new DockPanel{Background=PanelColor,LastChildFill=true};
            var head=new DockPanel{Margin=new Thickness(18,12,16,12)};
            open=Btn(T("MBCFILE verbinden","Connect MBCFILE"),Attach,true,"\uE839");
            DockAt(head,open,Dock.Right);
            var intro=new StackPanel();
            intro.Children.Add(Label(T("Dateimanager","File manager"),22,true));
            info=Label("",13); info.Margin=new Thickness(0,4,0,0); intro.Children.Add(info);
            head.Children.Add(intro);
            DockAt(root,head,Dock.Top);
            var foot=new StackPanel{Margin=new Thickness(16,0,16,14)};
            var line=new DockPanel();
            cancel=Btn(T("Abbrechen","Cancel"),delegate { if(stop!=null) stop.Cancel(); });
            DockAt(line,cancel,Dock.Right);
            status=Label(T("Bereit","Ready"),13);
            status.TextTrimming=TextTrimming.CharacterEllipsis;
            line.Children.Add(status); foot.Children.Add(line);
            progress=new ProgressBar{Maximum=100,Height=7,Foreground=Blue,Margin=new Thickness(0,6,0,0)};
            foot.Children.Add(progress);
            DockAt(root,foot,Dock.Bottom);
            var actions=new DockPanel{Margin=new Thickness(14,0,14,10)};
            send=Btn(T("Senden →","Send →"),Upload,true);
            get=Btn(T("← Empfangen","← Receive"),Download,true);
            DockAt(actions,send,Dock.Left); DockAt(actions,get,Dock.Left);
            changed=new CheckBox{Content=T("Nur Änderungen (CRC)","Changes only (CRC)"),IsChecked=true,
                Foreground=TextColor,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,8,0)};
            DockAt(actions,changed,Dock.Left);
            restore=Btn(T("Wiederherstellen …","Restore …"),Restore);
            backup=Btn(T("Laufwerk sichern …","Back up drive …"),Backup);
            DockAt(actions,restore,Dock.Right); DockAt(actions,backup,Dock.Right);
            actions.Children.Add(new Border());
            DockAt(root,actions,Dock.Bottom);
            var panels=new Grid{Margin=new Thickness(12,0,12,12)};
            panels.ColumnDefinitions.Add(new ColumnDefinition()); panels.ColumnDefinitions.Add(new ColumnDefinition());
            var left=Pane(panels,0); var right=Pane(panels,1);
            folderPane=(Border)left.Parent;
            folderPane.AllowDrop=true;
            folderPane.PreviewDragEnter+=FolderDrag;
            folderPane.PreviewDragOver+=FolderDrag;
            folderPane.PreviewDragLeave+=delegate {folderPane.BorderBrush=Edge;};
            folderPane.PreviewDrop+=FolderDrop;
            var a=new DockPanel{Margin=new Thickness(0,0,0,8)};
            choose=Btn(T("Ordner wählen …","Choose folder …"),ChooseFolder,false,"\uE8B7");
            DockAt(a,choose,Dock.Right);
            a.Children.Add(Label("Windows",17,true)); DockAt(left,a,Dock.Top);
            location=Label(T("Noch kein Ordner ausgewählt","No folder selected"),13);
            location.TextTrimming=TextTrimming.CharacterEllipsis; location.Height=34;
            location.SizeChanged+=delegate {ShowPath();};
            DockAt(left,location,Dock.Top);
            var b=new DockPanel{Margin=new Thickness(0,0,0,8)};
            refresh=Btn(T("Aktualisieren","Refresh"),Refresh,false,"\uE72C");
            DockAt(b,refresh,Dock.Right);
            empty=Btn(T("Laufwerk leeren …","Empty drive …"),delegate {SendBatch(SendMode.EmptyDrive,new LocalEntry[0]);});
            empty.Foreground=Paint(Dark?"#FF9696":"#AE222B");
            DockAt(b,empty,Dock.Right);
            var title=Label("CP/M ▌",20,true);
            b.Children.Add(title); DockAt(right,b,Dock.Top);
            var selector=Row(); selector.Height=34;
            selector.Children.Add(Label(T("Laufwerk  ","Drive  ")));
            drive=Choice(Enumerable.Range(0,16).Select(n=>((char)(65+n))+":").ToArray(),0);
            user=Choice(Enumerable.Range(0,16).Select(n=>n.ToString()).ToArray(),0);
            selector.Children.Add(drive); selector.Children.Add(Label("     User  ")); selector.Children.Add(user);
            DockAt(right,selector,Dock.Top);
            local=Listing(T("Dateiname","Filename"),"Target",T("CP/M-Name","CP/M name"));
            var display=new CpmDisplay(config.Current);
            remote=display.List;
            var lf=new DockPanel{Margin=new Thickness(0,8,0,0)};
            DockAt(lf,Btn(T("Alle","All"),local.SelectAll),Dock.Left);
            mode=Choice(new[]{T("Ergänzen","Add missing"),T("Aktualisieren","Update"),T("Ersetzen …","Replace …")},1);
            mode.Width=138;
            DockAt(lf,mode,Dock.Right);
            DockAt(lf,Label(T("Modus   ","Mode   "),13),Dock.Right);
            localInfo=Label("",12); lf.Children.Add(localInfo); DockAt(left,lf,Dock.Bottom);
            var rf=new DockPanel{Margin=new Thickness(0,8,0,0)};
            var remoteAll=Btn(T("Alle","All"),remote.SelectAll);
            DockAt(rf,remoteAll,Dock.Left);
            rename=Btn(T("Umbenennen","Rename"),Rename); delete=Btn(T("Löschen","Delete"),Delete);
            DockAt(rf,delete,Dock.Right); DockAt(rf,rename,Dock.Right);
            remoteInfo=Label("",12); rf.Children.Add(remoteInfo); DockAt(right,rf,Dock.Bottom);
            var localArea=new Grid();
            localArea.Children.Add(local);
            dropHint=Label(T("Ordner aus dem Explorer hier ablegen","Drop a folder here from File Explorer"),14,true);
            dropHint.HorizontalAlignment=HorizontalAlignment.Center;
            dropHint.IsHitTestVisible=false;
            dropHint.Opacity=.75;
            localArea.Children.Add(dropHint);
            left.Children.Add(localArea);
            remoteHint=display.Hint;
            display.Install(right,title,selector,drive,user,new[]{refresh,empty,remoteAll,rename,delete},remoteInfo,
                T("DATEINAME","FILENAME"),T("ATTRIBUTE","ATTRIBUTES"));
            root.Children.Add(panels); Content=root;
            local.SelectionChanged+=delegate { Controls(); };
            remote.SelectionChanged+=delegate { Controls(); };
            drive.SelectionChanged+=delegate { InvalidateListing(); };
            user.SelectionChanged+=delegate { InvalidateListing(); };
            mode.SelectionChanged+=delegate { Controls(); };
            Closing+=OnClosing;
            Controls();
        }
        DockPanel Pane(Grid host,int col) {
            var pane=new DockPanel();
            var card=new Border{Child=pane,Background=Surface,BorderBrush=Edge,BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(5),Padding=new Thickness(12),Margin=new Thickness(5,0,5,0)};
            Grid.SetColumn(card,col); host.Children.Add(card); return pane;
        }
        ListView Listing(string name,string property,string heading) {
            var view=new GridView{AllowsColumnReorder=false};
            view.Columns.Add(new GridViewColumn{Header=name,Width=194,DisplayMemberBinding=new Binding("Name")});
            view.Columns.Add(new GridViewColumn{Header="Bytes",Width=96,DisplayMemberBinding=new Binding("DisplaySize")});
            view.Columns.Add(new GridViewColumn{Header=heading,Width=122,DisplayMemberBinding=new Binding(property)});
            var list=new ListView{View=view,SelectionMode=SelectionMode.Extended,BorderBrush=Edge,BorderThickness=new Thickness(1),
                Background=Surface,Foreground=TextColor,Margin=new Thickness(0,10,0,0),FontSize=14};
            list.SizeChanged+=delegate {view.Columns[0].Width=Math.Max(132,list.ActualWidth-247);};
            var style=new Style(typeof(ListViewItem));
            style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(3,5,3,5)));
            style.Setters.Add(new Setter(Control.ForegroundProperty,TextColor));
            var selected=new Trigger{Property=ListViewItem.IsSelectedProperty,Value=true};
            selected.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.Black));
            style.Triggers.Add(selected); list.ItemContainerStyle=style;
            return list;
        }
        bool Ready { get {return !lost && board!=null && board.Connected;} }
        bool listed;
        void Controls() {
            bool idle=!busy&&!lost, available=idle&&Ready&&listed;
            int n=local.SelectedItems.Count,m=remote.SelectedItems.Count;
            open.IsEnabled=idle&&link!=null&&!Ready;
            open.Visibility=Ready?Visibility.Collapsed:Visibility.Visible;
            choose.IsEnabled=local.IsEnabled=remote.IsEnabled=drive.IsEnabled=user.IsEnabled=changed.IsEnabled=idle;
            refresh.IsEnabled=idle&&Ready;
            mode.IsEnabled=idle;
            empty.IsEnabled=available&&drive.SelectedIndex>0;
            empty.ToolTip=drive.SelectedIndex==0?T("Laufwerk A: ist geschützt.","Drive A: is protected."):
                T("Alle Dateien in User 0–15 löschen","Delete all files in users 0–15");
            cancel.IsEnabled=busy&&!exiting;
            bool replacing=mode.SelectedIndex==(int)SendMode.Replace;
            send.IsEnabled=available&&n>0&&(!replacing||drive.SelectedIndex>0);
            send.Content=replacing?T("Ersetzen …","Replace …"):T("Senden →","Send →");
            send.Background=replacing?Paint("#B22632"):Blue;
            send.ToolTip=replacing?(drive.SelectedIndex==0?T("Laufwerk A: ist geschützt.","Drive A: is protected."):
                T("Löscht zuerst den gewählten Userbereich","Clears the selected user area first")):null;
            get.IsEnabled=available&&m>0&&folder!="";
            rename.IsEnabled=available&&m==1;
            delete.IsEnabled=available&&m>0;
            backup.IsEnabled=restore.IsEnabled=available;
            localInfo.Text="  "+n+" / "+files.Length+T(" ausgewählt"," selected");
            remoteInfo.Text=" "+m+" / "+entries.Length;
            remoteHint.Visibility=entries.Length==0?Visibility.Visible:Visibility.Collapsed;
            remoteHint.Text=lost?T("Verbindung unterbrochen","Disconnected"):
                busy?T("Bitte warten ...","Please wait ..."):
                listed?T("Keine Dateien","No files"):
                Ready?T("Aktualisieren","Refresh"):
                link==null?"Offline":T("MBCFILE verbinden","Connect MBCFILE");
            if(lost) info.Text=T("Verbindung unterbrochen.","Disconnected.");
            else if(Ready&&!listed) info.Text=T("Mit „Aktualisieren“ das gewählte Laufwerk einlesen. Nur eingerichtete Laufwerke wählen.",
                "Use Refresh to read the selected drive. Choose configured drives only.");
            else if(Ready) info.Text=String.Format(T("CP/M {0}   ·   {1}   ·   {2:N0} Byte frei","CP/M {0}   ·   {1}   ·   {2:N0} bytes free"),
                board.Version==0x22?"2.2":"3",Destination,board.Free);
            else info.Text=link==null?T("Offline · COM-Port verbinden und MBCFILE auf dem Z80 starten.","Offline · Connect a COM port and start MBCFILE on the Z80."):
                T("MBCFILE am CP/M-Prompt starten. Erst bei „Ready“ verbinden.","Start MBCFILE at the CP/M prompt. Connect when it says “Ready”.");
        }
        void InvalidateListing() {
            mode.SelectedIndex=1;
            listed=false; entries=new BoardEntry[0]; remote.ItemsSource=entries;
            Controls();
        }
        void ChooseFolder() {
            using(var d=new System.Windows.Forms.FolderBrowserDialog()){
                d.Description=T("Lokaler Ordner","Local folder"); d.SelectedPath=folder;
                if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK) return;
                SetFolder(d.SelectedPath);
            }
        }
        string DroppedFolder(IDataObject data,DragDropEffects allowed) {
            if(busy||lost||exiting||(allowed&DragDropEffects.Copy)==0) return null;
            try {
                var paths=data.GetData(DataFormats.FileDrop,false) as string[];
                if(paths!=null && paths.Length==1 && Directory.Exists(paths[0])) return paths[0];
            } catch(System.Runtime.InteropServices.COMException) { }
            return null;
        }
        void FolderDrag(object sender,DragEventArgs e) {
            bool valid=DroppedFolder(e.Data,e.AllowedEffects)!=null;
            e.Effects=valid?DragDropEffects.Copy:DragDropEffects.None;
            folderPane.BorderBrush=valid?Blue:Edge;
            e.Handled=true;
        }
        void FolderDrop(object sender,DragEventArgs e) {
            folderPane.BorderBrush=Edge;
            e.Handled=true;
            var path=DroppedFolder(e.Data,e.AllowedEffects);
            e.Effects=path!=null&&SetFolder(path)?DragDropEffects.Copy:DragDropEffects.None;
        }
        bool SetFolder(string path) {
            if(busy||lost||exiting) return false;
            if(!LocalList(path)) return false;
            mode.SelectedIndex=(int)SendMode.Update;
            status.Text=T("Ordner geöffnet","Folder opened");
            status.ToolTip=null; progress.Value=0;
            return true;
        }
        void LocalList() {
            if(folder!="") LocalList(folder);
        }
        void ShowPath() {
            if(folder=="") return;
            string value=folder;
            if(location.ActualWidth>0) {
                var text=new FormattedText(value,System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,new Typeface(location.FontFamily.Source),location.FontSize,TextColor,
                    VisualTreeHelper.GetDpi(location).PixelsPerDip);
                if(text.Width>location.ActualWidth) {
                    var directory=new DirectoryInfo(folder);
                    value=directory.Root.FullName+"…\\"+directory.Name;
                }
            }
            location.Text=value; location.ToolTip=folder;
        }
        bool LocalList(string path) {
            try {
                var directory=new DirectoryInfo(path);
                files=directory.GetFiles().Where(f=>(f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))==0)
                    .OrderBy(f=>f.Name).Select(f=>new LocalEntry{Name=f.Name,Size=f.Length,Path=f.FullName,
                        Target=CpmName.Map(f.Name)??T("Kein 8.3-Name","Invalid 8.3")}).ToArray();
                folder=directory.FullName;
            } catch(Exception e) {
                Warn(e.Message);
                if(path!=folder) return false;
                files=new LocalEntry[0];
            }
            dropHint.Text=T("Keine Dateien","No files");
            dropHint.Visibility=files.Length==0?Visibility.Visible:Visibility.Collapsed;
            ShowPath(); local.ItemsSource=files; Controls();
            return true;
        }
        bool Ask(string text) {
            return MessageBox.Show(this,text,Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        string Error(Exception ex) {
            if(ex is OperationCanceledException) return T("Abgebrochen","Cancelled");
            if(ex is TimeoutException) return T("Keine Antwort. MBCFILE prüfen und neu verbinden.","No reply. Check MBCFILE and reconnect.");
            if(ex is InvalidDataException) return T("Sicherung ungültig oder beschädigt.","Invalid or corrupt backup.");
            var b=ex as BoardError;
            if(b==null) return ex.Message;
            switch(b.Code) {
                case 2:return T("Unerwartete Antwort. Bitte MBCFILE.COM 1.1 auf dem Z80 verwenden.","Unexpected reply. Use MBCFILE.COM 1.1 on the Z80.");
                case 3:return T("Datei existiert bereits.","File already exists.");
                case 4:return T("Datei nicht gefunden.","File not found.");
                case 5:return T("Datenträger voll oder Diskettenfehler.","Drive full or disk error.");
                case 6:return T("Schreibschutz oder Zugriff verweigert.","Read-only or access denied.");
                case 7:return T("MBCFILE bitte neu verbinden.","Please reconnect MBCFILE.");
                case 8:return T("Ungültiger oder nicht unterstützter 8.3-Name.","Invalid or unsupported 8.3 filename.");
                case 10:return T("Auf dem Ziel fehlen freie Datenblöcke. Es wurde nichts gelöscht.","Not enough free data blocks on the destination. Nothing was deleted.");
                case 11:return T("Der Inhalt des Zielbereichs hat sich geändert. Bitte prüfen.","The destination contents changed. Check the drive.");
                case 12:return T("Laufwerk A: darf nicht vollständig geleert werden.","Drive A: cannot be emptied.");
                case 13:return T("CP/M konnte keine temporäre Datei anlegen. Verzeichniseinträge und Schreibschutz prüfen.","CP/M could not create a temporary file. Check directory space and write protection.");
                case 14:return T("Die freien Verzeichniseinträge reichen laut CP/M nicht aus. Es wurde nichts gelöscht.","CP/M reports too few free directory entries. Nothing was deleted.");
                case 15:return T("Die ausgewählten Dateien überschreiten zusammen 8 MiB.","The selected files exceed 8 MiB in total.");
                default:return T("Größe oder CRC stimmt nicht.","Size or CRC mismatch.");
            }
        }
        void Notify(string name) {
            current=name;
            Dispatcher.BeginInvoke(new Action(delegate {status.Text=name; progress.Value=0;}));
        }
        void Attach() { Run(delegate {board.Connect();return T("Verbunden","Connected");}); }
        void Refresh() { Run(delegate {return T("Aktualisiert","Refreshed");}); }
        // Keep the entire batch on the session's single existing COM worker.
        void Run(Func<string> operation) {
            if(busy||lost||link==null) return;
            int disk=drive.SelectedIndex,area=user.SelectedIndex;
            busy=true; stop=new CancellationTokenSource(); current="";
            board.Cancel=stop.Token; Controls();
            status.Text=T("Bitte warten …","Please wait …"); progress.Value=0;
            board.Progress=delegate(long n,long total) {
                if(total==0||(n!=total&&monitor.ElapsedMilliseconds<120)) return;
                monitor.Restart(); string caption=current;
                Dispatcher.BeginInvoke(new Action(delegate {
                    progress.Value=n*100.0/total; status.Text=caption+"  ·  "+n.ToString("N0")+" / "+total.ToString("N0")+T(" Byte"," bytes");
                }));
            };
            link.Transfer(CancellationToken.None,delegate {
                string message; bool failed=false,cancelled=false; BoardEntry[] rows=null;
                try {
                    message=operation();
                } catch(Exception e) {
                    cancelled=e is OperationCanceledException;
                    if(!cancelled) board.Errors++;
                    failed=true; message=(current.Length>0?current+"  ·  ":"")+Error(e);
                    if(cancelled) message=T("Abgebrochen","Cancelled");
                }
                if(board.Connected && !exiting && !board.Cancel.IsCancellationRequested) {
                    try {
                        board.Select(disk,area);
                        rows=board.List();
                    } catch(Exception e) {
                        if(!(e is OperationCanceledException)) board.Errors++;
                        if(!failed) {cancelled=e is OperationCanceledException;message=Error(e);}
                        failed=true;
                    }
                }
                Dispatcher.BeginInvoke(new Action(delegate {
                    if(lost) return;
                    busy=false; stop.Dispose(); stop=null;
                    if(exiting) {
                        if(failed) Warn(T("Beenden nicht bestätigt. Bei Bedarf im Terminal Esc drücken.",
                            "Quit not acknowledged. Press Esc in the terminal if needed."));
                        Close();return;
                    }
                    listed=rows!=null;entries=rows??new BoardEntry[0];remote.ItemsSource=entries;
                    status.Text=message; status.ToolTip=message; progress.Value=failed?0:100;
                    Controls(); LocalList();
                    if(failed && !cancelled) Warn(message);
                }));
            });
        }
        public void Lost() {
            lost=true;
            if(stop!=null) stop.Cancel();
            busy=false; Controls();status.Text=info.Text;
            if(exiting) Close();
        }
        void OnClosing(object sender,CancelEventArgs e) {
            if(lost) return;
            if(busy) {e.Cancel=true;if(!exiting)stop.Cancel();return;}
            if(Ready&&!exiting) {
                e.Cancel=true;exiting=true;
                Run(delegate {board.Quit();return "";});
            }
        }
        bool Permit(BoardEntry[] items) {
            if(items.Any(x=>x.Unsupported)) { Warn(Error(new BoardError(8)));return false; }
            if(items.Any(x=>x.ReadOnly||x.SystemFile)) {
                Warn(T("Schreibgeschützte und Systemdateien sind geschützt.","Read-only and system files are protected."));return false;
            }
            return true;
        }
        string Summary(int copied,int skipped) {
            return String.Format(T("{0} übertragen  ·  {1} übersprungen","{0} transferred  ·  {1} skipped"),copied,skipped);
        }
        void Upload() {
            var selected=local.SelectedItems.Cast<LocalEntry>().ToArray();
            var invalid=selected.FirstOrDefault(x=>CpmName.Map(x.Name)==null||x.Size>CpmName.Limit);
            if(invalid!=null) {Warn(invalid.Name+" · "+T("Bitte 8.3-Namen und Größe prüfen.","Check 8.3 filename and size."));return;}
            if(selected.Select(x=>x.Target).Distinct().Count()!=selected.Length) {Warn(Error(new BoardError(3)));return;}
            var modeToUse=(SendMode)mode.SelectedIndex;
            if(modeToUse==SendMode.Replace) mode.SelectedIndex=1;
            SendBatch(modeToUse,selected);
        }
        bool ConfirmBatch(FileBatch plan) {
            if(lost||stop==null||stop.IsCancellationRequested)return false;
            if(!plan.Destructive) return Ask(Destination+"\n"+T("Vorhandene Dateien aktualisieren?","Update existing files?")+
                "\n"+String.Join(", ",plan.Overwrites.Take(12))+(plan.Overwrites.Length>12?" … ("+plan.Overwrites.Length+")":""));
            var d=new EraseDialog(cfg,plan){Owner=this};
            if(d.ShowDialog()!=true)return false;
            plan.Approval=d.Confirmation;
            plan.BackupRequired=d.WithBackup;
            if(plan.Count>0 && plan.BackupRequired) {
                var pick=new SaveFileDialog {Filter="ZIP|*.zip",FileName="MBC-"+plan.Drive[0]+DateTime.Now.ToString("-yyyyMMdd-HHmmss")+".zip",
                    Title=T("Neue Sicherungsdatei anlegen","Create a new backup file"),OverwritePrompt=false};
                if(pick.ShowDialog(this)!=true)return false;
                if(File.Exists(pick.FileName)) {Warn(T("Bitte einen neuen Dateinamen wählen.","Choose a new filename."));return false;}
                plan.BackupPath=pick.FileName;
            }
            return true;
        }
        void SendBatch(SendMode action,LocalEntry[] selected) {
            bool diff=changed.IsChecked==true;
            int disk=drive.SelectedIndex,area=user.SelectedIndex;
            Run(delegate {
                board.Select(disk,area);
                var plan=new FileBatch(board,action,Notify);
                try { plan.Execute(selected,diff,p=>Dispatcher.Invoke(()=>ConfirmBatch(p))); }
                catch(Exception e) {
                    if(!plan.DeletionStarted) throw;
                    throw new IOException(Error(e)+"\n"+T("Dateien können bereits gelöscht sein. Laufwerk prüfen.",
                        "Files may already have been deleted. Check the drive.")+
                        (plan.BackupPath==null?"":"\n"+T("Sicherung  ","Backup  ")+plan.BackupPath),e);
                }
                return (plan.Destructive?T("Gelöscht  ","Deleted  ")+plan.Count+"  ·  ":"")+Summary(plan.Incoming,plan.Skipped);
            });
        }
        void Download() {
            var selected=remote.SelectedItems.Cast<BoardEntry>().ToArray();
            var replace=new HashSet<string>();
            foreach(var entry in selected) {
                try { CpmName.Local(entry.Name); } catch(BoardError e) {Warn(entry.Name+" · "+Error(e));return;}
                if(File.Exists(Path.Combine(folder,entry.Name))) replace.Add(entry.Name);
            }
            if(replace.Count>0 && !Ask(folder+"\n"+T("Vorhandene Dateien ersetzen?","Replace existing files?")+"\n"+String.Join(", ",replace))) return;
            bool diff=changed.IsChecked==true;
            Run(delegate {
                int n=0,skip=0;
                foreach(var f in selected) {
                    board.Cancel.ThrowIfCancellationRequested();
                    Notify((++n)+" / "+selected.Length+"   "+f.Name);
                    string path=Path.Combine(folder,f.Name);
                    if(diff&&replace.Contains(f.Name)&&new FileInfo(path).Length<=CpmName.Limit&&
                        board.Same(f,MbcClient.Padded(File.ReadAllBytes(path)))) {skip++;board.Skipped++;continue;}
                    FileTransfer.Receive(path,replace.Contains(f.Name),stream=>board.Download(f,stream));
                    board.Sent++;
                }
                return Summary(n-skip,skip);
            });
        }
        void Rename() {
            var f=(BoardEntry)remote.SelectedItem;
            if(!Permit(new[]{f})) return;
            var d=new Ui(cfg){Owner=this,Width=380,SizeToContent=SizeToContent.Height,Title=T("Umbenennen","Rename"),ResizeMode=ResizeMode.NoResize};
            var panel=new StackPanel{Margin=new Thickness(18)};
            panel.Children.Add(Label(Destination+"  ·  "+f.Name,15,true));
            var field=Field(f.Name);field.Margin=new Thickness(0,12,0,12);panel.Children.Add(field);
            var ok=Btn(T("Umbenennen","Rename"),delegate{d.DialogResult=true;},true);
            ok.IsDefault=true;panel.Children.Add(ok);d.Content=panel;
            d.Loaded+=delegate {field.Focus();field.SelectAll();};
            if(d.ShowDialog()!=true)return;
            string dest=CpmName.Map(field.Text);
            if(dest==null) {Warn(Error(new BoardError(8)));return;}
            if(dest==f.Name)return;
            Run(delegate {board.Rename(f.Name,dest);return f.Name+" → "+dest;});
        }
        void Delete() {
            var selected=remote.SelectedItems.Cast<BoardEntry>().ToArray();
            if(!Permit(selected)||!Ask(Destination+"\n"+T("Endgültig löschen?","Permanently delete?")+"\n"+String.Join(", ",selected.Select(x=>x.Name))))return;
            Run(delegate {
                board.DeleteSelection(selected,Notify);
                return T("Gelöscht  ","Deleted  ")+selected.Length;
            });
        }
        void Backup() {
            var pick=new SaveFileDialog {Filter="ZIP|*.zip",FileName="MBC-"+drive.Text[0]+DateTime.Now.ToString("-yyyyMMdd-HHmmss")+".zip",OverwritePrompt=true};
            if(pick.ShowDialog(this)!=true)return;
            string path=pick.FileName; bool replace=File.Exists(path);
            Run(delegate {
                FileTransfer.Receive(path,replace,stream=>DriveBackup.Save(board,stream,Notify));
                return T("Gesichert  ","Saved  ")+path;
            });
        }
        void Restore() {
            var pick=new OpenFileDialog{Filter="ZIP|*.zip"};
            if(pick.ShowDialog(this)!=true)return;
            string path=pick.FileName;
            if(!Ask(path+"\n"+drive.Text+" · User 0–15\n"+T("Fehlende Dateien ergänzen? Abweichende Dateien stoppen die Wiederherstellung.",
                "Restore missing files? Conflicting files stop the restore.")))return;
            Run(delegate {
                using(var stream=File.OpenRead(path)) return T("Wiederhergestellt  ","Restored  ")+DriveBackup.Restore(board,stream,Notify);
            });
        }
    }
}
