# Freddie analog model and validation

The AG500 clean preamp, BDI-21 and Meowglass Bsebby use reduced circuit models. The drawings set the topology and nominal parts. Published specifications constrain device behavior. The calculations below compare software with service readings and separate circuit simulations. No physical amp or pedal was recorded.

[Hear the previous and current builds](examples/analog-comparison.wav) on the same bass riff. Each pair plays the previous build first. The three pairs use the amp pushed with +18 dB input, BDI · Warm DI, then Meowglass Bsebby. Each take has the same Studio cabinet and is matched after rendering to −22 dBFS RMS.

## Input level and overload

The voltage reference is **1 V peak per full-scale sample at 0 dB input trim**. A measured interface sensitivity of 2 V peak at full scale corresponds to +6.02 dB trim. Input gain acts once, before the gate. Stage voltages can exceed unity. Turning down Output leaves the driven waveform intact up to the final limiter.

[Analog.cs](Freddie.Dsp/Models/Analog.cs) gives each modeled amplifier channel independent state. For followers and fixed-gain sections the closed-loop pole is the gain-bandwidth product divided by estimated noise gain. The integrator uses the exact one-pole response to a linear ramp between samples. The slope of the result is bounded by slew rate divided by internal sample rate. For IC3C and IC3D in the BDI and IC3.1 in Meowglass, the dominant pole is instead solved implicitly with the actual feedback impedances. Trapezoidal capacitor histories use the saturated output so a hard attack changes the following recovery. At typical audio rates the nominal slew limits only matter for very fast, large excursions.

| Device assumption | Bandwidth | Slew rate | Nominal AC peak limit |
| --- | ---: | ---: | ---: |
| AG500 TL072 | 3 MHz | 13 V/µs | 14.97 V |
| BDI TL074 | 3 MHz | 13 V/µs | 3.50 V |
| BDI 4558 | 4 MHz | 2.2 V/µs | 3.50 V |
| Meowglass TL072 | 3 MHz | 13 V/µs | 3.39 V |
| Meowglass CD4049UBE | Nonlinear inverter | Charge model | +5.09 / −3.69 V |

* The [TI TL072](https://www.ti.com/product/TL072) and [TL074](https://www.ti.com/product/TL074) product pages list the classic 3 MHz and 13 V/µs values. Family revisions and packages vary. The [TL07xx electrical tables](https://www.ti.com/lit/ds/symlink/tl072.pdf#page=15) also include faster variants. Freddie uses the classic ratings and estimates headroom using a 1–1.55 V rail margin with light loading, informed by [figure 5-44](https://www.ti.com/lit/ds/symlink/tl072.pdf#page=25). Model rails are ±16.5 V on the amp and half the effective supply in the pedals.
* IC1 carries a 4558 marking. The [TI RC4558 Rev. H table](https://www.ti.com/lit/ds/symlink/rc4558.pdf#page=6) gives 4 MHz gain bandwidth and 2.2 V/µs typical slew, and about 0.9 V rail margin at ±15 V into 10 kΩ. The BDI’s [9 V supply](https://mediadl.musictribe.com/media/sys_master/hb7/hef/8849723752478.pdf#page=2) falls below the [TI part’s stated 10 V minimum](https://www.ti.com/product/RC4558). Freddie extrapolates a 1 V output margin. The trace does not establish the fitted manufacturer.
* Op-amp soft knees begin at 86% of the estimated peak. The normalized excess above the knee follows `x / sqrt(1 + x²)`. This curve and the interpolation between supply voltages are engineering estimates. The [TI specification guide](https://www.ti.com/lit/an/sloa011b/sloa011b.pdf) explains bandwidth and slew. Fixed feedback networks still use ideal internal summing nodes. Input common-mode faults, detailed output current limiting, charge storage in saturated silicon, thermal drift, power-supply ripple and dynamic sag are outside this model.

## Component variation

The [rig profile](README.md#analog-settings) is fixed when the stream or WAV renderer starts. Seed zero runs nominal values. Other seeds select repeatable uniform variations by board and component number. Every patch sees the same physical rig. There is no audio-rate randomization. Selected resistors vary by ±5% or ±1% where specified in the model, capacitors by ±10%, the AG input transistor coefficients by ±15%, the matched Meowglass pair’s IDSS by ±20% and the BDI switch resistance by ±30%. The AG drawing specifies 5% resistors and 10% capacitors unless marked. Pedal tolerances and transistor spreads are assumptions. Some pot laws, paired resistors, divider ratios, bias and gain calibrations stay nominal.

The 24-seed test produced **0.47027–0.57906 V RMS** at TP1012 with the same 1 kHz stimulus and knob settings. This sensitivity check illustrates the assumed tolerances. Actual production spread is unknown.

## Circuit checks

Run `dotnet run -c Release --project Freddie.Tests -- --analog` to reproduce the comparisons. The [test fixture](Freddie.Tests/AnalogTests.cs) uses frozen values from `ngspice -b Freddie.Tests/Circuits/analog.cir` with ngspice 44.2. The [separate netlist](Freddie.Tests/Circuits/analog.cir) uses JFETs, a MOSFET, explicit passives and bridge diodes. It reduces the AG cascode and mirrors to a differential current output and uses a voltage-controlled current source for the op-amp dominant pole. The references share assumptions with Freddie and test the numerical implementation of those sections.

| Check | Result |
| --- | --- |
| Small-signal magnitude, 192 kHz internal rate | Largest absolute difference 0.090 dB across 48 comparisons. Frequencies were 40, 80, 200, 1,000, 5,000 and 10,000 Hz. |
| Meowglass Q1/Q2 and flat Attack | Second harmonic 4.698 mV in Freddie vs 4.700 mV in ngspice. Third harmonic 0.6794 vs 0.6796 mV. |
| AG500 input through Bright off | Fundamental 6.992 vs 6.980 V. Third harmonic 2.206 vs 2.142 mV. |
| Speed and headroom | A noise gain of 100 puts the TL07x pole near 30 kHz. Step tests check both slew rates. Reducing each supply reduces its overloaded output peak. |

The eight small-signal nodes are TP1002, TP1003, TP1005, TP1006, the two BDI boost sections, the Meowglass Drive section and the Meowglass JFET/Attack network. Harmonic tests use the last cycle of an 80 ms, 200 Hz, 250 mV peak sine. The AC and transient checks do not cover the complete signal chain, the inverter or the physical units.

The AG500 service check uses 77.5 mV RMS at 1 kHz, knobs at noon, Operate on, Bright and Deep off. The drawing reports averages over four units. Several ratios were used for calibration, so this is a consistency check. The model computes the gain and bridge response ahead of TP1006.

| Test point | Service RMS V | Freddie RMS V | Difference dB |
| --- | ---: | ---: | ---: |
| TP1002 | 0.075 | 0.07391 | −0.127 |
| TP1003 | 0.073 | 0.07322 | +0.027 |
| TP1005 | 2.34 | 2.34276 | +0.010 |
| TP1006 | 2.20 | 2.21009 | +0.040 |
| TP1007 | 0.825 | 0.82899 | +0.042 |
| TP1008 | 2.87 | 2.88373 | +0.041 |
| TP1012 | 0.513 | 0.51545 | +0.041 |

## Oversampling and aliasing

Nonlinear processing generates harmonics that can fold into the audible band. [Kahles, Esqueda and Välimäki (2019)](https://aes.org/publications/elibrary-page/?id=20485) compared filters at 8× for a hard clipper. Their preferred decimator in that test was a compensated CIC. Freddie uses a different design to serve several factors with low monitoring delay. The [JUCE oversampling reference](https://docs.juce.com/master/classjuce_1_1dsp_1_1Oversampling.html) describes the tradeoff between linear-phase FIR latency and polyphase IIR phase shift. Freddie implements its own polyphase IIR in [C#](Freddie.Dsp/Processing/Oversampling.cs).

The selected DI pedal uses one converter between the input gate and compressor. A model change temporarily feeds both circuits from the same upsampled input and blends their outputs before downsampling. Drive and the amp share a second one so Drive's blend and the amp's nonlinear input use the same sample clock. Drive retains first-order antiderivative antialiasing. The gate, compressor, transformer DI, IR, EQ and final sample limiter run at the original rate. Active filters have frequency-dependent delay. Bypassing both nonlinear sections returns the original signal without converter delay after the bypass fade.

Each doubling uses a half-band elliptic low-pass split into alternating first-order all-pass sections. The first stage uses order 19 and a passband ending at 0.455 times the device rate. Each subsequent stage uses order 9 and an edge at 0.285 times that stage's input rate. To reproduce the coefficients, use an odd-order elliptic digital low-pass, with pass ripple `−10 log10(1 − 10^(−As/10))` dB and stop attenuation `As` dB. Solve for the real pole at zero. Sort the squared radii of the positive-imaginary poles and assign alternate entries to each branch. Coefficients and storage are fixed before playback.

Impulse tests measured low-frequency round-trip delays per converter of 3.587 frames at 2×, 4.660 at 4× and 5.197 at 8×. At 48 kHz and 4× that is about 0.097 ms for Drive and amp combined, or 0.194 ms including either DI. These numbers only cover rate conversion. They exclude the rest of the circuit, IR, driver and hardware.

### Measured tradeoff

The table uses a 3,130 Hz sine at 0.45 peak and 48 kHz. It shows the remaining nonharmonic energy relative to the fundamental after removing DC and the in-band harmonics. More negative is better. The last column times one second of the BDI-21, Drive and amp chain in 128-frame blocks without cabinet convolution. These are synthetic tests of Freddie. The tone is deliberately high to expose aliasing. The Meowglass test uses Drive at 96%, Blend at 100% and both voicings flat. Results depend on pitch, settings, CPU and load.

| Mode | Amp dBc | Drive dBc | BDI-21 dBc | Meowglass dBc | Combined render time |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1× | −27.4 | −29.6 | −31.9 | −25.7 | 15.8 ms |
| 2× | −40.5 | −46.1 | −40.5 | −29.2 | 29.6 ms |
| 4× | −56.1 | −63.9 | −60.5 | −37.8 | 54.9 ms |
| 8× | −72.5 | −86.4 | −74.0 | −55.5 | 103.1 ms |

Auto chooses 4× at 48 kHz because it substantially reduced this residual while keeping the five live voices within the tested playback budget. Higher factors cannot remove every alias. The [benchmark](Freddie.Tests/OversamplingBenchmark.cs) covers four frequencies and reports the best of three timed trials after warm-up. The timings above are elapsed times on a Core i5-1235U under Linux. Run `DOTNET_TieredCompilation=0 dotnet run --project Freddie.Tests -c Release -- --oversampling` to compare the current modes.

## Aguilar clean preamp

[DiscreteInput.cs](Freddie.Dsp/Models/DiscreteInput.cs) follows the passive input on Clean Preamp 01 rev 3.3. [CleanPreamp.cs](Freddie.Dsp/Models/CleanPreamp.cs) continues through the tone controls and mixer.

* **Input and buffer.** R1006, C1006, R1009 and C1007 form a loaded RC network. D1001/2 are approximated by limiting large excursions at about 15.65 V. Q1002 and R1011 set current in the matched Q1001 follower. The AC approximation uses this current for the follower’s compliance limit. The [Vishay SST202 sheet, page 2](https://www.spelektroniikka.fi/kuvat/sst201.pdf#page=2) specifies IDSS of 0.9–4.5 mA and a cutoff magnitude of 0.8–4 V. Freddie chooses 2.5 mA and 2 V. For Q1003, the [FQP7N10 sheet](https://media.digikey.com/pdf/Data%20Sheets/Fairchild%20PDFs/FQP7N10.pdf#page=2) specifies threshold at a different current. The model removes DC offset and uses a local square-law coefficient of 0.25 A/V² with R1013 at 820 Ω and a 10 kΩ pot load. Its transconductance near 20 mA is an estimate. The 1 µF coupling capacitor and VR1001A load set the interstage low-frequency response.
* **Gain and overload.** Q1006/7 form a source-degenerated SST202 differential pair. Q1008 and D1006/7 set a tail current estimated as 0.65 V divided by R1021 (768 Ω). R1019 and R1020 are each 100 Ω. The difference between the two gate voltages follows the difference of the square roots of their currents plus degeneration. The solution includes R1024, R1023, C1025 and integration into C1027. The nominal half-tail current into 56 pF gives a maximum slope near 7.56 V/µs. The cascode and current mirror are reduced to a current output. Upper and lower collector limits use estimates informed by the [MMBT5087](https://www.onsemi.com/download/data-sheet/pdf/mmbt5087-d.pdf#page=2) and [MMBT5551](https://www.diodes.com/part/view/MMBT5551) saturation ratings. The lower limit also reserves 0.65 V across R1028. The references specify different currents and drive conditions.
* **Bridge.** C1030 is marked 0u22, or 220 nF. BR1001 is biased from both rails through 46.4 kΩ resistors and loaded by R1033 at 100 kΩ. The bridge uses an estimated 0.55 V forward drop and a hyperbolic tangent current split with 72 mV scale. The implicit input and gain solutions use interpolated tables generated before playback. Only capacitor state, voltages and gain controls change while processing.
* **Calibration.** Noon corresponds to +9 dB Gain and −3 dB Volume. The nominal VR1001A fraction of about 0.42 comes from TP1003, TP1005 and the 11.3 kΩ / 150 Ω feedback network. Gain changes split equally in dB between this stage and U1002B until the latter reaches unity. The highest settings include extra gain beyond the physical pot. The exact dual taper is unknown. U1005A uses the VR1006 and R1051 ratio up to 25/22, with excess volume applied as output trim. U1005B uses 100/15. The bypassed effects loop and subsequent path use the TP1012/TP1008 ratio with switchable Deep. Fixed scaling returns the result to digital levels. The active input pad, second channel, tuner send and power amp are outside this model.

| Drawing | Nominal values used in Freddie | Scope |
|---|---|---|
| U1002A Bright | R1032 5.6 kΩ, R1034 11.3 kΩ, C1031 4.7 nF | Switched high shelf with finite output swing |
| U1004A | R1038 and R1045 3.74 kΩ, C1046 680 pF, VR1002–VR1004 25 kΩ | Shared feedback calculation for three bands |
| Low mid, U1003A | C1037 220 nF, C1039 3.3 nF, R1040 604 Ω, R1039 84.5 kΩ | Solid-line gyrator branch |
| High mid, U1003B | C1042 220 nF, C1044 2.2 nF, R1042 604 Ω, R1041 84.5 kΩ | Solid-line gyrator branch |
| Treble | R1043 499 Ω, C1045 68 nF | Series RC branch |
| Bass, U1004B | VR1005 25 kΩ, R1046/R1049 2.49 kΩ, R1047/R1048 249 kΩ, C1050/C1051 68 nF each | Uses 136 nF in parallel and omits overall phase inversion |
| Deep, U1007B | R1065/R1066 26.7 kΩ, C1065 22 nF | Relative shelf response |

## Transformer DI

[TransformerDi.cs](Freddie.Dsp/Models/TransformerDi.cs) models the direct output after the preamp, in parallel with the speaker path. The values are voicing choices. The model has no hardware calibration or magnetic hysteresis simulation.

A 160 Hz one-pole low-pass estimates core flux `f`. The correction `(0.006 − 0.002 f) f² / (1 + f²)` adds a small asymmetric component and rounds off at high levels. A 30% blend of a 5.6 kHz low-pass with the full-band signal softens the highs. A 4 Hz high-pass removes DC after the asymmetric stage.

[Tests](Freddie.Tests/TransformerDiTests.cs) measured the stage in isolation at 48 kHz. An 80 Hz sine produced 0.0572% second harmonic at 0.25 peak and 0.1307% at 1.0 peak, relative to the fundamental. At 0.25 peak the gain was −0.073 dB at 31 Hz, −0.069 dB at 1 kHz and −1.962 dB at 8 kHz.

## Behringer BDI21

[Bdi21.cs](Freddie.Dsp/Pedals/Di/Bdi21.cs) and [RcNetwork.cs](Freddie.Dsp/Models/RcNetwork.cs) follow X3 to X2 on the January 2022 third-party trace.

| Drawing | Nominal values used in Freddie | Scope |
|---|---|---|
| IC1A input | C4 22 nF, R10 10 kΩ, R2 1 MΩ | Input coupling and attenuation with a finite-swing buffer |
| IC3C contour | C17/C18/C19/C26 22 nF, R16/R22 100 kΩ, R3 2.2 kΩ, R11 22 kΩ | Coupled RC network |
| IC3C/IC3D Presence and Drive | VR5/VR1 100 kΩ, R24/R23 3.3 kΩ, C31 10 nF, R26/R25 330 kΩ, C32/C28 220 pF | Finite-bandwidth feedback solve including capacitor charge during overload |
| IC3A | R17/R18 10 kΩ, R121/R122/R123 22 kΩ, C23 47 nF, C13 470 pF, C14 10 nF | Linear active filter with finite output swing |
| IC3B | R34/R35 33 kΩ, C34 1.2 nF, C33 2.2 nF | Linear active filter with finite output swing |
| IC1B | R36 22 kΩ, R9 6.2 kΩ, C27 22 nF, C30 47 nF | Output shaping before wet coupling |
| Blend and level | C1 2.2 µF, C12 47 nF, VR6/VR4 100 kΩ, R402 10 kΩ, R30 22 kΩ, C22 33 pF | Loaded blend and nominal IC4B gain of −2.2 |
| IC4C | C25 100 nF, R28 1 MΩ, C29 33 pF, VR2/VR3 100 kΩ, C20/C21 10 nF, C15/C16 22 nF, R14 3.3 kΩ, R401/R403/R404 10 kΩ | Coupled treble and bass network |
| X2 output | C7/C10 2.2 µF each, R33 1 kΩ, R272/R273 1 MΩ, R29 10 kΩ, C9 47 µF, R1 100 kΩ | T1 modeled at 60 Ω in the on state, with a high-impedance load after R13. The [J113 reference](https://www.onsemi.com/pdf/datasheet/mmbfj113-d.pdf#page=2) gives a 100 Ω maximum under its small-signal test conditions. |

The pedal model treats VCOM as an ideal AC ground. IC1A can overload before the split, so the dry end of Blend can still distort. The wet stages and the shared level and tone stages each feed their actual modeled output into the following stage. Digital bypass fades to the untouched input. The balanced output, switching logic, bypass bleed and supply transients are outside the model. The trace alone cannot identify the exact op-amp manufacturer, component grades or pot curves of the user's pedal.

## Meowglass Bsebby

[Meowglass.cs](Freddie.Dsp/Pedals/Di/Meowglass.cs) follows Warbass’s Microtubes B7K Clone, rev 1.0 from IN to OUT. The [Darkglass B7K V2 control guide](https://www.darkglass.com/en-int/products/b7k2) describes the clean blend, wet level and two voicing switches. Freddie uses the three frequencies per mid band on the supplied drawing. A production B7K V2 offers two choices per band.

**Q1 and Q2** are unlabeled beyond their reference designators. The working assumption is a matched pair of MMBFJ201 N-channel JFETs. A [related B3K build](https://peperspedals.blogspot.com/2017/03/b3k-clone-update.html) mentions J201s and describes testing with substitute 2N5458s. Neither that build nor the clone drawing establishes the parts in a particular B7K. The [onsemi data sheet, page 2](https://aionfx.com/app/files/2020/06/onsemi-j201-mmbfj201.pdf#page=3) specifies an IDSS range of 0.2–1 mA and a VGS(off) range of −0.3 to −1.5 V. The model uses **0.5 mA and −0.8 V** for each device. These are representative points chosen within the ranges. The data sheet test conditions differ from the pedal’s operating point.

| Section | Implementation and assumptions |
| --- | --- |
| IC1.1 and Q1/Q2 | Ideal source, C1/R2 input, buffered split, C2 with R4/R5. A square-law current model solves the lower device with R6 at 3.3 kΩ and C3 at 220 nF. The upper device follows the C4 bootstrap through R7 and R8. The pair sees the frequency-dependent load of the Attack circuit, including the bootstrap divider current and DC load through R9/R12/R13. Combined drain resistance is estimated at 100 kΩ. Gate current, mismatch and full triode behavior are omitted. |
| Attack and Drive | C5–C7, C9 and R9–R14 form a coupled network. SW1 connects C8 (220 pF) to ground, opens it or bridges R12. The switch crossfades the responses and carries the shared capacitor history into the new position. IC3.1 uses R15 at 330 kΩ in parallel with C10 at 47 pF, R16 at 3.3 kΩ and the C100K pot. |
| Grunt and clipping | SW2 leaves C11 at 4.7 nF alone or adds 47 or 220 nF in parallel. R17 at 6.8 kΩ drives an unbuffered [TI CD4049UBE](https://www.ti.com/product/CD4049UB/part-details/CD4049UBE) with 330 kΩ and 22 pF feedback. A 15 pF input capacitance and an estimated 42% switching point follow the [TI input table and figure 5-7](https://www.ti.com/lit/ds/symlink/cd4049ub.pdf#page=13). A local slope of −30, knee at 72% of available excursion and rational compression toward each rail approximate the transfer curve. The feedback current and inverter voltage are solved together. D1/D2 are [1N4148](https://www.vishay.com/docs/81857/1n4148.pdf) input protection approximated by clamps 0.6 V beyond each rail. |
| Filters and blend | C15 feeds IC3.2. Two fixed RC networks model IC4.1 and IC4.2 with their feedback capacitors. The A100K level wiper drives the B100K blend track against IC1.1’s clean signal. The A and C tapers assume a 10% midpoint in opposite directions. |
| Four-band EQ | IC5.2 reuses the loaded bass and treble network with 47 pF feedback. IC5.1 and IC6.2 use 100 kΩ pots with 2.2 kΩ and 220 kΩ resistors. The paired capacitances in nF are 90/9, 44/4.4 and 22/2.2 for S1, and 28.8/2.88, 13.6/1.36 and 6.8/0.68 for S2. Frequency labels follow the drawing. Actual response depends on pot position. |
| Buffers and output | The [TL072](https://www.ti.com/product/TL072) stages use estimated headroom on a nominal 9 V supply less an estimated 0.22 V drop across [D3, a 1N5817 Schottky](https://ww1.microchip.com/downloads/aemDocuments/documents/HRDS/ProductDocuments/DataSheets/1n5817.pdf#page=2). C28 sees an estimated 53.3 kΩ load. C41 has no clear DC return on the drawing so Freddie assumes 1 MΩ. IC7.2 inverts with gain 22 kΩ / 10 kΩ. C42 and R41 drive a high-impedance load. Supply sag and the LED circuit are omitted. |

[Automated tests](Freddie.Tests/MeowglassTests.cs) cover the two branches, all six mid settings, Grunt, Attack, overload, bypass and switching. The [audio comparison](examples/di-comparison.wav) uses the same generated input and the Studio cabinet for each model. Each pass is scaled to −22 dBFS RMS after rendering. Hardware calibration would require measuring bias, swept response and clipping onset on a reference unit.

### Switching under load

The packaged Linux x64 build ran with synthetic input on an isolated PipeWire server at 48 kHz, Auto oversampling and four patch helpers. The stress test changed the DI model, Attack, Grunt, Drive, bypass, IR, EQ and active patch while the controller forced full collections. Both runs reported zero callback and helper DSP allocations, worker collections, late jobs, deferred recalls, overruns and xruns.

| Block | Duration | Callbacks | Mean processing | Worst processing | Block period |
| --- | ---: | ---: | ---: | ---: | ---: |
| 128 frames | 15 s | 5,620 | 0.347 ms | 1.766 ms | 2.667 ms |
| 256 frames | 15 s | 2,813 | 0.741 ms | 2.122 ms | 5.333 ms |

These short tests exclude physical I/O and cannot guarantee deadlines under different system loads.

## What would establish a closer match

1. Set a measured input voltage for a known digital level at the interface's current gain. Compare the AG500 internal gains to the service table with the same switch and knob positions.
2. Compare clean frequency sweeps across control positions, including the active/passive switch and the actual fitted capacitor options. Check each stage before comparing the whole chain.
3. Measure harmonic levels and clipping onset across input levels and Drive/Presence settings on the pedal. Match the source and output loading. Use these observations to constrain voltage headroom, asymmetry and recovery.
4. Compare subsequent models against separate recordings at settings that were not used to fit them. Software regression tests alone cannot establish the match.

The rack gate, compressor, overdrive, parametric EQ, tuner and output limiter are independent digital features. The built-in Studio 4×10 IR is synthetic.
