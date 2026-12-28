![Akku-Overlay](docs/banner-en.png)

<p align="center">
  <b>English</b> · <a href="README.de.md">Deutsch</a>
</p>
<p align="center">
  <a href="https://github.com/FGSeRaser/AkkuOverlay/releases/latest"><img src="https://img.shields.io/github/v/release/FGSeRaser/AkkuOverlay?style=for-the-badge&color=4AD68A&label=Download" alt="Latest release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-5CB2FF?style=for-the-badge" alt="Windows 10 and 11">
  <a href="https://github.com/FGSeRaser/AkkuOverlay/actions"><img src="https://img.shields.io/github/actions/workflow/status/FGSeRaser/AkkuOverlay/release.yml?style=for-the-badge&label=Build" alt="Build status"></a>
</p>

Your headset dies mid-match because nobody told you it was at 3 %. **Akku-Overlay** shows the battery of your headset, mouse, keyboard and controller on screen and warns you in time. (*Akku* is German for rechargeable battery.)

## The island

![Island animation](docs/island.gif)

A small pill that pops open when something happens: every 10 %, when you plug in, when a battery is full, or when it's about to die. Prefer a clean screen? Hide the pill and only the animation shows up.

## Six ways to show it

| Mode | What it looks like |
|---|---|
| **Card** | Name, percentage, bar and estimated time left |
| **Mini** | One slim pill, horizontal or stacked |
| **Rings** | A battery ring for each device |
| **Status bar** | Thin bar across the whole screen, top or bottom |
| **Island** | Stays small or hidden, opens with an animation |
| **Edge line** | A few pixels of color along the screen edge |

Pick one for the desktop and another for games. It switches by itself, clicks go straight through, and your game keeps focus.

## Make it yours

![Six themes](docs/themes.png)
![Custom pictures](docs/custom.png)

- **Drag it anywhere, pull a corner to resize.** Every mode remembers its own place and size.
- **Your own background picture** with zoom, position and dimming
- **Your own picture for each device**, your own names, your own warning level
- **Six themes** or your own colors, plus fonts, corners, borders and bar styles
- **Your own warning sound**
- **English and German**

## Supported devices

| Type | Supported | How |
|---|---|---|
| Headsets | Many models from Logitech, Corsair, SteelSeries, HyperX, Audeze, Sony INZONE, EPOS/Sennheiser, ROCCAT, Jabra and Poly ([list](https://github.com/Sapd/HeadsetControl)) | HeadsetControl, included |
| Logitech mice and keyboards | Models that report their battery | G HUB, or directly without it |
| Razer mice and keyboards | Many wireless models | Directly |
| ASUS mice | ROG Chakram, Gladius, Harpe, Keris, Spatha X, Strix, TUF M4, ProArt | Directly |
| SteelSeries mice | Aerox 3/5/9, Prime, Rival 3, Rival 650 | Directly |
| Corsair mice and keyboards | Whatever iCUE reports a battery for | iCUE, see below |
| Controllers | Xbox (rough levels), DualSense, DualShock 4 | Directly |
| Bluetooth | Everything Windows knows a battery level for | Windows |

**Not supported yet:** ASUS headsets over their dongle, most Razer headsets, and smaller mouse brands such as Glorious or Pulsar.

> [!NOTE]
> Support is built from public protocol documentation, and I can't own every device. If yours is missing or shows a wrong value, open **Settings > Devices > Copy diagnostics** and paste it into an [issue](https://github.com/FGSeRaser/AkkuOverlay/issues).

## Install

1. Download `Akku-Overlay.zip` from the [latest release](https://github.com/FGSeRaser/AkkuOverlay/releases/latest) and unzip it to a folder you'll keep.
2. Start `AkkuOverlay.exe`. Keep the `tools` folder next to it, headsets need it.
3. Set your games to **borderless window**. In exclusive fullscreen you usually only hear the warning sound.

Windows may warn about an unknown publisher because the program isn't signed. Choose **More info > Run anyway** if you trust it, or build it yourself.

**Updates** install themselves from this page, but never while a game is running. Each download is checked against its SHA-256 checksum. You can turn this off under **Settings > System**.

<details>
<summary><b>Corsair mice and keyboards</b></summary>

Corsair's license doesn't clearly allow shipping its library, so you add it yourself:

1. Download the [iCUE SDK](https://github.com/CorsairOfficial/cue-sdk/releases).
2. Copy `redist\x64\iCUESDK.x64_2019.dll` into the `tools` folder.
3. Allow third-party control in iCUE and restart Akku-Overlay.

Virtuoso SE/XT and Void headsets don't need this.
</details>

<details>
<summary><b>Good to know</b></summary>

- It's a normal window. It doesn't inject anything into your game.
- The only internet connection is the update check on GitHub. No account, no tracking.
- Some devices only report a voltage, so their percentage is an estimate.
- `Ctrl + Alt + A` shows and hides the overlay.
- `AkkuOverlay.exe --demo` starts with sample devices.
</details>

## Build it yourself

Open `AkkuOverlay.vbproj` in Visual Studio (.NET Framework 4.8) or run `dotnet build -c Release`. GitHub builds the EXE on every push. Raise the version in `src/AssemblyInfo.vb` to publish a new release.

## Thanks

[HeadsetControl](https://github.com/Sapd/HeadsetControl) runs as a separate program and does the headset work. Protocol knowledge also comes from [LGSTrayBattery](https://github.com/andyvorld/LGSTrayBattery), [OpenRazer](https://github.com/openrazer/openrazer), [G-Helper](https://github.com/seerge/g-helper), [rivalcfg](https://github.com/flozz/rivalcfg) and [SDL](https://github.com/libsdl-org/SDL).

Made by [FGSeRaser](https://github.com/FGSeRaser) · [GPL-3.0](LICENSE)
