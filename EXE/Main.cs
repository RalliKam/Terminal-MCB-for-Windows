using System;
using System.Linq;
using System.IO;
using System.IO.Ports;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Mbc {
    sealed class MainWindow : Ui {
        readonly Screen screen=new Screen();
        readonly DispatcherTimer timer=new DispatcherTimer();
        Terminal term;
        Profile P { get { return cfg.Current; } }
        Session session;
        Profile active;
        TransferDialog dialog;
        FileManager manager;
        Button manage;
        MenuItem manageItem;
        PasteJob paste;
        ComboBox port,baud,board;
        Button connect,send,receive;
        TextBlock state,format,grid,rx,tx;
        ScrollBar scroll;
        MenuItem action,upload,download,demo,pasteItem;
        bool online,building,closing,full;
        int ticks;
        WindowState previous;
        readonly Action persist;
        public MainWindow(Config config,Action save) : base(config) {
            persist=save;
            Title=Product.Name;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Width=Math.Min(1100,SystemParameters.WorkArea.Width-24); Height=Math.Min(790,SystemParameters.WorkArea.Height-30);
            MinWidth=674; MinHeight=390;
            NewTerminal(); Build();
            Loaded+=delegate { Fit(); screen.Focus(); };
            timer.Interval=TimeSpan.FromMilliseconds(250);
            timer.Tick+=delegate {
                ticks++;
                if(ticks%2==0) { screen.Phase=!screen.Phase; screen.InvalidateVisual(); }
                rx.Foreground=tx.Foreground=TextColor;
                if(ticks%8==0 && session==null && !port.IsDropDownOpen) {
                    var names=Session.Names();
                    if(!names.SequenceEqual(port.Items.Cast<string>())) { RefreshPorts(port); Status(); }
                }
            };
            timer.Start();
            Closing+=delegate { closing=true; timer.Stop(); if(session!=null) session.Close(); Save(); };
        }
        void NewTerminal() {
            term=new Terminal(P.Columns,P.Rows,P.History);
            term.Reply=s=>Write(s,false);
            term.Bell=delegate { System.Media.SystemSounds.Beep.Play(); };
        }
        void Fit() {
            if(P.Resize!=2 || WindowState!=WindowState.Normal || !IsLoaded) return;
            Width=Math.Min(SystemParameters.WorkArea.Width,Math.Max(MinWidth,ActualWidth-screen.ActualWidth+screen.NaturalWidth));
            Height=Math.Min(SystemParameters.WorkArea.Height,Math.Max(MinHeight,ActualHeight-screen.ActualHeight+screen.NaturalHeight));
        }
        void Save() {
            try { persist(); }
            catch(Exception e) { Warn(T("Profile konnten nicht gespeichert werden. ","Could not save profiles. ")+e.Message); }
        }
        MenuItem Group(Menu menu,string title) {
            var item=new MenuItem{Header=title,Padding=new Thickness(9,5,9,5),Foreground=TextColor};
            menu.Items.Add(item); return item;
        }
        MenuItem Item(MenuItem parent,string title,Action handler,string hint="") {
            var item=new MenuItem{Header=title,InputGestureText=hint,Foreground=Brushes.Black};
            item.Click+=delegate { handler(); }; parent.Items.Add(item); return item;
        }
        void Build() {
            building=true;
            Theme();
            screen.Changed=null;
            if(screen.Parent!=null) ((Panel)screen.Parent).Children.Remove(screen);
            var root=new DockPanel();
            var top=new DockPanel {Background=PanelColor};
            var lang=Btn(cfg.German?"DE ▾":"EN ▾",delegate {
                var popup=new ContextMenu();
                foreach(string s in new[]{"Deutsch","English"}) {
                    var i=new MenuItem{Header=s,IsChecked=cfg.German==(s=="Deutsch")};
                    i.Click+=delegate { cfg.German=s=="Deutsch"; Apply(); screen.Focus(); }; popup.Items.Add(i);
                }
                popup.PlacementTarget=top; popup.Placement=PlacementMode.Bottom; popup.HorizontalOffset=Math.Max(0,top.ActualWidth-130); popup.IsOpen=true;
            });
            lang.Height=27; lang.ToolTip=T("Sprache","Language");
            DockAt(top,lang,Dock.Right);
            var menu=new Menu {Background=PanelColor,FontSize=14,Padding=new Thickness(4,1,1,1)};
            var file=Group(menu,T("_Datei","_File"));
            Item(file,T("Beenden","Exit"),Close,"Alt+F4");
            var edit=Group(menu,T("_Bearbeiten","_Edit"));
            Item(edit,T("Kopieren","Copy"),Copy,T("Strg+Umschalt+C","Ctrl+Shift+C"));
            pasteItem=Item(edit,"",delegate { if(paste!=null) paste.Cancelled=true; else Paste(); });
            Item(edit,T("Bildschirm und Verlauf löschen","Clear screen and history"),Clear);
            var view=Group(menu,T("_Ansicht","_View"));
            Item(view,T("Vollbild","Full screen"),Full,"F11");
            Item(view,T("Darstellung …","Appearance …"),()=>Settings(2));
            demo=Item(view,T("Testbild anzeigen","Show test screen"),Demo);
            var connection=Group(menu,T("_Verbindung","_Connection"));
            action=Item(connection,"",Toggle);
            Item(connection,T("Serielle Einstellungen …","Serial settings …"),()=>Settings(0));
            var transfer=Group(menu,T("Ü_bertragung","_Transfer"));
            upload=Item(transfer,T("XMODEM senden …","Send XMODEM …"),()=>Transfer(true));
            download=Item(transfer,T("XMODEM empfangen …","Receive XMODEM …"),()=>Transfer(false));
            manageItem=Item(transfer,T("Dateimanager …","File manager …"),ShowManager);
            var settings=Group(menu,T("_Einstellungen","_Settings"));
            string[] pages={T("Verbindung","Connection"),"Terminal",T("Darstellung","Appearance"),T("Tastatur","Keyboard"),"XMODEM",T("Sprache","Language")};
            for(int i=0;i<pages.Length;i++) { int n=i; Item(settings,pages[i]+" …",()=>Settings(n)); }
            var help=Group(menu,T("_Hilfe","_Help"));
            Item(help,T("Über ","About ")+Product.Name,delegate {
                MessageBox.Show(this,Product.Name+"  "+typeof(Product).Assembly.GetName().Version.ToString(3)+"  ·  x64\nANSI / VT100  ·  IBM CP437  ·  XMODEM\nMBCFILE  ·  Z80 CP/M 2.2 / 3\n\n"+
                    T("Offline-Test unter Ansicht → Testbild anzeigen.\nProfilablage  ","Offline test under View → Show test screen.\nProfile storage  ")+
                    (cfg.Portable?T("Programmordner","Application folder"):"AppData"),Product.Name);
            });
            top.Children.Add(menu); DockAt(root,top,Dock.Top);
            var tools=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
            board=Choice(cfg.Boards.Select(p=>p.Name).ToArray(),cfg.Active); board.Width=124;
            var shown=active??P;
            port=Ports(shown.Port); port.Width=108;
            baud=Choice(Rates,-1,true); baud.Text=shown.Baud.ToString(); baud.Width=96;
            foreach(var b in new[]{board,port,baud}) { b.Margin=new Thickness(3,3,3,3); tools.Children.Add(b); }
            board.ToolTip=T("Profil","Profile"); port.ToolTip="COM"; baud.ToolTip=T("Baudrate","Baud rate");
            board.SelectionChanged+=delegate {
                if(building||board.SelectedIndex<0||session!=null) return;
                cfg.Active=board.SelectedIndex; NewTerminal(); Apply(); screen.Focus();
            };
            port.DropDownOpened+=delegate { RefreshPorts(port); };
            port.SelectionChanged+=delegate {
                if(!building && session==null && port.SelectedItem!=null) { P.Port=(string)port.SelectedItem; Status(); }
            };
            baud.LostKeyboardFocus+=delegate { if(!building&&session==null) ReadBaud(); };
            connect=Btn("",Toggle); connect.MinWidth=106; tools.Children.Add(connect);
            send=Btn(T("XMODEM senden","Send XMODEM"),()=>Transfer(true),true,"\uE74A"); tools.Children.Add(send);
            receive=Btn(T("XMODEM empfangen","Receive XMODEM"),()=>Transfer(false),true,"\uE74B"); tools.Children.Add(receive);
            manage=Btn(T("Dateimanager","File manager"),ShowManager,false,"\uE8B7"); tools.Children.Add(manage);
            var clear=Btn("",Clear,false,"\uE74D"); clear.ToolTip=T("Bildschirm und Verlauf löschen","Clear screen and history"); tools.Children.Add(clear);
            var opts=Btn("",()=>Settings(0),false,"\uE713"); opts.ToolTip=T("Einstellungen","Settings"); tools.Children.Add(opts);
            DockAt(root,Band(tools,new Thickness(6,5,6,5),new Thickness(0,1,0,1)),Dock.Top);
            var foot=new DockPanel();
            var leds=Row(); rx=Label("● RX    ",13,true); tx=Label("● TX",13,true); leds.Children.Add(rx); leds.Children.Add(tx);
            DockAt(foot,leds,Dock.Right);
            state=Label("",13,true); format=Label("",13); grid=Label("",13);
            DockAt(foot,state,Dock.Left); DockAt(foot,format,Dock.Left); foot.Children.Add(grid);
            DockAt(root,Band(foot,new Thickness(11,6,11,6),new Thickness(0,1,0,0)),Dock.Bottom);
            var center=new DockPanel(); scroll=new ScrollBar {Orientation=Orientation.Vertical,SmallChange=1};
            scroll.Scroll+=delegate { screen.Scroll((int)Math.Round(scroll.Maximum-scroll.Value)); };
            DockAt(center,scroll,Dock.Right); center.Children.Add(screen); root.Children.Add(center); Content=root;
            screen.Changed=Sync; screen.Set(P,term); building=false;
            Status(); Sync();
        }
        bool ReadBaud() {
            int value;
            if(!int.TryParse(baud.Text,out value)||value<50||value>4000000) return false;
            P.Baud=value; Status(); return true;
        }
        void Sync() {
            grid.Text="    │    ANSI / VT100    │    "+term.Width+" × "+term.Height+"    │    CP437";
            scroll.Maximum=term.History.Count; scroll.ViewportSize=term.Height; scroll.LargeChange=term.Height;
            screen.Offset=Math.Min(screen.Offset,term.History.Count); scroll.Value=scroll.Maximum-screen.Offset;
        }
        void Status() {
            bool idle=session==null;
            board.IsEnabled=port.IsEnabled=baud.IsEnabled=demo.IsEnabled=idle;
            send.IsEnabled=receive.IsEnabled=upload.IsEnabled=download.IsEnabled=online && paste==null;
            manage.IsEnabled=manageItem.IsEnabled=(idle||online)&&paste==null;
            pasteItem.IsEnabled=online;
            pasteItem.Header=paste==null?T("Einfügen","Paste"):T("Einfügen abbrechen","Cancel paste");
            pasteItem.InputGestureText=paste==null?T("Strg+Umschalt+V","Ctrl+Shift+V"):"Esc";
            connect.IsEnabled=action.IsEnabled=idle||online;
            connect.Content=action.Header=idle?T("Verbinden","Connect"):T("Trennen","Disconnect");
            state.Text=online?T("●  Verbunden","●  Connected"):idle?T("●  Getrennt","●  Disconnected"):T("●  Bitte warten …","●  Please wait …");
            if(online && paste!=null) state.Text=T("●  Einfügen … (Esc)","●  Pasting … (Esc)");
            state.Foreground=online?Paint(Dark?"#61ED93":"#087D39"):TextColor;
            var p=active??P;
            string name=String.IsNullOrEmpty(p.Port)?T("Port wählen","Select port"):p.Port;
            if(idle && p.Port!="" && !port.Items.Contains(p.Port)) name+=T(" (fehlt)"," (missing)");
            if(idle && p.Port=="" && port.Items.Count==0) name=T("Kein COM-Port erkannt","No COM port detected");
            format.Text="    │    "+name+"    │    "+p.Baud+"  "+p.Format;
        }
        internal void Apply() {
            term.Limit=P.History;
            while(term.History.Count>P.History) term.History.Dequeue();
            Save(); Build(); UpdateLayout(); Fit();
        }
        void Settings(int tab) {
            new Options(cfg,session!=null,Apply,tab){Owner=this}.ShowDialog(); screen.Focus();
        }
        void Toggle() {
            if(session!=null) { online=false; session.Close(); Status(); return; }
            if(!ReadBaud()) { Warn(T("Ungültige Baudrate.","Invalid baud rate.")); return; }
            if(!Session.Names().Contains(P.Port)) { Warn(T("Bitte einen verfügbaren COM-Port wählen.","Select an available COM port.")); return; }
            Save(); active=P.Copy();
            try {
                var link=new Session(active);
                link.Data=data=>Dispatcher.Invoke(delegate {
                    if(closing||session!=link) return;
                    int old=term.History.Count;
                    term.Feed(data);
                    if(screen.Offset>0) screen.Offset+=Math.Max(0,term.History.Count-old);
                    rx.Foreground=Brushes.LimeGreen; Sync(); screen.InvalidateVisual();
                });
                link.Sent=count=>Dispatcher.BeginInvoke(new Action(delegate { tx.Foreground=Brushes.Orange; }));
                link.Opened=()=>Dispatcher.BeginInvoke(new Action(delegate {
                    if(closing || session!=link) return;
                    online=true; Clear(); Status(); screen.Focus();
                }));
                link.Ended=e=>Dispatcher.BeginInvoke(new Action(delegate {
                    if(closing || session!=link) return;
                    online=false; session=null; active=null; paste=null;
                    if(dialog!=null) dialog.Lost();
                    if(manager!=null) manager.Lost();
                    Build(); screen.Focus();
                    if(e!=null && dialog==null && manager==null) Warn(T("COM-Verbindung fehlgeschlagen. ","Serial connection failed. ")+e.Message);
                }));
                session=link; Status(); link.Start();
            } catch(Exception e) { session=null; active=null; Status(); Warn(e.Message); }
        }
        void ShowManager() {
            if(manager!=null || dialog!=null || paste!=null || (session!=null && !online)) return;
            manager=new FileManager(cfg,online?session:null,active??P){Owner=this};
            try {manager.ShowDialog();} finally {manager=null;screen.Focus();}
        }
        void Transfer(bool sending) {
            if(!online || paste!=null) return;
            if(active.Bits!=8 || active.Flow==Handshake.XOnXOff || active.Flow==Handshake.RequestToSendXOnXOff) {
                Warn(T("Für XMODEM bitte 8 Datenbits wählen und XON/XOFF deaktivieren. Danach neu verbinden.",
                    "For XMODEM, select 8 data bits, disable XON/XOFF and reconnect.")); return;
            }
            FileDialog picker=sending?(FileDialog)new OpenFileDialog():new SaveFileDialog {OverwritePrompt=true,AddExtension=false};
            picker.Title=sending?T("XMODEM senden","Send XMODEM"):T("XMODEM empfangen","Receive XMODEM");
            picker.Filter=T("Alle Dateien|*.*","All files|*.*");
            if(picker.ShowDialog(this)!=true || !online) return;
            var options=active.Copy(); options.Mode=P.Mode; options.Seconds=P.Seconds; options.Attempts=P.Attempts;
            dialog=new TransferDialog(cfg,options,sending,picker.FileName){Owner=this};
            dialog.Start(session); dialog.ShowDialog(); dialog=null; screen.Focus();
        }
        void Write(string s,bool echo) {
            if(!online||dialog!=null||manager!=null||s.Length==0||(paste!=null && echo)) return;
            if(screen.Offset!=0) screen.Scroll(0);
            byte[] data=Terminal.OEM.GetBytes(s); session.Enqueue(data);
            if(P.Echo && echo) { term.Feed(data); Sync(); screen.InvalidateVisual(); }
        }
        void Copy() {
            try { Clipboard.SetText(screen.Selection()); } catch(Exception e) { Warn(e.Message); }
            screen.Focus();
        }
        void Paste() {
            if(!online || dialog!=null || paste!=null) return;
            string text;
            try { text=PasteJob.Normalize(Clipboard.GetText(),EnterText()); }
            catch(Exception e) { Warn(e.Message); return; }
            screen.Focus();
            if(text.Length==0) return;
            if(P.PasteCharDelayMs==0 && P.PasteLineDelayMs==0) { Write(text,true); return; }
            if(screen.Offset!=0) screen.Scroll(0);
            var job=new PasteJob(text,P);
            paste=job; Status();
            session.Paste(job,data=>Dispatcher.Invoke(delegate {
                if(closing || paste!=job) return;
                term.Feed(data); Sync(); screen.InvalidateVisual();
            }),()=>Dispatcher.BeginInvoke(new Action(delegate {
                if(closing || paste!=job) return;
                paste=null; Status();
            })));
        }
        string EnterText() { return new[]{"\r","\n","\r\n"}[P.Enter]; }
        void Full() {
            if(!full) { previous=WindowState; WindowState=WindowState.Normal; WindowStyle=WindowStyle.None; WindowState=WindowState.Maximized; }
            else { WindowState=WindowState.Normal; WindowStyle=WindowStyle.SingleBorderWindow; WindowState=previous; }
            full=!full;
        }
        void Clear() { term.Reset(); screen.Scroll(0); screen.Focus(); }
        public void Demo() {
            if(session!=null) return;
            Clear();
            term.Write("  "+Product.Name+"   /   "+T("Offline-Testbild","Offline test screen")+"   /   CP437 + ANSI\r\n\r\n");
            term.Write("  ┌─────┬─────┐    ╔═════╦═════╗    ╔═════╤═════╗\r\n"+
                       "  │  A  │  B  │    ║  A  ║  B  ║    ║  A  │  B  ║\r\n"+
                       "  ├─────┼─────┤    ╠═════╬═════╣    ╟─────┼─────╢\r\n"+
                       "  │  C  │  D  │    ║  C  ║  D  ║    ║  C  │  D  ║\r\n"+
                       "  └─────┴─────┘    ╚═════╩═════╝    ╚═════╧═════╝\r\n\r\n  ");
            term.Feed(Enumerable.Range(176,48).Select(n=>(byte)n).ToArray());
            term.Write("\r\n\r\n  ANSI  ");
            for(int i=0;i<16;i++) term.Write("\x1b["+(i<8?40+i:92+i)+"m   ");
            term.Write("\x1b[0m\r\n\r\n  \x1b[1m"+T("Fett","Bold")+"\x1b[0m   \x1b[4m"+T("Unterstrichen","Underline")+"\x1b[0m   \x1b[7m "+T("Invers","Inverse")+" \x1b[0m   ÄÖÜ äöü ß\r\n\r\n");
            term.Write("  DEC   \x1b(0lqqqwqqqk\x1b(B\r\n        \x1b(0tqqqnqqqu\x1b(B\r\n        \x1b(0mqqqvqqqj\x1b(B\r\n\r\n");
            Sync(); screen.InvalidateVisual();
        }
        protected override void OnPreviewKeyDown(KeyEventArgs e) {
            base.OnPreviewKeyDown(e);
            var mod=Keyboard.Modifiers; var k=e.Key;
            if(paste!=null && k==Key.Escape) { paste.Cancelled=true; e.Handled=true; return; }
            if(k==Key.F11) { Full(); e.Handled=true; return; }
            if(!screen.IsKeyboardFocused) return;
            if(mod==(ModifierKeys.Control|ModifierKeys.Shift)) {
                if(k==Key.C) { Copy(); e.Handled=true; return; }
                if(k==Key.V) { Paste(); e.Handled=true; return; }
            }
            if(mod==ModifierKeys.Shift && (k==Key.PageUp||k==Key.PageDown)) {
                screen.Scroll(screen.Offset+(k==Key.PageUp?1:-1)*term.Height); e.Handled=true; return;
            }
            string text=null;
            if(mod==ModifierKeys.Control && k>=Key.A && k<=Key.Z) text=((char)(1+(int)k-(int)Key.A)).ToString();
            if(mod==ModifierKeys.Control && k==Key.Space) text="\0";
            if(mod==ModifierKeys.None) {
                string prefix=term.AppKeys?"\x1bO":"\x1b[";
                switch(k) {
                    case Key.Return: text=EnterText(); break;
                    case Key.Tab: text="\t"; break;
                    case Key.Escape: text="\x1b"; break;
                    case Key.Back: text=P.Del?"\x7f":"\b"; break;
                    case Key.Up: text=prefix+"A"; break;
                    case Key.Down: text=prefix+"B"; break;
                    case Key.Right: text=prefix+"C"; break;
                    case Key.Left: text=prefix+"D"; break;
                    case Key.Home: text=prefix+"H"; break;
                    case Key.End: text=prefix+"F"; break;
                    case Key.Insert: text="\x1b[2~"; break;
                    case Key.Delete: text="\x1b[3~"; break;
                    case Key.PageUp: text="\x1b[5~"; break;
                    case Key.PageDown: text="\x1b[6~"; break;
                }
                if(k>=Key.F1&&k<=Key.F12) text="\x1b"+new[]{"OP","OQ","OR","OS","[15~","[17~","[18~","[19~","[20~","[21~","[23~","[24~"}[(int)k-(int)Key.F1];
            }
            if(text!=null) { Write(text,true); e.Handled=true; }
        }
        protected override void OnTextInput(TextCompositionEventArgs e) {
            if(screen.IsKeyboardFocused && e.Text.Length!=0) { Write(e.Text,true); e.Handled=true; }
            base.OnTextInput(e);
        }
    }

    static class Program {
        [STAThread] public static void Main(string[] args) {
            var app=new Application();
            Config config;
            try { config=Config.Read(args.Contains("--user")); }
            catch(Exception e) {
                MessageBox.Show(new Config().T("Fehler beim Lesen der Profile. ","Unable to read profiles. ")+e.Message,Product.Name);
                return;
            }
            var window=new MainWindow(config,config.Save);
            if(args.Contains("--demo")) window.Loaded+=delegate { window.Demo(); };
            app.Run(window);
        }
    }
}
