using System.Buffers.Binary;

namespace MovieStoreShowcaseSharp.Services.Trailers;

public static class TrailerAudio
{
    public const int SampleRate = 44100;
    private const float TwoPi = MathF.PI * 2f;

    private static readonly int[][] Scales =
    {
        new[] { 0, 2, 3, 5, 7, 8, 10 },
        new[] { 0, 2, 4, 5, 7, 9, 11 },
        new[] { 0, 2, 3, 5, 7, 9, 10 },
        new[] { 0, 2, 4, 6, 7, 9, 11 }
    };

    private static readonly int[][] Arps =
    {
        new[] { 0, 2, 4, 2, 6, 4, 2, 0 },
        new[] { 0, 1, 2, 4, 5, 4, 2, 1 },
        new[] { 4, 2, 0, 2, 4, 6, 4, 2 },
        new[] { 0, 4, 2, 6, 1, 5, 3, 7 },
        new[] { 7, 5, 4, 2, 0, 2, 4, 5 }
    };

    private static readonly int[][] KickPatterns =
    {
        new[] { 0, 4 },
        new[] { 0, 3, 4, 7 },
        new[] { 0, 2, 4, 6 },
        new[] { 0, 4, 6 }
    };

    private static readonly int[][] Motifs =
    {
        new[] { 4, 7 },
        new[] { 6, 5 },
        new[] { 4, 2 },
        new[] { 5, 7 }
    };

    public static byte[] Synthesize(TrailerPlan plan)
    {
        var audio = plan.Audio;
        var duration = plan.Duration;
        var sampleCount = (int)Math.Ceiling(duration * SampleRate);
        var left = new float[sampleCount];
        var right = new float[sampleCount];

        var beat = 60.0 / audio.Bpm;
        var barLength = beat * 4.0;
        var barCount = (int)Math.Ceiling(duration / barLength);
        var scale = Scales[audio.Mode % Scales.Length];
        var arp = Arps[audio.ArpPattern % Arps.Length];
        var kickSteps = KickPatterns[audio.DrumPattern % KickPatterns.Length];
        var motif = Motifs[(audio.DrumPattern + audio.ArpPattern) % Motifs.Length];
        var noise = new DeterministicRandom(audio.NoiseSeed);

        float ScaleFreq(int degree, int octave)
        {
            var oct = degree / 7;
            var idx = ((degree % 7) + 7) % 7;
            var semis = scale[idx] + 12 * (oct + octave);
            return (float)(audio.RootHz * Math.Pow(2, semis / 12.0));
        }

        void Add(int index, float value, float pan = 0.5f)
        {
            if (index < 0 || index >= sampleCount) return;
            left[index] += value * (1.06f - pan * 0.6f);
            right[index] += value * (0.46f + pan * 0.6f);
        }

        for (var bar = 0; bar < barCount; bar++)
        {
            var barStart = bar * barLength;
            var chordDegree = audio.Progression[bar % audio.Progression.Length];
            var chordEnd = Math.Min(duration, barStart + barLength + 0.6);

            var padStart = (int)(barStart * SampleRate);
            var padSamples = (int)((chordEnd - barStart) * SampleRate);
            var offsets = new[] { 0, 2, 4, 6 };
            for (var n = 0; n < offsets.Length; n++)
            {
                var freq = ScaleFreq(chordDegree + offsets[n], 1);
                var detune = 1f + (n - 1.5f) * 0.0016f;
                var pan = 0.28f + n * 0.15f;
                for (var i = 0; i < padSamples; i++)
                {
                    var t = i / (float)SampleRate;
                    var local = (float)(barStart + t);
                    if (local >= duration) break;
                    var attack = MathF.Min(1f, t / 0.55f);
                    var release = MathF.Min(1f, MathF.Max(0f, (float)(chordEnd - local)) / 0.6f);
                    var env = attack * release;
                    var phase = TwoPi * freq * detune * t;
                    var wobble = 1f + 0.08f * MathF.Sin(TwoPi * 0.21f * local + (float)n);
                    var sample = (MathF.Sin(phase) + 0.32f * MathF.Sin(phase * 2.003f) + 0.12f * MathF.Sin(phase * 3.01f)) * wobble;
                    Add(padStart + i, sample * env * 0.043f, pan);
                }
            }

            var bassFreq = ScaleFreq(chordDegree, 0);
            var bassSamples = (int)(Math.Min(barLength, duration - barStart) * SampleRate);
            var bassStart = (int)(barStart * SampleRate);
            for (var i = 0; i < bassSamples; i++)
            {
                var t = i / (float)SampleRate;
                var env = MathF.Min(1f, t / 0.03f) * MathF.Exp(-t * 1.1f) * MathF.Min(1f, (float)(barLength - t) / 0.12f);
                var phase = TwoPi * bassFreq * t;
                var sample = MathF.Sin(phase) + 0.35f * MathF.Sin(phase * 2f) + 0.12f * MathF.Tan(MathF.Min(0.7f, MathF.Sin(phase) * 0.45f));
                Add(bassStart + i, sample * env * 0.13f, 0.5f);
            }

            for (var step = 0; step < 8; step++)
            {
                var stepTime = barStart + step * beat * 0.5;
                if (stepTime >= duration) break;

                var arpDegree = chordDegree + arp[step];
                var arpFreq = ScaleFreq(arpDegree, 2);
                var arpStart = (int)(stepTime * SampleRate);
                var arpLen = (int)(beat * 0.5 * 1.25f * SampleRate);
                var pan = 0.3f + 0.4f * ((step % 2 == 0) ? 0.2f : 0.8f);
                var accent = step % 2 == 0 ? 1f : 0.72f;
                for (var i = 0; i < arpLen; i++)
                {
                    var t = i / (float)SampleRate;
                    if (stepTime + t >= duration) break;
                    var env = MathF.Min(1f, t / 0.004f) * MathF.Exp(-t * 9.5f);
                    var phase = TwoPi * arpFreq * t;
                    var sample = MathF.Sin(phase) + 0.42f * MathF.Sin(phase * 2f) + 0.14f * MathF.Sin(phase * 3f);
                    Add(arpStart + i, sample * env * 0.055f * accent, pan);
                }

                if (kickSteps.Contains(step))
                {
                    var kickStart = (int)(stepTime * SampleRate);
                    var kickLen = (int)(0.34f * SampleRate);
                    for (var i = 0; i < kickLen; i++)
                    {
                        var t = i / (float)SampleRate;
                        if (stepTime + t >= duration) break;
                        var freq = 42f + 95f * MathF.Exp(-t * 26f);
                        var phase = TwoPi * (42f * t + (95f / 26f) * (1 - MathF.Exp(-t * 26f)));
                        var env = MathF.Exp(-t * 11f) * MathF.Min(1f, t / 0.002f);
                        var click = i < 60 ? ((float)(noise.NextDouble() * 2 - 1)) * 0.35f * (1 - i / 60f) : 0f;
                        Add(kickStart + i, (MathF.Sin(phase) * 0.52f * env) + click * 0.22f, 0.5f);
                    }
                }

                if (step == 2 || step == 6 || (step == 7 && bar % 2 == 1))
                {
                    var snareStart = (int)(stepTime * SampleRate);
                    var snareLen = (int)(0.26f * SampleRate);
                    for (var i = 0; i < snareLen; i++)
                    {
                        var t = i / (float)SampleRate;
                        if (stepTime + t >= duration) break;
                        var env = MathF.Exp(-t * 17f) * MathF.Min(1f, t / 0.003f);
                        var n1 = (float)(noise.NextDouble() * 2 - 1);
                        var n2 = (float)(noise.NextDouble() * 2 - 1);
                        var body = MathF.Sin(TwoPi * 185f * t) * MathF.Exp(-t * 28f) * 0.35f;
                        Add(snareStart + i, (n1 - n2 * 0.8f) * env * 0.19f + body * env * 0.45f, 0.5f);
                    }
                }

                var hatStart = (int)(stepTime * SampleRate);
                var hatLen = (int)(0.07f * SampleRate);
                var hatAmp = step % 2 == 1 ? 0.085f : 0.04f;
                for (var i = 0; i < hatLen; i++)
                {
                    var t = i / (float)SampleRate;
                    if (stepTime + t >= duration) break;
                    var n = (float)(noise.NextDouble() * 2 - 1);
                    var env = MathF.Exp(-t * 75f);
                    Add(hatStart + i, n * env * hatAmp, step % 2 == 1 ? 0.62f : 0.38f);
                }
            }

            for (var m = 0; m < 2; m++)
            {
                var noteTime = barStart + (m == 0 ? beat * 2.5 : beat * 3.75);
                if (noteTime >= duration - 0.1) continue;
                var freq = ScaleFreq(chordDegree + motif[m], 3);
                var start = (int)(noteTime * SampleRate);
                var len = (int)(Math.Min(1.1, duration - noteTime) * SampleRate);
                for (var i = 0; i < len; i++)
                {
                    var t = i / (float)SampleRate;
                    var env = MathF.Min(1f, t / 0.006f) * MathF.Exp(-t * 4.2f);
                    var phase = TwoPi * freq * t;
                    var sample = MathF.Sin(phase) + 0.3f * MathF.Sin(phase * 2.76f) + 0.12f * MathF.Sin(phase * 5.4f);
                    Add(start + i, sample * env * 0.04f, m == 0 ? 0.35f : 0.65f);
                }
            }
        }

        var events = new List<double>(audio.TransitionTimes) { audio.ImpactTime };
        foreach (var eventTime in events)
        {
            var riserStart = eventTime - 1.15;
            if (riserStart >= 0)
            {
                var start = (int)(riserStart * SampleRate);
                var len = (int)(1.15 * SampleRate);
                for (var i = 0; i < len; i++)
                {
                    var t = i / (float)SampleRate;
                    if (riserStart + t >= duration) break;
                    var p = t / 1.15f;
                    var env = p * p * p;
                    var noiseSample = ((float)(noise.NextDouble() * 2 - 1));
                    var prev = ((float)(noise.NextDouble() * 2 - 1));
                    var bright = noiseSample - prev * 0.75f;
                    var freq = 180f + 760f * p * p;
                    var tone = MathF.Sin(TwoPi * freq * t) * 0.4f;
                    Add(start + i, (bright * 0.11f + tone * 0.05f) * env, 0.5f);
                }
            }

            var boomStart = (int)(eventTime * SampleRate);
            var boomLen = (int)(Math.Min(2.4, duration - eventTime) * SampleRate);
            for (var i = 0; i < boomLen; i++)
            {
                var t = i / (float)SampleRate;
                var env = MathF.Min(1f, t / 0.005f) * MathF.Exp(-t * 2.4f);
                var phase = TwoPi * (38f * t + (72f / 9.5f) * (1 - MathF.Exp(-t * 9.5f)));
                var sub = MathF.Sin(phase) * 0.42f;
                var n = ((float)(noise.NextDouble() * 2 - 1)) * 0.085f * MathF.Exp(-t * 3.6f);
                Add(boomStart + i, (sub + n) * env, 0.5f);
            }
        }

        for (var i = 0; i < sampleCount; i++)
        {
            var t = i / (float)SampleRate;
            var fade = MathF.Min(1f, t / 0.03f) * MathF.Min(1f, MathF.Max(0f, (float)(duration - t)) / 0.45f);
            left[i] *= fade;
            right[i] *= fade;
        }

        ApplyReverb(left, right);

        var peak = 0f;
        for (var i = 0; i < sampleCount; i++)
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(left[i]), MathF.Abs(right[i])));
        var gain = peak > 0.0001f ? 0.86f / peak : 1f;
        if (gain > 1.6f) gain = 1.6f;

        var dataSize = sampleCount * 4;
        var wav = new byte[44 + dataSize];
        WriteAscii(wav, 0, "RIFF");
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), 36 + dataSize);
        WriteAscii(wav, 8, "WAVE");
        WriteAscii(wav, 12, "fmt ");
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), 2);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), SampleRate * 4);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 4);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), 16);
        WriteAscii(wav, 36, "data");
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), dataSize);

        var offset = 44;
        for (var i = 0; i < sampleCount; i++)
        {
            var l = SoftClip(left[i] * gain);
            var r = SoftClip(right[i] * gain);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(offset), (short)(l * 32767f));
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(offset + 2), (short)(r * 32767f));
            offset += 4;
        }

        return wav;
    }

    private static float SoftClip(float v)
    {
        if (v > 1f || v < -1f) return Math.Clamp(v, -1f, 1f);
        return v - (v * v * v) / 3f * 0.35f;
    }

    private static void ApplyReverb(float[] left, float[] right)
    {
        var n = left.Length;
        var wetL = new float[n];
        var wetR = new float[n];
        var delayL1 = (int)(0.113f * SampleRate);
        var delayL2 = (int)(0.171f * SampleRate);
        var delayR1 = (int)(0.127f * SampleRate);
        var delayR2 = (int)(0.193f * SampleRate);
        Array.Copy(left, wetL, n);
        Array.Copy(right, wetR, n);

        for (var i = delayL1; i < n; i++) wetL[i] += 0.36f * wetL[i - delayL1];
        for (var i = delayL2; i < n; i++) wetL[i] += 0.28f * wetL[i - delayL2];
        for (var i = delayR1; i < n; i++) wetR[i] += 0.36f * wetR[i - delayR1];
        for (var i = delayR2; i < n; i++) wetR[i] += 0.28f * wetR[i - delayR2];

        for (var i = 0; i < n; i++)
        {
            left[i] += wetL[i] * 0.16f + wetR[i] * 0.04f;
            right[i] += wetR[i] * 0.16f + wetL[i] * 0.04f;
        }
    }

    private static void WriteAscii(byte[] buffer, int offset, string text)
    {
        for (var i = 0; i < text.Length; i++)
            buffer[offset + i] = (byte)text[i];
    }
}
