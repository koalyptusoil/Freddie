using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Freddie.App;
using Freddie.Dsp;
using static DesktopInput;
using static TestAssert;

if (args is [WorkerProtocol.Argument])
{
    Environment.ExitCode = WorkerHost.Run();
    return;
}
if (args is ["--jack"])
{
    WorkerTests.Sizes();
    WorkerTests.Loopback();
    return;
}

// The audio process never initializes Avalonia. Measure patch threads
// before creating UI dispatcher threads or installing the UI context.
if (args is not ["--midi", ..]) MulticoreTests.Run();
if (args is ["--multicore"]) return;
if (args is not ["--midi", ..])
{
    LocaleTests.Run();
    RenderCommandTests.Run();
    CabinetDesignerTests.Run();
    AudioRoutingTests.Run();
}

AppBuilder.Configure<Application>().UseSkia().With(RackTheme.Fonts()).UseHeadless(new AvaloniaHeadlessPlatformOptions
{ UseHeadlessDrawing = false }).SetupWithoutStarting();
Application.Current!.Styles.Add(new FluentTheme());
Application.Current.Styles.Add(new RackTheme());
var family = FontManager.Current.DefaultFontFamily;
Check(family.Key != null && family.Name == "Liberation Sans", "desktop text uses the embedded font family");
foreach (var weight in new[] { FontWeight.Normal, FontWeight.Bold })
{
    var face = new Typeface(family, weight: weight).GlyphTypeface;
    Check(face.FamilyName == family.Name && face.Weight == weight, $"bundled {weight} desktop text resolves");
}
MidiTests.Run(args is ["--midi", var midiFolder] ? midiFolder : null);
if (args is ["--midi", var previewFolder])
{
    var preview = new AmpWindow(() => new MockAudio());
    preview.Show(); Dispatcher.UIThread.RunJobs();
    CancelStartup(preview);
    Click(preview, new(420, 37));
    Click(preview, new(519, 116));
    Check(preview.ActiveSettings.Di == DiModel.MeowglassBsebby && preview.ActiveSettings.Bdi, "Meowglass factory preset");
    preview.CaptureRenderedFrame()!.Save(Path.Combine(previewFolder, "meowglass.png"));
    Click(preview, new(481, 267));
    TopLevel.GetTopLevel(preview.DiMenu!)!.CaptureRenderedFrame()!.Save(Path.Combine(previewFolder, "di-selector.png"));
    preview.DiMenu!.Close();
    preview.Close();
}
if (args is ["--midi", ..]) return;
FactoryPresetTests.Run();
DesignerTests.Run();
TunerDisplayTests.Run();
RackHitTests.Run();
PedalLayoutTests.Run();
MeterUpdateTests.Run();
var output = new TestArtifacts(args);
var rig = new DesktopRig();
var clean = new PlaybackTests(rig, output).Run();
var effects = new EffectTests(rig, output);
var tuner = new TuningTests(rig, output);
var eqState = effects.VerifyEqualizer();
effects.VerifyDi();
tuner.VerifyStrings();
effects.VerifyDrive(clean);
tuner.VerifyLive();
effects.VerifyDynamics();
rig.Window.Close();
Check(!rig.Audio.Running, "close releases audio");

DevicePanelTests.VerifyWasapi(output);
DevicePanelTests.VerifyLimiter(output);
WorkerTests.Allocation();
WorkerProtocolTests.Run();
PatchTests.Run();
if (output.Demo != null) PatchTests.RenderDemo(output.Demo);
DevicePanelTests.VerifyAsioSizes();
LibraryTests.Run(eqState, output);
