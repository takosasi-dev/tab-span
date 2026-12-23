# TabSpan

![TabSpan banner: a PC monitor and a tablet side by side, with one window spanning both screens](docs/hero.png)

Software to turn an Android device into an extended monitor for a Windows PC (work in progress).

English | [日本語](README.md)

> [!IMPORTANT]
> **Work in progress.** Phases 1 to 5 are in, and versions up to v0.4.0 mirrored a screen over USB and LAN on the author's PC and a dtab d-01J (Android 7.0). v0.4.1 reworks how the two sides reconnect after a drop. That rework has been checked with automated tests and an Android 7.0 emulator, but not yet on real hardware.

## Contents

- [What it will be](#what-it-will-be)
- [Status](#status)
- [What the measurements showed](#what-the-measurements-showed)
- [Screenshots](#screenshots)
- [Trying the app (v0.4.1)](#trying-the-app-v041)
- [Getting started](#getting-started)
- [Using the probes](#using-the-probes)
- [Building from source](#building-from-source)
- [Safety and privacy](#safety-and-privacy)
- [Manual](#manual)
- [License](#license)

## What it will be

The PC side (a C# / .NET 10 tray app) captures a screen, encodes it as H.264 and sends it. The Android side (Kotlin) decodes it and shows it full screen, and sends touch positions back to the PC. It connects over USB (adb port forwarding) or LAN, wrapped in TLS either way.

```mermaid
flowchart LR
    subgraph PC["Windows PC"]
        A["Capture the screen"] --> B["Encode as H.264"]
        T["Inject touch"]
    end
    subgraph DEV["Android device"]
        C["Decode"] --> D["Show full screen"]
        D --> E["Read touch positions"]
    end
    B -- "TLS (USB or LAN)" --> C
    E -- "Touch coordinates (TLS)" --> T
```

Design rules:

- No display driver is written, installed or reconfigured. You pick a virtual display you installed yourself as the screen to send. Picking a real monitor works as a mirror with no driver at all.
- The PC side never runs as administrator.
- All traffic is TLS, even over USB, and only paired devices get through. The first pairing must happen over USB.
- Video, touch coordinates and screen contents are never stored. Nothing is sent anywhere except the paired device.

## Status

The latest release is [v0.4.1](https://github.com/takosasi-dev/tab-span/releases/tag/v0.4.1) (pre-release). It shows a PC monitor on the device over USB or LAN (mirroring and extending), and you can operate the PC by touching the device. The only device it has been checked on is a dtab d-01J (Android 7.0).

| Phase | What | State |
|---|---|---|
| 0 | Measurements and baseline (probes) | Partly done (breakdown below) |
| 1 | Connection: TLS, pairing, device list, adb reverse | Implemented. Pairing and connecting worked on a dtab d-01J |
| 2 | Video over USB: capture, encode, send, decode and show on the device | Done. Mirroring a real monitor showed up on a dtab d-01J (1920x1080@60). Extending (showing a virtual display) has not been checked on real hardware yet. No hardware encoder can be opened on the author's PC (ffmpeg's `h264_nvenc` fails too), so it encodes in software |
| 3 | Touch | Done. Checked on a dtab d-01J that touch points arrive converted to the right PC screen coordinates (checked without injecting). Operating the PC for real, and two fingers, are still to be checked by the author |
| 4 | LAN, discovery, detaching and attaching the virtual display | Done. Connecting over LAN and the buttons that attach and detach the virtual display worked on the author's PC and a dtab d-01J. Detaching by itself after a disconnect is not checked yet |
| 5 | Resident app and finished windows: tray, settings, diagnostics, single instance, start with Windows, English UI | Done. The author ran it as a tray app on a real PC up to the point where the device connected and showed the screen. The English UI has only been checked without showing a window |
| 6 | Release package and measurements | Partly done: setup guides ([English](docs/setup.en.md), [日本語](docs/setup.ja.md)), [signing](docs/signing.md), `tools\publish.ps1`, [measurements](docs/measurements.md) (mostly not measured yet) |

Phase 0 breakdown:

| Phase 0 item | State |
|---|---|
| Write the PC probe `TabSpan.Probe` | Done |
| Write the Android probe app | Done |
| Monitor list (`monitors`) and screen capture (`capture`) | Done (run) |
| H.264 encoder list (`encoders`) | Done (run) |
| Encoding (`encode`) with a software encoder | Done (run) |
| Encoding (`encode`) with a hardware encoder | Not available on the author's PC (see Phase 2 above) |
| adb check (`adb`) | Done (run) |
| TLS from the device to the PC (`tls` and the device's "TLS のテスト") | Done (connected) |
| Device decoder survey and decode test | Done (run on a dtab d-01J) |
| Detaching and attaching monitors (`detach` / `attach`) | To do (the app's buttons worked) |
| Touch injection (`touch`) | To do |
| Measuring latency by photographing `clock` | To do |
| Trying a virtual display | Attaching and detaching worked. Showing it on the device is to do |
| Comparison with spacedesk | To do |

## What the measurements showed

The device is a dtab d-01J (Android 7.0).

- **Delay when mirroring with the app**: at 1920x1080@30, the median delay from capture on the PC to the frame being decoded on the device was about 16 ms, with no dropped frames (software encoder on the PC). This does not include the time until the picture appears on the device's screen. Since v0.1.1 the device also reports the sizes for which it could actually create a decoder, in addition to what the decoder itself reports, so on the dtab it sends 1920x1080 without scaling even at 60 fps (median about 16 ms at 1920x1080@60, no dropped frames). If decoding fails, the PC steps the size down one level at a time.
- **TLS**: the device connected to the PC's `tls` over USB (`adb reverse`) with TLS 1.2 (ECDHE-ECDSA, AES-256-GCM).
- **Decoding**: the device's hardware decoder (`OMX.IMG.MSVDX.Decoder.AVC`) decoded every size tried, 1280x720 to 2560x1600 at 30 fps and 60 fps, faster than real time. That includes sizes the decoder itself reports as unsupported (1920x1080@60, 1920x1200, 2560x1440, 2560x1600).
- **Software decoder**: `OMX.google.h264.decoder` managed about 48 fps at 2560x1600, with a delay of 90 to 200 ms.
- **PC encoding**: no hardware encoder can be opened on the author's PC (ffmpeg's `h264_nvenc` fails too). The software encoder took about 2.5 ms per frame at 1920x1080.
- **Reconnecting after a drop** (v0.4.1, Android 7.0 emulator): when only the device side dropped, the picture was back in 2.1 seconds (10.4 seconds in v0.4.0). When the PC froze, the device noticed in 5.2 to 5.5 seconds (v0.4.0 still showed the frozen picture after 14 seconds).

Hardware decoder results (decoding to a Surface; synthetic video at 8 Mbps):

| Size | 30 fps: speed | 30 fps: delay | 60 fps: speed | 60 fps: delay |
|---|---:|---:|---:|---:|
| 1280x720 | 457 fps | 5.8 ms | 483 fps | 6.0 ms |
| 1280x800 | 425 fps | 7.8 ms | 443 fps | 7.3 ms |
| 1920x1080 | 223 fps | 10.7 ms | 230 fps | 9.8 ms |
| 1920x1200 | 203 fps | 10.9 ms | 209 fps | 10.2 ms |
| 2560x1440 | 125 fps | 17.0 ms | 128 fps | 12.4 ms |
| 2560x1600 | 115 fps | 14.4 ms | 116 fps | 13.4 ms |

- Speed: frames per second out when fed as fast as possible.
- Delay: median time from feeding a frame to getting the picture, when fed at real-time intervals.

These are results from one device with synthetic video. Other devices, or real desktop content, will differ.

## Screenshots

| PC: main window | Device: home |
|---|---|
| ![The PC window: the state and the device name at the top, then the list of screens to show and the Add device button](docs/images/pc-main.en.png) | ![The device's home screen: a paired PC and the Add PC button](docs/images/tablet-home.en.png) |

The names and numbers shown are made up.

The Android probe open on a dtab d-01J. When it starts, it surveys the device and its decoders on its own.

<img src="docs/images/android-probe.png" alt="The Android probe screen: a port field and the TLS test and decode test buttons at the top, and the device and decoder survey below" width="360">

## Trying the app (v0.4.1)

It shows a PC monitor on the device over USB or LAN, and you can operate the PC by touching the device. Choosing a real monitor mirrors it; choosing a virtual display (Virtual Display Driver) extends the desktop.

> [!WARNING]
> What has worked on the author's PC and a dtab d-01J, with versions up to v0.4.0: mirroring over USB (1920x1080@60), connecting over LAN, the buttons that attach and detach the virtual display, and disconnecting from the device's menu. The reconnection fixes in v0.4.1 have been checked with automated tests and an Android 7.0 emulator only. Extending onto a virtual display, detaching it by itself after a disconnect, and two-finger touch have not been checked on real hardware yet.

The full setup steps are in [docs/setup.en.md](docs/setup.en.md).

### Short version

1. Download `TabSpan-v0.4.1-win-x64.zip` from the [v0.4.1 release](https://github.com/takosasi-dev/tab-span/releases/tag/v0.4.1) and extract it somewhere you will not move it from later (the firewall permission and the "start with Windows" setting are tied to where the exe is). It includes the .NET 10 runtime, so you do not need to install .NET.
2. Download `TabSpan-v0.4.1-android.apk` from the same release and install it (`adb install -r TabSpan-v0.4.1-android.apk`). The APK is **a stopgap signed with the debug key** ([docs/signing.md](docs/signing.md)).
3. Connect the device by USB and start `TabSpan.App.exe` on the PC (no administrator rights needed). The exe is not code-signed, so SmartScreen may ask you to confirm.
4. Choose the screen to show, press "Add device", then press "Add PC" in TabSpan on the device. If both 6-digit numbers match, press "Allow" on the PC.

After that, opening TabSpan on the device connects by itself, trying USB (127.0.0.1), then the last address, then an address you typed, then LAN discovery.

### PC windows

| Where | What you can do |
|---|---|
| Tray | Shows the state (waiting, connected, showing, problem) by the icon's shape and colour. Open, toggle touch, stop showing, quit. Closing the window hides it in the tray |
| Main | State, the connected device, the screen to show, add device, disconnect |
| Settings | USB, LAN, port, adb location; frame rate cap, resolution cap and bit rate; detach the virtual display after a disconnect (seconds); touch and its hotkey; start with Windows; language (日本語 / English); unpair devices; recreate this PC's key; reset to defaults |
| Diagnostics | Delay breakdown (capture to send, send to arrival, arrival to decode, total, 50% and 95%), frame rate, dropped frames, round trip, data rate, a 60-second graph, copy the numbers |
| Getting started | The three steps (virtual display, adb, USB debugging) with done marks. Commands are only copied; TabSpan never runs them |

Starting TabSpan a second time brings the running one to the front. Keyboard: `Ctrl+1`–`4` switch tabs, `F5` refreshes the monitor list, `Esc` hides to the tray, `Ctrl+Alt+T` (configurable) toggles touch.

### Device screens

- On the video screen, the Back action opens a menu from the bottom (send touch to the PC, show diagnostics, disconnect, close). While the PC has touch turned off, the switch cannot be pressed.
- Settings (top right of the home screen) lets you unpair a PC, type its address (LAN), connect automatically on start, show diagnostics and share the logs.

### Connecting over LAN

Pair over USB once, then turn on "Connect over LAN" in the PC settings. **If Windows Firewall asks, allow private networks only.** Pairing works only over USB. The PC does not answer discovery from devices that are not paired.

### Virtual display

If you choose a virtual display and it is detached, TabSpan attaches it before showing it. If the device does not reconnect within the set time after disconnecting (30 seconds by default), TabSpan removes it from the desktop, and puts it back where it was on reconnect. Real monitors are never touched.

### Where data is kept

| Where | What |
|---|---|
| `%APPDATA%\TabSpan` | Settings (`settings.json`), the PC's identity key (`identity.bin`, protected with Windows DPAPI so only that user can read it), the list of paired devices (`devices.json`), and where detached virtual displays were (`state.json`) |
| `%LOCALAPPDATA%\TabSpan\logs` | Logs (`tabspan-<date>.log`; a new file every 5 MB, files older than 14 days are deleted at startup) |
| TabSpan's private storage on the device | The device ID, paired PCs, and the device settings and logs (same rules) |

### Trying it without a window (`TabSpan.Probe serve`)

`TabSpan.Probe.exe serve` runs the same parts as the app, without a window, and listens and mirrors. It uses the same data locations as the app.

```powershell
# First time: accept pairing for 120 seconds
TabSpan.Probe.exe serve --pair
# After that
TabSpan.Probe.exe serve
```

With `--pair`, pressing "Add PC" on the device prints `PAIRING CODE <6 digits>`. Type the 6 digits shown on the device into standard input; it allows the device only if they match. You can also pass them up front with `--approve-code <6 digits>`. Other options: `--monitor <id>` (the monitor to mirror; a `DeviceName` printed by `monitors`), `--fps 30|60`, `--bitrate <Mbps>`, `--seconds <N>`, `--software` (software encoder only), `--no-adb` (you set up adb reverse yourself), `--touch log|inject` (touch: `log` prints the contacts it would inject without injecting, `inject` really injects; `t` toggles either one; without it, touch is off) and `--lan` (also listen on the LAN). Press Ctrl+C or `q` to stop.

## Getting started

From here on, this is about the measurement tools (Phase 0 probes) used to settle the design.

### Install the Android probe

Android 7.0 or later.

1. Download `TabSpan-Probe-v0.1.0-android.apk` from the [v0.1.0 release](https://github.com/takosasi-dev/tab-span/releases/tag/v0.1.0) (the probe has not changed since v0.0.2).
2. Install it. From the PC: `adb install TabSpan-Probe-v0.1.0-android.apk`. To open it on the device directly, you need to allow installing apps from unknown sources (where that setting is depends on the device).
3. Open "TabSpan Probe" on the device. The survey starts on its own and ends with `--- 終わり ---` ("end").

> [!NOTE]
> The APK is **a temporary build signed with a debug key**. Once it moves to the real key you will need to uninstall it and install again.

### Get the PC probe

The PC probe (`TabSpan.Probe.exe`) is in `TabSpan-v0.4.1-win-x64.zip` on the [v0.4.1 release](https://github.com/takosasi-dev/tab-span/releases/tag/v0.4.1), next to the app. You can also [build it from source](#building-from-source).

## Using the probes

The probes' output is in Japanese. The quoted labels below are what you will see on screen.

### PC probe (`TabSpan.Probe.exe`)

Run it from a non-elevated PowerShell. Run it with no arguments to see the usage. `<id>` is a `DeviceName` printed by `monitors` (for example `\\.\DISPLAY2`).

| Subcommand | What it does | Caution |
|---|---|---|
| `monitors` | Lists monitors (name, id, size, position, attached or not, primary or not) | |
| `capture <id>` | Captures that monitor for 5 seconds and reports frame count, size, and whether the cursor and border settings took effect | Captured images are not saved |
| `encoders` | Lists H.264 encoders and the properties they support | |
| `encode <id>` | Captures and encodes for 5 seconds and reports frames, key frames, bytes and encode time | Neither images nor encoded data are saved |
| `detach <id>` | Removes that monitor from the desktop | **The screen goes away.** Asks first |
| `attach <id> [x y width height]` | Puts a detached monitor back on the desktop | **Changes your display layout.** Asks first |
| `touch <x> <y>` | Taps that point once, then tries a 3-second long press four times | **Whatever is at that point really gets pressed.** Asks first |
| `adb` | Shows where adb is, its version and connected devices (serials masked) | May start the adb server |
| `clock` | Shows a millisecond clock window (for measuring latency by photo) | **Opens a window.** Close it to finish |
| `tls <port>` | Opens a TLS listener on 127.0.0.1 for 60 seconds (for a connection test from the device) | Listens on 127.0.0.1 only |

`detach`, `attach`, `touch` and `clock` make real changes to your screen or input. Read the matching part of the [manual](#manual) before running them.

### Android probe

| Control | What it does |
|---|---|
| Opening the app | Shows device info, screen size, the `video/avc` decoders, and for each candidate size what the decoder reports and whether configure succeeds |
| Port field | The port the TLS test connects to (47815 by default) |
| "TLS のテスト" (TLS test) | Connects to that port on 127.0.0.1 with TLS 1.2 and shows the result and the peer certificate fingerprint |
| "復号のテスト" (decode test) | Decodes the H.264 files you placed with each decoder and measures speed and delay |

Every line also goes to logcat (tag `TabSpanProbe`). On the PC, `adb logcat -s TabSpanProbe` shows them.

You can also start the tests from adb:

```powershell
# TLS test (port 47815)
adb shell am start -n io.github.takosasidev.tabspan.probe/.MainActivity --es action tls --ei port 47815
# Decode test
adb shell am start -n io.github.takosasidev.tabspan.probe/.MainActivity --es action decode-test
```

### TLS test

1. On the PC, run `TabSpan.Probe.exe tls 47815`. It prints the certificate's SHA-256 fingerprint and listens for 60 seconds.
2. In another PowerShell, run `adb reverse tcp:47815 tcp:47815`. The device's 127.0.0.1:47815 now reaches the PC.
3. Within those 60 seconds, tap "TLS のテスト" in the app. The app runs its jobs one at a time, so if the startup survey or a decode test is still running, wait for `--- 終わり ---` first (best done before step 1).
4. Check that the fingerprint on the PC (`証明書の SHA-256 の指紋`) matches the one on the device (`相手の証明書の SHA-256 の指紋`). Both are upper-case hex with no separators.

Example output (an example; the fingerprint is made up):

```text
PC:     証明書の SHA-256 の指紋: 0A1B2C3D4E5F60718293A4B5C6D7E8F90A1B2C3D4E5F60718293A4B5C6D7E8F9
PC:     接続 1 (12 秒後): TLS の版 = Tls12、暗号スイート = TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384
Device: TLS の結果: 成功
Device: 相手の証明書の SHA-256 の指紋: 0A1B2C3D4E5F60718293A4B5C6D7E8F90A1B2C3D4E5F60718293A4B5C6D7E8F9
```

### Decode test

1. Tap "復号のテスト" once in the app. The `置き場:` (location) line shows the folder to put videos in. It looks like `/storage/emulated/0/Android/data/io.github.takosasidev.tabspan.probe/files`; from adb, `/sdcard/Android/data/io.github.takosasidev.tabspan.probe/files` is the same place.
2. Make the videos on the PC. They must be raw H.264 (Annex B) with an AUD at the start of each frame, named `tabspan_<width>x<height>_<fps>.h264`. With ffmpeg:

   ```powershell
   ffmpeg -f lavfi -i testsrc2=size=1280x800:rate=30 -t 5 -c:v libx264 -profile:v main -bf 0 -g 60 -b:v 8M -x264-params aud=1 -f h264 tabspan_1280x800_30.h264
   ```

3. Put them in that folder: `adb push tabspan_1280x800_30.h264 /sdcard/Android/data/io.github.takosasidev.tabspan.probe/files/`
4. Tap "復号のテスト" again. It measures speed and delay for each decoder and prints a table at the end. This can take a few minutes (each measurement gives up after 20 seconds).

Reading the table cells:

| Cell | Meaning |
|---|---|
| `425.0fps/7.8ms` | Speed / median delay |
| Ends with `BB` | Could not decode to a Surface, so it was measured with ByteBuffer output |
| Ends with `(140/150枚)` | Fewer pictures came out than were fed in |
| `時間切れ 0/150枚` (timed out) and similar | Could not be measured (reason, and pictures out) |

The `R-4(1280x800@30 を復号できるか)` line under the table says whether any decoder decoded every frame of the 1280x800@30 video at 30 fps or faster. Without `tabspan_1280x800_30.h264` it says it cannot decide (`判定できない`).

## Building from source

### PC (app and probe)

- Windows 11 (x64)
- .NET 10 SDK
- The Windows SDK reference comes automatically with the project's target framework (`net10.0-windows10.0.22621.0`). Nothing else to install.

```powershell
dotnet build pc\TabSpan.sln -c Release
```

The exes end up at `pc\src\TabSpan.App\bin\Release\net10.0-windows10.0.22621.0\win-x64\TabSpan.App.exe` and `pc\src\TabSpan.Probe\bin\Release\net10.0-windows10.0.22621.0\win-x64\TabSpan.Probe.exe`.

### Android (app and probe)

- JDK 17
- Android SDK (compileSdk 35)
- Put the SDK location in `android\local.properties` (this file is not committed).

```properties
sdk.dir=C\:\\Android\\Sdk
```

```powershell
cd android
.\gradlew.bat assembleDebug
```

The APKs end up at `android\app\build\outputs\apk\debug\app-debug.apk` (the app) and `android\probe\build\outputs\apk\debug\probe-debug.apk` (the probe).

## Safety and privacy

### The app (App, `serve` and TabSpan on the device)

- **Video is not saved**: captured screens and encoded video are not written to files.
- **What it keeps**: settings, the PC's identity key, the list of paired devices, and logs ([where](#where-data-is-kept)). The identity key is protected with Windows DPAPI so only that user can read it. Logs are designed not to contain video, touch coordinates, tokens or private keys.
- **It only talks to paired devices**: by default the PC listens only on 127.0.0.1 (port 47815 by default). The device reaches it over USB (adb reverse) and connects with TLS. Only when you turn on "Connect over LAN" does the PC also listen on the LAN over TCP and UDP (discovery), and it only answers paired devices. Nothing is sent anywhere else (no HTTP). The device app's only permissions are INTERNET and ACCESS_NETWORK_STATE.
- **Pairing**: only accepted from a device connected by USB. Only a device whose 6-digit number matches the one on the PC, and that you allow on the PC, is added to the list.

### Measurement tools (probes)

- **Nothing is saved**: captured screens, encoded video and results are not written to files (`serve` follows the app's rules above). Results only go to the console and the device screen (and logcat). The key for the `tls` certificate is placed in your Windows user key store for a short time and removed when the probe is done with it.
- **Nothing goes out**: the PC's `tls` listens only on 127.0.0.1, and the device app only connects to 127.0.0.1. The device app's only permission is INTERNET.
- **The TLS test does not validate the certificate** (probe only). Confirm that the peer really is your PC by comparing the fingerprints shown on both sides.
- **`detach` can remove a real monitor too.** Before detaching it prints a command that puts the monitor back at the same position and size. Note it down before pressing `y`. It refuses the primary monitor and the last attached monitor.
- **The output contains details of your PC**, such as monitor and adapter names and device IDs. Do not paste it in public places as is.

## Manual

A manual for the measurement tools (the probes; PDF, Japanese only), with steps and screenshots, is attached to the [v0.3.0 release](https://github.com/takosasi-dev/tab-span/releases/tag/v0.3.0). The manual's source is in [`docs/manual/`](docs/manual/). The app itself is covered by this README and the [setup guide](docs/setup.en.md).

## License

MIT ([LICENSE](LICENSE)). Third-party licenses are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md), with the full texts in [licenses/](licenses/).
