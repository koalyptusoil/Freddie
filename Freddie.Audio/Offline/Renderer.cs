using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.Audio;

public static class Renderer
{
    public static void Run(IAudioInput input, IAudioOutput output, Settings settings, float[]? ir, int oversampling = 0, AnalogProfile? analog = null)
    {
        if (input.Rate != output.Rate) throw new ArgumentException(Locale.Get("wave.sampleRates"));
        var dsp = new SignalChain(input.Rate, oversampling, analog);
        if (ir != null) dsp.SetCabinet(new(ir));
        Span<float> buffer = stackalloc float[512];
        int tail = settings.Cab && ir != null && settings.Mix > 0 ? ir.Length - 1 : 0;
        while (true)
        {
            int count = input.Read(buffer);
            if (count == 0)
            {
                if (tail == 0) break;
                count = Math.Min(tail, buffer.Length);
                tail -= count;
                buffer.Clear();
            }
            dsp.Process(buffer[..count], buffer, settings);
            output.Write(buffer[..count]);
        }
    }
}
