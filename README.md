# OviPods · WIP

A Windows tray app that requests your AirPods Max when a video starts and lets go when playback stops.

**Work in progress.** Playback detection has been tested with a muted video on Windows 11. The timing tests pass. Taking over from another device, switching the audio output and releasing real headphones still need hardware testing.

## How it works

- After one second of playback, OviPods asks the Windows Bluetooth audio driver to connect and selects the headphones as the default output.
- After 20 seconds with all media paused or stopped, it releases an automatic connection and tries to restore the previous output. Your phone or Mac decides whether to reconnect.
- Press **Win + Alt + A** or click the tray icon to switch manually. Manual connections stay connected. A manual release blocks another automatic attempt until playback has stopped for three seconds.
- Right-click the tray icon to disable automatic switching, open Bluetooth settings or quit.

OviPods uses Windows media sessions. Muted videos and music can trigger a switch. Players that don't publish playback status need the shortcut.

## Run from source

Use Windows 11, the .NET 8 SDK and a Bluetooth adapter managed by Windows. Pair one set of AirPods Max in Windows Bluetooth settings and keep “AirPods” in its name. USB transmitters that appear only as sound cards cannot be controlled through this interface.

```powershell
git clone https://github.com/ovidijusr/ovi-pods.git
cd ovi-pods
dotnet publish OviPods.csproj -c Release -o app
.\app\OviPods.exe
```

The app runs in the notification area. It doesn't install a driver or start at login. The optional [launch script](launch.ps1) adds a Start menu shortcut and launches the app in the signed-in desktop session using a temporary scheduled task.

## Verify

Run `dotnet app/OviPods.dll --test` to check the handoff logic and enumerate audio endpoints. Results go to `%LOCALAPPDATA%\OviPods\events.log`. A passing test with zero endpoints verifies the timing logic only.

To test playback detection without headphones, run `dotnet publish smoke/Probe.csproj -c Release -o smoke/app`, put a short video named `silent.mp4` beside `Probe.exe`, then run the probe while OviPods is open. It plays muted for four seconds. Check the log for playback and idle transitions.

## Implementation

[AirPods Connect](https://github.com/jacobrakaiFoundation/airpods-connect) supplies the Bluetooth driver helper in [BtAudio.cs](BtAudio.cs) under its [MIT licence](LICENSE.airpods-connect). OviPods uses [NAudio](https://github.com/naudio/NAudio) for endpoint discovery and the undocumented Windows PolicyConfig interface for output selection.
