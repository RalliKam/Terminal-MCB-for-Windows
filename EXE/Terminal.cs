using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Mbc {
    [Flags] enum Attr : byte { Bold=1, Underline=2, Blink=4, Reverse=8, Hide=16, Faint=32 }
    struct Cell {
        public char Ch;
        public byte Fg, Bg; // 0 = profile, 1..16 = ANSI
        public Attr Style;
        public char Text { get { return Ch == 0 ? ' ' : Ch; } }
    }

    sealed class Terminal {
        public static readonly Encoding OEM = Encoding.GetEncoding(437);
        public int Width, Height, X, Y, Limit;
        public bool Visible=true, AppKeys, Wrap=true;
        public Cell[][] Lines;
        public readonly Queue<Cell[]> History = new Queue<Cell[]>();
        public Action<string> Reply;
        public Action Bell;
        int top, bottom, savedX, savedY, state;
        bool pending, insert, origin, g0, g1, shift;
        Cell pen, saved;
        string sequence="";
        static readonly string DEC="◆▒␉␌␍␊°±␤␋┘┐┌└┼⎺⎻─⎼⎽├┤┴┬│≤≥π≠£·";
        static readonly string Table = OEM.GetString(Enumerable.Range(0,256).Select(i=>(byte)i).ToArray());

        public Terminal(int w, int h, int limit) { Limit=limit; Resize(w,h); }
        public void Resize(int w,int h) {
            if(w==Width && h==Height) return;
            var old=Lines;
            int offset=Math.Max(0,Y-h+1);
            Lines = new Cell[h][];
            for(int i=0;i<h;i++) {
                Lines[i]=new Cell[w];
                if(i+offset<Height) Array.Copy(old[i+offset],Lines[i],Math.Min(w,Width));
            }
            Width=w; Height=h; top=0; bottom=h-1;
            Move(X,Y-offset);
        }
        public void Reset() {
            pen=saved=new Cell();
            top=state=savedX=savedY=0; bottom=Height-1;
            insert=origin=g0=g1=shift=AppKeys=false;
            Visible=Wrap=true;
            Move(0,0); History.Clear();
            for(int i=0;i<Height;i++) Array.Clear(Lines[i],0,Width);
        }
        static int Clamp(int x,int a,int b) { return Math.Min(b,Math.Max(a,x)); }
        void Move(int x,int y) {
            X=Clamp(x,0,Width-1); Y=Clamp(y,origin?top:0,origin?bottom:Height-1); pending=false;
        }
        void Save() { savedX=X; savedY=Y; saved=pen; }
        void Restore() { Move(savedX,savedY); pen=saved; }
        void Erase(int y,int start,int end) {
            for(int x=start;x<end;x++) Lines[y][x]=pen;
        }
        void Scroll(int a, int b, int n, bool up, bool log) {
            for(int i=0;i<Math.Min(n,b-a+1);i++) {
                Cell[] row=Lines[up?a:b];
                if(log && up && a==0 && b==Height-1 && Limit>0) {
                    History.Enqueue(row);
                    while(History.Count>Limit) History.Dequeue();
                    row=new Cell[Width];
                }
                Array.Copy(Lines,up?a+1:a,Lines,up?a:a+1,b-a);
                Lines[up?b:a]=row; Erase(up?b:a,0,Width);
            }
        }
        void Index(bool up) {
            pending=false;
            if(Y==(up?bottom:top)) Scroll(top,bottom,1,up,true);
            else Move(X,Y+(up?1:-1));
        }
        void ShiftLine(int n,bool right) {
            n=Math.Min(n,Width-X);
            var row=Lines[Y];
            Array.Copy(row,right?X:X+n,row,right?X+n:X,Width-X-n);
            Erase(Y,right?X:Width-n,right?X+n:Width);
        }
        public void Feed(byte[] bytes) { foreach(byte b in bytes) Feed(b); }
        public void Write(string s) { Feed(OEM.GetBytes(s)); }
        void Feed(byte b) {
            char c=(char)b;
            // OSC/DCS strings end at BEL or ST. Ignore their payload.
            if(state==5 || state==6) {
                if(b==7 || (state==6 && c=='\\') || b==24 || b==26) state=0;
                else state=b==27?6:5;
                return;
            }
            switch(b) {
                case 27: state=1; return;
                case 24: case 26: state=0; return;
                case 7: if(Bell!=null) Bell(); return;
                case 8: Move(X-1,Y); return;
                case 9: Move((X/8+1)*8,Y); return;
                case 10: case 11: case 12: Index(true); return;
                case 13: Move(0,Y); return;
                case 14: shift=true; return;
                case 15: shift=false; return;
            }
            if(b<32 || b==127) return;
            if(state==1) {
                state=0;
                switch(c) {
                    case '[': sequence=""; state=2; break;
                    case '(': state=3; break;
                    case ')': state=4; break;
                    case ']': case 'P': case '^': case '_': state=5; break;
                    case '#': state=7; break;
                    case '7': Save(); break;
                    case '8': Restore(); break;
                    case 'D': Index(true); break;
                    case 'M': Index(false); break;
                    case 'E': X=0; Index(true); break;
                    case 'c': Reset(); break;
                    case 'Z': Respond("\x1b[?1;0c"); break;
                }
                return;
            }
            if(state==2) {
                if(b>=64 && b<=126) { state=0; Csi(c); }
                else if(sequence.Length<128) sequence+=c;
                else state=0;
                return;
            }
            if(state!=0) {
                if(state==3) g0=c=='0';
                if(state==4) g1=c=='0';
                state=0; return;
            }
            if(pending && Wrap) { X=0; Index(true); }
            if(insert) ShiftLine(1,true);
            Cell cell=pen;
            cell.Ch=(shift?g1:g0) && b>=96 && b<=126 ? DEC[b-96] : Table[b];
            Lines[Y][X]=cell;
            if(X<Width-1) X++; else pending=Wrap;
        }
        void Respond(string s) { if(Reply!=null) Reply(s); }
        static int Num(string s) {
            int v; return int.TryParse(s,out v)?Clamp(v,0,65535):0;
        }
        void Csi(char c) {
            bool priv=sequence.StartsWith("?");
            string args=priv?sequence.Substring(1):sequence;
            if(args.Any(k=>k!=';' && (k<'0'||k>'9'))) return;
            int[] p=args.Split(';').Select(Num).ToArray();
            int a=p[0], n=Math.Max(1,a), m=p.Length>1?p[1]:0;
            if(c=='h'||c=='l') {
                bool on=c=='h';
                foreach(int v in p) {
                    if(!priv) { if(v==4) insert=on; continue; }
                    if(v==25) Visible=on;
                    if(v==7) { Wrap=on; pending=false; }
                    if(v==1) AppKeys=on;
                    if(v==6) { origin=on; Move(0,origin?top:0); }
                }
                return;
            }
            if(priv) return;
            switch(c) {
                case 'H': case 'f': Move(m-1,n-1+(origin?top:0)); break;
                case 'A': Move(X,Y>=top?Math.Max(top,Y-n):Y-n); break;
                case 'B': case 'e': Move(X,Y<=bottom?Math.Min(bottom,Y+n):Y+n); break;
                case 'C': case 'a': Move(X+n,Y); break;
                case 'D': Move(X-n,Y); break;
                case 'E': Move(0,Y+n); break;
                case 'F': Move(0,Y-n); break;
                case 'G': case '\u0060': Move(n-1,Y); break;
                case 'd': Move(X,n-1+(origin?top:0)); break;
                case 'J':
                    if(a==3) History.Clear();
                    if(a==0||a==2) for(int j=Y;j<Height;j++) Erase(j,j==Y&&a==0?X:0,Width);
                    if(a==1||a==2) for(int j=0;j<=Y;j++) Erase(j,0,j==Y&&a==1?X+1:Width);
                    pending=false; break;
                case 'K': Erase(Y,a==0?X:0,a==1?X+1:Width); pending=false; break;
                case 'X': Erase(Y,X,Math.Min(Width,X+n)); break;
                case 'P': case '@': ShiftLine(n,c=='@'); break;
                case 'M': case 'L': if(Y>=top && Y<=bottom) Scroll(Y,bottom,n,c=='M',false); break;
                case 'S': case 'T': Scroll(top,bottom,n,c=='S',true); break;
                case 's': Save(); break;
                case 'u': Restore(); break;
                case 'r':
                    if(m==0) m=Height;
                    if(n<m && m<=Height) { top=n-1; bottom=m-1; Move(0,origin?top:0); }
                    break;
                case 'n':
                    if(a==5) Respond("\x1b[0n");
                    if(a==6) Respond(String.Format("\x1b[{0};{1}R",Y+1-(origin?top:0),X+1));
                    break;
                case 'c': if(a==0) Respond("\x1b[?1;0c"); break;
                case 'm':
                    for(int i=0;i<p.Length;i++) {
                        int v=p[i];
                        if((v==38||v==48) && i+1<p.Length) { i+=p[i+1]==2?4:2; continue; }
                        if(v==0) pen=new Cell();
                        if(v==1) pen.Style|=Attr.Bold;
                        if(v==2) pen.Style|=Attr.Faint;
                        if(v==4) pen.Style|=Attr.Underline;
                        if(v==5||v==6) pen.Style|=Attr.Blink;
                        if(v==7) pen.Style|=Attr.Reverse;
                        if(v==8) pen.Style|=Attr.Hide;
                        if(v==22) pen.Style&=~(Attr.Bold|Attr.Faint);
                        if(v==24) pen.Style&=~Attr.Underline;
                        if(v==25) pen.Style&=~Attr.Blink;
                        if(v==27) pen.Style&=~Attr.Reverse;
                        if(v==28) pen.Style&=~Attr.Hide;
                        if(v>=30 && v<=37) pen.Fg=(byte)(v-29);
                        if(v>=90 && v<=97) pen.Fg=(byte)(v-81);
                        if(v>=40 && v<=47) pen.Bg=(byte)(v-39);
                        if(v>=100 && v<=107) pen.Bg=(byte)(v-91);
                        if(v==39) pen.Fg=0;
                        if(v==49) pen.Bg=0;
                    }
                    break;
            }
        }
    }
}
