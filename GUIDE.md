# Freddie user guide

[Back to Freddie](README.md) · [Windows setup](WINDOWS.txt) · [Report an issue](https://github.com/koalyptusoil/Freddie/issues)

| Topic | Sections |
| --- | --- |
| Get connected | [Download and start](#download-and-start) · [Linux setup](#start-on-linux-x64) · [Audio settings](#audio-settings) · [Windows audio](#windows-shared-and-exclusive-audio) |
| Play | [Views](#views) · [Tuner](#bass-tuner) · [Presets and files](#freddie-data) · [Live patches](#live-patch-switching) · [MIDI](#midi-control) |
| Shape your sound | [Gain and limiting](#input-gain-and-output-limiting) · [Pedals](#compressor-gate-and-drive-controls) · [DI pedals](#di-pedals) · [Transformer DI](#transformer-di) · [Cab Designer](#cab-designer) · [Post EQ](#parametric-eq) |
| Rendering and settings | [WAV rendering](#offline-rendering) · [Analog settings](#analog-settings) · [Language](#language-and-text) |
| Performance | [Older hardware](#older-laptops-and-tablets) · [Multicore processing](#multicore-patch-processing) · [Oversampling](#oversampling) · [Garbage collection](#live-audio-and-garbage-collection) |
| Development | [Circuit assumptions](#sound-and-circuit-assumptions) · [Projects](#projects-and-backend-integration) · [Build and verify](#build-and-verify) |

## Download and start

Choose your build on the [GitHub releases page](https://github.com/koalyptusoil/Freddie/releases). Extract the **whole ZIP** and keep its folders together. The release includes the .NET runtime.

| Platform | ZIP ending | Start |
| --- | --- | --- |
| Windows, Intel or AMD | `win-x64.zip` | Open `Freddie.exe` |
| Windows on ARM | `win-arm64.zip` | Open `Freddie.exe` |
| macOS, Apple Silicon | `osx-arm64.zip` | Move `Freddie.app` to Applications |
| macOS, Intel | `osx-x64.zip` | Move `Freddie.app` to Applications |
| Linux x64 | `linux-x64.zip` | Run `./Freddie` with JACK or PipeWire JACK installed |

Windows and macOS packages are unsigned. On first launch, select your instrument input and playback outputs, then click **Start**. Press **T** to tune. See [Getting started](GETTING-STARTED.txt) and the [Windows guide](WINDOWS.txt) for setup help.

![Freddie desktop controls](examples/panel.png)

## Views

Freddie opens on **Amp/Cab**. The amber strip above a key marks the active view. The four views share one signal chain. Switching views keeps your preset, live patches, input gain, output meter and audio connection in place. Edits take effect as you play.

| View | Key | Controls |
| --- | --- | --- |
| [Tuner](examples/chromatic.png) | **T** | Chromatic and polyphonic tuning, A4 and monitor mute. Press **T** again to return to the previous view. |
| [Stompboxes](examples/pedal.png) | **S** | Noise gate, switchable DI pedal, compressor and drive in signal order. Click each footswitch to bypass or engage it. |
| [Amp/Cab](examples/panel.png) | **A** | Amp head, [Cab Designer](#cab-designer), cabinet bypass, IR dropdown, Load IR, reset and Mix. |
| [Post](examples/eq.png) | **E** | Eight-band parametric EQ and trim. Press **E** again to return to Amp/Cab. |

## Start on Linux x64

Run `./Freddie` in the extracted folder. From a source checkout, the same command uses the launcher to build or start the self-contained executable in `dist/linux-x64`. Live audio requires the PipeWire JACK compatibility library (`libjack.so.0`). Freddie starts audio automatically when your saved input and outputs are available. Otherwise it opens Audio settings.

For a Linux app-menu entry with the Freddie badge, run `./install-desktop.sh` from the published `dist/linux-x64` folder once it's in its final location. The shortcut is installed for your account only. Run the script again if you move the folder.

* On first launch, select your interface’s instrument input and one or two playback ports, then click **Start**. Both outputs receive the same signal. Keep monitor volume low at first and avoid routing a microphone into nearby speakers. For manual patching, leave ports unconnected and connect Freddie’s bass and amp ports in your patchbay after starting audio.
* **Stop** releases the stream and keeps the selected ports. **Start** uses them again. Open **Settings** or click the **Input** jack to change routing. If you cancel the startup dialog, audio stays off until you click **Start**.
* Drag a dial vertically or scroll. Hold Shift for fine adjustment. Double-click for the default. Hover to see values in the footer. Click the gate, compressor, drive and cabinet switches to bypass individual stages. The **Amp** button bypasses the preamp while keeping the rest of the chain running.
* Right-click any knob or the post EQ output fader to [assign a MIDI controller](#midi-control).
* In **Stompboxes**, each gear opens that pedal’s full set of knobs. The preset menu loads factory sounds, browses IR folders and opens or saves JSON presets.
* On **Amp/Cab**, click the cabinet name to open the [IR dropdown](examples/ir-selector.png). **Factory** lists WAVs installed under `IRs/Factory` beside the executable. **Bass Cabinets** contains the bundled packs. **User** shows your files under `Freddie Data/IRs/User`. A checkmark follows the active WAV through its folders. Reopen a folder to see newly installed files.
* The [cabinet display](examples/cabinet-selection.png) shows the IR’s folder and filename. Use the arrows to audition installed cabinets in menu order. For personal WAVs the arrows stay in the current folder. With Cab Designer active, the display shows the mic selection and the arrows step through cabinet models.
* **Load IR** opens the file picker so you can pick a WAV from any folder. The curved arrow restores the built-in synthetic Studio 4×10. **Mix** blends the amp’s [transformer DI](#transformer-di) with the cabinet. IR levels are preserved, so start with low output when trying an unfamiliar file.

From left to right, the knobs are **Gain**, **Treble**, **High Mid**, **Low Mid**, **Bass** and **Volume**. Volume controls the preamp master level stored as `Sound.Master`. **Output** beside the view tabs sets the final level after the cabinet and post EQ. Bright and Deep have blue indicators when active.

Three examples use the same phrase with different settings. Listen to [Studio Clean](examples/clean.wav), [Deep Pocket](examples/deep.wav) and [Grit & Growl](examples/growl.wav).

## Cab Designer

Open **Amp/Cab → Designer**. Choose the cabinet above the front view and a mic in the **A** menu. The right pane looks down on the cabinet. The white marks on the grille indicate speaker centers. Grab the mic by its body or click the floor to place it. Drag sideways for a brighter center or darker edge. Drag down to move away from the grille. The readout shows position relative to the nearest driver, distance and angle.

![Cabinet front and overhead mic placement](examples/cab-designer.png)

* **+ Mic B** adds a second mic. Select **A** or **B** to edit it. Choose **Off** in the B menu to return to one mic.
* **Gear** opens the selected mic’s position, distance and angle controls. **A / B Blend** moves from A to B. **Align** removes the flight-time difference, **B Time** trims it by up to 1 ms in either direction and **Flip B** reverses B’s polarity. Identical mics can cancel completely with a 50% blend and reversed polarity.
* **Port** blends in the vent on ported cabinets. **Dynamics** adds low-frequency excursion and slower thermal compression. **Room** brings in studio reflections. The wall button switches between felt and wood. Right-click a knob for MIDI Learn.
* **Amp** returns to the amp face with your design active. **IR Loader** returns to the last loaded WAV or Studio 4×10. **Load IR** selects a new WAV directly. The cabinet switch and Mix work in either mode. Saving a preset or a live patch retains the design. Keep the IRs and DesignerRooms folders with the executable.

Try [this two-mic preset](examples/cab-designer.json) or [listen to the demo](examples/cab-designer.wav). To render the same phrase locally, run `./Freddie --render demo pair.wav --settings examples/cab-designer.json`. An explicit `--ir` overrides Designer.

### Sources and modeling limits

* All six public cabinet models use [Darwin’s Cat](https://darwinscat.com/felitronics/ir/bass-cab-free-irs) responses from the Typical collection. The 6×10 and 8×10 use closed cabinets. The 4×10 and 1×15 are ported, and the two 2×15 options are Ported and Ported Horn. Mic coloration, radial position, distance, angle and port contribution are modeled.
* Existing local installations with the prepared Science Amplification library retain the measured 6×10 and 2×15 options. These optional files are separate from the release. The original preset identifiers remain compatible, but those three cabinets sound different with modeled responses.
* Room uses the first 110 ms of two [RSoANU studio recordings](https://zenodo.org/records/10720345) by Grace Chesworth, Amy Bastine and Thushara Abhayapala. Freddie removes the direct sound, fades the reflections and normalizes their energy. Darwin’s Cat and RSoANU use [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). See the [adaptation notes](Freddie.App/DesignerRooms/CREDITS.txt) and [cabinet credits](Freddie.App/IRs/Bass%20Cabinets/README.md#credits-and-use) before distributing builds.
* Dragging schedules a background render of one mono FIR for the entire mic pair and room. Live patches hold their finished FIRs in memory. Speaker dynamics run separately on the wet path. With those optional measured files installed, the designer tests estimate 22 withheld Science positions using neighboring captures and compare spectral shape at 84 frequencies from 50 Hz to 6 kHz, after removing average gain. Narrow dips can differ substantially. This check covers interpolation at the captured distance only.

## Language and text

Freddie ships with English. Edit [Locales/en.json](Freddie.Localization/Locales/en.json) in the source tree before publishing, or edit the UTF-8 file in `Locales` beside the executable and restart Freddie. On macOS this folder lives in `Freddie.app/Contents/MacOS`. Rebuilding or updating the app may replace the packaged files.

To add a translation, save just the entries you want to change in a new file such as `Locales/fr.json`. For example, this changes the tuner tab, the Apply button and the buffer size readout.

```json
{
  "view.tuner": "Accordeur",
  "action.apply": "Appliquer",
  "audio.samples": "{0} échantillons"
}
```

Freddie uses the system UI language. To try another language, launch with `FREDDIE_LOCALE=fr-CA ./Freddie` or set `$env:FREDDIE_LOCALE = "fr-CA"` in PowerShell before running `.\Freddie.exe`. For each key it tries `fr-CA.json`, `fr.json`, `en.json`, then the embedded English copy. Missing or malformed files are optional. Numeric formatting follows the system’s regional settings.

Keep each placeholder intact, including any alignment and precision such as `{0:0.00}`. You can reorder placeholders. Freddie ignores translations with missing or altered placeholders. Use short labels on the hardware controls and check `--preview` for fit. Keep CLI switches, preset arguments, filenames and musical note names unchanged. Device identifiers, MIDI assignments, custom names and settings stay independent of the display language.

## MIDI control

Right-click a knob, choose **Learn MIDI CC**, select the input and move a hardware knob, fader or expression pedal. Freddie captures the first control change, shows the channel and CC in the footer and leaves the software knob where it was until the next movement. You can set this up with audio stopped.

[Right-click menu](examples/midi-menu.png) · [Learn prompt](examples/midi-learn.png) · [Assignment editor](examples/midi-edit.png)

* **Assign MIDI CC…** lets you enter the channel (1–16) and CC number (0–127) manually, even offline. Use **Edit MIDI assignment…** to change them later. Each knob can have one assignment. Reusing a channel and CC requires confirming **Replace**.
* **Min %** and **Max %** limit the hardware control to part of the software knob’s travel. **Reverse** swaps the ends. **Pickup** waits until you reach or cross the current knob position, which helps prevent jumps after changing patches.
* **Remove MIDI assignment** clears just that knob. A knob on a pedal and the same knob in its settings share one assignment. Mapped knobs work in other views and leave bypass switches alone.

Freddie uses one MIDI input for all assignments and accepts absolute 7-bit CC values. Choose **Off** and save to suspend all mappings, or **Refresh** to reconnect a device. Changing the input affects every mapping when you save. Assignments are stored in `Documents/Freddie Data/settings.json` and stay in place across patches, presets and restarts.

Linux uses the ALSA sequencer. Select a device directly, or select **Freddie MIDI In (manual routing)** and connect to that port in your MIDI patchbay. Windows uses WinMM and macOS uses CoreMIDI. The controller process handles MIDI independently of the audio driver and sends parameter changes through the same path as mouse edits.

## Live patch switching

For a short accent, select **Studio Clean** and press **Ctrl+1**. Select **Grit & Growl** and press **Ctrl+2**. Press **1** to go back to clean. Now hold **Space** for as long as you want the driven sound. Release it to return to clean. Use **Cmd** on macOS.

Compare [the clean phrase](examples/clean.wav) with [four short bursts of drive](examples/patches.wav). The second burst starts in the middle of a sustained note.

![Holding slot 2 in Freddie](examples/patches.png)

| Action | Shortcut or mouse |
| --- | --- |
| Store the current sound, including its IR | Ctrl or Cmd + 1–4, or click an empty slot |
| Recall a stored patch | 1–4, or click a filled slot |
| Hold a patch temporarily | Shift + 1–4, or Space for slot 2 |
| Replace or clear a patch | Click its dropdown arrow or right-click the slot |

Hover over a patch to see shortcuts in the footer. The shortcuts work while Freddie has focus. Releasing the key or switching away from the window restores the previous sound, including unsaved knob edits. An asterisk marks changes to a recalled sound. Store it again to update the slot. Freddie saves the four snapshots and their IR paths in `settings.json`. Keep external WAVs available for future launches. If a slot reports **IR unavailable**, restore the file and reopen Freddie or replace the slot.

Each filled slot processes the incoming bass continuously, keeping its filters, compressor and cabinet history ready. Recall needs no disk read or stream restart. A ready patch starts contributing on the first sample of the next block that receives the command. A 1 ms crossfade smooths the switch. At 48 kHz that's 48 samples. A 128-frame block lasts 2.67 ms, and keyboard, OS and interface timing add to the delay you hear.

More slots use more CPU. With all four filled, Freddie processes five chains including the working sound. Clear unused slots to reduce load. Opening a preset or loading a WAV still takes time, so store the sounds you need before playing.

## Compressor, gate and drive controls

Follow the arrows from **Input → Noise gate → DI pedal → Compressor → Drive → Amp**. The gate listens to the bass after input gain, so the boost and EQ on either DI leave the opening threshold alone. The compressor then evens out how hard you hit Drive. This combines [UnitBasse’s input gate placement](https://unitbasse.com/resources/bass-noise-gate.html) with the compressor-before-drive order used in [BOSS’s bass examples](https://articles.boss.info/order-of-operation-a-guide-to-bass-effects-signal-chain/).

Older versions gated the BDI output. If a saved patch uses both pedals and soft notes get cut off, lower **Noise gate → Threshold** until they come through. Set input gain first.

In **Stompboxes**, click the **gear beside Compressor** for Threshold, Ratio, Attack, Release and Makeup. Drag a knob up or down, use the wheel, hold Shift for finer adjustments or double-click to reset. Try bypassing the compressor with the switch in the overlay while you play. Changes take effect immediately and follow the same preset and live patch controls as the amp. Close with **×**, **Escape** or a click outside.

![Compressor overlay with live gain reduction and a peak marker](examples/compressor.png)

The **GR** meter and dB reading under Compressor show how much the compressor turns down your signal before makeup gain. The expanded meter lights from 0 toward −24 dB, and the numerical reading continues beyond the scale. The pale marker holds the peak for about 350 ms so you can catch short notes. Bypassing the compressor clears the meter.

The [noise gate gear](examples/gate.png) opens Threshold, Hold and Release. Hold keeps the gate open briefly when the signal falls below the closing threshold. Release sets how quickly it fades out afterward.

The [Drive gear](examples/drive.png) opens Drive, Tone and Blend. This stage runs after the compressor and before the amp. Its settings are independent of both DI models.

## Input gain and output limiting

**Input gain** changes how hard your bass hits the entire chain, from −24 to +24 dB. Double-click to reset it to 0 dB. Turning it up feeds a stronger signal through the gate, selected DI, compressor, Drive pedal and amp. Each enabled stage responds to the signal it receives. Its own controls stay fixed. With the pedal and amp bypassed and all other effects off, the trim stays clean up to the final limiter.

To hear the amp break up, bypass the compressor, set amp **Gain** to +9 dB and **Volume** to −12 dB, then raise **Input gain** while playing. Use **Output** to bring the listening level back down while keeping the grit. The amp's Volume sits between the tone controls and a later gain stage, so it can change the sound. Compare the same demo at [0 dB input](examples/gain-clean.wav) and [+18 dB input](examples/gain-hot.wav). Only the input and final output trims change, with RMS levels matched within 0.01 dB. Try the [clean](examples/gain-clean.json) and [driven](examples/gain-hot.json) settings with the Studio 4×10.

Hover over **Input gain** during playback for the estimated peak voltage entering the model. Freddie maps a full-scale sample at 0 dB trim to 1 V peak. The input meter's red end marks that reference. Peaks can pass it internally, and an active stage can saturate below it. This reading describes the software model. Reduce hardware gain if your interface clips. The tuner reads the raw signal. Presets store the trim in `Sound.Input`.

An always-on **0.0 dBFS sample-peak limiter** follows the final **Output** knob, including when all effects are bypassed. It works during playback and WAV rendering. It catches peaks immediately without lookahead, holds the gain for 25 ms and recovers smoothly with an 80 ms release time constant. The ceiling applies to digital samples. Reconstructed intersample peaks can still exceed it.

The output meter reads the limited signal. The red **LIM** indicator on the [amp](examples/limiter.png) and [post EQ](examples/eq-limiter.png) stays lit for at least 400 ms after a peak triggers gain reduction. If it lights often, lower **Output** to preserve more of your playing dynamics.

## Freddie Data

**Save preset** always starts in **Documents/Freddie Data/Presets**. Click the preset name and choose **Show preset folder** to open it. Freddie uses your operating system’s Documents location, including redirected folders. Run `./Freddie --init-presets` to create the library and print its location.

Freddie adds one JSON file per factory sound on first launch and recreates missing files at startup. It leaves existing files alone. Edit a file such as `Deep Pocket.json` and select that sound again to hear the changes. The offline renderer reads the same file with `--preset "Deep Pocket"`. Unsaved knob changes are kept in your session.

* **Reset preset…** lets you choose a factory sound, check the file path and restore the original. Confirming replaces just that file and loads the sound immediately. To keep an edit, save it under a different name first.
* **User presets** lists personal sounds in the Presets folder. **Older presets** inside that menu points to previous files in Freddie Data, including the User subfolder. Existing files stay in place.
* **Settings → Preset browsing folder** lets you choose an extra location for **Open preset** and **Additional presets**. Click **Default**, then **Apply** to return to the Presets folder. Save always starts in Presets.

To keep an older library, close Freddie and rename **Documents/Freddie Presets** to **Freddie Data** before first launch. If both folders exist, copy only the files you want to keep.

~~~text
Freddie Data/
├── settings.json
├── Presets/
├── User/
└── IRs/
    └── User/
~~~

* Open **IRs → Bass Cabinets** in the preset menu to browse the 70 included bass responses. **IRs → Factory** contains the 48 kHz Studio 4×10 WAV. These folders ship beside Freddie in `IRs/` and stay there. The macOS app includes them inside `Contents/MacOS/IRs/`. See the [cabinet guide and credits](Freddie.App/IRs/Bass%20Cabinets/README.md).
* Put personal WAVs under **Documents/Freddie Data/IRs/User**. Browse them in **IRs → User**. Subfolders are supported. Freddie leaves all personal WAVs in place.
* **Save preset** stores the amp, effects, pedals and cabinet selection together. Original factory files and older flat JSON presets keep the current IR selected. Saving over a factory file adds your cabinet selection to it.
* Freddie writes sound parameters with up to five decimal places in presets, live patches and `settings.json`. It keeps full precision while playing and when reading older files.
* **settings.json** automatically remembers the last sound, selected IR, tuner configuration, audio driver, routing, sample rate and buffer size. If you leave the input unconnected, Freddie asks you to select one at the next launch. Freddie imports existing audio preferences from the old local `Freddie/audio.json` on first setup. Edit settings while the app is closed. Invalid settings disable autosave until you repair the file and reopen the app.
* Bundled WAVs use portable references such as `bundled:Bass Cabinets/Darwin's Cat - Modeled/Typical/8x10/8x10 - Closed.wav`. Moving the whole distribution or opening a preset on a different platform keeps these links intact. Older references to missing files under `IRs/User/Bass Cabinets` or `IRs/Factory/Studio 4x10.wav` resolve to the packaged equivalents. Existing local files take priority for legacy paths.
* Personal WAVs in the library use relative paths, so copying the entire **Freddie Data** folder preserves those links. WAVs selected outside the library stay at their original locations. If the last IR is missing at startup, Freddie uses the built-in Studio 4×10.
* The offline renderer accepts both a preset and the session file via `--settings`. An explicit `--ir` takes priority over the saved cabinet.

## Audio settings

Select **Buffer size** to request 32 through 4,096 samples in powers of two, or select **Driver default**. ASIO offers sizes based on the selected interface. Smaller buffers reduce the time available to process each block. If you hear clicks or see xruns, try increasing the size one step.

**Apply** saves the driver, buffer request and sample rate for future launches. During playback **Apply and restart** briefly interrupts audio to reopen the stream. **Cancel** leaves it running. The footer shows the actual callback frame count and flags a different request.

**Latency** shows the running stream's reported input and output times added together. A dash means the stream is stopped or one of those values is unavailable. Freddie uses the upper ends of the [JACK port ranges](https://jackaudio.org/api/group__LatencyFunctions.html), the [WASAPI endpoint maxima](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-getstreamlatency) for direct shared audio, or [PortAudio's stream estimates](https://files.portaudio.com/docs/v19-doxydocs/structPaStreamInfo.html) for the other paths. A physical loopback test is needed to measure the full round trip through your interface.

![Audio and preset settings on PipeWire](examples/audio.png)

* **PipeWire / JACK** follows the server rate. Freddie initially requests 128 frames at 48 kHz. Each audio worker requests its own latency and the server decides the quantum. An explicit `PIPEWIRE_LATENCY=256/48000 ./Freddie` overrides the saved request at launch.
* **Windows Audio (WASAPI)**, **ASIO** and **CoreAudio** use [PortAudio](Freddie.Audio/native/README.md). Choose a driver, a sample rate, and one or two channels on the same output device. Starting audio also requires an instrument input. Each available ASIO interface appears as a separate driver and uses its own input and output channels. The choices follow the [ASIO buffer limits](https://files.portaudio.com/docs/v19-doxydocs/pa__asio_8h.html). Device support for a chosen format is checked when the stream opens.

### Older laptops and tablets

For a first-generation Intel Surface Pro, use the Windows x64 package. Start at 48 kHz if your interface supports it, 256 frames, **Auto** oversampling and **Auto** patch processing. Try 128 frames after checking the actual stream and late counts during playback. Clear unused live slots to save CPU. The remaining slots stay ready for instant switching. A larger buffer changes the latency and scheduling budget while keeping the circuit model, oversampling, limiter and IR length intact.

Run **Check-performance.cmd** from the extracted Windows package or use `./Freddie --benchmark 128` on Linux. An optional frame count from 32 through 4096 changes the test buffer size. The test uses the real mixer at 48 kHz with 4× oversampling and the Studio cabinet. It leaves audio hardware and saved settings alone. Each row reports mean and 99th-percentile rendering time as a percentage of one buffer period, plus a count of late renders. The last row switches between the main sound and four warm patches. All five chains run on one thread for this test. Allow additional headroom for drivers, scheduling and other apps.

The DSP processes up to 32 samples at a time inside the current callback, including any shorter final group. It retains full-rate parameter ramps and the same per-stage precision. Independent filter phases and capacitor updates use 128-bit SIMD. Periodic cleanup of state below `1e-120` avoids slow subnormal arithmetic during silence. The UI reuses static faceplates for meter-only updates.

### Multicore patch processing

Use **Settings → Patch processing** to change how Freddie keeps the other patches ready. **Auto** is the default, including for existing settings. The choice is saved as `Audio.Processing` in `settings.json`. Applying a change restarts the audio stream. Recalling a patch leaves the stream running.

| Mode | When Freddie uses extra threads |
| --- | --- |
| Auto | At least four logical CPUs available, two or more filled slots plus the working sound, and an actual block at least 1 ms long (64 frames qualifies at 48 kHz). |
| Multicore | At least two logical CPUs and a silent chain available, including smaller buffers or a single stored patch. |
| Single thread | All chains run on the audio callback. Use this to compare timing or avoid scheduling issues. |

The callback renders the audible sound and every voice in a crossfade. Up to four persistent threads process independent silent chains using preallocated copies of the same input. They can share the work and sleep between blocks. This adds no buffer to the monitor path. A single chain, WAV renders and blocks above 4,096 frames run serially. The OS decides where threads run. Spreading work across cores may lower callback time while increasing total CPU use.

Open Settings during playback for a snapshot of helper use and mean callback time. A **late job** means a silent chain was unfinished when the next callback arrived. Freddie takes back queued work. Only the affected patch pauses handoffs for an extra block. Repeated misses extend this pause up to a second. If a helper is already processing a requested patch, Freddie keeps playing the current sound and retries the recall on the next block. **Deferred recalls** count these blocks. Freddie retains one extra block of input per busy patch. Sustained delays can discard older silent history, shown as **history drops**. If this repeats, increase the buffer, reduce oversampling or clear unused live slots.

On Linux, compare the same five-chain workload with the following commands. These overrides leave saved settings untouched. The callback times exclude work still running on helper threads. Check late jobs, recalls, history drops and audio deadlines alongside the average.

~~~sh
PIPEWIRE_LATENCY=128/48000 ./Freddie --stress 15 --processing single
PIPEWIRE_LATENCY=128/48000 ./Freddie --stress 15 --processing multi
PIPEWIRE_LATENCY=128/48000 ./Freddie --stress 15 --processing auto
~~~

<details>
<summary>Five-chain callback measurements</summary>

These historical measurements are individual 10-second runs from before the analog update. See the [current stress results](MODEL-AUDIT.md#switching-under-load) for the updated DSP. The earlier runs used a packaged Linux build on a Core i5-1235U using a private PipeWire graph, 48 kHz, 128 frames and Auto oversampling. The callback budget was 2.667 ms. The stress test changes parameters and patches, swaps cabinet IRs and exercises the tuner while the controller triggers garbage collections.

| Mode | Mean callback | Worst callback | Overruns / callbacks | Late patch jobs |
| --- | ---: | ---: | ---: | ---: |
| Single thread | 1.809 ms | 4.365 ms | 154 / 3581 | 0 |
| Auto | 0.540 ms | 3.560 ms | 2 / 3744 | 10 |
| Multicore | 0.675 ms | 5.218 ms | 4 / 3740 | 6 |

Auto and Multicore both used the same four helpers here. Timing varies between runs. All three runs reported zero backend xruns, deferred recalls, history drops, audio-worker collections and measured callback or helper DSP allocations. All three exceeded the deadline at least once. A separate 10-second Auto run with 256 frames averaged 1.259 ms and peaked at 4.762 ms against a 5.333 ms budget, with zero overruns, late patch jobs or xruns. These are wall-clock callback measurements on a shared laptop. They exclude the rest of the signal path and cannot predict hardware latency.

</details>

### Oversampling

Choose **Oversampling** beside **Sample rate** in Settings. **Auto** is the default for new installations and older settings. It follows the actual stream rate. The footer shows the active factor. At a standard 48 kHz device rate, Freddie runs the selected DI, Drive and amp at 192 kHz internally.

| Device or WAV rate | Auto | Internal rate |
| --- | --- | --- |
| 44.1 or 48 kHz | 4× | 176.4 or 192 kHz |
| 88.2 or 96 kHz | 2× | 176.4 or 192 kHz |
| 176.4 or 192 kHz | 1× | 176.4 or 192 kHz |

Try **8×** for heavy distortion or offline rendering. At 48 kHz, use **2×** if the CPU struggles with several live patches. **1×** disables oversampling. Higher factors use more CPU and can cause dropouts. Oversampling leaves the interface buffer size, WAV rate, cabinet IR and limiter ceiling unchanged.

Applying a different factor during playback restarts the audio stream. Freddie remembers the choice in `settings.json` under `Audio.Oversampling` (0 for Auto, otherwise 1, 2, 4 or 8). All live slots share this setting so recalling a patch never reloads the filters. See the [filter design and benchmark](MODEL-AUDIT.md#oversampling-and-aliasing).

### Windows shared and exclusive audio

Extract the full Windows package before launching `Freddie.exe`. Keep `portaudio.dll` beside it. See the [Windows quick start](WINDOWS.txt).

![Choosing WASAPI Shared with automatic buffer size](examples/wasapi.png)

* **Shared** lets you monitor bass while another app plays a backing track. **Lowest available** is the initial Windows setting. Use the same interface for capture and playback and match the sample rate in Freddie and Windows Sound. Freddie suggests the output mix rate for a new route and warns about mismatched rates. A previous manual buffer setting stays selected.
* **Exclusive** requests sole access to the selected endpoints. Close other audio apps and check the Windows device's exclusive access setting if it fails. It never silently switches access mode. Stop to release the device.
* Choose a larger manual size if you hear clicks or see xruns. Applying a mode change during playback restarts the stream. If opening the new stream fails, Freddie tries to restore the previous route. The mode is stored under `Audio.Mode` in `settings.json`. Existing settings with no mode use Shared.

In Shared mode the worker queries each endpoint's [Windows audio engine periods](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient3-getsharedmodeengineperiod). It first requests the minimum period or rounds a manual request up to a supported step. It retries other valid periods, including the current engine period when another app has locked it. The [event-driven render stream](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient3-initializesharedaudiostream) targets one period of queued playback. A short silent startup check tests render timing and capture progress. Patch changes reuse the open stream.

Settings shows the negotiated input and output periods on the direct shared path. The footer shows the actual DSP block size. Neither figure measures instrument-to-headphone latency. If this path is unavailable, the request exceeds the engine range, or the startup check fails, Freddie tries PortAudio shared mode, then Windows format conversion if needed. Settings identifies the compatibility path. The worker uses [PortAudio's WASAPI extensions](https://github.com/PortAudio/portaudio/blob/v19.7.0/include/pa_win_wasapi.h) for endpoint discovery and exclusive mode.

## Transformer DI

Leave **Amp** on and bypass the cabinet or set **Mix** to **0%** to hear the direct output. The transformer gently rounds off the top end and adds a little second harmonic to bass notes. Turn Mix up to blend in the cabinet. At **100%** you hear the cabinet alone. Hover over Mix to see both percentages.

The transformer follows the amp’s Volume control. Bypassing the amp also bypasses the transformer. The two DI pedals keep their own switches and sit before the amp. For an offline DI track, use `--ir off`.

[Compare the two direct outputs](examples/transformer-di.wav). The same five-second Studio Clean riff plays first through the original output, then through the transformer DI. Both takes are level-matched.

## DI pedals

Open **Stompboxes** and [click the second pedal’s nameplate](examples/di-selector.png). Two switches appear on the rail above it. The lit key identifies the selected model, **BDI-21** or **Meowglass Bsebby**. Use the metal footswitch or press **B** to engage the selected pedal. The amber light above the footswitch means it’s on. Switching models preserves bypass and each pedal’s knob positions. When the pedal is on, the two sounds crossfade over 10 ms. Both models use the same oversampling setting.

[Listen to the comparison](examples/di-comparison.wav). The same five-second bass phrase plays through the BDI-21 first and Meowglass Bsebby second. Both use their default pedal settings, the same amp and Studio cabinet, and matched average levels.

The preset stores the shared footswitch in `Bdi`, the choice in `Di` and the Meowglass controls in `Bsebby`. Presets without a model selection load the BDI-21. Each model has its own MIDI assignments. The tuner always reads the raw input.

### Meowglass Bsebby

Choose the **Meowglass Bsebby** factory preset to hear [the pedal with the amp and cabinet](examples/meowglass.wav).

![Meowglass Bsebby with seven knobs and four switches](examples/meowglass.png)

* **Drive** pushes the distortion stage. **Level** sets the driven path’s volume. **Blend** mixes it with the clean bass. Back off Blend to keep more of the original attack.
* **Grunt** changes the lows going into the inverter. **Attack** changes the treble before the gain stage. Click either switch for **Cut**, **Flat** or **Boost**.
* **Bass**, **Lo Mid**, **Hi Mid** and **Treble** shape the blended signal. The menus under the mid knobs select 250, 500 or 1,000 Hz and 750, 1,500 or 3,000 Hz respectively. Start with the knobs at noon, turn up one mid knob and change its frequency to hear the difference.

[Meowglass.cs](Freddie.Dsp/Pedals/Di/Meowglass.cs) follows the supplied B7K clone drawing. Q1 and Q2 use an assumed matched MMBFJ201 pair. See the [circuit review](MODEL-AUDIT.md#meowglass-bsebby) for component values, sources and limitations.

### BDI-21

Select **BDI · Warm DI** for a starting sound, or compare [the bypassed riff](examples/clean.wav) with [the same riff through the pedal](examples/bdi.wav).

![Freddie BDI-21 input stompbox](examples/pedal.png)

* **Drive** sets gain in the modeled op-amp stage. **Presence** adjusts the frequency-dependent gain ahead of it. Both are independent of the orange Drive pedal.
* **Blend** moves from the clean side toward the driven side of the passive mixing network. The two coupling capacitors allow some signal through from the other side, even at the stops. Use the footswitch for transparent bypass.
* **Level** sets the signal into the shared **Bass** and **Treble** network. These three controls affect both paths. Hover for knob values, drag or scroll to adjust, and double-click to reset.
* Settings use the boolean `Bdi` and six positions from 0 to 1 named `BdiDrive`, `BdiPresence`, `BdiBlend`, `BdiLevel`, `BdiBass` and `BdiTreble`. Files without `Bdi` open with the pedal off.

[Bdi21.cs](Freddie.Dsp/Pedals/Di/Bdi21.cs) follows the supplied BDI21 trace from X3 toward the unbalanced X2 output. [RcNetwork.cs](Freddie.Dsp/Models/RcNetwork.cs) reduces the fixed RC sections to state-space filters. Both branches use the selected internal rate. The IC1A input buffer feeds the clean path and the IC3C/IC3D gain stages, followed on the wet path by IC3A/IC3B active filters. The model includes the loaded VR6/VR4 blend and level pots and the coupled IC4C tone controls. The model tracks finite bandwidth, slew rate and supply-limited swing. The unbalanced path includes the engaged J113 switch resistance and coupling capacitors. The digital bypass uses a 10 ms fade. The separate balanced output, power supply transients and physical switching logic are omitted.

## Parametric EQ

Select **Post** or press **E**. The eight bands process the signal after the cabinet dry/wet mix. The EQ remains available with the cabinet bypassed. The **Parametric EQ** switch shows whether the EQ is active. Changing views leaves the EQ running.

![Freddie eight-band post EQ](examples/eq.png)

* New sessions and older presets start with the EQ bypassed. Opening the panel leaves the sound unchanged. Dragging a point or knob engages that band and the EQ. Use the **Parametric EQ** switch to compare with the unprocessed signal. **Reset** sets a flat curve with no trim and both end cuts off.
* Drag a numbered point horizontally for frequency and vertically for gain. Scroll over it to adjust Q. Higher Q makes a peak narrower. Hold Shift for finer adjustment. Double-click a point to reset that band, or double-click a knob to reset its value.
* Each strip has a power switch and a filter menu. Choose **Peak**, **Low shelf**, **High shelf**, **Low cut**, **High cut** or **Notch**. Cuts have a 12 dB/octave slope. Cuts and notches use frequency and Q, with fixed gain. The band range is 20 Hz to 20 kHz, limited to 49% of the stream sample rate. Q runs from 0.1 to 12 and gain from −24 to +24 dB.
* Colored areas show individual responses. The white line shows the combined EQ curve including trim. In bypass, the gray line previews your settings. The piano strip maps frequencies to notes. Hover over the graph for frequency, note and combined gain.
* **Trim** adjusts EQ output by up to ±24 dB before the main output control. The meter shows the final output peak. Lower trim if boosts trigger frequent limiting. Presets and `settings.json` store the controls under `Sound.Eq`. The EQ uses smoothed state variable filters in both the desktop app and offline renderer.

Compare the [clean riff](examples/clean.wav) with [the curve shown above](examples/post-eq.wav). Load [the example preset](examples/post-eq.json) through **Open preset**.

## Bass tuner

Click **Tuner** or press **T**. If audio is stopped, click **Start**. The default **Chromatic** mode follows one string at a time. Pluck any open or fretted bass note. The display shows the nearest note, its octave, the measured frequency and the error in cents. Only the middle LED row is used. Green means you're within **±10 cents**. A red light on the left means flat and one on the right means sharp.

![Chromatic tuner with one LED row](examples/chromatic.png)

For **polyphonic** tuning, choose a four-, five- or six-string tuning from the dropdown. Strum the open strings together or pluck them individually. A single pluck follows the closest open string, including notes several semitones out. The LEDs stop at the outermost light beyond ±50 cents. The readout keeps showing the full error. One semitone is 100 cents.

The curved LED rows and staggered side readouts run from string 1 (the thinnest) at the top to the thickest string at the bottom. On a standard four-string bass, that’s G, D, A, E.

Freddie weighs the energy in the note and its overtones. Once it locks on, a quieter sustain can keep the reading alive. A brief louder peak or a fading octave doesn't immediately switch the note. In a chord, faint sympathetic ringing stays dark. These level checks only affect the tuner display.

The tuner updates at most once every **100 ms**. It ignores changes smaller than half a cent while the tuning status stays the same, filters isolated spikes and holds the reading through two missed updates. If the pitch stays unclear, the row goes dark. In chromatic mode, a note change must persist for two readings before the name switches.

The orange note below the rows follows the most detuned string. **Click a row or side readout to pin a string** when tuning from far away. For example, pin E1 and pluck G1 to see +300 cents against E1. Without the pin, G1 is closer to A1 and reads −200 cents. Click the pinned string again to resume automatic tracking. A strum still shows each string independently.

![Four open strings in the tuner](examples/tuner.png)

See the [five-string](examples/tuner5.png) and [six-string](examples/tuner6.png) layouts.

* Open the [tuning dropdown](examples/tunings.png) to see each tuning and its open notes. The checkmark shows the active tuning. Factory choices include standard four-, five- and six-string bass, Drop D, half-step down, whole-step down and five-string Drop A.
* Click **+** beside the tuning or choose **New tuning…** to [start from the current notes](examples/tuning-editor.png). Give it a name, choose 4–6 strings and set the notes with octaves from lowest to highest. For example, [C Standard](examples/tuning-custom.png) uses C1, F1, Bb1 and Eb2. Each note shows its target frequency at your A4 reference. The editor accepts distinct ascending pitches from C0 through G3.
* **Save tuning** selects it immediately. To change or delete a saved tuning, select it and choose **Edit current tuning…** from the dropdown. Custom tunings and the current selection live in `settings.json` and stay in place across patch changes. Deleting the selected tuning restores the last factory choice.
* Set A4 from 430 to 450 Hz with the minus and plus controls. Click the reference itself to reset to 440 Hz.
* Opening the tuner mutes the monitor with a short fade. Toggle **Output muted** to hear yourself. Choose another tab or press **T** to restore monitoring.
* The detector reads the raw mono input before the gate and effects. It advances in complete 100 ms windows. It checks the last three windows for a single note, comparing possible roots when upper harmonics dominate. It uses seven windows to check for interference near 50 or 60 Hz and to separate chord tones. For strums it checks close matches first, then searches up to three semitones either way, splitting neighboring strings at the pitch midpoint. Strong hum close to a weak fundamental can still cause octave errors. A shared harmonic, especially the two D strings in Drop D, can hide a string. Mute the other strings and pluck it alone to check.

## Offline rendering

Use a new output filename. The renderer never overwrites an existing file.

~~~sh
./Freddie --help
./Freddie --render demo riff.wav --preset "Grit & Growl"
./Freddie --render demo pedal.wav --preset "BDI · Warm DI" --oversampling 8
./Freddie --render demo meow.wav --preset "Meowglass Bsebby"
./Freddie --render demo closed.wav --ir "bundled:Bass Cabinets/Darwin's Cat - Modeled/Typical/8x10/8x10 - Closed.wav"
./Freddie --render input.wav result.wav --ir cab.wav --settings examples/studio.json
./Freddie --render input.wav direct.wav --ir off
./Freddie --settings my-settings.json
~~~

Use `--oversampling auto`, `1`, `2`, `4` or `8` to override the render factor. The renderer uses Auto by default or the saved factor when given a session file with `--settings`.

WAV input supports PCM 8/16/24/32 and float 32/64 at 8–192 kHz. Multiple channels are averaged. Output is mono 32-bit float at the input rate. Offline rendering includes the FIR tail. Cabinet WAVs can be up to one second long and are resampled to the stream rate. Use short cabinet impulses for lower CPU use. The one-second limit excludes long room reverbs.

## Analog settings

[Listen to the analog update](examples/analog-comparison.wav). Each pair plays the previous build and then the current build at matching RMS levels. The first pair is the amp at +18 dB input. The BDI-21 pair starts near 11 seconds and Meowglass near 22 seconds.

The new circuits run automatically during playback and offline rendering. Existing presets keep their controls and may sound different. Input level now drives a modeled JFET gain stage and biased diode bridge in the amp. Both DI models track how clipping changes the charge on their gain stages’ feedback capacitors.

The optional `Audio.Analog` object in **Freddie Data/settings.json** applies to the whole rig. Close Freddie before editing this file. These are the defaults.

~~~json
{
  "AmpRail": 16.5,
  "BdiSupply": 9,
  "BsebbySupply": 9,
  "ToleranceSeed": 0
}
~~~

* **AmpRail** sets the magnitude of each positive and negative preamp rail, from 12 to 18 V. The two pedal supplies accept 7–10 V. These are simulation controls only. Lower voltages reduce headroom.
* **ToleranceSeed** at zero uses nominal values. A nonzero integer, for example 42, selects a repeatable spread of part values. All live patches share it, so swapping patches never changes the simulated components. Return to zero for the reference sound.
* The controls are available in JSON. Audio settings and patch changes preserve them. For offline comparison, run `./Freddie --render demo alternate.wav --settings examples/analog.json`. The [example](examples/analog.json) plays Meowglass with a lower supply and a fixed seed. A flat preset file uses nominal values. Use the full session file with `--settings` to render the current rig.

See [circuit assumptions and validation](MODEL-AUDIT.md) for the seven AG500 service levels, reference simulations, tolerances and limitations.

## Sound and circuit assumptions

Input gain → gate → DI pedal → compressor → drive → clean preamp → transformer DI and cabinet mix → eight-band parametric EQ → output trim → 0.0 dBFS limiter.

* The noise gate uses 6 dB hysteresis, hold and exponential release. The compressor uses a peak envelope, 6 dB soft knee and manual makeup. The drive attenuates bass before saturation, applies first-order antiderivative antialiasing, then restores low end and blends with the clean path.
* The supplied AG500 Clean Preamp 01 rev 3.3 drawing informs the idealized tone network. U1004A's low mid, high mid and treble controls share the same feedback path. The model uses the solid-line 220 nF series caps and 3.3/2.2 nF gyrator caps. Dashed alternate parts are omitted. U1004B uses 25 kΩ, 2.49 kΩ, 249 kΩ and the parallel 68 nF capacitors. Bright and Deep use the switched RC values around U1002A and U1007B. See [CleanPreamp.cs](Freddie.Dsp/Models/CleanPreamp.cs) for the equations.
* Drive and the amp share the selected internal rate. Its discrete gain stage, Bright, second gain stage, shared EQ, bass stage, volume, mixer and Deep path have separate output swing limits. The [model audit](MODEL-AUDIT.md) lists the service levels and headroom estimates. Loud presets may break up differently from earlier builds. Gain and master tapers, device characteristics and saturation are approximations. Pot positions are normalized and the four amp EQ controls span −1 to +1 in JSON. The [discrete input model](Freddie.Dsp/Models/DiscreteInput.cs) reduces the cascode and current mirror to an equivalent stage. Hardware calibration, the second channel and the power amp remain outside the model. The additional drive is independent. Studio 4×10 is a synthesized filter response.
* Cabinet convolution uses a direct 128-sample head and an FFT-partitioned tail. It adds no block delay. Manual cabinet loads crossfade over 20 ms on the working sound. Knob and bypass changes use 10 ms ramps. Preset recall uses 1 ms ramps. Device buffers and the IR's own leading silence still affect latency.

## Live audio and garbage collection

The app starts a separate copy of its executable as an audio worker when it needs to query or open a device. It exits on Stop, on a cancelled setup or if the parent closes its pipe. The worker owns the audio device and the DSP. Audio samples stay in that process. Control messages, cabinet data and meter readings travel over private pipes on the control thread. A UI collection may delay a knob update, but cannot suspend the worker’s .NET runtime.

* Before activation the worker warms up the processing path, allocates two cabinet buffers per signal chain and the tuner buffers, and requests a 32 MiB no-GC region. The command-line stress test prepares its synthetic input before playback. Tiered compilation is disabled only in the worker.
* The callback reads a fixed-size control snapshot once per block. If a write overlaps it, the previous snapshot stays in use for that block. The callback never waits for the writer, UI, file operations or control messages. The worker prepares the spare IR slot off the audio thread and reuses the previous one after its crossfade ends. Rapid changes keep only the latest pending IR.
* The footer shows **GC FALLBACK** if the worker cannot maintain its no-GC reservation. It then uses sustained low-latency GC. **Late** counts rendering calls longer than the block duration. **Xruns** counts underrun or overrun notifications from the audio backend. These measure different events. Neither a no-GC reservation nor a successful test can guarantee deadlines on a general-purpose OS.
* On Linux run `./Freddie --stress 45` with other monitoring stopped to test the installed build. This opens unconnected JACK ports, switches between four preloaded patches and the working sound, switches DI models and voicings, sweeps a band with all eight EQ filters active, cycles through tuning and amp changes, alternates short and one-second IRs and forces full collections in the controller process. It reports worker collections, allocations, rendering times and xruns. No hardware is connected and no GC is forced in the audio worker. Repeat after changing your sample rate, buffer size or hardware. A nonzero exit status flags a failed check. If late calls or xruns recur, increase **Buffer size** in **Settings** and check the actual frame count.

## Projects and backend integration

- **Freddie.Dsp** contains platform-independent DSP with no external packages. Call `Settings.Validate()` on control input before publication. Create one `SignalChain` per independent sound and pass mono float spans plus an immutable settings snapshot to `Process`. It accepts arbitrary block sizes and in-place operation. Prepare a new `Cabinet` outside the callback and pass it to `SetCabinet`. Each cabinet owns its filter history.
- **Freddie.Audio** holds separate `IAudioInput` and `IAudioOutput` interfaces for pull/push sources and sinks, with WAV adapters and a generated demo. A duplex device owns its clock through `ILiveAudio`. The Linux adapter uses PipeWire's JACK API. `PortAudioDevice` handles WASAPI, ASIO and CoreAudio. To add a backend, implement `ILiveAudio`, expose its channels and buffer choices through `Profiles` and select the adapter in [WorkerHost.Run](Freddie.App/Engine/Worker/WorkerHost.cs). Each adapter supplies mono input and copies the mono output to the selected channels.
- **Freddie.App** is the desktop and command-line host. The UI publishes immutable settings. The worker control thread analyzes the tuner snapshot. The audio thread only feeds a decimated ring buffer for tuning. The audio callback does no file access or UI work. **Freddie.Tests** exercises the DSP and adapters. **Freddie.UiTests** drives the desktop in headless mode using a mock device.

### Where to make a change

| Area | Start here | Boundary to preserve |
| --- | --- | --- |
| Desktop or CLI startup | [Program](Freddie.App/Program.cs), [Commands](Freddie.App/CommandLine/Commands.cs) | The worker starts without initializing Avalonia. [RenderCommand](Freddie.App/CommandLine/RenderCommand.cs) resolves CLI overrides before opening audio files. |
| Controls and views | [UI/Shell](Freddie.App/UI/Shell), then [UI](Freddie.App/UI) by feature | `AmpWindow` coordinates the window and `PanelArt` renders its snapshot. Pointer edits and MIDI assignment use [RackHitTest](Freddie.App/UI/Shell/RackHitTest.cs) in logical coordinates. |
| Display strings | [Freddie.Localization](Freddie.Localization) | Add English keys to [en.json](Freddie.Localization/Locales/en.json). Use `Locale.Get` for labels and `Locale.Format` for complete messages with values. Load translations once before audio starts. |
| Cab Designer | [Cabinets](Freddie.Dsp/Cabinets), [sources](Freddie.App/Cabinets), [editor](Freddie.App/UI/Cabinets) | `CabinetDesigner` compiles one FIR from `ICabinetSources`. `CabinetTopView` shares placement geometry between rendering and pointer input. |
| Factory sounds | [FactoryPresets.cs](Freddie.App/Presets/FactoryPresets.cs), [JSON originals](Freddie.App/Presets/Factory) | The module installs missing files, reads edits and resets one sound at a time. Numbered template filenames set the menu order. Benchmarks use the originals for repeatable results. |
| Settings and presets | [Presets](Freddie.App/Presets), [UI/Library](Freddie.App/UI/Library) | `PresetJson` handles document formats, `PresetLibrary` handles storage, and `SessionSettings` schedules saves. Keep built-in IR identifiers portable across installations. |
| Audio routing | [UI/Audio](Freddie.App/UI/Audio), [Live](Freddie.Audio/Live) | `AudioForm` owns controls. `AudioRouting` chooses defaults and validates selections. `AudioStatus` distinguishes requested settings from the running stream. |
| Audio worker | [IAudioSession](Freddie.App/Engine/IAudioSession.cs), [Engine/Worker](Freddie.App/Engine/Worker) | `Worker` and `WorkerHost` share packet framing through `WorkerProtocol`. Preserve command order and the fixed number of tuner readings. |
| Stompboxes | [Adding a pedal](Freddie.Dsp/Pedals/README.md), [DSP](Freddie.Dsp/Pedals), [UI definitions](Freddie.App/UI/Pedals/Definitions) | `PedalOrder` sets the processing and display order. Each voice owns its DSP state. The UI definition supplies the knobs, art, footswitch, overlay, hints and MIDI bindings. |
| Audio processing | [SignalChain](Freddie.Dsp/SignalChain.cs), [Models](Freddie.Dsp/Models), [Processing](Freddie.Dsp/Processing), [Equalizer](Freddie.Dsp/Equalizer), [Tuner](Freddie.Dsp/Tuner) | Prepare DSP state before entering the callback. Use [Offline](Freddie.Audio/Offline) for file and demo sources. |

## Build and verify

Run [`./tools/verify.sh`](tools/verify.sh) for a Release build with warnings as errors, SDK analyzer and style checks at warning severity, and both default test suites. The suites are console programs. Run them directly as shown below to select extra device or benchmark cases. The [desktop tests](Freddie.UiTests/Desktop) share an audio stream across playback, effects and tuning scenarios to check that edits preserve running audio.

Use the .NET 10 SDK. Rebuild the Linux binary with `./publish.sh` after source edits.

To package all five targets from a clean export of the current commit, run `./tools/release.sh` on Linux with Git, tar, zip, unzip and sha256sum installed. The ZIPs and `SHA256SUMS.txt` appear under `dist/releases/v<version>/`. The export excludes uncommitted files, local cabinet packs and earlier builds.

The app header, window icon and desktop packages all use [logo.png](logo.png). Publishing refreshes the PNG, Windows ICO and macOS ICNS assets in `Freddie.App/Icons` when the artwork changes. To regenerate them for a local build, run `dotnet run --file tools/BuildIcons.cs` from the project root.

Freddie embeds all seven [font files](Freddie.App/Fonts) in the application. SkiaSharp and Avalonia share the same resources for the desktop UI and command-line previews. No font installation or download is required. Keep [Font-Licenses](Freddie.App/Font-Licenses) with each build.

| Use | Bundled fonts |
| --- | --- |
| Panel labels, menus, settings and general text | [Liberation Sans](https://github.com/liberationfonts/liberation-fonts) Regular and Bold |
| Rack controls and nameplates | [Barlow Condensed](https://github.com/google/fonts/tree/main/ofl/barlowcondensed) SemiBold and [Audiowide](https://github.com/google/fonts/tree/main/ofl/audiowide) |
| Digital displays | [Share Tech Mono](https://github.com/google/fonts/tree/main/ofl/sharetechmono) |
| Compressor and Meowglass lettering | [Lobster](https://github.com/google/fonts/tree/main/ofl/lobster) |
| Drive pedal lettering | [Racing Sans One](https://github.com/google/fonts/tree/main/ofl/racingsansone) |

For Windows or macOS, pass a target to the publisher, for example `./publish.sh win-x64` or `./publish.sh osx-arm64`. It also accepts `win-arm64` and `osx-x64`. Copy the whole target folder under `dist` including the `IRs`, `DesignerRooms` and `Locales` directories, native library and license. Windows builds also refresh the ZIP when `zip` is installed. The builds include the playback collection in `Freddie.App/IRs/` and the studio reflections in `Freddie.App/DesignerRooms/`. Check the [third-party notices](Freddie.App/IRs/Bass%20Cabinets/README.md#credits-and-use) before sharing them. Windows and macOS builds are unsigned. The Windows x64 worker has been exercised with virtual endpoints under Wine on Linux. Native Windows and macOS hardware playback, recording and latency still need verification.

~~~sh
dotnet build -c Release
dotnet run -c Release --project Freddie.App
dotnet run -c Release --project Freddie.Tests
dotnet run -c Release --project Freddie.Tests -- --analog
dotnet run -c Release --project Freddie.Tests -- --meowglass
dotnet run -c Release --project Freddie.UiTests
dotnet run -c Release --project Freddie.UiTests -- --multicore
dotnet run -c Release --project Freddie.UiTests -- --midi
dotnet run -c Release --project Freddie.Tests -- --midi-alsa
PIPEWIRE_LATENCY=128/48000 dotnet run -c Release --project Freddie.Tests -- --jack
PIPEWIRE_LATENCY=128/48000 dotnet run -c Release --project Freddie.UiTests -- --jack
./publish.sh
./Freddie --stress
~~~

The MIDI UI tests use a simulated controller. The optional Linux `--midi-alsa` test creates a temporary sequencer source and verifies a CC through the native input. The optional JACK test connects two isolated clients. It sends a processed generated phrase between them without attaching physical input or output. This verifies callback routing and signal delivery. It does not measure round-trip hardware latency or compare the sound with a physical AG500.
