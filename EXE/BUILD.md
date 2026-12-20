# Terminal MBC for Windows 2.0

This folder contains the C# source for the standalone Windows x64 application, including the WPF interface, terminal emulator, serial communication, XMODEM and the CP/M file manager.

## Build the Windows executable

On 64-bit Windows with .NET Framework 4.8 or later, open PowerShell in this folder and run the following command. The build was tested with PowerShell 7. Your environment must allow local PowerShell scripts.

```powershell
.\build.ps1
```

The script generates the application icon from `tools\Icon.ps1` and compiles the C# files with the .NET Framework compiler. The output is `bin\Terminal MBC for Windows.exe`. No external packages or Z80 tools are required for this build.

The CP/M file manager connects to the separate MBCFILE.COM 1.1 helper running on the Z80. The Windows application can start, open serial connections and transfer files via XMODEM without that helper.

## License

GNU General Public License, version 3. See [LICENSE](LICENSE).
