# KVM Switch

A small Windows tray app that switches your monitor's input with a global hotkey. On monitors with a built-in KVM, like the Dell U3425WE, your keyboard and mouse follow the video to the other PC, so one key press moves you between machines.

![The KVM Switch settings window in dark mode](docs/settings.png)

## Why

Monitors with a built-in KVM switch your USB devices along with the video input, which makes them a great way to share one desk between two PCs. Dell Display and Peripheral Manager can do the switching from a hotkey, but in practice its hotkeys stop responding until the app is restarted, or need pressing several times before they register.

KVM Switch does that one job reliably. It talks to the monitor directly over DDC/CI, the same control channel the monitor's own buttons use, and checks the switch actually happened.

## Features

- **Global hotkeys** for each input, registered with Windows so they work from any app.
- **Verified switching**: after sending a switch it reads the input back, and resends if the monitor ignored the command.
- **Tray menu** showing the inputs, with the current one ticked.
- **Settings window** with hotkey recording (just press the combination), warnings when a hotkey is already taken by another app, and automatic discovery of the inputs your monitor supports.
- **Follows the Windows theme**, light or dark.
- **Command line mode** for scripts, Stream Deck buttons and the like.
- **Start with Windows** option.
- **Lightweight**: about 20 MB of RAM and no CPU while idle. It only talks to the monitor when you switch, open the tray menu or open the settings.

## Requirements

- Windows 10 or 11.
- A monitor with **DDC/CI enabled** in its on-screen menu. Most monitors support it; on Dell monitors the setting is usually under **Others**.
- For keyboard and mouse switching, a monitor with a built-in KVM where each video input has a USB upstream port assigned to it. On Dell monitors this is set in the monitor's menu or in Dell Display and Peripheral Manager.

## Installation

1. Download `KvmSwitch.exe` from the [latest release](../../releases/latest). It's a single self-contained file, so there's nothing else to install.
2. Put it somewhere permanent, such as `C:\Program Files\KvmSwitch\`, and run it. A monitor icon appears in the system tray.
3. Double-click the tray icon to open the settings, set up your inputs and hotkeys, and tick **Start with Windows**.
4. **Repeat on every PC connected to the monitor.** The PC that currently has your keyboard is the one that sends the switch, so each PC needs a hotkey to switch to the other.

If you also run Dell Display and Peripheral Manager, turn off its input-switching hotkeys so the two apps don't fight over the same keys.

> **Tip:** each PC really only needs one hotkey: the one that switches *away* to the other machine. Keys F13 to F24 make great dedicated switch keys, since nothing else uses them. Many gaming mice and keyboards can send them from a spare button.

## Usage

### Hotkeys

The defaults are set up for a two-PC desk and can be changed in the settings window:

| Hotkey | Input | Input value |
| --- | --- | --- |
| Ctrl+Alt+1 | DisplayPort - Home | `0x0F` |
| Ctrl+Alt+2 | HDMI - Work | `0x11` |

### Tray menu

Right-click the tray icon to switch inputs directly, open the settings or log, toggle **Start with Windows**, or exit.

### Settings

Double-click the tray icon, or right-click it and choose **Settings…**. Changes apply as soon as you hit **Save**.

- **Monitor model** picks which monitor to control. It's matched against the name Windows gives the monitor, and against the model the monitor reports about itself, so it still works if Windows only knows it as "Generic PnP Monitor". Connected monitors are detected when the window opens.
- **Inputs** lists each input you want to switch to, with a name, an input value and an optional hotkey. **Add from monitor** adds every input your monitor reports that isn't already in the list.
- **Hotkey**: click the box and press the key combination. Backspace clears it. You'll get a warning if another app already uses the combination or another input has it. Hotkeys are paused while the settings window is open so you can record them.
- **Reliability** controls how many times a switch is attempted, how long to wait before checking it worked, and the delay between attempts.

Settings are stored in `%APPDATA%\KvmSwitch\settings.json`. Failed switches and retries are logged to `%APPDATA%\KvmSwitch\kvmswitch.log`.

### Command line

Pass an argument and KVM Switch performs that one action and exits, without starting the tray app:

```
KvmSwitch home          Switch by input name, or a unique part of one
KvmSwitch 0x11          Switch by raw input value (decimal or 0x hex)
KvmSwitch --status      Print the current input
KvmSwitch --help        List the configured inputs
```

The exit code is 0 on success, 1 on failure and 2 for an unknown input.

## How it works

Every video cable (DisplayPort, HDMI, USB-C) carries a small side channel called DDC, originally used by the PC to read the monitor's name and supported resolutions. **DDC/CI** extends it so the PC can send commands back to the monitor. The VESA Monitor Control Command Set (MCCS) gives each monitor setting a code, and code `0x60` is **Input Source**. Switching inputs is a single write of the input's value to that code, using the Windows `dxva2` monitor configuration API.

The input values come from the monitor's capabilities string, which lists every value it accepts. The standard defines some values, such as `0x0F` for DisplayPort 1 and `0x11` for HDMI 1, but manufacturers add their own. On the U3425WE, Thunderbolt is `0x19`. **Add from monitor** reads this list for you.

The KVM part is done entirely by the monitor. Each video input is assigned a USB upstream port, so when the input changes, the monitor's built-in USB hub reconnects your keyboard and mouse to the matching PC.

## Compatibility

Developed and tested with a **Dell U3425WE**, with one PC on DisplayPort and another on HDMI. It should work with any monitor that supports DDC/CI input switching, and the keyboard and mouse switching should work on any monitor whose built-in KVM follows the video input, but other models haven't been tested.

## Troubleshooting

- **Nothing happens when I press the hotkey.** Open the settings and check the hotkey has no warning under it; another app may already own the combination. Also check the switch isn't failing: the log (tray menu > **Open log**) records every failed attempt.
- **"No monitors answered over DDC/CI."** Turn on DDC/CI in the monitor's on-screen menu. Some docks, adapters and laptop HDMI ports don't pass DDC/CI through; run `KvmSwitch --status` on that PC to check.
- **"Add from monitor" can't read the input list.** Reading the list is a long transfer that sometimes arrives garbled, especially while Dell's own software is polling the monitor. KVM Switch retries automatically; if it still fails, try again.
- **The switch works from one PC but not the other.** The other PC needs KVM Switch installed and running too, with a hotkey for switching back.

## Building from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet build -c Release
```

To produce the single self-contained `KvmSwitch.exe` used for releases:

```
dotnet publish KvmSwitch -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
```

## License

[MIT](LICENSE)

## Disclaimer

KVM Switch is an independent project and isn't affiliated with or endorsed by Dell. Dell and U3425WE are trademarks of Dell Inc.
