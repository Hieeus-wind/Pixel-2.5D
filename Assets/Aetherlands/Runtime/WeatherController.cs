using System;
using UnityEngine;

namespace Aetherlands.Coast
{
    public enum WeatherKind : byte
    {
        Clear = 0,
        Rain = 1,
        CoastalFog = 2,
        AetherStorm = 3
    }

    /// <summary>
    /// Drives the HD-2D Dynamic Weather &amp; Aether Storm state, smooth rain intensity transitions,
    /// global URP shader uniform (_AetherRainIntensity), and zero-GC automatic cycling in PlayMode.
    /// </summary>
    public sealed class WeatherController : MonoBehaviour
    {
        public static WeatherController Instance { get; private set; }

        public static readonly int RainIntensityShaderId = Shader.PropertyToID("_AetherRainIntensity");

        private const float MinCycleDurationSeconds = 90f;
        private const float MaxCycleDurationSeconds = 140f;
        private const float RainLerpSpeed = 1.25f;

        public WeatherKind CurrentWeather { get; private set; } = WeatherKind.Clear;
        public float RainIntensity { get; private set; }
        public bool IsAetherStorm => CurrentWeather == WeatherKind.AetherStorm;

        public bool pauseWeatherCycle;
        public bool externalWeatherDriven;

        public static event Action<WeatherKind> OnWeatherChanged;

        private float _targetRainIntensity;
        private float _cycleTimer;
        private float _nextCycleDuration = 115f;
        private uint _rngState = 0x51A7E3C9u;

        private void Awake()
        {
            if (Instance == null || Instance == this)
            {
                Instance = this;
            }

            _targetRainIntensity = GetTargetRainIntensity(CurrentWeather);
            RainIntensity = _targetRainIntensity;
            Shader.SetGlobalFloat(RainIntensityShaderId, RainIntensity);
            _nextCycleDuration = NextCycleDuration();
        }

        private void OnEnable()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            Shader.SetGlobalFloat(RainIntensityShaderId, RainIntensity);
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (Mathf.Abs(RainIntensity - _targetRainIntensity) > 0.0005f)
            {
                RainIntensity = Mathf.Lerp(RainIntensity, _targetRainIntensity, 1f - Mathf.Exp(-RainLerpSpeed * dt));
                if (Mathf.Abs(RainIntensity - _targetRainIntensity) <= 0.0005f)
                {
                    RainIntensity = _targetRainIntensity;
                }

                Shader.SetGlobalFloat(RainIntensityShaderId, RainIntensity);
            }

            if (pauseWeatherCycle || externalWeatherDriven)
            {
                return;
            }

            _cycleTimer += dt;
            if (_cycleTimer >= _nextCycleDuration)
            {
                _cycleTimer = 0f;
                _nextCycleDuration = NextCycleDuration();
                AdvanceWeatherSmoothly(PickNextWeather(CurrentWeather));
            }
        }

        private void OnDestroy()
        {
            if (Instance == this || Instance == null)
            {
                if (Instance == this)
                {
                    Instance = null;
                }

                ResetGlobalShaderDefaults();
            }
        }

        public static WeatherController EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            WeatherController existing = FindFirstObjectByType<WeatherController>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("WeatherController");
            WeatherController created = go.AddComponent<WeatherController>();
            Instance = created;
            return created;
        }

        public static float GetTargetRainIntensity(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.CoastalFog:
                    return 0.15f;
                case WeatherKind.Rain:
                    return 0.75f;
                case WeatherKind.AetherStorm:
                    return 1.0f;
                case WeatherKind.Clear:
                default:
                    return 0f;
            }
        }

        public void SetWeather(WeatherKind kind)
        {
            WeatherKind sanitized = SanitizeWeatherKind(kind);
            bool changed = sanitized != CurrentWeather;

            CurrentWeather = sanitized;
            _targetRainIntensity = GetTargetRainIntensity(sanitized);
            RainIntensity = _targetRainIntensity;
            _cycleTimer = 0f;
            _nextCycleDuration = NextCycleDuration();

            Shader.SetGlobalFloat(RainIntensityShaderId, RainIntensity);

            if (changed)
            {
                OnWeatherChanged?.Invoke(CurrentWeather);
            }
        }

        public static void ResetGlobalShaderDefaults()
        {
            Shader.SetGlobalFloat(RainIntensityShaderId, 0f);
        }

        private void AdvanceWeatherSmoothly(WeatherKind nextKind)
        {
            WeatherKind sanitized = SanitizeWeatherKind(nextKind);
            bool changed = sanitized != CurrentWeather;
            CurrentWeather = sanitized;
            _targetRainIntensity = GetTargetRainIntensity(sanitized);

            if (changed)
            {
                OnWeatherChanged?.Invoke(CurrentWeather);
            }
        }

        private WeatherKind PickNextWeather(WeatherKind current)
        {
            // Weighted coastal transition so Clear is most common, followed by Rain/Fog, and rare AetherStorm.
            float roll = NextFloat01();
            WeatherKind candidate;
            if (roll < 0.42f)
            {
                candidate = WeatherKind.Clear;
            }
            else if (roll < 0.68f)
            {
                candidate = WeatherKind.Rain;
            }
            else if (roll < 0.86f)
            {
                candidate = WeatherKind.CoastalFog;
            }
            else
            {
                candidate = WeatherKind.AetherStorm;
            }

            if (candidate == current)
            {
                candidate = (WeatherKind)(((int)current + 1) % 4);
            }

            return candidate;
        }

        private float NextCycleDuration()
        {
            return Mathf.Lerp(MinCycleDurationSeconds, MaxCycleDurationSeconds, NextFloat01());
        }

        private float NextFloat01()
        {
            uint s = _rngState;
            if (s == 0u)
            {
                s = 0x51A7E3C9u;
            }

            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            _rngState = s;
            return (s & 0xFFFFu) / 65535f;
        }

        private static WeatherKind SanitizeWeatherKind(WeatherKind kind)
        {
            return (byte)kind <= (byte)WeatherKind.AetherStorm ? kind : WeatherKind.Clear;
        }
    }
}
