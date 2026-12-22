using System.Numerics;
using System.Runtime.InteropServices;

namespace Norixium.Audio;

public enum AudioBus : byte { Master = 0, Music = 1, Sfx = 2, Ambient = 3, Ui = 4 }
public readonly record struct VoiceHandle(int Slot, int Token);

public sealed unsafe class NorixiumAudioEngine : IDisposable
{
    public const int OutputSampleRate = 44100;
    private const int Channels = 2, FramesPerBuffer = 1024, BufferCount = 4, MaxVoices = 64;

    private sealed class Voice
    {
        public int Token; public long StartedTick; public byte Priority;
        public NorixiumAudioClip? Clip; public AudioBus Bus;
        public double Position; public float Volume, Pitch, Pan, MinDist, MaxDist;
        public bool Loop, Is3D, Active; public Vector3 WorldPos;
    }

    private readonly Voice[] _voices = Enumerable.Range(0, MaxVoices).Select(_ => new Voice()).ToArray();
    private readonly float[] _busVol = [0.85f, 0.70f, 0.90f, 0.75f, 0.85f];
    private readonly object _lock = new();
    private readonly short*[] _pcmPtrs = new short*[BufferCount];
    private readonly WAVEHDR*[] _hdrPtrs = new WAVEHDR*[BufferCount];

    private Vector3 _listenerPos, _listenerRight = Vector3.UnitX;
    private int _nextToken = 1;
    private long _startCounter;
    private nint _hWaveOut;
    private Thread? _thread;
    private volatile bool _running;

    public bool IsInitialized { get; private set; }
    public DspBiquad MasterFilter { get; } = new();
    public DspStereoReverb MasterReverb { get; } = new();

    public bool Initialize()
    {
        if (IsInitialized) return true;
        if (!OperatingSystem.IsWindows()) return false;
        var fmt = new WAVEFORMATEX { wFormatTag = 1, nChannels = Channels, nSamplesPerSec = OutputSampleRate, wBitsPerSample = 16, nBlockAlign = 4, nAvgBytesPerSec = OutputSampleRate * 4 };
        if (waveOutOpen(out _hWaveOut, unchecked((uint)-1), ref fmt, 0, 0, 0) != 0 || _hWaveOut == 0) return false;

        uint hdrBytes = (uint)sizeof(WAVEHDR);
        uint pcmBytes = (uint)(FramesPerBuffer * Channels * sizeof(short));
        for (int i = 0; i < BufferCount; i++)
        {
            _pcmPtrs[i] = (short*)NativeMemory.AlignedAlloc(pcmBytes, 64);
            _hdrPtrs[i] = (WAVEHDR*)NativeMemory.AlignedAlloc(hdrBytes, 16);
            *_hdrPtrs[i] = new WAVEHDR { lpData = (nint)_pcmPtrs[i], dwBufferLength = pcmBytes };
            waveOutPrepareHeader(_hWaveOut, _hdrPtrs[i], hdrBytes);
            MixAndSubmit(i);
        }

        _running = true; IsInitialized = true;
        _thread = new Thread(MixLoop) { IsBackground = true, Name = "NorixiumAudioDSP", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
        return true;
    }

    public void SetBusVolume(AudioBus bus, float v) { lock (_lock) _busVol[(int)bus] = Math.Clamp(v, 0f, 1.5f); }
    public void UpdateListener(Vector3 pos, Vector3 right) { lock (_lock) { _listenerPos = pos; _listenerRight = right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.UnitX; } }

    public VoiceHandle Play(NorixiumAudioClip clip, AudioBus bus = AudioBus.Sfx, float volume = 1f, float pitch = 1f, float pan = 0f, bool loop = false, byte priority = 128)
        => Start(clip, bus, volume, pitch, pan, loop, priority, false, Vector3.Zero, 1f, 32f);

    public VoiceHandle Play3D(NorixiumAudioClip clip, Vector3 worldPos, float minDist = 2f, float maxDist = 36f, AudioBus bus = AudioBus.Sfx, float volume = 1f, float pitch = 1f, bool loop = false, byte priority = 128)
        => Start(clip, bus, volume, pitch, 0f, loop, priority, true, worldPos, minDist, maxDist);

    public void Stop(VoiceHandle h) { if ((uint)h.Slot >= MaxVoices) return; lock (_lock) { if (_voices[h.Slot].Token == h.Token) _voices[h.Slot].Active = false; } }

    private VoiceHandle Start(NorixiumAudioClip clip, AudioBus bus, float vol, float pitch, float pan, bool loop, byte prio, bool is3D, Vector3 pos, float minD, float maxD)
    {
        if (!IsInitialized || clip.MonoSamples.Length == 0) return new(-1, 0);
        lock (_lock)
        {
            int targetIdx = -1, stealIdx = -1;
            byte lowestPrio = byte.MaxValue;
            long oldestTick = long.MaxValue;

            for (int i = 0; i < MaxVoices; i++)
            {
                if (!_voices[i].Active) { targetIdx = i; break; }
                if (_voices[i].Priority < lowestPrio || (_voices[i].Priority == lowestPrio && _voices[i].StartedTick < oldestTick))
                {
                    lowestPrio = _voices[i].Priority; oldestTick = _voices[i].StartedTick; stealIdx = i;
                }
            }

            if (targetIdx < 0) { if (stealIdx >= 0 && prio >= lowestPrio) targetIdx = stealIdx; else return new(-1, 0); }

            var v = _voices[targetIdx];
            v.Token = _nextToken++; v.StartedTick = ++_startCounter; v.Priority = prio;
            v.Clip = clip; v.Bus = bus; v.Position = 0;
            v.Volume = Math.Clamp(vol, 0f, 2f); v.Pitch = Math.Clamp(pitch, 0.25f, 4f); v.Pan = Math.Clamp(pan, -1f, 1f);
            v.Loop = loop; v.Is3D = is3D; v.WorldPos = pos;
            v.MinDist = Math.Max(0.1f, minD); v.MaxDist = Math.Max(v.MinDist + 0.1f, maxD);
            v.Active = true;
            return new VoiceHandle(targetIdx, v.Token);
        }
    }

    private void MixLoop()
    {
        while (_running)
        {
            bool any = false;
            for (int i = 0; i < BufferCount; i++) if ((_hdrPtrs[i]->dwFlags & 1u) != 0) { MixAndSubmit(i); any = true; }
            if (!any) Thread.Sleep(4);
        }
    }

    private void MixAndSubmit(int slot)
    {
        short* pcm = _pcmPtrs[slot];
        lock (_lock)
        {
            float master = _busVol[(int)AudioBus.Master];
            for (int f = 0; f < FramesPerBuffer; f++)
            {
                float mixL = 0f, mixR = 0f;
                for (int vi = 0; vi < MaxVoices; vi++)
                {
                    var v = _voices[vi];
                    if (!v.Active || v.Clip is null) continue;
                    var s = v.Clip.MonoSamples;
                    int i0 = (int)v.Position;
                    if (i0 >= s.Length) { if (v.Loop) { v.Position = 0; i0 = 0; } else { v.Active = false; continue; } }
                    int i1 = i0 + 1 < s.Length ? i0 + 1 : (v.Loop ? 0 : i0);
                    float raw = s[i0] + (s[i1] - s[i0]) * (float)(v.Position - i0);
                    float gain = v.Volume * _busVol[(int)v.Bus];
                    float pan = v.Pan;
                    if (v.Is3D)
                    {
                        Vector3 d = v.WorldPos - _listenerPos; float dist = d.Length();
                        if (dist >= v.MaxDist) gain = 0f;
                        else if (dist > v.MinDist) { float att = 1f - (dist - v.MinDist) / (v.MaxDist - v.MinDist); gain *= att * att; }
                        pan = dist > 1e-4f ? Math.Clamp(Vector3.Dot(d / dist, _listenerRight), -1f, 1f) : 0f;
                    }
                    float ang = (pan + 1f) * (MathF.PI * 0.25f);
                    mixL += raw * gain * MathF.Cos(ang);
                    mixR += raw * gain * MathF.Sin(ang);
                    v.Position += v.Pitch * (v.Clip.SampleRate / (double)OutputSampleRate);
                }

                MasterFilter.ProcessStereo(ref mixL, ref mixR);
                MasterReverb.ProcessStereo(ref mixL, ref mixR);
                pcm[f * 2] = (short)(MathF.Tanh(mixL * master) * 32767f);
                pcm[f * 2 + 1] = (short)(MathF.Tanh(mixR * master) * 32767f);
            }
        }
        waveOutWrite(_hWaveOut, _hdrPtrs[slot], (uint)sizeof(WAVEHDR));
    }

    public void Dispose()
    {
        _running = false; _thread?.Join(250);
        if (_hWaveOut != 0)
        {
            waveOutReset(_hWaveOut);
            uint hdrBytes = (uint)sizeof(WAVEHDR);
            for (int i = 0; i < BufferCount; i++)
            {
                if (_hdrPtrs[i] != null) { waveOutUnprepareHeader(_hWaveOut, _hdrPtrs[i], hdrBytes); NativeMemory.AlignedFree(_hdrPtrs[i]); _hdrPtrs[i] = null; }
                if (_pcmPtrs[i] != null) { NativeMemory.AlignedFree(_pcmPtrs[i]); _pcmPtrs[i] = null; }
            }
            waveOutClose(_hWaveOut); _hWaveOut = 0;
        }
        IsInitialized = false;
    }

    [StructLayout(LayoutKind.Sequential)] private struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }
    [StructLayout(LayoutKind.Sequential)] private struct WAVEHDR { public nint lpData; public uint dwBufferLength, dwBytesRecorded; public nint dwUser; public uint dwFlags, dwLoops; public nint lpNext, reserved; }
    [DllImport("winmm.dll")] private static extern int waveOutOpen(out nint phwo, uint id, ref WAVEFORMATEX fmt, nint cb, nint inst, uint f);
    [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(nint h, WAVEHDR* p, uint s);
    [DllImport("winmm.dll")] private static extern int waveOutWrite(nint h, WAVEHDR* p, uint s);
    [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(nint h, WAVEHDR* p, uint s);
    [DllImport("winmm.dll")] private static extern int waveOutReset(nint h);
    [DllImport("winmm.dll")] private static extern int waveOutClose(nint h);
}
