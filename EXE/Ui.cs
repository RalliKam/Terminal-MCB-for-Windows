using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using Microsoft.Win32;

namespace Mbc {
    class Ui : Window {
        protected readonly Config cfg;
        protected string T(string de,string en) { return cfg.T(de,en); }
        protected Brush Surface,PanelColor,TextColor,Edge,Blue;
        protected bool Dark;
        protected static Brush Paint(string hex) {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b;
        }
        protected void Theme() {
            Dark=cfg.Theme==2;
            if(cfg.Theme==0) {
                try { Dark=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0; }
                catch { Dark=false; }
            }
            Surface=Paint(Dark?"#202327":"#FFFFFF"); PanelColor=Paint(Dark?"#2D3138":"#F5F6F8");
            TextColor=Paint(Dark?"#F5F6F8":"#17202C"); Edge=Paint(Dark?"#515660":"#D7DADF"); Blue=Paint("#0866C5");
            Background=Surface; Foreground=TextColor;
        }
        public Ui(Config config) {
            cfg=config; FontFamily=new FontFamily("Segoe UI"); FontSize=14; UseLayoutRounding=true;
            WindowStartupLocation=WindowStartupLocation.CenterOwner; Theme();
        }
        protected TextBlock Label(string s,double size=14,bool strong=false) {
            return new TextBlock {Text=s,FontSize=size,Foreground=TextColor,VerticalAlignment=VerticalAlignment.Center,
                FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal};
        }
        protected StackPanel Row() { return new StackPanel {Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center}; }
        protected Border Band(UIElement child,Thickness pad,Thickness border) {
            return new Border {Child=child,Background=PanelColor,Padding=pad,BorderBrush=Edge,BorderThickness=border};
        }
        protected void DockAt(DockPanel p,UIElement child,Dock where) { DockPanel.SetDock(child,where); p.Children.Add(child); }
        protected ComboBox Choice(string[] choices,int index,bool edit=false) {
            var b=new ComboBox { ItemsSource=choices, SelectedIndex=index,IsEditable=edit,Height=32,Padding=new Thickness(8,4,4,4),
                VerticalContentAlignment=VerticalAlignment.Center,Foreground=Brushes.Black, Background=Brushes.White,
                BorderBrush=Edge,MinWidth=74 };
            return b;
        }
        protected TextBox Field(object value) {
            return new TextBox{Text=value.ToString(),VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(7,2,7,2),
                Height=32,Foreground=Brushes.Black,Background=Brushes.White,BorderBrush=Brushes.Silver};
        }
        static readonly ControlTemplate TemplateButton=(ControlTemplate)XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
              <Border Name='Chrome' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                BorderThickness='1' CornerRadius='4' Padding='{TemplateBinding Padding}'>
                <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/></Border>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Chrome' Property='BorderBrush' Value='#419CF9'/><Setter TargetName='Chrome' Property='Opacity' Value='.83'/></Trigger>
                <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Chrome' Property='BorderBrush' Value='#36AAFF'/></Trigger>
                <Trigger Property='IsPressed' Value='True'><Setter TargetName='Chrome' Property='Opacity' Value='.6'/></Trigger>
                <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Chrome' Property='Opacity' Value='.52'/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate>");
        protected Button Btn(string name, Action action,bool primary=false,string symbol=null) {
            var button=new Button{ Template=TemplateButton,Height=33,Padding=new Thickness(11,2,11,2),Margin=new Thickness(3,0,3,0),
                Foreground=primary?Brushes.White:TextColor,Background=primary?Blue:Surface,BorderBrush=primary?Blue:Edge,Content=name };
            if(symbol!=null) {
                var r=Row();
                r.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=symbol,FontSize=16,VerticalAlignment=VerticalAlignment.Center});
                if(name!="") r.Children.Add(new TextBlock{Text=name,Margin=new Thickness(7,0,0,0)});
                button.Content=r;
            }
            button.Click+=delegate { action(); };
            return button;
        }
        protected void Warn(string msg) { MessageBox.Show(this,msg,Product.Name,MessageBoxButton.OK,MessageBoxImage.Warning); }
        protected static string[] Rates={"300","1200","2400","4800","9600","19200","38400","57600","115200","230400","460800","921600"};
        protected ComboBox Ports(string name) {
            var names=Session.Names();
            var box=Choice(names,Array.IndexOf(names,name),true);
            box.Text=name==""?PortHint(names.Length):name; box.IsReadOnly=true;
            return box;
        }
        string PortHint(int count) {
            return count==0?T("Kein Port","No port"):T("Port wählen","Select port");
        }
        protected static string PortName(ComboBox box) {
            return box.Text.StartsWith("COM",StringComparison.OrdinalIgnoreCase)?box.Text:"";
        }
        protected void RefreshPorts(ComboBox box) {
            string name=PortName(box); string[] names=Session.Names();
            if(!System.Linq.Enumerable.SequenceEqual(names,(string[])box.ItemsSource)) box.ItemsSource=names;
            box.Text=name==""?PortHint(names.Length):name;
        }
    }
}
