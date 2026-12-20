# Freddie

Freddie is a standalone bass amp simulator inspired by the Aguilar AG500. It runs on Windows, macOS and Linux. Plug your bass into an audio interface to play live, or run a recorded bass track through the same rig and save it as a WAV.

**[Releases](https://github.com/koalyptusoil/Freddie/releases)** · [User guide](GUIDE.md) · [Windows setup](WINDOWS.txt) · [Report a bug](https://github.com/koalyptusoil/Freddie/issues)

Hear the same riff through three factory presets — [Studio Clean](examples/clean.wav?raw=true), [Deep Pocket](examples/deep.wav?raw=true) and [Grit & Growl](examples/growl.wav?raw=true).

![Freddie with Studio Clean selected, the F-500 amp head, a Studio 4×10 cabinet and four live patch slots](examples/panel.png)

## Get playing

You can [run Freddie from source](#build-from-source) or grab a ZIP from [Releases](https://github.com/koalyptusoil/Freddie/releases). Each ZIP includes the .NET runtime. Extract the whole folder before launching Freddie.

| Platform | ZIP ending | Launch | Audio |
| --- | --- | --- | --- |
| Windows | `win-x64` for Intel or AMD, `win-arm64` for ARM | Open `Freddie.exe` | WASAPI or ASIO |
| macOS | `osx-arm64` for Apple Silicon, `osx-x64` for Intel | Move `Freddie.app` to Applications and open it | CoreAudio |
| Linux | `linux-x64` | Run `./Freddie` | JACK or PipeWire JACK |

Windows and macOS builds are unsigned. The macOS app hasn’t been notarized.

1. Plug into the instrument input on your interface and turn your headphones or monitors down.
2. In **Settings**, choose that input and your playback outputs. Click **Start**. Freddie reconnects automatically on the next launch if those channels are available.
3. Select **Studio Clean** and bring up the volume. If you hear two bass signals, switch off direct monitoring on your interface.

## Find your sound

| Key | View | Try this |
| --- | --- | --- |
| **T** | [Tuner](GUIDE.md#bass-tuner) | Pluck one string in chromatic mode, or choose a four-, five- or six-string tuning and strum. Green means you’re within ±10 cents. The tuner mutes your output by default. Press **T** again to return. |
| **S** | [Stompboxes](GUIDE.md#di-pedals) | Click the DI pedal’s nameplate to switch between BDI-21 and Meowglass Bsebby. [Hear both pedals](examples/di-comparison.wav?raw=true). |
| **A** | [Amp/Cab](GUIDE.md#cab-designer) | Leave the amp on and turn **Mix** down to 0% for the transformer DI. Turn it up to blend in a cabinet. Open **Designer** to move the mics or **Load IR** to use your own cabinet WAV. |
| **E** | [Post EQ](GUIDE.md#parametric-eq) | Use the eight-band EQ to adjust the whole rig after the DI and cabinet blend. |

**Try a fill with some grit.** Select Studio Clean and press **Ctrl+1** to store it. Switch to Grit & Growl and press **Ctrl+2**. Use **Cmd** on Mac. Press **1** to go clean, hold **Space** for the fill, and release it to drop back to clean. [Hear the switch](examples/patches.wav?raw=true) or [set up all four slots](GUIDE.md#live-patch-switching).

## Keep your settings

Click the preset name and choose **Show preset folder**. Freddie saves the seven factory sounds as editable JSON files in `Documents/Freddie Data/Presets`. **Save preset** starts there too. Save your edits under a new name before using **Reset preset** to restore a factory sound.

Right-click a knob and choose **Learn MIDI CC** to map a hardware control. [MIDI assignments](GUIDE.md#midi-control) stay in place when you switch presets.

## Render a bass track

From the extracted Linux folder, try the demo riff or supply your own recording. Choose a fresh output filename each time.

```sh
./Freddie --render demo riff.wav --preset "Deep Pocket"
./Freddie --render bass.wav direct.wav --preset "Studio Clean" --ir off
```

See [offline rendering](GUIDE.md#offline-rendering) for custom cabinets, session files and oversampling.

## Build from source

With the .NET 10 SDK installed, run `dotnet run --project Freddie.App -c Release` from the repository root. On Linux, `./tools/verify.sh` builds the solution and runs the analyzer, style, DSP and desktop checks.

[Build and packaging](GUIDE.md#build-and-verify) · [Circuit modeling notes](MODEL-AUDIT.md) · [Cabinet credits](Freddie.App/IRs/Bass%20Cabinets/README.md) · [Room recordings](Freddie.App/DesignerRooms/CREDITS.txt) · [Third-party notices](THIRD-PARTY-NOTICES.txt)
