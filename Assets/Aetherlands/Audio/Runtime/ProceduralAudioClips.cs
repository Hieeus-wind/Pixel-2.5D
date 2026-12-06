using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Audio
{
    /// <summary>
    /// Procedural retro RPG sound effects synthesized directly into PCM AudioClips.
    /// </summary>
    public enum SfxKind
    {
        UiClick = 0,
        FishCast = 1,
        FishBite = 2,
        FishCatch = 3,
        Harvest = 4,
        CraftAnvil = 5,
        PotionDrink = 6,
        SwordSlash = 7,
        BowShot = 8,
        StaffCast = 9,
        HitImpact = 10,
        DodgeSwoosh = 11,
        LevelUp = 12,
        BossRoar = 13,
        PlayerDowned = 14,
        AllyRevive = 15,
        Thunder = 16,
        BountyComplete = 17
    }

    /// <summary>
    /// Procedural looping chiptune/ambient background music tracks for each Aetherlands zone.
    /// </summary>
    public enum BgmTrack
    {
        CoastalCrossing = 0,
        CoastalVillage = 1,
        WhisperingForest = 2,
        BossArena = 3
    }

    /// <summary>
    /// 100% code-generated 22050 Hz mono PCM AudioClip synthesizer and cache for retro RPG SFX and BGM.
    /// Owns all created clips and releases them cleanly on Dispose().
    /// </summary>
    public sealed class ProceduralAudioClips : IDisposable
    {
        public const int SampleRate = 22050;
        private const float TwoPi = Mathf.PI * 2f;

        private readonly Dictionary<SfxKind, AudioClip> _sfxCache = new Dictionary<SfxKind, AudioClip>();
        private readonly Dictionary<BgmTrack, AudioClip> _bgmCache = new Dictionary<BgmTrack, AudioClip>();
        private bool _disposed;

        public int CachedClipCount => _sfxCache.Count + _bgmCache.Count;

        public AudioClip GetSfx(SfxKind kind)
        {
            if (_disposed)
            {
                return null;
            }

            if (_sfxCache.TryGetValue(kind, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            AudioClip clip = CreateSfxClip(kind);
            if (clip != null)
            {
                _sfxCache[kind] = clip;
            }

            return clip;
        }

        public AudioClip GetBgm(BgmTrack track)
        {
            if (_disposed)
            {
                return null;
            }

            if (_bgmCache.TryGetValue(track, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            AudioClip clip = CreateBgmClip(track);
            if (clip != null)
            {
                _bgmCache[track] = clip;
            }

            return clip;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            foreach (KeyValuePair<SfxKind, AudioClip> pair in _sfxCache)
            {
                DestroyClip(pair.Value);
            }

            foreach (KeyValuePair<BgmTrack, AudioClip> pair in _bgmCache)
            {
                DestroyClip(pair.Value);
            }

            _sfxCache.Clear();
            _bgmCache.Clear();
        }

        public static AudioClip CreateSfxClip(SfxKind kind)
        {
            float[] samples = SynthesizeSfxSamples(kind);
            return BuildClip($"SFX_{kind}", samples);
        }

        public static AudioClip CreateBgmClip(BgmTrack track)
        {
            float[] samples = SynthesizeBgmSamples(track);
            return BuildClip($"BGM_{track}", samples);
        }

        private static AudioClip BuildClip(string clipName, float[] samples)
        {
            if (samples == null || samples.Length == 0)
            {
                return null;
            }

            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.hideFlags = HideFlags.DontSave;
            clip.SetData(samples, 0);
            return clip;
        }

        private static void DestroyClip(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(clip);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        private static float[] SynthesizeSfxSamples(SfxKind kind)
        {
            switch (kind)
            {
                case SfxKind.UiClick:
                    return SynthUiClick();
                case SfxKind.FishCast:
                    return SynthFishCast();
                case SfxKind.FishBite:
                    return SynthFishBite();
                case SfxKind.FishCatch:
                    return SynthArpeggio(new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.11f, 0.48f, wave: 1);
                case SfxKind.Harvest:
                    return SynthHarvest();
                case SfxKind.CraftAnvil:
                    return SynthCraftAnvil();
                case SfxKind.PotionDrink:
                    return SynthPotionDrink();
                case SfxKind.SwordSlash:
                    return SynthSwordSlash();
                case SfxKind.BowShot:
                    return SynthBowShot();
                case SfxKind.StaffCast:
                    return SynthStaffCast();
                case SfxKind.HitImpact:
                    return SynthHitImpact();
                case SfxKind.DodgeSwoosh:
                    return SynthDodgeSwoosh();
                case SfxKind.LevelUp:
                    return SynthArpeggio(new[] { 523.25f, 659.25f, 783.99f, 987.77f, 1046.50f }, 0.135f, 0.52f, wave: 0);
                case SfxKind.BossRoar:
                    return SynthBossRoar();
                case SfxKind.PlayerDowned:
                    return SynthArpeggio(new[] { 440.00f, 349.23f, 293.66f, 220.00f }, 0.13f, 0.45f, wave: 1);
                case SfxKind.AllyRevive:
                    return SynthArpeggio(new[] { 392.00f, 493.88f, 587.33f, 783.99f }, 0.125f, 0.48f, wave: 0);
                case SfxKind.Thunder:
                    return SynthThunder();
                case SfxKind.BountyComplete:
                    return SynthBountyComplete();
                default:
                    return SynthUiClick();
            }
        }

        private static float[] SynthUiClick()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.055f);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(920f, 1380f, t);
                phase += TwoPi * freq / SampleRate;
                float env = Envelope(t, 0.06f, 0.85f);
                data[i] = Triangle(phase) * env * 0.42f;
            }

            return data;
        }

        private static float[] SynthFishCast()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.28f);
            var data = new float[count];
            uint rng = 0x1F2E3D4Cu;
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = t < 0.45f
                    ? Mathf.Lerp(280f, 840f, t / 0.45f)
                    : Mathf.Lerp(840f, 220f, (t - 0.45f) / 0.55f);
                phase += TwoPi * freq / SampleRate;
                float noise = NextNoise(ref rng);
                lp += 0.18f * (noise - lp);
                float env = Envelope(t, 0.08f, 0.72f);
                data[i] = (Mathf.Sin(phase) * 0.45f + lp * 0.55f) * env * 0.48f;
            }

            return data;
        }

        private static float[] SynthFishBite()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.24f);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                bool second = t >= 0.5f;
                float localT = second ? (t - 0.5f) * 2f : t * 2f;
                float freq = second ? 1174.66f : 880.0f;
                phase += TwoPi * freq / SampleRate;
                float env = Envelope(localT, 0.08f, 0.8f);
                data[i] = (SoftSquare(phase) * 0.55f + Triangle(phase) * 0.45f) * env * 0.46f;
            }

            return data;
        }

        private static float[] SynthHarvest()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.19f);
            var data = new float[count];
            uint rng = 0x55AA1234u;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(260f, 115f, t);
                phase += TwoPi * freq / SampleRate;
                float env = Envelope(t, 0.04f, 0.85f);
                float pop = t < 0.18f ? NextNoise(ref rng) * (1f - t / 0.18f) * 0.35f : 0f;
                data[i] = (Triangle(phase) * 0.75f + pop) * env * 0.52f;
            }

            return data;
        }

        private static float[] SynthCraftAnvil()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.38f);
            var data = new float[count];
            float p1 = 0f, p2 = 0f, p3 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                p1 += TwoPi * 740f / SampleRate;
                p2 += TwoPi * 1108.7f / SampleRate;
                p3 += TwoPi * 1661.2f / SampleRate;
                float decay = Mathf.Exp(-t * 5.2f);
                float attack = Mathf.Clamp01(t / 0.015f);
                float metallic = Mathf.Sin(p1) * 0.45f + Mathf.Sin(p2) * 0.35f + Triangle(p3) * 0.25f;
                data[i] = metallic * attack * decay * 0.54f;
            }

            return data;
        }

        private static float[] SynthPotionDrink()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.34f);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float bubble = (t * 3f) % 1f;
                float baseFreq = 340f + Mathf.Floor(t * 3f) * 140f;
                float freq = Mathf.Lerp(baseFreq, baseFreq * 1.65f, bubble);
                phase += TwoPi * freq / SampleRate;
                float env = Envelope(bubble, 0.12f, 0.75f) * Envelope(t, 0.05f, 0.85f);
                data[i] = Mathf.Sin(phase) * env * 0.48f;
            }

            return data;
        }

        private static float[] SynthSwordSlash()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.20f);
            var data = new float[count];
            uint rng = 0x7A91C3E5u;
            float phase = 0f;
            float prev = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(1120f, 240f, t * t);
                phase += TwoPi * freq / SampleRate;
                float n = NextNoise(ref rng);
                float hp = n - prev * 0.65f;
                prev = n;
                float env = Envelope(t, 0.05f, 0.82f);
                data[i] = (hp * 0.42f + Triangle(phase) * 0.58f) * env * 0.52f;
            }

            return data;
        }

        private static float[] SynthBowShot()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.21f);
            var data = new float[count];
            uint rng = 0x3C8E19B7u;
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(420f, 165f, t);
                phase += TwoPi * freq / SampleRate;
                float n = NextNoise(ref rng);
                lp += 0.25f * (n - lp);
                float twang = Mathf.Sin(phase) * Mathf.Exp(-t * 9f);
                float zip = lp * Envelope(t, 0.12f, 0.75f) * 0.55f;
                data[i] = (twang * 0.65f + zip) * 0.50f;
            }

            return data;
        }

        private static float[] SynthStaffCast()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.34f);
            var data = new float[count];
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float vibrato = Mathf.Sin(t * TwoPi * 11f) * 18f;
                float f1 = Mathf.Lerp(440f, 880f, t) + vibrato;
                float f2 = f1 * 1.498f;
                p1 += TwoPi * f1 / SampleRate;
                p2 += TwoPi * f2 / SampleRate;
                float env = Envelope(t, 0.08f, 0.78f);
                data[i] = (Mathf.Sin(p1) * 0.55f + Triangle(p2) * 0.45f) * env * 0.46f;
            }

            return data;
        }

        private static float[] SynthHitImpact()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.16f);
            var data = new float[count];
            uint rng = 0x91B2C3D4u;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(190f, 52f, t);
                phase += TwoPi * freq / SampleRate;
                float env = Mathf.Exp(-t * 10f);
                float crunch = NextNoise(ref rng) * Mathf.Exp(-t * 18f) * 0.45f;
                data[i] = (Mathf.Sin(phase) * 0.75f + crunch) * env * 0.58f;
            }

            return data;
        }

        private static float[] SynthDodgeSwoosh()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.18f);
            var data = new float[count];
            uint rng = 0x4D5E6F70u;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float alpha = Mathf.Lerp(0.06f, 0.32f, Mathf.Sin(t * Mathf.PI));
                lp += alpha * (NextNoise(ref rng) - lp);
                float env = Envelope(t, 0.18f, 0.70f);
                data[i] = lp * env * 0.52f;
            }

            return data;
        }

        private static float[] SynthBossRoar()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.66f);
            var data = new float[count];
            uint rng = 0xDEADBEEFu;
            float p1 = 0f, p2 = 0f;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(148f, 54f, t);
                p1 += TwoPi * freq / SampleRate;
                p2 += TwoPi * (freq * 0.503f) / SampleRate;
                lp += 0.14f * (NextNoise(ref rng) - lp);
                float tremolo = 0.75f + 0.25f * Mathf.Sin(t * TwoPi * 16f);
                float env = Envelope(t, 0.08f, 0.75f);
                float growl = Sawtooth(p1) * 0.45f + SoftSquare(p2) * 0.30f + lp * 0.35f;
                data[i] = growl * tremolo * env * 0.52f;
            }

            return data;
        }

        private static float[] SynthThunder()
        {
            int count = Mathf.RoundToInt(SampleRate * 0.85f);
            var data = new float[count];
            uint rng = 0xA7E57011u;
            float lp1 = 0f;
            float lp2 = 0f;
            float prevNoise = 0f;
            float subPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float n = NextNoise(ref rng);

                // Crisp initial lightning crack (high-passed burst in first ~0.09s)
                float hp = n - prevNoise * 0.82f;
                prevNoise = n;
                float crackEnv = t < 0.11f ? Mathf.Exp(-t * 34f) : 0f;
                float crack = hp * crackEnv * 0.65f;

                // Deep two-pole low-pass filtered rolling thunder rumble
                lp1 += 0.065f * (n - lp1);
                lp2 += 0.045f * (lp1 - lp2);
                float swell = 0.72f + 0.28f * Mathf.Sin(t * TwoPi * 4.5f);
                float rumbleEnv = Envelope(t, 0.03f, 0.32f) * Mathf.Exp(-t * 2.1f);

                float subFreq = Mathf.Lerp(64f, 32f, t);
                subPhase += TwoPi * subFreq / SampleRate;
                float sub = Mathf.Sin(subPhase) * 0.28f * rumbleEnv;

                float sample = crack + (lp2 * 2.1f * swell * rumbleEnv) + sub;
                data[i] = Mathf.Clamp(sample * 0.68f, -0.85f, 0.85f);
            }

            return data;
        }

        private static float[] SynthBountyComplete()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 987.77f, 1046.50f, 1318.51f };
            int samplesPerNote = Mathf.Max(1, Mathf.RoundToInt(SampleRate * 0.095f));
            int tailSamples = Mathf.RoundToInt(SampleRate * 0.22f);
            int total = samplesPerNote * notes.Length + tailSamples;
            var data = new float[total];
            float p1 = 0f;
            float p2 = 0f;

            for (int i = 0; i < total; i++)
            {
                int noteIdx = Mathf.Min(notes.Length - 1, i / samplesPerNote);
                float freq = notes[noteIdx];
                p1 += TwoPi * freq / SampleRate;
                p2 += TwoPi * (freq * 2.0f) / SampleRate;

                float env;
                if (i < samplesPerNote * notes.Length)
                {
                    float localT = (float)(i % samplesPerNote) / samplesPerNote;
                    env = Envelope(localT, 0.06f, 0.82f);
                }
                else
                {
                    float tailT = (float)(i - samplesPerNote * notes.Length) / tailSamples;
                    env = Mathf.Exp(-tailT * 4.5f);
                }

                float chime = Mathf.Sin(p1) * 0.62f + Triangle(p2) * 0.26f + Mathf.Sin(p1 * 1.5f) * 0.12f;
                data[i] = Mathf.Clamp(chime * env * 0.52f, -0.85f, 0.85f);
            }

            return data;
        }

        private static float[] SynthArpeggio(float[] notes, float noteDurationSec, float gain, int wave)
        {
            int samplesPerNote = Mathf.Max(1, Mathf.RoundToInt(SampleRate * noteDurationSec));
            int total = samplesPerNote * notes.Length;
            var data = new float[total];
            float phase = 0f;

            for (int n = 0; n < notes.Length; n++)
            {
                float freq = notes[n];
                int start = n * samplesPerNote;
                for (int i = 0; i < samplesPerNote; i++)
                {
                    float localT = (float)i / samplesPerNote;
                    phase += TwoPi * freq / SampleRate;
                    float env = Envelope(localT, 0.08f, 0.78f);
                    float sample = wave == 0
                        ? (Mathf.Sin(phase) * 0.6f + Triangle(phase * 2f) * 0.25f)
                        : (Triangle(phase) * 0.65f + SoftSquare(phase) * 0.25f);
                    data[start + i] = sample * env * gain;
                }
            }

            return data;
        }

        private static float[] SynthesizeBgmSamples(BgmTrack track)
        {
            float[] melody;
            float[] bass;
            float stepSeconds;
            bool energetic;

            switch (track)
            {
                case BgmTrack.CoastalCrossing:
                    // Breezy C-major coastal theme (16 steps @ 0.30s = 4.8s seamless loop)
                    melody = new[]
                    {
                        523.25f, 659.25f, 783.99f, 659.25f,
                        587.33f, 659.25f, 523.25f, 392.00f,
                        440.00f, 523.25f, 659.25f, 783.99f,
                        659.25f, 587.33f, 523.25f, 523.25f
                    };
                    bass = new[]
                    {
                        130.81f, 130.81f, 196.00f, 196.00f,
                        146.83f, 146.83f, 130.81f, 196.00f,
                        110.00f, 110.00f, 130.81f, 130.81f,
                        146.83f, 196.00f, 130.81f, 130.81f
                    };
                    stepSeconds = 0.30f;
                    energetic = false;
                    break;

                case BgmTrack.CoastalVillage:
                    // Warm cozy F-major harbor town theme (16 steps @ 0.32s = 5.12s loop)
                    melody = new[]
                    {
                        349.23f, 440.00f, 523.25f, 440.00f,
                        587.33f, 523.25f, 440.00f, 392.00f,
                        349.23f, 392.00f, 440.00f, 523.25f,
                        440.00f, 392.00f, 349.23f, 349.23f
                    };
                    bass = new[]
                    {
                        174.61f, 174.61f, 130.81f, 130.81f,
                        146.83f, 146.83f, 174.61f, 130.81f,
                        116.54f, 116.54f, 130.81f, 130.81f,
                        146.83f, 130.81f, 174.61f, 174.61f
                    };
                    stepSeconds = 0.32f;
                    energetic = false;
                    break;

                case BgmTrack.WhisperingForest:
                    // Mysterious D-dorian woodland theme (16 steps @ 0.34s = 5.44s loop)
                    melody = new[]
                    {
                        293.66f, 349.23f, 440.00f, 392.00f,
                        349.23f, 329.63f, 293.66f, 261.63f,
                        293.66f, 440.00f, 523.25f, 493.88f,
                        440.00f, 392.00f, 349.23f, 293.66f
                    };
                    bass = new[]
                    {
                        146.83f, 146.83f, 110.00f, 110.00f,
                        130.81f, 130.81f, 146.83f, 130.81f,
                        146.83f, 146.83f, 164.81f, 164.81f,
                        110.00f, 130.81f, 146.83f, 146.83f
                    };
                    stepSeconds = 0.34f;
                    energetic = false;
                    break;

                case BgmTrack.BossArena:
                default:
                    // Driving E-minor boss battle ostinato (16 steps @ 0.20s = 3.2s loop)
                    melody = new[]
                    {
                        329.63f, 392.00f, 493.88f, 440.00f,
                        392.00f, 369.99f, 329.63f, 293.66f,
                        329.63f, 493.88f, 587.33f, 523.25f,
                        493.88f, 440.00f, 392.00f, 369.99f
                    };
                    bass = new[]
                    {
                        82.41f, 164.81f, 82.41f, 164.81f,
                        98.00f, 196.00f, 92.50f, 185.00f,
                        82.41f, 164.81f, 110.00f, 220.00f,
                        98.00f, 196.00f, 123.47f, 110.00f
                    };
                    stepSeconds = 0.20f;
                    energetic = true;
                    break;
            }

            int samplesPerStep = Mathf.Max(1, Mathf.RoundToInt(SampleRate * stepSeconds));
            int totalSamples = samplesPerStep * melody.Length;
            var data = new float[totalSamples];

            float leadPhase = 0f;
            float bassPhase = 0f;
            float padPhase = 0f;

            for (int step = 0; step < melody.Length; step++)
            {
                float mFreq = melody[step];
                float bFreq = bass[step];
                float pFreq = bFreq * 2f;
                int offset = step * samplesPerStep;

                for (int i = 0; i < samplesPerStep; i++)
                {
                    float localT = (float)i / samplesPerStep;
                    leadPhase += TwoPi * mFreq / SampleRate;
                    bassPhase += TwoPi * bFreq / SampleRate;
                    padPhase += TwoPi * pFreq / SampleRate;

                    float leadEnv = Envelope(localT, 0.06f, 0.80f);
                    float bassEnv = Envelope(localT, 0.04f, 0.85f);

                    float lead = energetic
                        ? (SoftSquare(leadPhase) * 0.55f + Triangle(leadPhase) * 0.45f)
                        : (Triangle(leadPhase) * 0.70f + Mathf.Sin(leadPhase) * 0.30f);

                    float low = energetic
                        ? (Sawtooth(bassPhase) * 0.35f + Mathf.Sin(bassPhase) * 0.65f)
                        : Mathf.Sin(bassPhase);

                    float pad = Mathf.Sin(padPhase) * 0.14f;

                    int idx = offset + i;
                    float sample = (lead * leadEnv * 0.18f) + (low * bassEnv * 0.13f) + pad * 0.22f;

                    // Gentle loop-boundary crossfade to eliminate clicks on loop wrap.
                    int fadeLen = 128;
                    if (idx < fadeLen)
                    {
                        sample *= (float)idx / fadeLen;
                    }
                    else if (idx > totalSamples - fadeLen)
                    {
                        sample *= (float)(totalSamples - idx) / fadeLen;
                    }

                    data[idx] = Mathf.Clamp(sample, -0.85f, 0.85f);
                }
            }

            return data;
        }

        private static float Envelope(float t, float attackFraction, float releaseStart)
        {
            if (t < attackFraction && attackFraction > 0f)
            {
                return Mathf.Clamp01(t / attackFraction);
            }

            if (t > releaseStart && releaseStart < 1f)
            {
                return Mathf.Clamp01(1f - (t - releaseStart) / (1f - releaseStart));
            }

            return 1f;
        }

        private static float Triangle(float phase)
        {
            float p = (phase / TwoPi) % 1f;
            if (p < 0f)
            {
                p += 1f;
            }

            return 1f - 4f * Mathf.Abs(p - 0.5f);
        }

        private static float SoftSquare(float phase)
        {
            float s = Mathf.Sin(phase);
            return Mathf.Clamp(s * 2.2f, -1f, 1f);
        }

        private static float Sawtooth(float phase)
        {
            float p = (phase / TwoPi) % 1f;
            if (p < 0f)
            {
                p += 1f;
            }

            return 2f * p - 1f;
        }

        private static float NextNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return ((state & 0xFFFFu) / 32767.5f) - 1f;
        }
    }
}
