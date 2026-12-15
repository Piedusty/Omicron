<div align="center">
  <img src="https://github.com/user-attachments/assets/3f923872-68cc-4463-b8a9-571539f129ae" alt="Omicron logo" width="88" />
  <h1>Omicron</h1>
  <p><strong>A compact Windows screen recorder for capturing your screen, a window, or a custom region.</strong></p>

  <p>
    <img src="https://img.shields.io/badge/Windows-10%20%2B-0078D6?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 10 and newer" />
    <img src="https://img.shields.io/badge/.NET-8-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 8" />
    <img src="https://img.shields.io/badge/Architecture-x64-555555?style=for-the-badge" alt="x64" />
  </p>
</div>

---

## Preview

<p align="center">
  <img src="https://github.com/user-attachments/assets/6cb9d78f-0d0e-4fe8-a10c-13cfada53dd3" alt="Omicron recording bar showing capture modes, display selection, and quality preset" width="100%" />
</p>

<p align="center"><em>Choose a capture mode, display, and recording quality from the compact recording bar.</em></p>

### Settings

<p align="center">
  <img src="https://github.com/user-attachments/assets/72bb8169-0f30-43cd-aeb5-71b5d2fd78c0" alt="Omicron settings for save location, audio, hotkeys, cursor, countdown, and tray behavior" width="420" />
</p>

---

## Features

- **Three capture modes** — Record an entire display, select a window, or draw a custom region.
- **MP4 video** — Save recordings as H.264 MP4 files.
- **Flexible audio** — Capture system audio, microphone audio, both, or neither.
- **Quality presets** — Choose Low (720p, 30 fps), Medium (1080p, 30 fps), High (1080p, 60 fps), or Ultra (native resolution, 60 fps).
- **Custom recording controls** — Choose the save folder, show or hide the cursor, and enable a three-second countdown.
- **Keyboard shortcuts** — Start or stop with `Ctrl + Shift + R` and pause or resume with `Ctrl + Shift + P`. Both shortcuts can be changed in Settings.
- **Multi-display support** — Pick a display and see its resolution before recording.
- **Compact desktop bar** — Keep the controls accessible, or minimize Omicron to the system tray while recording.
- **Portable build** — The self-contained Windows x64 release includes the .NET runtime; a separate .NET installation is not required to run it.

---

## Download and run

Download the Omicron release ZIP and extract it. The ZIP should contain `Omicron.exe` and `omicron.ico`. Run `Omicron.exe` to open the recorder.

Choose a capture mode and quality from the recording bar, then click the red record button. Use the pause button or keyboard shortcut to pause and resume. Omicron saves MP4 recordings to the configured folder, which defaults to your Videos folder under `Omicron`.

> Windows Graphics Capture and Media Foundation must be available on the PC. Omicron checks capture support when recording starts.

---

## Keyboard shortcuts

| Action | Default shortcut |
| --- | --- |
| Start / stop recording | `Ctrl + Shift + R` |
| Pause / resume recording | `Ctrl + Shift + P` |

Change either shortcut from **Settings → Hotkeys**.

---

## Build from source

**Requirements:** Windows 10 (build 19041) or newer, and the .NET 8 SDK.

From the directory containing `Omicron.csproj`, publish a self-contained, single-file Windows x64 build:

```powershell
dotnet publish .\Omicron.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=none `
  -p:EnableWindowsTargeting=true `
  -o .\dist
```

The executable is written to `dist\Omicron.exe`. Copy `omicron.ico` into `dist` if it is not already present:

```powershell
Copy-Item .\omicron.ico .\dist\omicron.ico -Force
```

---

## Project structure

```text
Omicron/
├── Program.cs        # WinForms interface, settings, capture selection, and hotkeys
├── CaptureEngine.cs  # Screen capture, video encoding, and audio capture
├── Omicron.csproj    # .NET 8 Windows project configuration
├── omicron.ico       # Application icon
└── build.bat         # Windows publish helper
```

---

## Tech

Omicron is built with C# and .NET 8 WinForms. It uses Windows Graphics Capture for video frames, Media Foundation for H.264/MP4 encoding, and Windows audio capture APIs for optional system and microphone audio.
