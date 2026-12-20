using System;
using System.IO;
using System.IO.Ports;
using System.Xml.Serialization;
using System.Xml;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace Mbc {
    public class Profile {
        public string Name="Z80-MBC2", Port="", Font="Consolas", Ink="#50FF58", Paper="#000000";
        string boldInk;
        public string BoldInk {
            get {
                // Older profiles have no separate bold color. Highlight the original
                // green-on-black scheme and preserve other custom palettes.
                return boldInk ?? (String.Equals(Ink,"#50FF58",StringComparison.OrdinalIgnoreCase)
                    && Paper=="#000000" ? "#FFFF00" : Ink);
            }
            set { boldInk=value; }
        }
        public int Baud=115200, Bits=8, Columns=80, Rows=24, History=5000, PointSize=22;
        public int Cursor, Resize, Enter, Mode, Seconds=3, Attempts=10;
        public const int MaxPasteDelayMs=60000;
        public int PasteCharDelayMs, PasteLineDelayMs;
        public bool Dtr, Rts, Echo, Del, Blink=true;
        public Parity Parity;
        public StopBits Stop=StopBits.One;
        public Handshake Flow;
        public Profile Copy() { return (Profile)MemberwiseClone(); }
        public string Format { get { return Bits+Parity.ToString().Substring(0,1)+(Stop==StopBits.OnePointFive?"1.5":((int)Stop).ToString()); } }
        public static bool ColorOk(string s) {
            uint val;
            return s!=null && s.Length==7 && s[0]=='#' && uint.TryParse(s.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out val);
        }
        public void Validate() {
            if(String.IsNullOrWhiteSpace(Name)||String.IsNullOrWhiteSpace(Font)||Port==null||
               Baud<50||Baud>4000000||Bits<5||Bits>8||Columns<10||Columns>300||Rows<4||Rows>150||
               PointSize<8||PointSize>60||History<0||History>100000||Seconds<1||Seconds>60||
               Attempts<3||Attempts>50||!ColorOk(Ink)||!ColorOk(Paper)||Ink.ToLowerInvariant()==Paper.ToLowerInvariant()||
               !ColorOk(BoldInk)||String.Equals(BoldInk,Paper,StringComparison.OrdinalIgnoreCase)||
               PasteCharDelayMs<0||PasteCharDelayMs>MaxPasteDelayMs||PasteLineDelayMs<0||PasteLineDelayMs>MaxPasteDelayMs||
               Cursor<0||Cursor>2||Resize<0||Resize>2||Enter<0||Enter>2||Mode<0||Mode>3||
               !Enum.IsDefined(typeof(Parity),Parity)||Stop==StopBits.None||!Enum.IsDefined(typeof(StopBits),Stop)||
               !Enum.IsDefined(typeof(Handshake),Flow)) throw new FormatException();
        }
    }

    public class Config {
        public bool German=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="de";
        public int Active, Theme;
        public Profile[] Boards={new Profile(),new Profile{Name="Z80-MBC"},new Profile{Name="V20-MBC",Rows=25}};
        [XmlIgnore] public bool Portable;
        [XmlIgnore] public Profile Current { get { return Boards[Active]; } }
        public string T(string de,string en) { return German?de:en; }
        const string ProfileFile=Product.Name+".xml";
        static readonly string LocalDir=AppDomain.CurrentDomain.BaseDirectory;
        static readonly string AppData=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        static readonly string Local=Path.Combine(LocalDir,ProfileFile);
        static readonly string User=Path.Combine(AppData,Product.Name,ProfileFile);
        static readonly XmlSerializer Xml=new XmlSerializer(typeof(Config));
        public static Config Load(string path) {
            using(var reader=XmlReader.Create(path,new XmlReaderSettings { XmlResolver=null, DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=65536 })) {
                var value=(Config)Xml.Deserialize(reader);
                if(value.Boards==null||value.Boards.Length!=3||value.Active<0||value.Active>2||value.Theme<0||value.Theme>2)
                    throw new FormatException();
                foreach(var p in value.Boards) p.Validate();
                return value;
            }
        }
        public static Config Read(bool userOnly) {
            return ReadFrom(userOnly,LocalDir,AppData);
        }
        internal static Config ReadFrom(bool userOnly,string localDir,string appData) {
            // Preserve portable precedence. Save only under the new name, leaving old files intact.
            string path=Path.Combine(localDir,ProfileFile);
            if(!File.Exists(path)) path=Path.Combine(localDir,"MBC-Terminal.xml");
            bool local=!userOnly && File.Exists(path);
            if(!local) {
                path=Path.Combine(appData,Product.Name,ProfileFile);
                if(!File.Exists(path)) path=Path.Combine(appData,"MBC Terminal","MBC-Terminal.xml");
                if(!File.Exists(path)) return new Config { Portable=!userOnly };
            }
            var result=Load(path);
            result.Portable=local;
            return result;
        }
        public void SaveTo(string path) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var f=new FileStream(tmp,FileMode.CreateNew)) Xml.Serialize(f,this);
                if(File.Exists(path)) File.Replace(tmp,path,null);
                else File.Move(tmp,path);
            } finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }
        public void Save() {
            if(!Portable) { SaveTo(User); return; }
            try { SaveTo(Local); }
            catch(UnauthorizedAccessException) {
                if(File.Exists(Local)) throw;
                SaveTo(User); Portable=false;
            }
        }
    }
}
