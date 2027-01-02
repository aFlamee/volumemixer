# <img src="assets/icon.svg" width="38" height="38" alt=""> Volume Mixer

**Control one Windows app at a time with your keyboard's volume knob.**

I built this for my own desk. In the middle of a Rainbow Six match, I wanted to turn down Discord without touching the game audio. My Keychron V6 Max has four spare keys next to the knob, so I mapped one to each app. I also use Helium, so I wrote a Chromium extension to give each playing tab its own slider.

[**Download for Windows x64**](https://github.com/aFlamee/volumemixer/releases/latest/download/Mixer-Portable.zip) · [Release notes](https://github.com/aFlamee/volumemixer/releases/latest) · [Deutsche Anleitung](docs/README.de.md) · [Contributing](CONTRIBUTING.md)

<p align="center">
  <img src="docs/mixer.png" width="318" alt="Mixer with separate volume sliders for Spotify, Discord, Helium, YouTube and Twitch">
  <img src="docs/settings.png" width="318" alt="Settings with four app shortcuts and a two-point volume step">
</p>

## Get started

1. Extract the ZIP to a folder you want to keep. Run **Mixer.exe**. The portable build includes the .NET runtime.
2. Start playback in an app. Click its name in Mixer. The green row shows which app the volume keys control.
3. Turn the knob or press the volume keys. Press mute to toggle sound for the selected app. Select **System** to return to master volume.

Mixer starts in English. To switch to German, click the gear and select **Deutsch** under **Language**. Mixer applies the change immediately and remembers your choice.

The app runs on 64-bit Windows 10 and 11. The panel stays above normal desktop windows. Exclusive fullscreen games and secure Windows dialogs can cover it.

<img src="docs/floating-logo.png" align="right" width="56" alt="Floating Mixer logo">

Click the green logo next to **Mixer** to collapse the panel. Drag the floating logo where you want it. Click it again to reopen the panel. Your volume keys still control the selected app while the panel is collapsed.

Drag an app's logo up or down to move its row. Mixer remembers the order. **System** stays at the top, and Helium's tabs move with Helium.

**×** hides the panel in the system tray. Right-click the tray icon and choose **Quit** to exit. To start in the tray at sign-in, open **Settings** and turn on **Start with Windows**.

## Use your own keyboard

Any keyboard that sends the standard Windows volume and mute commands can control the selected app. You can also use the sliders without a keyboard. The symbols below match the keys on my V6 Max.

| Key | Windows key | Default target |
| :--: | :-- | :-- |
| ○ | F13 | Spotify |
| △ | F14 | Discord |
| □ | F15 | Helium |
| × | F16 | System |

Pressing the same shortcut again keeps the app selected. To control system volume, click **System** or press its shortcut. F16 selects **System** by default. I remapped it to Rainbow Six on my machine.

Open **Settings** with the gear icon. Click a shortcut and press a replacement, or use **+** to pick an executable. **Step size** sets how far the volume moves with each press, from 1 to 10 percentage points. Mixer registers global hotkeys with Windows and leaves your keyboard firmware alone.

## Control individual Helium tabs

The browser-wide slider works out of the box. For separate tabs, install the optional [Manifest V3 extension](https://github.com/aFlamee/volumemixer/tree/main/helium). I tested the native messaging setup with **Helium**. Other Chromium browsers may use a different host registration.

1. In Mixer, open **Settings** and click **Extension** beside **Helium tabs**. Mixer opens the extension folder and registers its current executable for your Windows account.
2. In Helium, open `chrome://extensions` and enable **Developer mode**.
3. Choose **Load unpacked** and select `%LOCALAPPDATA%\Volumemixer\Helium`.
4. Reload any media pages you already had open. Play a video or audio clip, then select its row under Helium.

The extension uses Helium's display language and falls back to English. To update an existing installation, repeat step 1 and reload the extension in Helium. Repeat step 1 if you move Mixer to a different folder.

The Helium slider affects every tab. Each tab slider controls the audio and video elements on that page. Private windows, browser pages, and sites that use only Web Audio have no separate row.

The extension runs on HTTP and HTTPS pages to detect playback. It sends playing tab titles, IDs, volume, mute state, and command status to the local app through Native Messaging. Mixer keeps titles in memory and sends no data to a remote service.

## Adjust quiet audio

Drag the slider toward a 10% mark and it snaps into place within two percentage points. For a value like 49% or 51%, click directly on the slider, drag again from 50%, or hold **Shift** as you drag. **Shift + mouse wheel** and the arrow keys move one point at a time.

The amber half adds gain up to **200%**, about 6 dB for a quiet signal. Start low, especially with headphones.

Above 100%, Mixer captures the selected app's audio locally, limits peaks, and plays it through the same output. This can add latency. While boost is active, the app appears near zero in the Windows volume mixer. Changing its Windows level ends boost. Mixer restores the previous level on exit, or on the next launch after a crash.

System volume and system sounds stop at 100%. App boost requires active playback and Windows process loopback. Protected media and some cross-origin streams cannot use tab boost.

## Build from source

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows x64. From the repository root, run

```powershell
dotnet run --project Mixer.vbproj -c Release
```

See the [contribution guide](CONTRIBUTING.md) for tests and packaging. [Report a bug](https://github.com/aFlamee/volumemixer/issues/new/choose) or [report a security issue privately](SECURITY.md).

## License

The app and extension use the [MIT license](LICENSE). [NAudio](assets/NAudio-Lizenz.txt) and the [Manrope-derived fonts](assets/Manrope-Lizenz.txt) retain their own licenses. Product names and logos belong to their respective owners.
