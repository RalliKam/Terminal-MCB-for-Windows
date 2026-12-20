using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Globalization;

namespace Mbc {
    sealed class Screen : FrameworkElement {
        public Terminal Term;
        public Profile P;
        public int Offset;
        public bool Phase=true;
        public Action Changed;
        public double CW, CH;
        public double NaturalWidth { get { return Math.Ceiling(P.Columns*P.PointSize*.56)+16; } }
        public double NaturalHeight { get { return Math.Ceiling(P.Rows*P.PointSize*1.16)+16; } }
        static readonly string[] Colors={"000000","BA2929","00B840","C6A400","3576DF","AD42BD","00ADAD","CECECE",
            "767676","FF5757","53FF65","FFFF58","6EA0FF","FF70FF","60FFFF","FFFFFF"};
        SolidColorBrush ink,boldInk,paper;
        readonly SolidColorBrush[] palette=Colors.Select(s=>Paint("#"+s)).ToArray();
        Typeface regular,bold;
        double size;
        int anchor=-1, endpoint=-1;
        Dictionary<int,FormattedText> cache=new Dictionary<int,FormattedText>();
        static SolidColorBrush Paint(string hex) {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b;
        }
        public Screen() {
            Focusable=true; ClipToBounds=true; Cursor=Cursors.IBeam;
            // Adjacent fills share the same device-pixel boundary. Text remains antialiased.
            RenderOptions.SetEdgeMode(this,EdgeMode.Aliased);
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            SizeChanged+=delegate { LayoutCells(); };
            MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e) {
                Focus(); CaptureMouse(); anchor=Position(e.GetPosition(this)); endpoint=-1; InvalidateVisual();
            };
            MouseMove+=delegate(object s,MouseEventArgs e) {
                if(IsMouseCaptured) { endpoint=Position(e.GetPosition(this)); InvalidateVisual(); }
            };
            MouseLeftButtonUp+=delegate { ReleaseMouseCapture(); };
            MouseWheel+=delegate(object s,MouseWheelEventArgs e) { Scroll(Offset+Math.Sign(e.Delta)*3); e.Handled=true; };
        }
        public void Set(Profile p,Terminal t) {
            Term=t; P=p; Offset=0; anchor=endpoint=-1;
            ink=Paint(p.Ink); boldInk=Paint(p.BoldInk); paper=Paint(p.Paper);
            regular=new Typeface(p.Font); bold=new Typeface(new FontFamily(p.Font),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
            cache.Clear(); LayoutCells(); InvalidateVisual();
        }
        public void LayoutCells() {
            if(P==null || ActualWidth<=20 || ActualHeight<=20) return;
            double w=ActualWidth-16,h=ActualHeight-16;
            int cols=P.Columns,rows=P.Rows;
            if(P.Resize==1) {
                cols=Math.Max(10,Math.Min(300,(int)(w/(P.PointSize*.56))));
                rows=Math.Max(4,Math.Min(150,(int)(h/(P.PointSize*1.16))));
            }
            if(cols!=Term.Width||rows!=Term.Height) { Term.Resize(cols,rows); anchor=endpoint=-1; }
            double next=Math.Max(1,Math.Min(w/(cols*.56),h/(rows*1.16)));
            if(P.Resize!=0) next=Math.Min(next,P.PointSize);
            if(size!=next) cache.Clear();
            size=next; CW=.56*size; CH=1.16*size;
            if(Changed!=null) Changed();
            InvalidateVisual();
        }
        int Position(Point point) {
            return Math.Min(Term.Height-1,Math.Max(0,(int)((point.Y-8)/CH)))*Term.Width+
                   Math.Min(Term.Width-1,Math.Max(0,(int)((point.X-8)/CW)));
        }
        public void Scroll(int offset) {
            Offset=Math.Max(0,Math.Min(Term.History.Count,offset)); anchor=endpoint=-1;
            if(Changed!=null) Changed(); InvalidateVisual();
        }
        Cell[][] VisibleRows() {
            if(Offset==0) return Term.Lines;
            return Term.History.Skip(Math.Max(0,Term.History.Count-Offset)).Concat(Term.Lines).Take(Term.Height).ToArray();
        }
        public string Selection() {
            var rows=VisibleRows(); var result=new StringBuilder();
            int a=0,b=Term.Width*Term.Height-1;
            if(endpoint>=0) { a=Math.Min(anchor,endpoint); b=Math.Max(anchor,endpoint); }
            for(int y=a/Term.Width;y<=b/Term.Width;y++) {
                if(y!=a/Term.Width) result.AppendLine();
                int start=Math.Max(0,a-y*Term.Width), end=Math.Min(Term.Width,b-y*Term.Width+1);
                result.Append(new string(rows[y].Skip(start).Take(end-start).Select(c=>c.Text).ToArray()).TrimEnd());
            }
            return result.ToString();
        }

        // Directions left/right/up/down. 1 = single stroke, 2 = double stroke.
        static readonly string[] Groups={
          "─┐┘┤┬┴┼╢╖╜╫╨╥", "─┌└├┬┴┼╟╓╙╫╨╥", "│└┘├┤┴┼╘╛╞╡╧╪", "│┌┐├┤┬┼╒╕╞╡╤╪",
          "═╗╝╣╦╩╬╡╕╛╪╧╤", "═╔╚╠╦╩╬╞╒╘╪╧╤", "║╚╝╠╣╩╬╙╜╟╢╨╫", "║╔╗╠╣╦╬╓╖╟╢╥╫"
        };
        static int Arm(char c,int dir) {
            return Groups[dir].IndexOf(c)>=0?1:Groups[dir+4].IndexOf(c)>=0?2:0;
        }
        static void Box(DrawingContext dc,Brush brush,Rect rect,char c) {
            // Draw continuous strokes to each edge. Double corners join on the same side.
            double x=rect.X+rect.Width/2, y=rect.Y+rect.Height/2;
            double t=Math.Max(1,rect.Width*.105), d=Math.Max(1.12*t,rect.Width*.13);
            int l=Arm(c,0),r=Arm(c,1),u=Arm(c,2),v=Arm(c,3);
            for(int side=0;side<4;side++) {
                bool horiz=side<2, neg=side%2==0;
                int count=Arm(c,side), across=Arm(c,side^1);
                int first=horiz?u:l,last=horiz?v:r;
                for(int k=0;k<count;k++) {
                    int sign=count==1?0:k*2-1;
                    double delta=sign*d;
                    double join=0;
                    if(across==0 && (first==2||last==2)) {
                        if(first==2&&last==2) join=neg?-d:d;
                        else join=(last==2?1:-1)*(neg?-1:1)*delta;
                    }
                    if(across==2 && (sign<0?first:last)==2) join=neg?-d:d;
                    if(horiz) {
                        double left=neg?rect.Left:x+join-t/2;
                        double right=neg?x+join+t/2:rect.Right;
                        dc.DrawRectangle(brush,null,new Rect(left,y+delta-t/2,right-left,t));
                    } else {
                        double top=neg?rect.Top:y+join-t/2;
                        double bottom=neg?y+join+t/2:rect.Bottom;
                        dc.DrawRectangle(brush,null,new Rect(x+delta-t/2,top,t,bottom-top));
                    }
                }
            }
        }
        void Glyph(DrawingContext dc,Cell c,Brush fg,Rect rect,bool sel) {
            char ch=c.Text;
            if(ch>='─' && ch<='╬') { Box(dc,fg,rect,ch); return; }
            if("█▀▄▌▐░▒▓".IndexOf(ch)>=0) {
                if(ch=='▀'||ch=='▄') { rect.Height/=2; if(ch=='▄') rect.Y+=rect.Height; }
                if(ch=='▌'||ch=='▐') { rect.Width/=2; if(ch=='▐') rect.X+=rect.Width; }
                if(ch>='░') dc.PushOpacity((ch-'░'+1)*.25);
                dc.DrawRectangle(fg,null,rect);
                if(ch>='░') dc.Pop(); return;
            }
            int colorKey=sel?35:(c.Style&Attr.Reverse)!=0?c.Bg+17:fg==boldInk?36:c.Fg;
            int key=ch|(colorKey<<16)|((int)(c.Style&Attr.Bold)<<24);
            FormattedText fmt;
            if(!cache.TryGetValue(key,out fmt)) {
                fmt=new FormattedText(ch.ToString(),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    (c.Style&Attr.Bold)!=0?bold:regular,size,fg,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                if(cache.Count>4096) cache.Clear();
                cache[key]=fmt;
            }
            dc.DrawText(fmt,new Point(rect.X+(CW-fmt.Width)/2,rect.Y+(CH-fmt.Height)/2));
        }
        protected override void OnRender(DrawingContext dc) {
            if(Term==null||CW==0) return;
            dc.DrawRectangle(paper,null,new Rect(RenderSize));
            var rows=VisibleRows();
            for(int y=0;y<Term.Height;y++) for(int x=0;x<Math.Min(Term.Width,rows[y].Length);x++) {
                Cell c=rows[y][x];
                int index=y*Term.Width+x;
                bool selected=endpoint>=0 && index>=Math.Min(anchor,endpoint)&& index<=Math.Max(anchor,endpoint);
                bool cursor=Term.Visible && Offset==0 && x==Term.X && y==Term.Y && (!P.Blink||Phase);
                var rect=new Rect(8+x*CW,8+y*CH,CW,CH);
                var fg=c.Fg!=0?palette[c.Fg-1]:(c.Style&Attr.Bold)!=0?boldInk:ink;
                var bg=c.Bg==0?paper:palette[c.Bg-1];
                if(fg==boldInk && fg.Color==bg.Color) fg=ink;
                if((c.Style&Attr.Reverse)!=0) { var tmp=bg; bg=fg; fg=tmp; }
                if(selected) { bg=Brushes.RoyalBlue; fg=Brushes.White; }
                if(bg!=paper) dc.DrawRectangle(bg,null,rect);
                if((c.Style&Attr.Hide)==0 && (Phase||(c.Style&Attr.Blink)==0)) {
                    if((c.Style&Attr.Faint)!=0) dc.PushOpacity(.58);
                    if(c.Text!=' ') Glyph(dc,c,fg,rect,selected);
                    if((c.Style&Attr.Underline)!=0) dc.DrawRectangle(fg,null,new Rect(rect.X,rect.Bottom-2,CW,1));
                    if((c.Style&Attr.Faint)!=0) dc.Pop();
                }
                if(cursor) {
                    if(P.Cursor==1) rect=new Rect(rect.X,rect.Bottom-2,CW,2);
                    if(P.Cursor==2) rect.Width=2;
                    dc.PushOpacity(.8); dc.DrawRectangle(fg,null,rect); dc.Pop();
                }
            }
        }
    }
}
