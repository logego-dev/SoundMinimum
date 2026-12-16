using NAudio.Wave;

namespace SoundMinimum.Audio;

public class SoftLimiterSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    private float _gain = 1.0f;

    public float Gain
    {
        get => _gain;
        set => _gain = Math.Clamp(value, 0.0f, 2.5f);
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    public SoftLimiterSampleProvider(ISampleProvider source, float initialGain = 1.0f)
    {
        _source = source;
        Gain = initialGain;
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int read = _source.Read(buffer, offset, count);
        float g = _gain;
        if (Math.Abs(g - 1.0f) < 0.0001f) return read;

        for (int i = 0; i < read; i++)
        {
            float s = buffer[offset + i] * g;
            if (g > 1.0f)
            {
                // Soft-knee limiter above 0.85 to avoid harsh digital clipping at 100%-200%
                float abs = MathF.Abs(s);
                if (abs > 0.85f)
                {
                    float sign = s >= 0 ? 1f : -1f;
                    float over = abs - 0.85f;
                    s = sign * (0.85f + 0.14f * MathF.Tanh(over / 0.35f));
                }
            }
            buffer[offset + i] = s;
        }
        return read;
    }
}
