# Terminal MBC for Windows 0.1 · Windows x64

Terminal MBC for Windows is a portable serial terminal for the Z80-MBC, Z80-MBC2 and V20-MBC. This preview supports one active serial connection at a time and requires .NET Framework 4.8 or later.

If you downloaded the ZIP archive, extract it to a folder where you can save files. The only file you need to run the application is **Terminal MBC for Windows.exe**.

## Try it without a board

1. Run **Terminal MBC for Windows.exe**. The application starts with all COM ports closed.
2. Use the language selector in the upper-right corner to switch between English and German. Windows controls the language of the system file and color dialogs and any system error messages.
3. Select **V20-MBC** in the upper-left corner, then choose **View → Show test screen**. The test screen displays CP437 box-drawing characters, color swatches, German umlauts and DEC line graphics. It replaces the current screen and clears the scrollback history. It is available only while disconnected.
4. Click the gear icon and select **Terminal**. Choose 80 × 24, 80 × 25 or 132 × 43, or enter your own column and row counts. Open **Appearance** to change the font, colors, cursor and theme.

Under **Settings → Terminal → Resizing**, choose how the terminal responds when you resize the window.

| Mode | Behavior |
|---|---|
| **Fit font to window** (default) | Keeps the row and column counts fixed and adjusts the font size to fit the window. |
| **Fit window to grid** | Sizes the window to match the selected font and grid. If the window would exceed the available screen space, the application reduces the font size. |
| **Adjust grid size** | Keeps the font size as close as possible to your selection and changes the number of rows and columns. Shrinking the grid can cut off columns. |

## Connect to a board

1. Close any Tera Term session using the same port. Select the board profile and choose the COM port. The port list updates automatically. To refresh it immediately, click the refresh icon under **Settings → Connection**.
2. Check the defaults against a configuration that works with your board. The initial settings are **115200 baud, 8 data bits, no parity, 1 stop bit, no flow control, DTR off and RTS off**. These values have not yet been verified on the boards.
3. Click **Connect**. The status bar shows the active settings. If you change serial settings during a session, disconnect and reconnect to apply them.

The terminal uses IBM CP437 and supports ANSI/VT100 cursor commands, 16 colors, text attributes and DEC line graphics. This release implements a subset of VT100 features. Choose compatible display settings in the software running on the board.

## Transfer files with XMODEM

Use **8 data bits** and disable **XON/XOFF** software flow control. The board needs an XMODEM program. The exact commands depend on which program you use. For your first transfer, use a copy of a small file and a new destination filename.

### Send a file from the PC to the board

1. Start the XMODEM receiver on the board and specify the destination filename.
2. Click **Send XMODEM** and select the file on your PC.
3. Wait for the completion message. The receiver must still be signaling that it is ready when you select the file. If it has timed out, restart the transfer.

### Receive a file from the board on the PC

1. Prepare the XMODEM sender on the board.
2. Click **Receive XMODEM** and choose where to save the file on your PC.
3. Watch the byte and block counts in the transfer dialog. Classic XMODEM does not report the original file size, so the receiver cannot calculate a completion percentage.

Terminal MBC for Windows preserves the padding in the final block, including any trailing `0x1A` bytes. It replaces an existing destination file only after you confirm the replacement and the transfer succeeds.

### Choose a transfer mode

Open **Settings → XMODEM** to select a mode.

- **Automatic** sends 128-byte blocks and uses CRC or checksum as requested by the receiver. When receiving, Terminal MBC for Windows requests CRC first and switches to checksum after three unsuccessful attempts.
- **Checksum** and **CRC-16** let you select the error-checking method explicitly.
- **1K / CRC-16** sends full 1024-byte blocks and uses 128-byte blocks for the remaining data. Select this mode only if the other system supports it.

## Keyboard shortcuts

| Shortcut | Action |
|---|---|
| Ctrl+C | Send the Ctrl+C control character to the board. |
| Ctrl+Shift+C | Copy the selected text, or the visible screen if nothing is selected. |
| Ctrl+Shift+V | Paste text using the configured Enter key setting for line breaks. |
| Shift+Page Up / Shift+Page Down | Scroll through the terminal history. |
| F11 | Toggle full-screen mode. |

## Profile storage and startup options

Terminal MBC for Windows stores the Z80-MBC2, Z80-MBC and V20-MBC profiles in `Terminal MBC for Windows.xml`. By default, it saves this file next to the executable. If it cannot create the file there on first use, it tries `%APPDATA%\Terminal MBC for Windows`.

Existing profiles from the previous release are loaded automatically if the new profile file is missing. Saving uses the new filename and leaves the original file intact.

| PowerShell command | Behavior |
|---|---|
| `& ".\Terminal MBC for Windows.exe" --user` | Read and save profiles only in the user folder. Without this option, an existing XML file next to the executable takes precedence. |
| `& ".\Terminal MBC for Windows.exe" --demo` | Start with the offline test screen. |

## Build and test

From the source directory, run `.\build.ps1` in PowerShell to build the x64 executable with the .NET Framework C# compiler. Run `.\build.ps1 -Test` to also build and run the test suite and save rendered views in the `bin` folder. Run `.\build.ps1 -Test -Package` to build, test and package the executable with this English README. No external packages are required.

The tests use simulated XMODEM peers and the application's WPF renderer. This preview is unsigned. Testing with physical USB adapters and boards, checking compatibility with the operating systems and transfer programs on the boards, and a separate Windows 10 test are still pending.
