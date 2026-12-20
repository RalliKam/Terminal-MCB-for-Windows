using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace Mbc {
    sealed class TransferDialog : Ui {
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly ProgressBar bar;
        readonly TextBlock details,count,status;
        readonly Button button;
        readonly bool send;
        readonly string file;
        readonly bool replace;
        readonly Profile profile;
        bool done;
        readonly Stopwatch watch=new Stopwatch();
        public TransferDialog(Config config,Profile active,bool sending,string path) : base(config) {
            profile=active; send=sending; file=path; replace=File.Exists(path);
            Title=send?T("XMODEM senden","Send XMODEM"):T("XMODEM empfangen","Receive XMODEM");
            Width=530; SizeToContent=SizeToContent.Height; ResizeMode=ResizeMode.NoResize;
            var root=new DockPanel{Background=Surface}; button=Btn(T("Abbrechen","Cancel"),Cancel); button.HorizontalAlignment=HorizontalAlignment.Right;
            DockAt(root,Band(button,new Thickness(12),new Thickness(0,1,0,0)),Dock.Bottom);
            var body=new StackPanel{Margin=new Thickness(25,20,25,20)};
            var title=Label((send?"↑  ":"↓  ")+Path.GetFileName(file),21,true); title.TextTrimming=TextTrimming.CharacterEllipsis;
            body.Children.Add(title);
            body.Children.Add(Label((send?"PC → "+active.Name:active.Name+" → PC")+"   ·   "+active.Port));
            count=Label(T("Warte auf Gegenstelle …","Waiting for peer …"),15,true);
            count.Margin=new Thickness(0,25,0,7); body.Children.Add(count);
            bar=new ProgressBar{Minimum=0,Maximum=100,Height=13,Foreground=Blue,IsIndeterminate=true};
            body.Children.Add(bar);
            details=Label(""); details.Margin=new Thickness(0,17,0,5); details.MinHeight=56;
            body.Children.Add(details);
            status=Label("",14,true); status.TextWrapping=TextWrapping.Wrap; body.Children.Add(status);
            root.Children.Add(body); Content=root;
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e) { if(!done) { e.Cancel=true; Cancel(); } };
        }
        void Cancel() {
            if(done) { Close(); return; }
            button.IsEnabled=false; stop.Cancel(); status.Text=T("Abbruch läuft …","Cancelling …");
        }
        public void Lost() { Finish(T("Verbindung unterbrochen.","Connection lost.")); }
        public void Start(Session session) {
            session.Transfer(stop.Token,delegate(IWire io) {
                var m=new XModem(io,(Protocol)profile.Mode,stop.Token,profile.Seconds,profile.Attempts);
                long total=0,last=-150;
                m.Progress=delegate {
                    if(m.Blocks==1&&!watch.IsRunning) watch.Start();
                    if(watch.ElapsedMilliseconds-last<100) return;
                    last=watch.ElapsedMilliseconds; Update(m,total);
                };
                string end=T("Übertragung abgeschlossen.","Transfer complete.");
                bool success=false,remote=false;
                try {
                    if(send) using(var stream=File.OpenRead(file)) { total=stream.Length; m.Send(stream); }
                    else FileTransfer.Receive(file,replace,m.Receive);
                    success=true;
                } catch(PeerCancel) { remote=true; end=T("Gegenstelle hat abgebrochen.","Cancelled by peer."); }
                  catch(OperationCanceledException) { end=T("Übertragung abgebrochen.","Transfer cancelled."); }
                  catch(TimeoutException) { end=T("Zeitüberschreitung. Gegenstelle prüfen.","Timeout. Check the peer."); }
                  catch(NegotiationError) { end=T("Prüfverfahren passt nicht zur Gegenstelle.","Peer requires a different checksum mode."); }
                  catch(InvalidDataException) { end=T("Unerwartete Blocknummer.","Unexpected block number."); }
                  catch(Exception e) { end=T("Übertragung fehlgeschlagen. ","Transfer failed. ")+e.Message; }
                if(!success&&!remote) try { m.Abort(); } catch(IOException) {} catch(InvalidOperationException) {} catch(TimeoutException) {}
                if(m.Blocks>0 || success) Update(m,total);
                Dispatcher.BeginInvoke(new Action(delegate {
                    if(success) { bar.IsIndeterminate=false; bar.Value=100; }
                    else if(m.Blocks==0) count.Text=T("Keine Daten bestätigt","No data confirmed");
                    Finish(end);
                }));
            });
        }
        void Update(XModem m,long total) {
            long bytes=m.Bytes;
            double percent=total==0?0:100.0*bytes/total;
            double speed=bytes/1024.0/Math.Max(.1,watch.Elapsed.TotalSeconds);
            string summary=send ? String.Format(T("{0:N0} von {1:N0} Byte    ·    {2:0} %","{0:N0} of {1:N0} bytes    ·    {2:0} %"),bytes,total,percent)
                :String.Format(T("{0:N0} Byte    ·    {1:N0} Blöcke","{0:N0} bytes    ·    {1:N0} blocks"),bytes,m.Blocks);
            string info=(m.Crc?"XMODEM-CRC":"XMODEM")+ "    ·    "+m.Size+T(" Byte"," bytes")+
                "    ·    "+speed.ToString("0.0")+" KiB/s\n"+T("Wiederholungen   ","Retries   ")+m.Repeats;
            Dispatcher.BeginInvoke(new Action(delegate {
                if(done) return;
                count.Text=summary; details.Text=info;
                if(send) { bar.IsIndeterminate=false; bar.Value=percent; }
            }));
        }
        void Finish(string message) {
            if(done) return;
            done=true; bar.IsIndeterminate=false; status.Text=message;
            button.IsEnabled=true; button.Content=T("Schließen","Close"); button.Focus();
        }
    }
}
