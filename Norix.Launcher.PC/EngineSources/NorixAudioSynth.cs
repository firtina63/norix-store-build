using System;
using System.Collections.Concurrent;
using Norixium.Audio;

namespace Norix.Engine.UI
{
    /// <summary>
    /// Norixium.Audio (64 kanallı gerçek zamanlı DSP ses motoru + Biquad + Schroeder Reverb)
    /// üzerine kurulu sıfır gecikmeli çok sesli arayüz ses sentezleyicisi.
    /// </summary>
    public static class NorixAudioSynth
    {
        private static readonly NorixiumAudioEngine Engine = new();
        private static readonly ConcurrentDictionary<string, NorixiumAudioClip> Clips = new();
        private static readonly object InitLock = new();
        private static bool _initialized;

        public static bool IsDspActive => Engine.IsInitialized;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            lock (InitLock)
            {
                if (_initialized) return;
                _initialized = true;
                try
                {
                    if (Engine.Initialize())
                    {
                        Engine.SetBusVolume(AudioBus.Master, 0.85f);
                        Engine.SetBusVolume(AudioBus.Ui, 0.72f);
                        Engine.MasterReverb.Enabled = true;
                        Engine.MasterReverb.WetMix = 0.08f;
                        Engine.MasterReverb.Feedback = 0.42f;
                    }
                }
                catch { }
            }
        }

        public static void Play(string kind = "click")
        {
            if (!NorixThemeManager.Config.SoundEnabled || NorixThemeManager.Config.SoundProfile == "Sessiz") return;
            EnsureInitialized();
            if (!Engine.IsInitialized) return;

            string profile = NorixThemeManager.Config.SoundProfile;
            string key = $"{profile}:{kind}";
            try
            {
                var clip = Clips.GetOrAdd(key, _ => BuildClip(kind, profile));
                float vol = profile == "Yumuşak" ? 0.50f : 0.72f;
                Engine.Play(clip, AudioBus.Ui, volume: vol, pitch: 1f, pan: 0f, loop: false, priority: 180);
            }
            catch { }
        }

        public static void Shutdown()
        {
            try { Engine.Dispose(); } catch { }
        }

        private static NorixiumAudioClip BuildClip(string kind, string profile)
        {
            double pitchMul = profile switch { "Mekanik" => 0.72, "Yumuşak" => 0.88, _ => 1.0 };
            return kind switch
            {
                "success" => BuildChord(new[] { 480 * pitchMul, 600 * pitchMul, 720 * pitchMul }, 165, 0.24),
                "ai" => BuildChord(new[] { 528 * pitchMul, 660 * pitchMul, 792 * pitchMul, 1056 * pitchMul }, 195, 0.20),
                "boot" => BuildSweep(220 * pitchMul, 520 * pitchMul, 200, 0.22),
                "error" => BuildSweep(210 * pitchMul, 118 * pitchMul, 130, 0.22),
                _ => BuildSweep(540 * pitchMul, 300 * pitchMul, 40, 0.18)
            };
        }

        private static NorixiumAudioClip BuildSweep(double fStart, double fEnd, int ms, double volume)
        {
            const int sr = NorixiumAudioEngine.OutputSampleRate;
            int n = Math.Max(64, sr * ms / 1000);
            float[] samples = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / n;
                phase += 2.0 * Math.PI * (fStart + (fEnd - fStart) * t) / sr;
                double env = Math.Sin(Math.PI * Math.Min(1.0, t * 8.0)) * (1.0 - t);
                samples[i] = (float)(Math.Sin(phase) * env * volume);
            }
            return new NorixiumAudioClip(samples, sr);
        }

        private static NorixiumAudioClip BuildChord(double[] freqs, int ms, double volume)
        {
            const int sr = NorixiumAudioEngine.OutputSampleRate;
            int n = Math.Max(64, sr * ms / 1000);
            float[] samples = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / n;
                double sum = 0;
                for (int f = 0; f < freqs.Length; f++) sum += Math.Sin(2.0 * Math.PI * freqs[f] * i / sr);
                double env = Math.Min(1.0, t * 14.0) * Math.Pow(1.0 - t, 1.25);
                samples[i] = (float)((sum / freqs.Length) * env * volume);
            }
            return new NorixiumAudioClip(samples, sr);
        }
    }
}
