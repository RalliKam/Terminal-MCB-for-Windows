using System;
using System.Linq;
using System.IO.Ports;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;

namespace Mbc {
    sealed class Options : Ui {
        readonly bool locked;
        readonly Action apply;
        readonly List<Action> read=new List<Action>();
        StackPanel page;
        Profile draft;
        int language,theme,tab;
        string error;
        public Options(Config settings,bool connected,Action commit,int initial) : base(settings) {
            locked=connected; apply=commit; tab=initial;
            Width=730; Height=Math.Min(640,SystemParameters.WorkArea.Height-20);
            MinWidth=590; MinHeight=390;
            Build();
        }
        void Build() {
            Theme(); read.Clear(); draft=cfg.Current.Copy(); language=cfg.German?0:1; theme=cfg.Theme;
            Title=Product.Name+" – "+T("Einstellungen","Settings");
            var root=new DockPanel {Background=Surface};
            var actions=Row(); actions.HorizontalAlignment=HorizontalAlignment.Right;
            var ok=Btn("OK",delegate { Commit(true); },true); ok.Width=94;
            var cancel=Btn(T("Abbrechen","Cancel"),Close); cancel.IsCancel=true;
            actions.Children.Add(ok); actions.Children.Add(cancel);
            actions.Children.Add(Btn(T("Übernehmen","Apply"),delegate { Commit(false); }));
            DockAt(root,Band(actions,new Thickness(12),new Thickness(0,1,0,0)),Dock.Bottom);
            var side=new StackPanel{Width=166};
            var pages=new Grid(); var buttons=new List<Button>();
            var names=new[]{T("Verbindung","Connection"),"Terminal",T("Darstellung","Appearance"),T("Tastatur","Keyboard"),"XMODEM",T("Sprache","Language")};
            string[] icons={"\uE968","\uE756","\uE7F4","\uE765","\uE8CB","\uE774"};
            Action<int> show=delegate(int n) {
                tab=n;
                for(int j=0;j<buttons.Count;j++) {
                    buttons[j].Background=j==n?Blue:PanelColor; buttons[j].Foreground=j==n?Brushes.White:TextColor;
                    pages.Children[j].Visibility=j==n?Visibility.Visible:Visibility.Collapsed;
                }
            };
            for(int i=0;i<names.Length;i++) {
                int n=i;
                var b=Btn(names[i],delegate { show(n); },false,icons[i]); b.Margin=new Thickness(3,3,3,3); b.Height=40;
                buttons.Add(b); side.Children.Add(b);
                page=new StackPanel{Margin=new Thickness(24,18,24,16)};
                pages.Children.Add(new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
                var title=Label(i==0?T("Serielle Verbindung","Serial connection"):names[i],22,true);
                title.Margin=new Thickness(0,0,0,14); page.Children.Add(title);
                if(i==0) Connection();
                if(i==1) TerminalOptions();
                if(i==2) Appearance();
                if(i==3) KeyboardOptions();
                if(i==4) Transfer();
                if(i==5) {
                    Pick(T("Sprache","Language"),new[]{"Deutsch","English"},language,v=>language=v);
                    Note(T("Die Sprache der Anwendung lässt sich ohne Neustart wechseln.","Switch the application language without restarting."));
                }
            }
            show(tab); DockAt(root,Band(side,new Thickness(7,14,7,0),new Thickness(0,0,1,0)),Dock.Left);
            root.Children.Add(pages); Content=root;
        }
        void Commit(bool close) {
            try {
                error="";
                foreach(var f in read) f();
                draft.Validate();
            } catch(FormatException) { Warn(T("Bitte Eingabe prüfen. ","Check this setting. ")+error); return; }
            cfg.Boards[cfg.Active]=draft; cfg.German=language==0; cfg.Theme=theme;
            apply();
            if(close) Close(); else Build();
        }
        void Add(string name,FrameworkElement field) {
            var line=new DockPanel {Margin=new Thickness(0,4,0,4)};
            var label=Label(name); label.Width=172;
            DockAt(line,label,Dock.Left); line.Children.Add(field); page.Children.Add(line);
        }
        void Note(string s) {
            var text=Label(s,13); text.TextWrapping=TextWrapping.Wrap; text.Opacity=.82;
            text.Margin=new Thickness(0,12,0,4); page.Children.Add(text);
        }
        ComboBox Pick(string name,string[] items,int selected,Action<int> update) {
            var box=Choice(items,selected); Add(name,box);
            read.Add(delegate { update(box.SelectedIndex); }); return box;
        }
        void Number(string name,int current,int min,int max,Action<int> update) {
            var field=Field(current); Add(name,field);
            read.Add(delegate {
                int n;
                if(!int.TryParse(field.Text,out n)||n<min||n>max) { error=name+" ("+min+"–"+max+")"; throw new FormatException(); }
                update(n);
            });
        }
        CheckBox Tick(string label,bool value,Action<bool> update) {
            var box=new CheckBox { Content=label,IsChecked=value,Foreground=TextColor,Margin=new Thickness(0,8,0,5),VerticalContentAlignment=VerticalAlignment.Center };
            read.Add(delegate { update(box.IsChecked==true); }); return box;
        }
        void Connection() {
            Add(T("Profil","Profile"),Label(draft.Name,15,true));
            var port=Ports(draft.Port); var row=new DockPanel();
            var refresh=Btn("",delegate { RefreshPorts(port); },false,"\uE72C");
            refresh.ToolTip=T("Ports aktualisieren","Refresh ports");
            DockAt(row,refresh,Dock.Right); row.Children.Add(port); Add(T("COM-Port","COM port"),row);
            var baud=Choice(Rates,-1,true); baud.Text=draft.Baud.ToString(); Add(T("Baudrate","Baud rate"),baud);
            read.Add(delegate {
                draft.Port=PortName(port);
                if(!int.TryParse(baud.Text,out draft.Baud)||draft.Baud<50||draft.Baud>4000000) { error=T("Baudrate","Baud rate"); throw new FormatException(); }
            });
            Pick(T("Datenbits","Data bits"),new[]{"5","6","7","8"},draft.Bits-5,n=>draft.Bits=n+5);
            Pick(T("Parität","Parity"),new[]{T("Keine","None"),T("Ungerade","Odd"),T("Gerade","Even"),"Mark","Space"},(int)draft.Parity,n=>draft.Parity=(Parity)n);
            Pick(T("Stoppbits","Stop bits"),new[]{"1","2",T("1,5","1.5")},(int)draft.Stop-1,n=>draft.Stop=(StopBits)(n+1));
            var flow=Pick(T("Flusssteuerung","Flow control"),new[]{T("Keine","None"),"XON/XOFF","RTS/CTS","RTS/CTS + XON/XOFF"},(int)draft.Flow,n=>draft.Flow=(Handshake)n);
            var flags=Row(); var dtr=Tick("DTR",draft.Dtr,v=>draft.Dtr=v); dtr.Width=105;
            var rts=Tick("RTS",draft.Rts,v=>draft.Rts=v); flags.Children.Add(dtr); flags.Children.Add(rts); Add("",flags);
            rts.IsEnabled=flow.SelectedIndex<2; flow.SelectionChanged+=delegate { rts.IsEnabled=flow.SelectedIndex<2; };
            if(locked) Note(T("Serielle Änderungen gelten ab der nächsten Verbindung.","Serial changes take effect on the next connection."));
        }
        void TerminalOptions() {
            Add(T("Emulation","Emulation"),Label("ANSI / VT100"));
            Add(T("Zeichensatz","Character set"),Label("IBM CP437 + DEC Graphics"));
            var preset=Choice(new[]{"80 × 24","80 × 25","132 × 43",T("Eigene Größe","Custom size")},3);
            var cols=Field(draft.Columns); var rows=Field(draft.Rows);
            Add(T("Voreinstellung","Preset"),preset);
            Add(T("Spalten","Columns"),cols); Add(T("Zeilen","Rows"),rows);
            Action sync=delegate {
                string key=cols.Text+" × "+rows.Text;
                int idx=preset.Items.IndexOf(key); preset.SelectedIndex=idx<0?3:idx;
            };
            sync();
            bool changing=false;
            cols.TextChanged+=delegate { if(!changing) sync(); }; rows.TextChanged+=delegate { if(!changing) sync(); };
            preset.SelectionChanged+=delegate {
                int i=preset.SelectedIndex; if(i<0||i>2) return;
                changing=true; cols.Text=i==2?"132":"80"; rows.Text=new[]{"24","25","43"}[i]; changing=false;
            };
            read.Add(delegate {
                if(!int.TryParse(cols.Text,out draft.Columns)||!int.TryParse(rows.Text,out draft.Rows)||
                    draft.Columns<10||draft.Columns>300||draft.Rows<4||draft.Rows>150) {
                    error="10–300 × 4–150"; throw new FormatException();
                }
            });
            Pick(T("Fenstergröße","Resizing"),new[]{T("Schrift anpassen","Fit font to window"),T("Zellzahl anpassen","Adjust grid size"),T("Fenster an Raster anpassen","Fit window to grid")},draft.Resize,n=>draft.Resize=n);
            Number(T("Verlauf in Zeilen","History lines"),draft.History,0,100000,n=>draft.History=n);
        }
        void Appearance() {
            Pick(T("Oberfläche","Theme"),new[]{"Windows",T("Hell","Light"),T("Dunkel","Dark")},theme,n=>theme=n);
            var fonts=Fonts.SystemFontFamilies.Where(f=>{
                GlyphTypeface face;
                return new Typeface(f,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out face)
                    && face.CharacterToGlyphMap.ContainsKey(77) && face.CharacterToGlyphMap.ContainsKey(105)
                    && face.AdvanceWidths[face.CharacterToGlyphMap[77]]==face.AdvanceWidths[face.CharacterToGlyphMap[105]];
            }).Select(f=>f.Source).Concat(new[]{draft.Font}).Distinct().OrderBy(s=>s).ToArray();
            Pick(T("Schriftart","Font"),fonts,Array.IndexOf(fonts,draft.Font),n=>draft.Font=fonts[n]);
            Number(T("Schriftgröße (DIP)","Font size (DIP)"),draft.PointSize,8,60,n=>draft.PointSize=n);
            Note(T("Bei automatischer Schriftanpassung bestimmt die Fenstergröße die Schriftgröße.","When fitting the font to the window, the window determines the font size."));
            string[] names={T("Grün","Green"),"Tera Term",T("Bernstein","Amber"),T("Weiß","White"),"DOS",T("Papier","Paper"),T("Eigene Farben","Custom")};
            string[][] presets={
                new[]{"#50FF58","#FFFF00","#000000"},
                new[]{"#FFFFFF","#FFFF00","#000000"},
                new[]{"#FFB42D","#FFB42D","#000000"},
                new[]{"#F2F2F2","#F2F2F2","#000000"},
                new[]{"#CBCBCB","#CBCBCB","#000080"},
                new[]{"#111111","#111111","#FFFFFF"}
            };
            int current=Array.FindIndex(presets,colors=>colors.SequenceEqual(
                new[]{draft.Ink,draft.BoldInk,draft.Paper},StringComparer.OrdinalIgnoreCase));
            var schemes=Choice(names,current<0?presets.Length:current);
            Add(T("Farbvorlage","Color preset"),schemes);
            var ink=ColorField(T("Textfarbe","Text color"),draft.Ink);
            var strong=ColorField(T("Fettschrift (ANSI 1)","Bold text (ANSI 1)"),draft.BoldInk);
            var paper=ColorField(T("Hintergrund","Background"),draft.Paper);
            bool picking=false;
            foreach(var field in new[]{ink,strong,paper})
                field.TextChanged+=delegate { if(!picking) schemes.SelectedIndex=presets.Length; };
            schemes.SelectionChanged+=delegate {
                int i=schemes.SelectedIndex;
                if(i<0||i>=presets.Length) return;
                picking=true;
                ink.Text=presets[i][0]; strong.Text=presets[i][1]; paper.Text=presets[i][2];
                picking=false;
            };
            read.Add(delegate {
                if(!Profile.ColorOk(ink.Text)||!Profile.ColorOk(strong.Text)||!Profile.ColorOk(paper.Text)||
                    String.Equals(ink.Text,paper.Text,StringComparison.OrdinalIgnoreCase)||
                    String.Equals(strong.Text,paper.Text,StringComparison.OrdinalIgnoreCase)) {
                    error=T("Farben als #RRGGBB eingeben. Beide Textfarben müssen sich vom Hintergrund unterscheiden.",
                        "Enter colors as #RRGGBB. Both text colors must differ from the background."); throw new FormatException();
                }
                draft.Ink=ink.Text; draft.BoldInk=strong.Text; draft.Paper=paper.Text;
            });
            Pick("Cursor",new[]{T("Block","Block"),T("Unterstrich","Underline"),T("Strich","Bar")},draft.Cursor,n=>draft.Cursor=n);
            page.Children.Add(Tick(T("Blinkender Cursor","Blinking cursor"),draft.Blink,b=>draft.Blink=b));
        }
        TextBox ColorField(string name,string value) {
            var box=Field(value); var panel=new DockPanel(); var swatch=new Border{Width=38,Height=20,Background=Paint(value)};
            var change=Btn("",delegate {
                using(var dialog=new System.Windows.Forms.ColorDialog()) {
                    dialog.FullOpen=true;
                    if(Profile.ColorOk(box.Text)) dialog.Color=System.Drawing.ColorTranslator.FromHtml(box.Text);
                    if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK) box.Text="#"+(dialog.Color.ToArgb()&0xffffff).ToString("X6");
                }
            });
            box.TextChanged+=delegate { if(Profile.ColorOk(box.Text)) swatch.Background=Paint(box.Text); };
            change.Content=swatch; change.ToolTip=name; DockAt(panel,change,Dock.Right); panel.Children.Add(box); Add(name,panel); return box;
        }
        void KeyboardOptions() {
            Pick("Enter",new[]{"CR","LF","CR + LF"},draft.Enter,n=>draft.Enter=n);
            Pick(T("Rücktaste","Backspace"),new[]{"BS (08)","DEL (7F)"},draft.Del?1:0,n=>draft.Del=n==1);
            page.Children.Add(Tick(T("Lokales Echo","Local echo"),draft.Echo,v=>draft.Echo=v));
            var heading=Label(T("Pausen beim Einfügen","Paste delays"),16,true);
            heading.Margin=new Thickness(0,17,0,6); page.Children.Add(heading);
            Number(T("Nach Zeichen (ms)","After character (ms)"),draft.PasteCharDelayMs,0,Profile.MaxPasteDelayMs,n=>draft.PasteCharDelayMs=n);
            Number(T("Nach Zeile (ms)","After line (ms)"),draft.PasteLineDelayMs,0,Profile.MaxPasteDelayMs,n=>draft.PasteLineDelayMs=n);
            Note(T("0 ms schaltet die jeweilige Pause aus. Die Zeilenpause gilt zusätzlich, bei CR + LF nur einmal. Esc bricht das Einfügen ab.",
                   "Set either delay to 0 ms to turn it off. The line delay is added once per line break, including CR + LF. Press Esc to stop pasting."));
            Note(T("Strg+C erreicht das Board.\nStrg+Umschalt+C kopiert die Auswahl oder den Bildschirm.\nStrg+Umschalt+V fügt Text ein.",
                "Ctrl+C is sent to the board.\nCtrl+Shift+C copies the selection or screen.\nCtrl+Shift+V pastes text."));
        }
        void Transfer() {
            Pick(T("Verfahren","Mode"),new[]{T("Automatisch","Automatic"),T("Prüfsumme","Checksum"),"CRC-16","1K / CRC-16"},draft.Mode,n=>draft.Mode=n);
            Number(T("Zeitlimit (s)","Timeout (s)"),draft.Seconds,1,60,n=>draft.Seconds=n);
            Number(T("Wiederholungen","Retries"),draft.Attempts,3,50,n=>draft.Attempts=n);
            Note(T("Automatik sendet mit 128-Byte-Blöcken. Für 1K muss die Gegenstelle diese Blockgröße unterstützen. Empfangene Füllbytes bleiben erhalten.",
                   "Automatic mode sends 128-byte blocks. Use 1K only with compatible peers. Received padding is preserved."));
        }
    }
}
