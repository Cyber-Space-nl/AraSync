# Ara Sync

Control the Windows microphone mute setting with the physical button on an **AKG Ara C22**. Ara Sync runs in the system tray and shows whether Windows has muted the microphone.

**[Download AraSync.exe for Windows x64](https://github.com/Cyber-Space-nl/AraSync/releases/download/v4.0.0/AraSync.exe)** · [Release and checksum](https://github.com/Cyber-Space-nl/AraSync/releases/tag/v4.0.0) · [Nederlandse handleiding](LEESMIJ.md)

The interface is in Dutch. This independent utility requires .NET Framework 4.8 and one connected AKG Ara. No installer, administrator access or replacement USB driver is required.

| Tray icon | Windows microphone state |
| :---: | --- |
| <img src="docs/Tray1.png" width="30" alt="Red dot with a minus"> | Muted |
| <img src="docs/Tray2.png" width="30" alt="Green dot"> | Unmuted |
| <img src="docs/Tray0.png" width="30" alt="Grey dot"> | No connection to a supported microphone |

## Getting started

1. Save `AraSync.exe` in a permanent folder. [Check the download](#why-windows-may-warn-you) and launch it.
2. Compare the microphone's mute light with the Windows status in Ara Sync. If they differ, click **Lampje opnieuw instellen of testen**, select the actual light state and choose **Knop koppelen zonder test**.
3. By default the button can mute the Windows input. To allow it to unmute as well, enable **Ook automatisch de microfoon aanzetten** and confirm. This affects all apps using that Windows input.
4. Close the window to keep Ara Sync running. Click the tray icon to reopen it. Right-click and select **Afsluiten** to quit.

<img src="docs/Linked.png" width="390" alt="Ara Sync window with the AKG linked, Windows input unmuted and automatic unmuting off">

For an optional live check, choose **Windows-test starten** after selecting the light state. Press once at each beep. This test actually switches Windows mute on and off. You may be audible during the test. Stopping early leaves the last setting in effect.

### Start at sign-in

Create a shortcut to the saved executable. Append ` --tray` after the closing quote in its **Target** field. In File Explorer, open `shell:startup` and place the shortcut there. Remove the shortcut to disable automatic startup. To uninstall, quit from the tray, remove the shortcut and delete the executable.

## Why Windows may warn you

The published executable is **unsigned**. Windows cannot verify its publisher using an Authenticode certificate. [Microsoft Defender SmartScreen](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) can warn about a new file with little download history. Windows 11 [Smart App Control](https://support.microsoft.com/en-gb/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions) can block an unsigned app when it cannot establish trust.

A reputation warning alone does not establish that the file is malicious. A named antivirus detection calls for separate investigation. Keep Windows protections enabled. If you see a detection or a checksum mismatch, do not run the file.

In PowerShell, from the download folder, run

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\AraSync.exe
```

The SHA-256 for **v4.0.0** is

```text
118F8FE5466F06829104BA389ABFAFFAEAC995CD36E0DDE703B802D7D9EA0C4E
```

A matching hash confirms that you have the published file. It cannot guarantee that software is safe. You can review and build the source below.

## How it works and what it can miss

Ara Sync reads button reports from the Ara USB HID interface and matches it to the capture endpoint by Windows device container ID. It uses Windows Core Audio to change and read back the mute setting. It does not record microphone audio, change the playback device, send telemetry or contact a server. It stores the unmute preference under `HKCU\Software\AraSync` as `AutoOpen`.

The tested device uses USB VID `0ECB`, PID `2057`, HID interface `03`. Each recognized press consists of two reports. The observed patterns do not reliably identify the absolute LED state. On startup and reconnect, the app adopts the Windows setting without changing it. A missed press, a different firmware revision or an external mute change can leave the light and Windows out of sync. **The icon reports the Windows setting only.** Check both before a private conversation.

## Build and test

On Windows x64, open PowerShell in a checkout with the .NET Framework 4.8 compiler available. No external packages are required.

```powershell
.\Build.ps1
.\Test.ps1
```

The build produces `AraSync.exe`. The tests use simulated devices and previously observed button timings. They also render the interface and tray icons without changing the system mute setting. The .NET Framework compiler generates a new module ID and timestamp, so a local build can have a different hash from the release.

[Device.cs](Device.cs) handles the AKG and Core Audio. [Logic.cs](Logic.cs) recognizes button presses. [Program.cs](Program.cs), [Tray.cs](Tray.cs) and [Main.xaml](Main.xaml) implement the interface.

## License

[MIT](LICENSE) © 2026 Cyber-Space-nl. Ara Sync is an independent project with no affiliation with AKG or Harman.
