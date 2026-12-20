using Avalonia.Threading;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed partial class AmpWindow
{
    // The UI owns the published array. A single background job owns all
    // mutable FFT buffers and cached spectra. Coalesce intervening edits
    // and check the desired sound again on the dispatcher before publishing.
    CabinetDesigner? compiler;
    int compilerRate;
    bool buildingCabinet;
    CabDesign compiled;
    internal float[] ActiveImpulse => impulse;
    internal bool PendingCabinet => CabinetKey != compiled;
    CabDesign CabinetKey => sound.Designer.Enabled ? sound.Designer with { Dynamics = 0 } : default;

    void TrackCabinet()
    {
        if (buildingCabinet || !PendingCabinet || !sound.Designer.Enabled || held != null) return;
        buildingCabinet = true;
        int rate = irRate;
        var request = CabinetKey;
        _ = Task.Run(() =>
        {
            try
            {
                if (compiler == null || compilerRate != rate)
                {
                    compiler = new CabinetDesigner(new DesignerSources(), rate);
                    compilerRate = rate;
                }
                var wave = compiler.Render(request);
                Dispatcher.UIThread.Post(() => Complete(wave, null));
            }
            catch (Exception e) when (PresetLibrary.IsFileError(e))
            {
                Dispatcher.UIThread.Post(() => Complete(null, e));
            }
        });

        void Complete(float[]? wave, Exception? error)
        {
            buildingCabinet = false;
            if (closed) return;
            if (rate != irRate || request != CabinetKey || !PendingCabinet || held != null)
            {
                TrackCabinet();
                return;
            }
            if (error != null)
            {
                // Leave the previous working sound audible if a source was
                // removed from the installation during editing.
                sound = sound with { Designer = compiled };
                status = Locale.Get("designer.missing");
                _ = Error(error);
            }
            else if (wave != null)
            {
                try { device?.Cabinet(wave); }
                catch (IOException e) { Stop(); status = e.Message; }
                impulse = wave;
                compiled = request;
                slot = 0;
            }
            Draw();
        }
    }
}
