using System.Buffers.Binary;
using System.Text;

namespace Norixium.Audio;

public sealed class NorixiumAudioClip
{
    public float[] MonoSamples { get; }
    public int SampleRate { get; }
    public double DurationSeconds => MonoSamples.Length / (double)SampleRate;

    public NorixiumAudioClip(float[] monoSamples, int sampleRate = 44100)
    {
        MonoSamples = monoSamples;
        SampleRate = sampleRate;
    }

    public byte[] ToWav16Bytes()
    {
        int dataBytes = MonoSamples.Length * 2;
        byte[] wav = new byte[44 + dataBytes];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(wav, 0);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4, 4), 36 + dataBytes);
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(wav, 8);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16, 4), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(20, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(22, 2), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24, 4), SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28, 4), SampleRate * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(32, 2), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(34, 2), 16);
        Encoding.ASCII.GetBytes("data").CopyTo(wav, 36);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40, 4), dataBytes);
        for (int i = 0; i < MonoSamples.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2, 2), (short)(Math.Clamp(MonoSamples[i], -1f, 1f) * 32767f));
        return wav;
    }

    public static NorixiumAudioClip FromWavBytes(ReadOnlySpan<byte> data)
    {
        if (data.Length < 44 || Encoding.ASCII.GetString(data[..4]) != "RIFF" || Encoding.ASCII.GetString(data[8..12]) != "WAVE")
            throw new InvalidDataException("Invalid RIFF WAVE file.");
        int off = 12; ushort tag = 1, ch = 1, bits = 16; int rate = 44100; ReadOnlySpan<byte> pcm = default;
        while (off + 8 <= data.Length)
        {
            string id = Encoding.ASCII.GetString(data.Slice(off, 4));
            int sz = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(off + 4, 4));
            off += 8;
            if (sz < 0 || off + sz > data.Length) break;
            if (id == "fmt " && sz >= 16) { tag = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(off, 2)); ch = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(off + 2, 2)); rate = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(off + 4, 4)); bits = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(off + 14, 2)); }
            else if (id == "data") pcm = data.Slice(off, sz);
            off += sz + (sz & 1);
        }
        int bps = Math.Max(1, bits / 8), fb = bps * Math.Max(1, (int)ch), frames = pcm.Length / fb;
        var mono = new float[frames];
        for (int f = 0; f < frames; f++)
        {
            float sum = 0f;
            for (int c = 0; c < ch; c++) sum += Decode(pcm, f * fb + c * bps, tag, bits);
            mono[f] = sum / ch;
        }
        return new NorixiumAudioClip(mono, rate);
    }

    public static NorixiumAudioClip SynthesizeSine(float freqHz, float durationSec, float amp = 0.5f, int rate = 44100)
    {
        var samples = new float[Math.Max(1, (int)(rate * durationSec))];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = MathF.Sin(2f * MathF.PI * freqHz * (i / (float)rate)) * amp;
        return new NorixiumAudioClip(samples, rate);
    }

    private static float Decode(ReadOnlySpan<byte> s, int p, ushort tag, ushort bits)
    {
        if (tag == 3 && bits == 32) return BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(s.Slice(p, 4)));
        return bits switch
        {
            8 => (s[p] - 128) / 128f,
            16 => BinaryPrimitives.ReadInt16LittleEndian(s.Slice(p, 2)) / 32768f,
            24 => (((s[p + 2] << 24) | (s[p + 1] << 16) | (s[p] << 8)) >> 8) / 8388608f,
            32 => BinaryPrimitives.ReadInt32LittleEndian(s.Slice(p, 4)) / 2147483648f,
            _ => 0f
        };
    }
}

public sealed class DspBiquad
{
    private float _b0 = 1f, _b1, _b2, _a1, _a2, _z1L, _z2L, _z1R, _z2R;
    public bool Enabled { get; set; }

    public void SetLowPass(float cutoffHz, float sampleRate = 44100f, float q = 0.7071f)
    {
        float w0 = 2f * MathF.PI * Math.Clamp(cutoffHz, 40f, sampleRate * 0.45f) / sampleRate;
        float cos = MathF.Cos(w0), alpha = MathF.Sin(w0) / (2f * Math.Max(0.1f, q)), a0 = 1f + alpha;
        _b0 = ((1f - cos) * 0.5f) / a0; _b1 = (1f - cos) / a0; _b2 = _b0; _a1 = (-2f * cos) / a0; _a2 = (1f - alpha) / a0;
        Enabled = true;
    }

    public void SetHighPass(float cutoffHz, float sampleRate = 44100f, float q = 0.7071f)
    {
        float w0 = 2f * MathF.PI * Math.Clamp(cutoffHz, 40f, sampleRate * 0.45f) / sampleRate;
        float cos = MathF.Cos(w0), alpha = MathF.Sin(w0) / (2f * Math.Max(0.1f, q)), a0 = 1f + alpha;
        _b0 = ((1f + cos) * 0.5f) / a0; _b1 = -(1f + cos) / a0; _b2 = _b0; _a1 = (-2f * cos) / a0; _a2 = (1f - alpha) / a0;
        Enabled = true;
    }

    public void ProcessStereo(ref float l, ref float r)
    {
        if (!Enabled) return;
        float ol = _b0 * l + _z1L; _z1L = _b1 * l - _a1 * ol + _z2L; _z2L = _b2 * l - _a2 * ol; l = ol;
        float or = _b0 * r + _z1R; _z1R = _b1 * r - _a1 * or + _z2R; _z2R = _b2 * r - _a2 * or; r = or;
    }
}

public sealed class DspStereoReverb
{
    private readonly float[][] _combsL = [new float[1116], new float[1188], new float[1277], new float[1356]];
    private readonly float[][] _combsR = [new float[1139], new float[1211], new float[1300], new float[1379]];
    private readonly int[] _idxL = new int[4];
    private readonly int[] _idxR = new int[4];

    public bool Enabled { get; set; }
    public float WetMix { get; set; } = 0.25f;
    public float Feedback { get; set; } = 0.78f;

    public void ProcessStereo(ref float left, ref float right)
    {
        if (!Enabled || WetMix <= 0.001f) return;
        float fb = Math.Clamp(Feedback, 0.1f, 0.92f);
        float wetL = 0f, wetR = 0f;
        for (int i = 0; i < 4; i++)
        {
            var bufL = _combsL[i]; int il = _idxL[i]; float yL = bufL[il]; bufL[il] = left + yL * fb; _idxL[i] = (il + 1) % bufL.Length; wetL += yL;
            var bufR = _combsR[i]; int ir = _idxR[i]; float yR = bufR[ir]; bufR[ir] = right + yR * fb; _idxR[i] = (ir + 1) % bufR.Length; wetR += yR;
        }
        float w = Math.Clamp(WetMix, 0f, 1f);
        left = left * (1f - w) + (wetL * 0.25f) * w;
        right = right * (1f - w) + (wetR * 0.25f) * w;
    }
}
