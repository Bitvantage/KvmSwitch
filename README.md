# KVM Switch

A tiny tray app that switches the input on a Dell U3425WE (or any DDC/CI monitor) using global hotkeys. It writes VCP code `0x60` (Input Source) directly, so the monitor's built-in KVM moves the USB upstream along with the video.

## Why it's reliable

- Hotkeys use `RegisterHotKey`, so Windows delivers them straight to the app; there's no keyboard hook to silently die.
- The monitor is re-enumerated on every switch, so stale handles after sleep, display changes or input switches can't break it.
- After sending a switch it reads the input back and resends if the monitor ignored the command (up to `MaximumAttempts`).
- Presses while a switch is in flight are ignored, so mashing the hotkey doesn't queue up a ping-pong.

## Setup

Install it on **every** PC connected to the monitor, because the PC that currently owns the keyboard is the one that has to send the switch.

1. Turn off the hotkeys in Dell Display and Peripheral Manager (Input Source > Hotkeys) so the two apps don't fight.
2. Build and run `KvmSwitch.exe`, then right-click the tray icon and tick **Start with Windows**.

Default hotkeys:

| Hotkey | Input | VCP value |
| --- | --- | --- |
| Ctrl+Alt+1 | DisplayPort - Home | `0x0F` (15) |
| Ctrl+Alt+2 | HDMI - Work | `0x11` (17) |

The U3425WE also has a Thunderbolt input (`0x19`); use **Add from monitor** in the settings window if you need it.

## Building

```
dotnet build -c Release
```

To publish a single exe for a PC that doesn't have the .NET 10 Desktop Runtime installed:

```
dotnet publish KvmSwitch -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
```

## Settings

Double-click the tray icon (or right-click > **Settings…**) to edit the monitor, inputs, hotkeys and retry behaviour. Changes apply as soon as you hit Save. The window and tray menu follow the Windows light/dark app theme.

- **Monitor model** picks which monitor to control. It's matched against the Windows monitor name, falling back to the model in the monitor's DDC/CI capabilities if Windows only knows it as "Generic PnP Monitor". Connected monitors are detected when the window opens.
- **Add from monitor** adds every input value the monitor reports that isn't already in the list.
- **Hotkey**: click the box and press the combination. It warns you if the hotkey is already taken by another app or assigned to another input. Global hotkeys are paused while the settings window is open so they can be recorded.

Everything is stored in `%APPDATA%\KvmSwitch\settings.json`, which can also be edited by hand (`VcpValue` is decimal there; hotkeys are written like `Ctrl+Alt+1` using any [Keys](https://learn.microsoft.com/dotnet/api/system.windows.forms.keys) name). Hand edits are picked up the next time the settings window is closed or the app starts.

Failed switches and retries are logged to `%APPDATA%\KvmSwitch\kvmswitch.log` (tray menu > **Open log**).

## Command line

```
KvmSwitch home          switch by name, part of a name...
KvmSwitch 0x11          ...or raw VCP value
KvmSwitch --status      print the current input
```

Exit code is 0 on success, 1 on failure, 2 for an unknown input, which makes it handy for Stream Deck buttons or scripts.
