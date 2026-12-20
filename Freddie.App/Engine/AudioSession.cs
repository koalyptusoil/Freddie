using Freddie.Audio;
using Freddie.Dsp;
using System.Diagnostics;
using System.Runtime;

namespace Freddie.App;

// The worker's control thread is the sole writer. The callback never spins,
// waits for a lock, accesses a pipe, prepares a filter or calls the UI.
sealed class AudioSession : IAudioSession
{
    readonly ILiveAudio io;
    public Ports Ports { get; }
    readonly bool isolated;
    readonly LiveMixer mixer;
    readonly PolyphonicTuner analyzer;
    float[] riff = [];
    TunerDemo? strum;
    int tuningRevision, capturedTuning;
    int position, chordPosition;
    double monitor, step;
    Controls requested, current;
    int version, seen, observedFrames;
    long calls, overruns, worst, totalTicks, allocations, initialBytes;
    int initialCollections;
    bool reserved;

    public AudioSession(ILiveAudio io, AudioConfig config, bool isolated)
        : this(io, isolated, config.Oversampling, config.Processing, config.Analog) { }

    public AudioSession(ILiveAudio io, bool isolated = false, int oversampling = 0, ProcessingMode processing = ProcessingMode.Auto, AnalogProfile? analog = null)
    {
        this.io = io;
        this.isolated = isolated;
        int rate = io.Rate;
        Ports = new(rate, io.BufferSize, io.Profiles);
        mixer = new(rate, oversampling, processing, analog);
        analyzer = new(rate);
    }

    public void Start(RouteOptions route, Controls controls, ReadOnlySpan<float> ir)
    {
        Validate(controls);
        requested = current = controls;
        if (route.Demo)
        {
            riff = Demo.Generate(io.Rate);
            strum = new TunerDemo(io.Rate);
        }
        mixer.PrepareMain(controls.Sound, ir);
        step = 1 / (.005 * io.Rate);
        monitor = controls.Mute ? 0 : 1;
        WarmUp(controls);
        mixer.StartWorkers();
        AudioBlock callback = Render;
        System.Runtime.CompilerServices.RuntimeHelpers.PrepareDelegate(callback);
        if (isolated)
        {
            // Only the dedicated worker owns this process-wide reservation.
            // A denied or exhausted budget must not stop an active stream.
            try { reserved = GC.TryStartNoGCRegion(32L << 20, disallowFullBlockingGC: false); }
            catch (InvalidOperationException) { reserved = false; }
            if (!reserved && GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
                GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
        }
        initialCollections = GC.CollectionCount(0);
        initialBytes = GC.GetTotalAllocatedBytes();
        io.Start(callback, route.Demo ? null : route.Source, route.Sinks);
    }

    void WarmUp(Controls controls)
    {
        // Exercise the callback before registration with no external I/O.
        Span<float> zeros = stackalloc float[512];
        zeros.Clear();
        mixer.Render(zeros, zeros, controls);
        for (int i = 0; i < io.Rate; i += zeros.Length) analyzer.Push(zeros);
        Span<Pitch> dummy = stackalloc Pitch[TuningNotes.Capacity];
        analyzer.Measure(BassTuning.Tunings[0], 440, dummy);
        int warmPosition = 0;
        strum?.Fill(TuningNotes.From(BassTuning.Tunings[2]), ref warmPosition, zeros);
        zeros.Clear();
        analyzer.ResetCapture();
        // Run the real callback on silence, including its counters and control
        // read. Temporarily suppress demo generation so playback starts at zero.
        var demo = riff;
        riff = [];
        Render(zeros, zeros);
        riff = demo;
        observedFrames = 0;
        analyzer.ResetCapture();
        calls = overruns = worst = totalTicks = allocations = 0;
    }

    static void Validate(Controls controls)
    {
        controls.Sound.Validate();
        if (controls.Slot is < 0 or > LiveMixer.Count) throw new ArgumentOutOfRangeException(nameof(controls));
        if (!controls.Tuning.Valid || controls.Reference is < 430 or > 450)
            throw new ArgumentOutOfRangeException(nameof(controls));
    }

    public void Change(Controls controls)
    {
        Validate(controls);
        Interlocked.Increment(ref version);
        if (controls.Tuning != requested.Tuning) tuningRevision++;
        requested = controls;
        Interlocked.Increment(ref version);
    }

    public void PreparePatch(int slot, Settings sound, ReadOnlySpan<float> ir) => mixer.Prepare(slot, sound, ir);

    public void Cabinet(ReadOnlySpan<float> ir) => mixer.PrepareMain(requested.Sound, ir);

    public AudioStats Poll(Span<Pitch> notes)
    {
        mixer.Publish();
        // Never interpret the previous capture as a new tuning before the
        // callback has seen the change and cleared the old signal history.
        if (requested.Tuning != default && Volatile.Read(ref capturedTuning) == tuningRevision)
        {
            Span<int> pitches = stackalloc int[TuningNotes.Capacity];
            requested.Tuning.CopyTo(pitches);
            analyzer.Measure(pitches[..requested.Tuning.Count], requested.Reference, notes);
        }
        else notes.Clear();
        if (reserved && GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
        {
            reserved = false;
            GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
        }
        var selected = mixer.Selected;
        return new(selected.InputPeak, selected.OutputPeak, selected.Reduction, selected.ReductionPeak, selected.LimiterLight, Volatile.Read(ref observedFrames), io.Failed, io.Xruns,
            Volatile.Read(ref calls), Volatile.Read(ref overruns), Volatile.Read(ref worst), Volatile.Read(ref totalTicks),
            Volatile.Read(ref allocations), GC.GetTotalAllocatedBytes() - initialBytes,
            GC.CollectionCount(0) - initialCollections, reserved && GCSettings.LatencyMode == GCLatencyMode.NoGCRegion,
            io.WindowsStream, mixer.Stats, io.Latency.Milliseconds(outputOnly: riff.Length != 0));
    }

    static void Fill(float[] loop, ref int pos, Span<float> output)
    {
        for (int j = 0; j < output.Length; j++)
        {
            output[j] = loop[pos++];
            if (pos == loop.Length) pos = 0;
        }
    }

    void Render(ReadOnlySpan<float> input, Span<float> output)
    {
        Volatile.Write(ref observedFrames, output.Length);
        long begin = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        int v = Volatile.Read(ref version);
        if ((v & 1) == 0 && v != seen)
        {
            var snapshot = requested;
            int revision = tuningRevision;
            Thread.MemoryBarrier();
            if (Volatile.Read(ref version) == v)
            {
                current = snapshot;
                seen = v;
                if (revision != capturedTuning)
                {
                    chordPosition = 0;
                    analyzer.ResetCapture();
                    Volatile.Write(ref capturedTuning, revision);
                }
            }
        }
        var tuning = current.Tuning;
        if (riff.Length != 0)
        {
            if (tuning != default) strum!.Fill(tuning, ref chordPosition, output);
            else Fill(riff, ref position, output);
            input = output;
        }
        if (tuning != default) analyzer.Push(input);
        mixer.Render(input, output, current);
        double desired = current.Mute ? 0 : 1;
        if (monitor != 1 || desired != 1)
            for (int j = 0; j < output.Length; j++)
            {
                monitor += Math.Clamp(desired - monitor, -step, step);
                output[j] *= (float)monitor;
            }
        allocations += GC.GetAllocatedBytesForCurrentThread() - bytes;
        long elapsed = Stopwatch.GetTimestamp() - begin;
        totalTicks += elapsed;
        if (elapsed > worst) worst = elapsed;
        if (elapsed * Ports.Rate > Stopwatch.Frequency * output.Length) overruns++;
        Volatile.Write(ref calls, calls + 1);
    }

    public void Dispose()
    {
        try { io.Dispose(); }
        finally
        {
            mixer.Dispose();
            if (reserved)
            {
                reserved = false;
                try { GC.EndNoGCRegion(); }
                catch (InvalidOperationException) { /* runtime already left the region */ }
            }
        }
    }
}
