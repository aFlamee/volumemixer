# Contributing to Volume Mixer

Reports from other keyboards, audio devices, and browsers are welcome. If a change needs a new Windows driver, browser permission, or background service, please [open an issue](https://github.com/aFlamee/volumemixer/issues/new/choose) to discuss it first. Follow the [code of conduct](CODE_OF_CONDUCT.md) in project discussions.

## Run a local build

Use Windows x64, the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and Node.js 22 or later. Node runs the extension tests. There are no npm dependencies.

1. Fork the repository, clone your fork, and create a branch from `main`.
2. If Mixer is running, choose **Beenden** in its tray menu. A second launch opens the existing instance.
3. From the repository root, run `dotnet run --project Mixer.vbproj -c Release`.

The development build shares settings with the installed app under `%LOCALAPPDATA%\Volumemixer`. Clicking **Erweiterung** registers the running executable as the native host. To switch back, quit the development build, start the installed app, and click **Erweiterung** again.

## Check your change

Run the same build and tests as GitHub Actions.

```powershell
dotnet build tests/Mixer.Checks.vbproj -c Release -warnaserror
dotnet run --project tests/Mixer.Checks.vbproj -c Release --no-build -- --no-audio
node --test tests/helium.test.mjs
```

For changes to audio handling, use an active default output and run the full suite.

```powershell
dotnet run --project tests/Mixer.Checks.vbproj -c Release
```

The audio test creates its own quiet playback session, measures gain, and checks mute and recovery. Leave the master volume unchanged while it runs.

For changes to tab handling, try two playing tabs in Helium. Adjust one, mute it, then pause it. Check that the other keeps its level. Use sample titles in screenshots.

To build the self-contained Windows ZIP and print its SHA-256 digest, run `./scripts/Publish-Portable.ps1` from PowerShell. The script writes `dist/Mixer-Portable.zip`.

## Open a pull request

Keep the change focused. Explain the problem, how you tested it, and any hardware you relied on. Include before and after screenshots for visible changes. English and German are both welcome.

Target `main`. GitHub requires the Windows check to pass and review conversations to be resolved. Maintainers squash merge the change. Contributions use the [MIT license](LICENSE).
