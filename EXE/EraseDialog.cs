using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mbc {
    sealed class EraseDialog : Ui {
        readonly TextBox input;
        readonly CheckBox backup;
        readonly Button confirm;
        public bool WithBackup {get {return backup.IsChecked==true;}}
        public string Confirmation {get {return input.Text;}}
        string FileCount(int n) {return n.ToString("N0")+" "+(n==1?T("Datei","file"):T("Dateien","files"));}

        public EraseDialog(Config config,FileBatch plan) : base(config) {
            bool all=plan.Mode==SendMode.EmptyDrive;
            Title=all?T("Laufwerk leeren","Empty drive"):T("Userbereich ersetzen","Replace user area");
            Width=530;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;
            var panel=new StackPanel{Margin=new Thickness(22)};
            var warning=Label(all?T("Alle Dateien auf "+plan.Drive+" löschen?","Delete all files on "+plan.Drive+"?"):
                T("Alle Dateien in User "+plan.Area+" ersetzen?","Replace all files in user "+plan.Area+"?"),21,true);
            warning.Foreground=Paint(Dark?"#FF9696":"#AE222B");
            panel.Children.Add(warning);
            var consequences=Label(all?T("Alle 16 Userbereiche werden geleert. Dieser Vorgang lässt sich nicht rückgängig machen.",
                "All 16 user areas will be emptied. This cannot be undone."):
                T("Zuerst werden alle Dateien in diesem Userbereich gelöscht. Danach werden nur die ausgewählten Dateien übertragen.",
                  "All files in this user area will be deleted first. Only the selected files will then be uploaded."));
            consequences.TextWrapping=TextWrapping.Wrap; consequences.Margin=new Thickness(0,8,0,14);
            panel.Children.Add(consequences);
            var details=new StackPanel();
            details.Children.Add(Label("CP/M "+plan.Version+"     ·     "+T("Laufwerk ","Drive ")+plan.Drive+"     ·     User "+(all?"0–15":plan.Area.ToString()),16,true));
            details.Children.Add(Label(FileCount(plan.Count)+"   ·   "+plan.Used.ToString("N0")+T(" Byte belegt"," bytes allocated")));
            if(!all) details.Children.Add(Label(T("Anschließend senden   ","Then upload   ")+FileCount(plan.Incoming)));
            panel.Children.Add(Band(details,new Thickness(12),new Thickness(1)));
            backup=new CheckBox { Content=T("Vorher das gesamte Laufwerk als ZIP sichern","Back up the entire drive to ZIP first"),
                Foreground=TextColor,IsChecked=true,Margin=new Thickness(0,16,0,12),Visibility=plan.Count==0?Visibility.Collapsed:Visibility.Visible };
            panel.Children.Add(backup);
            panel.Children.Add(Label(T("Zur Bestätigung exakt eingeben","To confirm, type exactly")));
            var phrase=Label(plan.Challenge,17,true);phrase.FontFamily=new FontFamily("Consolas");phrase.Margin=new Thickness(0,5,0,5);
            panel.Children.Add(phrase);
            input=Field("");panel.Children.Add(input);
            var actions=Row();actions.HorizontalAlignment=HorizontalAlignment.Right;actions.Margin=new Thickness(0,18,0,0);
            var cancel=Btn(T("Abbrechen","Cancel"),delegate {DialogResult=false;});cancel.IsCancel=true;
            confirm=Btn(Title,delegate {DialogResult=true;},true);
            confirm.Background=Paint("#717781");confirm.IsEnabled=false;
            input.TextChanged+=delegate {
                confirm.IsEnabled=plan.Disk!=0&&input.Text==plan.Challenge;
                confirm.Background=Paint(confirm.IsEnabled?"#B22632":"#717781");
            };
            actions.Children.Add(cancel);actions.Children.Add(confirm);
            panel.Children.Add(actions);Content=new Border{Background=Surface,Child=panel};
            Loaded+=delegate {input.Focus();};
        }
    }
}
