using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace Mbc {
    // Keep the native WPF list's keyboard navigation, selection and virtualization.
    // CP/M filenames use the ASCII subset of the terminal's CP437 character set.
    sealed class CpmDisplay {
        static readonly Brush Green=new SolidColorBrush(Color.FromRgb(80,255,88));
        static readonly Brush Line=new SolidColorBrush(Color.FromRgb(33,130,54));
        readonly FontFamily font;
        public readonly ListView List;
        public readonly TextBlock Hint;

        static readonly DataTemplate Row=(DataTemplate)XamlReader.Parse(
            @"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
                <DockPanel Margin='8,3'>
                    <TextBlock DockPanel.Dock='Right' Text='{Binding Flags}' Width='104' Margin='14,0,0,0'/>
                    <TextBlock DockPanel.Dock='Right' Text='{Binding DisplaySize}' Width='108' TextAlignment='Right'/>
                    <TextBlock Text='{Binding Name}' TextTrimming='CharacterEllipsis' ToolTip='{Binding Name}'/>
                </DockPanel>
              </DataTemplate>");
        static readonly ControlTemplate Item=(ControlTemplate)XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ListViewItem'>
                <Border Name='Line' Background='Black'><ContentPresenter/></Border>
                <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='Line' Property='Background' Value='#103A19'/>
                    </Trigger>
                    <Trigger Property='IsSelected' Value='True'>
                        <Setter TargetName='Line' Property='Background' Value='#50FF58'/>
                        <Setter Property='Foreground' Value='Black'/>
                    </Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>");
        static readonly ControlTemplate Selector=(ControlTemplate)XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBox'>
                <Grid>
                  <Border Name='Frame' Background='Black' BorderThickness='1' BorderBrush='#218236'>
                    <DockPanel Margin='8,0'>
                      <Path DockPanel.Dock='Right' Data='M0,0 L4,4 L8,0' Stroke='#50FF58' VerticalAlignment='Center'/>
                      <ContentPresenter VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}'/>
                    </DockPanel>
                  </Border>
                  <ToggleButton Focusable='False' ClickMode='Press' Opacity='0'
                      IsChecked='{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'/>
                  <Popup Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}'>
                    <Border Background='Black' BorderBrush='#50FF58' BorderThickness='1'
                            MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
                      <ScrollViewer CanContentScroll='True'><ItemsPresenter/></ScrollViewer>
                    </Border>
                  </Popup>
                </Grid>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#50FF58'/></Trigger>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#50FF58'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>");
        static readonly ControlTemplate ChoiceItem=(ControlTemplate)XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBoxItem'>
                <Border Name='Cell' Background='Black' Padding='8,4'><ContentPresenter/></Border>
                <ControlTemplate.Triggers>
                    <Trigger Property='IsHighlighted' Value='True'>
                        <Setter TargetName='Cell' Property='Background' Value='#50FF58'/>
                        <Setter Property='Foreground' Value='Black'/>
                    </Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>");

        public CpmDisplay(Profile profile) {
            font=new FontFamily(profile.Font);
            List=new ListView {Background=Brushes.Black,Foreground=Green,FontFamily=font,BorderThickness=new Thickness(0),
                FontSize=Math.Max(14,Math.Min(18,profile.PointSize)),ItemTemplate=Row,SelectionMode=SelectionMode.Extended};
            TextOptions.SetTextFormattingMode(List,TextFormattingMode.Ideal);
            ScrollViewer.SetHorizontalScrollBarVisibility(List,ScrollBarVisibility.Disabled);
            var style=new Style(typeof(ListViewItem));
            style.Setters.Add(new Setter(Control.TemplateProperty,Item));
            style.Setters.Add(new Setter(Control.ForegroundProperty,Green));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
            List.ItemContainerStyle=style;
            Hint=Caption("",List.FontSize);
            Hint.IsHitTestVisible=false;
            Hint.VerticalAlignment=VerticalAlignment.Top;
            Hint.Margin=new Thickness(8,6,0,0);
        }
        TextBlock Caption(string s,double size) {
            return new TextBlock{Text=s,Foreground=Green,FontFamily=font,FontSize=size,VerticalAlignment=VerticalAlignment.Center};
        }
        public void Install(DockPanel pane,TextBlock title,StackPanel selector,ComboBox drive,ComboBox user,Button[] buttons,
                            TextBlock counts,string filename,string attributes) {
            var card=(Border)pane.Parent;
            card.Background=Brushes.Black; card.BorderBrush=Line;
            title.FontFamily=font; title.Foreground=Green;
            counts.Foreground=Green; counts.FontFamily=font; counts.FontSize=14;
            foreach(var button in buttons) {
                button.FontFamily=font; button.Background=Brushes.Black; button.Foreground=Green;
                button.BorderBrush=Line; button.Padding=new Thickness(8,2,8,2);
            }
            foreach(var item in selector.Children) {
                var label=item as TextBlock;
                if(label!=null) {label.FontFamily=font;label.Foreground=Green;label.FontSize=15;}
            }
            var choices=new Style(typeof(ComboBoxItem));
            choices.Setters.Add(new Setter(Control.TemplateProperty,ChoiceItem));
            choices.Setters.Add(new Setter(Control.ForegroundProperty,Green));
            choices.Setters.Add(new Setter(Control.FontFamilyProperty,font));
            foreach(var box in new[]{drive,user}) {
                box.FontFamily=font; box.Foreground=Green; box.FontSize=16;
                box.Template=Selector; box.ItemContainerStyle=choices;
            }
            var fields=new DockPanel{Margin=new Thickness(8,5,8,5)};
            List.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler(delegate(object sender,ScrollChangedEventArgs args) {
                var viewer=args.OriginalSource as ScrollViewer;
                if(viewer!=null) fields.Margin=new Thickness(8,5,8+(viewer.ComputedVerticalScrollBarVisibility==Visibility.Visible?SystemParameters.VerticalScrollBarWidth:0),5);
            }));
            var attr=Caption(attributes,15);attr.Width=104;attr.Margin=new Thickness(14,0,0,0);
            var bytes=Caption("BYTES",15);bytes.Width=108;bytes.TextAlignment=TextAlignment.Right;
            DockPanel.SetDock(attr,Dock.Right);DockPanel.SetDock(bytes,Dock.Right);
            fields.Children.Add(attr);fields.Children.Add(bytes);fields.Children.Add(Caption(filename,15));
            var bar=new Border{Child=fields,Margin=new Thickness(0,10,0,0),BorderBrush=Line,BorderThickness=new Thickness(0,1,0,1)};
            DockPanel.SetDock(bar,Dock.Top);pane.Children.Add(bar);
            var content=new Grid();
            content.Children.Add(List);content.Children.Add(Hint);
            pane.Children.Add(content);
        }
    }
}
