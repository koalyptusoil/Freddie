using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// Each armed patch processes the same instrument continuously. Its gate,
// filters, cabinet history and limiter are already current on the first note.
// Audible and fading chains always stay on the callback. A silent chain
// may be lent to a helper until its independent block of work finishes.
sealed class LiveMixer : IDisposable
{
    public const int Count = 4;
    internal const int Chunk = 512;

    sealed class Bank(int rate)
    {
        public readonly Cabinet IR = new(rate);
        public Settings Sound = new();
    }

    sealed class Voice(int rate, int oversampling, AnalogProfile? analog)
    {
        public readonly SignalChain Chain = new(rate, oversampling, analog);
        public readonly float[] Samples = new float[Chunk];
        public Settings Sound = new();
        public double Weight, Step;
        public bool Armed;

        // If a helper was still running at the next callback, keep one extra
        // block to make up on return. Bound catch-up under prolonged starvation.
        readonly float[] pendingInput = new float[PatchJob.Capacity];
        int pendingFrames;
        long resumeAt;
        int backoff;

        // A single late patch sits out one more block. Repeated misses
        // back off up to one second without serializing healthy siblings.
        public void BackOff(long frame, int frames)
        {
            backoff = frame - resumeAt > rate || backoff == 0
                ? frames : Math.Min(rate, Math.Max(frames, 2 * backoff));
            resumeAt = frame + frames + backoff;
        }

        public bool Eligible(long frame) => frame >= resumeAt;

        public bool Remember(ReadOnlySpan<float> input)
        {
            bool lost = pendingFrames > 0 || input.Length > pendingInput.Length;
            pendingFrames = Math.Min(input.Length, pendingInput.Length);
            input[^pendingFrames..].CopyTo(pendingInput);
            return lost;
        }

        public void CatchUp()
        {
            for (int i = 0; i < pendingFrames; i += Chunk)
            {
                var block = pendingInput.AsSpan(i, Math.Min(Chunk, pendingFrames - i));
                Chain.Process(block, block, Sound);
            }
            pendingFrames = 0;
        }

        // A bank stays protected until both the command has been consumed
        // and the DSP has finished using the previous convolution buffer.
        readonly Bank first = new(rate), second = new(rate);
        readonly float[] pending = new float[rate];
        Settings pendingSound;
        int pendingLength;
        Bank? published;
        volatile Bank? ready;
        Bank? consumed;

        public void Prepare(Settings sound, ReadOnlySpan<float> ir)
        {
            sound.Validate();
            if (ir.Length > pending.Length) throw new ArgumentException(Locale.Get("engine.cabinetTooLong"));
            pendingSound = sound;
            ir.CopyTo(pending);
            pendingLength = ir.Length == 0 ? -1 : ir.Length;
            Publish();
        }

        public void Publish()
        {
            if (pendingLength == 0 || Chain.SettledCabinet != published?.IR) return;
            if (pendingLength < 0) published = null;
            else
            {
                var next = published == first ? second : first;
                next.IR.Prepare(pending.AsSpan(0, pendingLength));
                next.Sound = pendingSound;
                published = next;
            }
            pendingLength = 0;
            ready = published;
        }

        public bool Available => ready != null;

        public void Accept(bool manual)
        {
            var next = ready;
            if (next == consumed) return;
            if (next == null && Weight != 0) return;
            consumed = next;
            // A silent slot can replace its entire IR without running the
            // manual cabinet fade. Only detach from the audio thread.
            if (!manual && Weight == 0) Chain.DetachCabinet();
            Armed = next != null;
            if (next == null) return;
            Chain.SetCabinet(next.IR);
            Sound = next.Sound;
        }
    }

    readonly Voice[] voices = new Voice[Count + 1];
    readonly int fadeSamples, rate;
    readonly ProcessingMode processing;
    readonly PatchJob[] jobs;
    PatchWorkers? workers;
    int assigned;
    long frame;
    long late, deferred, missed;
    internal PatchStats Stats => workers?.Snapshot(Volatile.Read(ref assigned), Volatile.Read(ref late),
        Volatile.Read(ref deferred), Volatile.Read(ref missed)) ?? default;
    internal PatchJob Job(int slot) => jobs[slot];
    internal bool Idle
    {
        get
        {
            foreach (var job in jobs) if (!job.IdleNow) return false;
            return true;
        }
    }
    int target, remaining, revision;
    public SignalChain Selected => voices[Volatile.Read(ref target)].Chain;

    public LiveMixer(int rate, int oversampling = 0, ProcessingMode processing = ProcessingMode.Auto, AnalogProfile? analog = null)
    {
        this.rate = rate;
        this.processing = processing;
        fadeSamples = Math.Max(1, rate / 1000);
        for (int i = 0; i < voices.Length; i++) voices[i] = new(rate, oversampling, analog);
        jobs = voices.Select(v => new PatchJob(v.Chain)).ToArray();
        voices[0].Armed = true;
        voices[0].Weight = 1;
    }

    // Start only for an actual stream, never during device discovery.
    public void StartWorkers()
    {
        if (workers != null) throw new InvalidOperationException(Locale.Get("engine.alreadyStarted"));
        int count = PatchWorkers.Size(processing, Environment.ProcessorCount);
        if (count > 0) workers = new PatchWorkers(jobs, count);
    }

    public void Dispose() => workers?.Dispose();

    public void PrepareMain(Settings sound, ReadOnlySpan<float> ir)
    {
        if (ir.IsEmpty) throw new ArgumentException(Locale.Get("engine.emptyCabinet"));
        voices[0].Prepare(sound, ir);
    }

    public void Prepare(int slot, Settings sound, ReadOnlySpan<float> ir)
    {
        if (slot is < 1 or > Count) throw new ArgumentOutOfRangeException(nameof(slot));
        voices[slot].Prepare(sound, ir);
    }

    public void Publish()
    {
        foreach (var voice in voices) voice.Publish();
    }

    public void Render(ReadOnlySpan<float> input, Span<float> output, in Controls control)
    {
        int busy = 0, armed = 0;
        for (int i = 0; i < voices.Length; i++)
        {
            var voice = voices[i];
            if (workers != null)
            {
                var job = jobs[i];
                if (!job.IdleNow)
                {
                    // Overdue work cannot hold up the monitor. Take back a
                    // queued job, or leave a running chain entirely alone.
                    late++;
                    voice.BackOff(frame, input.Length);
                    if (job.TryClaim()) job.RunClaimed();
                    else if (!job.IdleNow)
                    {
                        busy |= 1 << i;
                        if (voice.Remember(input)) missed++;
                        continue;
                    }
                }
                voice.CatchUp();
            }
            voice.Accept(i == 0);
            if (voice.Armed) armed++;
        }

        int slot = control.Slot;
        if (!voices[slot].Armed || !voices[slot].Available) slot = 0;
        bool postpone = (busy & (1 << slot)) != 0;
        if (postpone) { slot = target; deferred++; }
        bool recall = !postpone && (slot != target || revision != control.Revision);
        if (!postpone) revision = control.Revision;
        if (slot != target)
        {
            Volatile.Write(ref target, slot);
            remaining = fadeSamples;
            for (int i = 0; i < voices.Length; i++)
                voices[i].Step = ((i == slot ? 1.0 : 0.0) - voices[i].Weight) / fadeSamples;
        }
        if (slot == control.Slot) voices[slot].Sound = control.Sound;

        // Dispatch whole blocks, including in-place input, before writing
        // anything back. The callback never reads samples of a loaned voice.
        int background = busy, offered = 0;
        if (workers != null)
        {
            int budget = PatchWorkers.Budget(processing, workers.Count, armed, input.Length, rate);
            for (int i = 0; i < voices.Length && offered < budget; i++)
            {
                var v = voices[i];
                if (i == slot || v.Weight != 0 || !v.Armed || !v.Eligible(frame) || (busy & (1 << i)) != 0) continue;
                jobs[i].Offer(input, v.Sound);
                background |= 1 << i;
                offered++;
            }
        }
        Volatile.Write(ref assigned, offered > 0 ? workers!.Dispatch(offered) : 0);
        frame += input.Length;

        // Never overwrite the source until all voices have seen it. Demo and
        // some backends share input and output. Chunks bound scratch storage.
        while (!input.IsEmpty)
        {
            int n = Math.Min(input.Length, Chunk);
            for (int i = 0; i < voices.Length; i++)
            {
                var v = voices[i];
                if (v.Armed && (background & (1 << i)) == 0) v.Chain.Process(input[..n], v.Samples.AsSpan(0, n), v.Sound, recall && i == slot);
            }
            int blend = Math.Min(n, remaining);
            for (int j = 0; j < blend; j++)
            {
                double sample = 0;
                for (int i = 0; i < voices.Length; i++)
                {
                    if ((background & (1 << i)) != 0) continue;
                    var v = voices[i];
                    v.Weight += v.Step;
                    sample += v.Weight * v.Samples[j];
                }
                output[j] = (float)Math.Clamp(sample, -1, 1);
            }
            if (blend > 0 && (remaining -= blend) == 0)
                for (int i = 0; i < voices.Length; i++) voices[i].Weight = i == slot ? 1 : 0;
            voices[slot].Samples.AsSpan(blend, n - blend).CopyTo(output[blend..]);
            input = input[n..]; output = output[n..];
            recall = false;
        }
    }
}
