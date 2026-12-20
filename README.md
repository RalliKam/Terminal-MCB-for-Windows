# Terminal MBC for Windows 2.0 · Windows x64 preview

[Deutsche Anleitung](README.de.md) · [Quick start](#quick-start) · [File manager](#cpm-file-manager) · [Troubleshooting](#troubleshooting-file-transfers)

Terminal MBC for Windows is a portable serial terminal for the **Z80-MBC**, **Z80-MBC2** and **V20-MBC**. Use it to run a CP/M session, paste BASIC listings at a controlled speed and transfer files over a serial cable. On a Z80 running CP/M 2.2 or CP/M 3, you can copy a folder of files to a disk image while the SD card stays in the board.

| Feature | What you can do |
|---|---|
| Terminal | Choose a custom grid, font and colors. Display CP437 box drawing, DEC line graphics and a subset of ANSI/VT100 commands. |
| Board profiles | Save serial and display settings for each board. Switch between English and German. |
| Text input | Set separate [paste delays](#slow-down-pasted-text) after each character and each line. |
| XMODEM | [Send and receive files](#transfer-files-with-xmodem) using checksum, CRC-16 or 1K/CRC-16. |
| CP/M file manager | [Send a folder](#send-a-folder-to-cpm), browse drives and user areas, rename or delete files, and [back up or restore a drive](#back-up-and-restore-files). |

## What's new in 2.0

- **Drop a folder** from File Explorer into the Windows pane. The file list updates immediately, even offline. Dropping a folder leaves the files in place and resets the send mode to **Update**. Select the files and click **Send →** when you are ready.
- **Green on black** gives the CP/M pane a classic terminal display. It uses the font from the current board profile. Selected files appear in reverse video.
- **Keep earlier releases** by extracting version 2.0 to a separate folder. To reuse portable settings, copy `Terminal MBC for Windows.xml` from your previous folder before first launch.

| Your current setup | What to update |
|---|---|
| Terminal 1.1 or 1.1.1 with MBCFILE 1.1 | Run the new Windows application. Keep the existing Z80 helper. |
| Terminal 1.0 with MBCFILE 1.0 | Update the Windows application and [install MBCFILE 1.1](#install-the-z80-helper) on the board. |
| Terminal or XMODEM only | The Windows EXE is all you need. |

Check **Help → About Terminal MBC for Windows** for version **2.0.0**. The welcome screen on the board still says **MBCFILE 1.1**.

## Quick start

You need 64-bit Windows and .NET Framework 4.8 or later. The application supports one active COM connection at a time.

Extract the application ZIP to a writable folder and run **Terminal MBC for Windows.exe**. You can [try the display offline](#try-it-without-a-board) or [connect to your board](#connect-to-a-board). Only the CP/M file manager requires the additional Z80 helper.

## CP/M file manager

The **File manager** button opens a second window using the terminal's existing COM connection. The left pane shows Windows files and works offline. The right pane shows one user area on a **Z80 running CP/M 2.2 or CP/M 3**. The Z80 helper cannot run in native V20 mode or under CP/M-86.

**Use a copy of your disk image for the first transfer.** Starting MBCFILE and connecting the file manager leave your files intact.

### Install the Z80 helper

1. [Connect to your board](#connect-to-a-board) and start the XMODEM receiver on CP/M. Specify `MBCFILE.COM` as the destination on a writable drive. The command depends on your receiver.
2. In Windows, choose **Send XMODEM** and select the included `MBCFILE.COM`. Use a binary transfer with 128-byte blocks.
3. Wait for the transfer to finish. You only need to install the helper once per system.

### Send a folder to CP/M

1. At the CP/M prompt on the drive containing the helper, run `MBCFILE`. Wait for `Ready`.
2. In Windows, open **Transfer → File manager**. Select a configured drive from A through P and a user area from 0 through 15. Click **Connect MBCFILE**. If you change either selection later, click **Refresh**. Selecting an absent drive can trigger a system error on CP/M 2.2.
3. Drag one folder from File Explorer onto the Windows pane or click **Choose folder**. Check the **CP/M name** column, then click **All** or select individual files. Subfolders are excluded.
4. Leave **Mode** set to **Update** and **Changes only (CRC)** checked for a normal transfer. Click **Send →**. Review any overwrite prompt and check the results in the right pane.
5. To copy files back, choose the Windows destination folder, select files on the right and click **← Receive**.
6. Close the file manager to return to the original CP/M drive and user area. The summary uses the Z80's perspective. **Files received** counts uploads from Windows. **Files sent** includes downloads and backup copies.

For example, sending `txt1.txt`, `txt2.txt` and `txt3.txt` with sizes of 10, 12 and 14 bytes produces three uppercase filenames, each showing **128 bytes** on the CP/M side. Each file occupies one 128-byte record. The manager pads the last record with `0x1A` and preserves those bytes on download, including for binary files.

### Choose what to send

| Mode | Result in the selected user area |
|---|---|
| **Add missing** | Copies new filenames and skips all existing names, even if the contents differ. |
| **Update** (default) | Adds new files and asks before overwriting existing ones. With **Changes only (CRC)** enabled, matching files are skipped. Unrelated files stay in place. |
| **Replace** | Clears **the entire selected user area** and leaves only the files you selected. Files missing from your selection are deleted. Other user areas stay intact. |

**Changes only (CRC)** compares the padded file length and CRC-16. Clear it to force a copy in **Update** mode or when receiving files. Read-only and system files on the board are protected against replacement, renaming and deletion.

### Before replacing files or emptying a drive

**Empty drive** is a separate command. It deletes files across **all user areas from 0 to 15** on the selected drive. It leaves boot tracks and disk geometry intact. Drive A is protected from both Replace and Empty drive.

The confirmation dialog shows the drive, scope, file count and allocated space. Type the exact phrase shown in the **Windows dialog**. For example, `DELETE B: USER 2` applies to one user area and `DELETE B:` applies to the whole drive.

Leave the backup option checked and choose a **new** ZIP filename. With this option enabled, the manager saves the entire drive and verifies the archive before deleting anything. If verification fails or you cancel the backup dialog, the files on the board stay in place.

The manager reads the selected source data into memory before replacing files. It checks free space, directory entries and protected files. On interruption, it stops issuing delete requests. **Completed deletions remain in effect**, and the final request may have succeeded even if its reply was lost. Inspect the disk before using Restore.

### Back up and restore files

**Back up drive** saves files from all 16 user areas to a ZIP with a SHA-256 manifest. Each archive holds up to 8 MiB of record data and 8,192 files. Keep a separate SD card image for boot tracks, disk geometry, file attributes, passwords and timestamps.

**Restore** validates the archive and compares existing files byte for byte before writing. It adds missing files, skips identical ones and stops on a conflict. Extra files remain on the drive.

### Troubleshooting file transfers

The free byte count applies to the whole drive. The file list shows only the selected user area. A drive can have free data blocks even when all directory entries are in use.

| Symptom | What to check |
|---|---|
| A folder drop has no effect | Drop one existing folder on the left while the file manager is idle. Individual files and multiple folders are ignored. You can also use **Choose folder**. |
| Small files trigger a space warning in version 1.1 | Use version 2.0 and retry in **Update** mode. There is no need to empty the drive. |
| CP/M cannot create a temporary file | Check that the drive is writable and has free directory entries. A new file needs at least one entry, even if it is empty. |
| Too few free data blocks | Allow space for temporary copies. Each small file can occupy a whole allocation block. Try a smaller selection. |
| The selection exceeds 8 MiB | Split the upload into smaller batches using **Update** or **Add missing**. **Replace** clears the target area each time. |
| Invalid name or **! 8.3** | Use simple ASCII filenames with up to eight characters and a three-character extension. Check for duplicates after conversion to uppercase. Unsupported CP/M names block a complete backup. Windows reserves device names such as `CON`. |
| A Windows file is missing from the list | Choose its containing folder directly. The manager excludes hidden files, system files, reparse points and subfolders. |
| No reply or an interrupted transfer | If MBCFILE is still running, press **Esc** in the terminal. Check the disk before retrying. Inspect any `MFxxxxxx.$$$` or `MFxxxxxx.BAK` files. A BAK file may hold the original. |

**Cancel** stops the transfer between requests. Files already copied stay in place.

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

## Highlight menu shortcuts

Select your board profile and open **Settings → Appearance → Color preset**. Choose **Tera Term** for white text and yellow highlights on black, or **Green** for green text and yellow highlights. Click **Apply** to update the current screen.

**Bold text (ANSI 1)** sets the color of bold characters that use the default foreground. An explicit ANSI foreground color from the board takes priority. To use the same color for normal and bold text, set **Bold text (ANSI 1)** to match **Text color**. The settings are saved per board.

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

## Slow down pasted text

Select your board profile, then open **Settings → Keyboard → Paste delays**. Each profile saves two independent delays from 0 to 60,000 milliseconds. Both default to **0 ms**. Click **Apply** to use the new values on the next paste without reconnecting.

| Setting | Effect |
|---|---|
| **After character (ms)** | Pause after each transmitted character, including CR and LF. |
| **After line (ms)** | Add one pause after each complete line break. CR + LF counts as one line break. |

For a BASIC listing, try **5 ms** per character and **100 ms** per line. If the board only needs time to process each line, set the character delay to **0**. The app converts line breaks to your **Enter** setting and preserves blank lines. It never adds a trailing Enter.

Use **Edit → Paste** or **Ctrl+Shift+V**. During a delayed paste, the terminal continues to display incoming text. Press **Esc** or choose **Edit → Cancel paste** to stop sending the remaining text. Normal keyboard input and XMODEM resume when the paste ends. The delays apply only to pasted text. Actual timing depends on Windows and your serial adapter.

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

## Preview status

The Windows application is unsigned. Automated tests cover WPF folder drop events, simulated XMODEM transfers and the Z80 helper running in an emulator with simulated CP/M 2.2, 3.0 and 3.1 file services. Testing on physical boards with real CP/M installations and a separate Windows 10 test are still pending.
