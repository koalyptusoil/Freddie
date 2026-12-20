# Adding a pedal

Freddie builds the signal path once per voice. The working sound and the four live slots have independent filters, envelopes, oversampling history and bypass ramps. The desktop and offline renderer use the same processors. Pedals are compiled into Freddie.

For a first example, compare [NoiseGate.cs](NoiseGate.cs) with [GatePedal.cs](../../Freddie.App/UI/Pedals/Definitions/GatePedal.cs). For a nonlinear effect such as fuzz immediately before the amp, start with [Overdrive.cs](Overdrive.cs) and [DrivePedal.cs](../../Freddie.App/UI/Pedals/Definitions/DrivePedal.cs).

## 1. Define the sound

Keep the public controls in the immutable [Settings](../Settings.cs) snapshot. For a new family of controls, add a nested value type like `BsebbySettings` with a default that bypasses the new effect for old patches. Validate finite values, enum choices and ranges in `Settings.Validate()`. Keep existing JSON names and defaults stable.

Settings travel between processes as unmanaged data. Use numbers, booleans, enums and unmanaged structs. Keep histories, arrays and prepared resources on the processor. If a pedal needs files, prepare them on the control thread as the cabinet does.

## 2. Choose a position and sample rate

Add the slot to `PedalSlot` and one list in [PedalOrder](Pedalboard.cs). Those lists control the audible order and the visible order.

| Position | Contract and registration | Timing |
| --- | --- | --- |
| Before the oversampled preamp section | Implement `IPedal` and construct it in [Pedalboard](Pedalboard.cs). | Host rate. [DiSlot](Di/DiSlot.cs) also demonstrates local oversampling and model crossfades. |
| In the same oversampled section as Drive | Implement `IPreampPedal` and construct it in [PreampSection](PreampSection.cs). | Internal rate. Report `Audible` after configuration and change the bypass target in `UpdateBypass`. The section freezes inner targets while fading to dry. |

Construct buffers up front. `Configure` receives ramp lengths in samples at the processor's rate. Zero snaps to the initial value. Use `Ramp` to smooth controls and bypass. `Process` edits a span in place and must handle short final tiles. Keep state on the voice between calls. `Flush` removes subnormal tails without clearing audible state. All three methods run on audio threads. Avoid allocation, locks, file access and per-sample interface calls.

## 3. Define the controls

Create one [PedalDefinition](../../Freddie.App/UI/Pedals/PedalDefinition.cs) subclass in [Definitions](../../Freddie.App/UI/Pedals/Definitions) and register it once in [PedalLayout.Definitions](../../Freddie.App/UI/Pedals/PedalLayout.cs). Choose a unique switch key. Every dial needs a stable MIDI ID, label, range and settings getter and setter. Add labels and hints to [en.json](../../Freddie.Localization/Locales/en.json). Keep the definition stateless.

The first dial appears on the compact face. Providing a settings hint creates a gear with all the controls. The default wordmark prints the name. Override the wordmark and decal for custom artwork. The board fits wider layouts into the rack and shares coordinates with pointer and MIDI hit testing. The MIDI registry reads every definition, including inactive DI models.

For another interchangeable DI, keep the shared slot, extend `DiModel`, update validation and implement the audio switching in [DiSlot](Di/DiSlot.cs). Register a [DiPedal](../../Freddie.App/UI/Pedals/Definitions/DiPedal.cs) subclass. The selector uses the registered names.

## 4. Check the result

Run `./tools/verify.sh` from the repository root. Extend [PedalTests](../../Freddie.Tests/PedalTests.cs) with a wet signal, dry bypass and a mid-tile transition. [PedalLayoutTests](../../Freddie.UiTests/Desktop/PedalLayoutTests.cs) demonstrates adding a fifth pedal in isolation. Check old preset loading, new preset round trips, MIDI IDs and the live patch allocation checks. Update the desktop tests that pin physical locations when the production board changes. Use `./Freddie --benchmark 128` after republishing to measure the cost of keeping four patches ready.
