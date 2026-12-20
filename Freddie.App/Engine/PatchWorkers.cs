using Freddie.Audio;
using Freddie.Dsp;

namespace Freddie.App;

// Single producer (device callback), multiple consumers. Only silent voices
// can be offered. Each job owns its input until its chain is returned. No
// audio backend span or pointer crosses the callback boundary.
sealed class PatchJob(SignalChain chain)
{
    public const int Capacity = 4096;
    const int Idle = 0, Queued = 1, Running = 2;
    readonly float[] samples = new float[Capacity];
    int state, length;
    Settings sound;

    public bool IdleNow => Volatile.Read(ref state) == Idle;

    public void Offer(ReadOnlySpan<float> source, in Settings settings)
    {
        source.CopyTo(samples);
        length = source.Length;
        sound = settings;
        Volatile.Write(ref state, Queued);
    }

    // The callback can reclaim work that has not started. If a helper already
    // claimed this job, only the helper may use the chain or its cabinet.
    public bool TryClaim() => Volatile.Read(ref state) == Queued &&
        Interlocked.CompareExchange(ref state, Running, Queued) == Queued;

    public void RunClaimed()
    {
        try
        {
            for (int start = 0; start < length; start += LiveMixer.Chunk)
            {
                var block = samples.AsSpan(start, Math.Min(length - start, LiveMixer.Chunk));
                chain.Process(block, block, sound);
            }
        }
        finally { Volatile.Write(ref state, Idle); }
    }
}

readonly record struct PatchStats(int Helpers, int Assigned, long Completed, long Late, long Deferred,
    long Missed, long Allocations, bool Failed);

sealed class PatchWorkers : IDisposable
{
    // Threads park between device callbacks. Wake at most one per job.
    // A helper that finishes early can claim another queued voice.
    sealed class Helper
    {
        readonly PatchWorkers pool;
        readonly int index;
        readonly Thread thread;
        readonly AutoResetEvent wake = new(false);
        readonly ManualResetEventSlim ready = new();
        public long Completed, Allocations;
        volatile bool stopping;

        public Helper(PatchWorkers pool, int index)
        {
            this.pool = pool;
            this.index = index;
            thread = new Thread(Run) { IsBackground = true, Name = $"Freddie patch {index + 1}" };
            try
            {
                thread.Start();
                ready.Wait();
            }
            catch
            {
                if (thread.IsAlive) Stop();
                else { ready.Dispose(); wake.Dispose(); }
                throw;
            }
        }

        public void Signal() => wake.Set();

        void Run()
        {
            try
            {
                // Helpers start one at a time. An empty job warms dispatch
                // without moving the chain or its cabinet history.
                pool.jobs[index].Offer([], default);
                Process();
                Completed = 0;
                Signal();
                wake.WaitOne();
                ready.Set();
                while (true)
                {
                    wake.WaitOne();
                    if (stopping) return;
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    Process();
                    Allocations += GC.GetAllocatedBytesForCurrentThread() - before;
                }
            }
            catch (Exception)
            {
                pool.Failed = true;
                ready.Set();
            }
        }

        void Process()
        {
            for (int i = 0; i < pool.jobs.Length; i++)
            {
                var job = pool.jobs[(index + i) % pool.jobs.Length];
                if (!job.TryClaim()) continue;
                job.RunClaimed();
                Completed++;
            }
        }

        public void Stop()
        {
            stopping = true;
            wake.Set();
            thread.Join();
            wake.Dispose();
            ready.Dispose();
        }
    }

    readonly PatchJob[] jobs;
    readonly Helper?[] helpers;
    bool disposed;
    public volatile bool Failed;
    public int Count => Failed ? 0 : helpers.Length;
    public static int Size(ProcessingMode mode, int processors) => mode switch
    {
        ProcessingMode.SingleThread => 0,
        ProcessingMode.Auto when processors < 4 => 0,
        _ => Math.Clamp(processors - 1, 0, LiveMixer.Count)
    };

    public static int Budget(ProcessingMode mode, int helpers, int armed, int frames, int rate)
    {
        if (helpers <= 0 || armed <= 1 || frames is < 1 or > PatchJob.Capacity || mode == ProcessingMode.SingleThread)
            return 0;
        if (mode == ProcessingMode.Auto && (armed < 3 || frames * 1000 < rate)) return 0;
        // Share the load with the callback on machines with fewer cores
        // than chains. Fades may keep additional voices in the foreground.
        return armed - Math.Max(1, armed / (helpers + 1));
    }

    public PatchWorkers(PatchJob[] jobs, int count)
    {
        this.jobs = jobs;
        helpers = new Helper[count];
        try
        {
            for (int i = 0; i < count; i++) helpers[i] = new Helper(this, i);
        }
        catch (Exception ex) when (ex is ThreadStateException or ThreadStartException or OutOfMemoryException or PlatformNotSupportedException)
        {
            Failed = true;
            Dispose();
        }
    }

    public int Dispatch(int offered)
    {
        int count = Math.Min(Count, offered);
        for (int i = 0; i < count; i++) helpers[i]!.Signal();
        return count;
    }

    public PatchStats Snapshot(int assigned, long late, long deferred, long missed)
    {
        long completed = 0, allocated = 0;
        foreach (var helper in helpers)
        {
            if (helper == null) continue;
            completed += Volatile.Read(ref helper.Completed);
            allocated += Volatile.Read(ref helper.Allocations);
        }
        return new(Count, assigned, completed, late, deferred, missed, allocated, Failed);
    }

    // Only after the backend has stopped invoking the callback.
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var helper in helpers) helper?.Stop();
    }
}
