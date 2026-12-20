# Terminal MBC for Windows 2.0 · Testversion für Windows x64

Die Anwendung unterstützt eine aktive serielle Verbindung und benötigt .NET Framework 4.8 oder höher. Entpacke Version 2.0 in einen eigenen beschreibbaren Ordner und starte **Terminal MBC for Windows.exe**. Frühere Versionen bleiben so erhalten. Um portable Einstellungen zu übernehmen, kopiere vor dem ersten Start die Datei `Terminal MBC for Windows.xml` aus dem bisherigen Ordner.

## Neu in Version 2.0

- Ziehe einen Ordner aus dem Windows-Explorer in die linke Hälfte des Dateimanagers. Die Dateien werden auch offline angezeigt. Beim Ablegen bleiben die Dateien am ursprünglichen Ort. Der Sendemodus springt auf **Aktualisieren** zurück.
- Die CP/M-Seite zeigt grüne Schrift auf schwarzem Grund und übernimmt die Schriftart des aktuellen Terminalprofils. Markierte Zeilen erscheinen in umgekehrten Farben.

## Integrierter Dateimanager für Z80 mit CP/M 2.2 und CP/M 3

Der Button **Dateimanager** öffnet im Terminal ein zweites Fenster und nutzt die bestehende COM-Verbindung. Die Windows-Seite funktioniert auch offline. Für die CP/M-Seite brauchst du die mitgelieferte **MBCFILE.COM** auf dem Z80. Im nativen V20-Modus und unter CP/M-86 ist die Datei nicht lauffähig.

**MBCFILE.COM 1.1** kann auf dem Board bleiben. Wenn du noch Version 1.0 verwendest, übertrage die mitgelieferte MBCFILE.COM. Beim Start bleiben alle Dateien erhalten.

Der Dateimanager akzeptiert jeweils einen Ordner. Einzelne Dateien, mehrere Ordner und das Ablegen während einer Übertragung werden ignoriert. **Ordner wählen** steht weiterhin zur Verfügung.

**Bitte zuerst mit einer Kopie des Diskimages testen.** Der Z80-Code lief im Emulator mit simulierten BDOS-Aufrufen. Die Prüfung mit echten Boards und CP/M-Installationen steht noch aus.

1. Verbinde das Terminal mit dem Board. Übertrage **MBCFILE.COM** einmalig mit deinem bisherigen CP/M-Empfangsprogramm und **XMODEM senden** auf ein beschreibbares Laufwerk. Wähle eine binäre Übertragung mit 128-Byte-Blöcken. Der Empfangsbefehl hängt vom verwendeten CP/M-Programm ab.
2. Gib auf diesem Laufwerk am CP/M-Prompt `MBCFILE` ein und warte auf `Ready`.
3. Öffne **Übertragung → Dateimanager**. Wähle ein eingerichtetes Laufwerk von A bis P und einen Userbereich von 0 bis 15. Klicke auf **MBCFILE verbinden**. Nach einem Wechsel von Laufwerk oder User klicke auf **Aktualisieren**. Ein nicht eingerichtetes Laufwerk kann unter CP/M 2.2 einen Systemfehler auslösen.
4. Ziehe einen Ordner in die linke Liste oder klicke auf **Ordner wählen**. Mit **Alle → Senden** überträgst du die angezeigten Dateien. Du kannst auch einzelne Dateien markieren. Für die Gegenrichtung markierst du rechts Dateien und klickst auf **Empfangen**. **Nur Änderungen (CRC)** überspringt Dateien mit gleicher Datensatzlänge und gleicher CRC-16. Entferne das Häkchen, um die Übertragung zu erzwingen. Ersetzen erfordert eine Bestätigung. Schreibgeschützte und Systemdateien auf dem Board sind vor Ersetzen, Umbenennen und Löschen geschützt.
5. Beim regulären Schließen zeigt MBCFILE eine Zusammenfassung aus Sicht des Z80 und kehrt zum ursprünglichen Laufwerk und Userbereich zurück. Gesendete Dateien schließen Sicherungskopien ein. Sollte MBCFILE nach einem Verbindungsverlust noch laufen, drücke im Terminal Esc und prüfe das Laufwerk vor dem nächsten Versuch.

### Sendemodus wählen

| Modus | Wirkung im gewählten Userbereich |
|---|---|
| **Ergänzen** | Überträgt nur neue Dateinamen. Vorhandene Dateien bleiben auch bei abweichendem Inhalt erhalten. |
| **Aktualisieren** (Vorgabe) | Ergänzt fehlende Dateien und fragt vor dem Überschreiben nach. **Nur Änderungen (CRC)** überspringt Dateien mit gleicher Länge und CRC. Andere Dateien bleiben erhalten. |
| **Ersetzen** | Löscht zuerst **alle Dateien im gewählten Userbereich**, auch solche, die im Quellordner fehlen. Danach wird die Auswahl übertragen. Andere Userbereiche bleiben erhalten. |

**Laufwerk leeren** löscht die Dateien in **allen Userbereichen von 0 bis 15**. Bootspuren und Laufwerksgeometrie bleiben erhalten. Auf Laufwerk A sind sowohl „Ersetzen“ als auch „Laufwerk leeren“ gesperrt.

Der Dialog zeigt Laufwerk, Userbereich, Dateianzahl und belegten Platz. Gib den angezeigten Text im Windows-Dialog ein. Für User 2 auf B wäre das `DELETE B: USER 2`, für das gesamte Laufwerk `DELETE B:`. Lass die Sicherung aktiviert und wähle einen **neuen** ZIP-Dateinamen. Die App sichert das gesamte Laufwerk und prüft das Archiv, bevor sie Dateien löscht. Bei einem Fehler oder Abbruch der Sicherung bleiben die Dateien auf dem Board erhalten.

Vor dem Ersetzen liest die App die ausgewählten Quelldateien in den Speicher. Sie prüft freien Platz, Verzeichniseinträge und geschützte Dateien. Bei einer Unterbrechung stoppt sie weitere Löschbefehle. **Bereits gelöschte Dateien bleiben gelöscht.** Auch der letzte Befehl kann trotz fehlender Antwort ausgeführt worden sein. Prüfe den Inhalt des Laufwerks vor einer Wiederherstellung.

### Was beim Kopieren passiert

- Der Dateimanager berücksichtigt reguläre Dateien im gewählten Ordner. Unterordner, versteckte Dateien, Systemdateien und Verknüpfungen über Dateisystemumleitungen bleiben außen vor. Nutze einfache ASCII-Namen im 8.3-Format. Die App wandelt sie in Großbuchstaben um und meldet ungültige oder doppelte Namen. Einträge mit **! 8.3** verhindern eine vollständige Sicherung. Reservierte Windows-Gerätenamen wie CON lassen sich nicht als normale Dateien empfangen.
- Links siehst du die ursprüngliche Dateigröße. Rechts zählt die App CP/M-Datensätze zu je 128 Byte. Sie füllt den letzten Datensatz bei Bedarf mit `0x1A` auf und behält diese Bytes beim Empfang bei. Aus 231 Byte werden beispielsweise 256 Byte. Die tatsächliche Belegung auf dem Laufwerk hängt zusätzlich von der Blockgröße ab.
- Zum Senden muss Platz für eine temporäre Kopie frei sein. Erst nach Rücklesen und CRC-Prüfung erhält sie ihren Zielnamen. **Abbrechen** stoppt zwischen zwei Anfragen. Bereits übertragene Dateien bleiben erhalten. Prüfe nach einem Verbindungsabbruch beim Ersetzen mögliche Reste mit den Namen `MFxxxxxx.$$$` und `MFxxxxxx.BAK`. Die BAK-Datei kann das Original enthalten.
- **Laufwerk sichern** erzeugt ein ZIP mit allen 16 Userbereichen und SHA-256-Prüfsummen. **Wiederherstellen** prüft das Archiv und vergleicht vorhandene Dateien vor dem Schreiben byteweise. Fehlende Dateien werden ergänzt, identische übersprungen. Bei Konflikten stoppt der Vorgang. Zusätzliche Dateien bleiben erhalten. Das Limit liegt bei 8 MiB Datensätzen und 8.192 Dateien. Für Bootspuren, Geometrie, Attribute, Passwörter und Zeitstempel behalte eine separate Kopie des SD-Karten-Images.

## Ohne Board ausprobieren

1. **Terminal MBC for Windows.exe** starten. Das Programm öffnet beim Start keinen COM-Port.
2. Links oben **V20-MBC** wählen. Über **Ansicht → Testbild anzeigen** werden CP437-Rahmen, Farbflächen, Umlaute und DEC-Grafik sichtbar. Das Testbild ersetzt die aktuelle Bildschirmansicht und leert den Verlauf. Es steht nur offline zur Verfügung.
3. Über das Zahnrad **Terminal** öffnen. Zwischen 80 × 24, 80 × 25 und 132 × 43 wechseln oder eigene Zeilen und Spalten eingeben. **Darstellung** enthält Schrift, Farben, Cursor und Design.
4. Rechts oben zwischen Deutsch und Englisch wechseln. Die Sprache der Windows-Datei- und Farbdialoge sowie der Systemfehler richtet sich nach Windows.

Bei der Vorgabe **Schrift anpassen** bestimmen Fenster und Raster die effektive Schriftgröße. Für eine bestimmte Schriftgröße **Fenster an Raster anpassen** auswählen. Ist das Fenster größer als die verfügbare Fläche, verkleinert die Anwendung die Schrift. **Zellzahl anpassen** hält die Schrift möglichst konstant und passt das Raster an. Ein kleineres Raster kann Spalten abschneiden.

## Menükürzel hervorheben

Wähle dein Boardprofil und öffne **Einstellungen → Darstellung → Farbvorlage**. **Tera Term** zeigt weißen Text mit gelben Hervorhebungen auf Schwarz. **Grün** kombiniert grünen Text mit gelben Hervorhebungen. Mit **Übernehmen** ändert sich die Anzeige sofort.

**Fettschrift (ANSI 1)** legt die Farbe für fett gesetzte Zeichen mit Standardtextfarbe fest. Gibt das Board eine eigene ANSI-Textfarbe vor, hat diese Vorrang. Für eine einfarbige Anzeige wählst du bei **Fettschrift (ANSI 1)** dieselbe Farbe wie bei **Textfarbe**. Die App speichert die Farben pro Boardprofil.

## Verbindung herstellen

- Tera Term für denselben Anschluss schließen. Das passende Boardprofil wählen und den COM-Port ausdrücklich auswählen. Die Liste aktualisiert sich automatisch. Das Aktualisierungssymbol in den Einstellungen fragt die Ports sofort ab.
- Die Startwerte sind **115200 Baud, 8 Datenbits, keine Parität, 1 Stoppbit, keine Flusssteuerung, DTR und RTS aus**. Diese Werte wurden noch nicht mit den Boards abgeglichen. Vor dem Verbinden mit der bisher funktionierenden Konfiguration vergleichen.
- **Verbinden** anklicken. Die Statusleiste zeigt die aktiven Werte. Änderungen an seriellen Parametern werden nach Trennen und erneutem Verbinden aktiv.
- Die Terminalausgabe verwendet IBM CP437. ANSI/VT100-Cursorbefehle, 16 Farben, Textattribute und DEC-Liniengrafik werden unterstützt. Die Anwendung bildet einen Teil der VT100-Funktionen ab. Die Bildschirmeinstellungen der Software auf dem Board müssen dazu passen.

## Dateien übertragen

Für Binärdaten 8 Datenbits und keine Software-Flusssteuerung verwenden. Das Board braucht ein passendes XMODEM-Programm. Die konkreten Befehle hängen vom installierten Programm ab.

**PC → Board**  
Auf dem Board das Empfangsprogramm mit dem gewünschten Zielnamen starten. **XMODEM senden** anklicken, die lokale Datei wählen und die Abschlussmeldung abwarten. Die Gegenstelle muss ihre Bereitschaft noch signalisieren, wenn die Datei gewählt wurde. Falls sie das Warten beendet hat, die Übertragung neu starten.

**Board → PC**  
Auf dem Board den Versand vorbereiten. **XMODEM empfangen** anklicken und den lokalen Zielnamen wählen. Der Dialog zählt Bytes und Blöcke. Klassisches XMODEM teilt die Originalgröße nicht mit. Die letzte Blockfüllung bleibt in der Datei erhalten, auch bei abschließendem 0x1A. Ein vorhandenes Ziel wird erst nach Rückfrage und erfolgreichem Empfang ersetzt.

**Einstellungen → XMODEM**  
Automatik sendet mit 128-Byte-Blöcken und wählt CRC oder Prüfsumme nach der Anforderung der Gegenstelle. Beim Empfang fordert sie zuerst CRC an und wechselt nach drei erfolglosen Versuchen auf Prüfsumme. Die Option **1K / CRC-16** verwendet beim Senden volle 1024-Byte-Blöcke und für den Rest 128-Byte-Blöcke. Nur für kompatible Gegenstellen auswählen. Die erste Übertragung am besten mit einer kleinen Kopie und neuem Zielnamen testen.

## Pausen beim Einfügen

Wähle dein Boardprofil und öffne **Einstellungen → Tastatur → Pausen beim Einfügen**. Beide Werte lassen sich pro Profil unabhängig von 0 bis 60.000 Millisekunden einstellen. Die Voreinstellung ist jeweils **0 ms**. Mit **Übernehmen** gelten die Werte ab dem nächsten Einfügen, auch bei bestehender Verbindung.

| Einstellung | Wirkung |
|---|---|
| **Nach Zeichen (ms)** | Pause nach jedem gesendeten Zeichen, einschließlich CR und LF. |
| **Nach Zeile (ms)** | Zusätzliche Pause nach jedem vollständigen Zeilenumbruch. CR + LF zählt als ein Zeilenumbruch. |

Für ein BASIC-Programm kannst du zunächst **5 ms** pro Zeichen und **100 ms** pro Zeile ausprobieren. Braucht das Board nur Zeit zum Verarbeiten einer Zeile, stelle die Zeichenpause auf **0**. Die App übernimmt Leerzeilen und sendet Zeilenumbrüche gemäß der Einstellung **Enter**. Sie fügt am Ende keinen weiteren Zeilenumbruch an.

Wähle **Bearbeiten → Einfügen** oder drücke **Strg+Umschalt+V**. Während des verzögerten Einfügens bleibt die Ausgabe des Boards sichtbar. Mit **Esc** oder **Bearbeiten → Einfügen abbrechen** stoppst du den noch ausstehenden Text. Danach sind Tastatureingaben und XMODEM wieder verfügbar. Die Pausen gelten nur für eingefügten Text. Die tatsächlichen Abstände hängen von Windows und dem seriellen Adapter ab.

## Tastatur

| Tasten | Funktion |
|---|---|
| Strg+C | Steuerzeichen an das Board senden |
| Strg+Umschalt+C | Markierten Text oder sichtbaren Bildschirm kopieren |
| Strg+Umschalt+V | Text gemäß der Enter-Einstellung einfügen |
| Umschalt+Bild auf / Bild ab | Verlauf durchblättern |
| F11 | Vollbild ein- oder ausschalten |

## Speicherung und Startoptionen

- Profile für Z80-MBC2, Z80-MBC und V20-MBC werden in **Terminal MBC for Windows.xml** gespeichert. Standardmäßig liegt die Datei neben der EXE. Beim ersten Start ohne dortige Schreibrechte wird eine Ablage unter %APPDATA%\Terminal MBC for Windows versucht.
- Vorhandene Profile der früheren Version werden automatisch geladen, wenn die neue Profildatei fehlt. Beim Speichern bleibt die alte Datei erhalten.
- Der PowerShell-Befehl `& ".\Terminal MBC for Windows.exe" --user` verwendet ausschließlich das Benutzerverzeichnis. Ohne diesen Schalter hat eine vorhandene lokale XML-Datei Vorrang.
- Der PowerShell-Befehl `& ".\Terminal MBC for Windows.exe" --demo` startet direkt mit dem Offline-Testbild.

## Prüfumfang

Die Tests verwenden simulierte XMODEM-Gegenstellen und die echte WPF-Darstellung. Die erste Testversion ist nicht digital signiert. Ausstehend sind der Praxistest an den einzelnen USB-Adaptern und Boards, der Abgleich der Betriebssysteme und Transferprogramme sowie ein separater Test unter Windows 10.
