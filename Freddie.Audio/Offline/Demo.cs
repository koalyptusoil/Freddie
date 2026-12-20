namespace Freddie.Audio;

public sealed class Demo(int rate) : IAudioInput
{
    readonly float[] riff = Generate(rate);
    int position;
    public int Rate => rate;
    public int Read(Span<float> samples)
    {
        int count = Math.Min(riff.Length - position, samples.Length);
        riff.AsSpan(position, count).CopyTo(samples);
        position += count;
        return count;
    }
    public void Dispose() { }

    public static float[] Generate(int rate)
    {
        int beat = (int)(rate * 60.0 / 96);
        var loop = new float[8 * beat];
        var random = new Random(500);
        (int Start, int Length, int Key)[] notes =
        [(0,3,28),(3,1,28),(5,2,35),(7,1,38),(8,4,40),(13,1,38),(14,2,35),
         (16,3,33),(19,1,33),(20,2,36),(23,1,35),(24,3,31),(28,2,26),(30,1,28)];
        foreach (var (start, length, key) in notes)
        {
            double f = 440 * Math.Pow(2, (key - 69) / 12.0);
            int n = length * beat / 4;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate, sum = 0;
                for (int h = 1; h <= 24; h++)
                    sum += Math.Sin(2 * Math.PI * h * f * t + .1 * h * (1 - Math.Exp(-t * 70))) *
                        Math.Sin(.72 * h) * Math.Exp(-t * (2 + h * h * .14)) / h;
                double click = (random.NextDouble() - .5) * .21 * Math.Exp(-t * 150);
                loop[start * beat / 4 + i] = (float)(.28 * (sum + click) * Math.Min(1, t * 500) * Math.Min(1, (n - i) * 40.0 / rate));
            }
        }
        return loop;
    }
}
