using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Coast
{
    public enum DayPhase
    {
        Dawn = 0,
        Day = 1,
        Sunset = 2,
        Night = 3
    }

    /// <summary>
    /// Drives the HD-2D 24-hour Day/Night cycle: directional sun/moon light arc and palette,
    /// RenderSettings ambient &amp; fog color, camera sky background, URP global shader lighting
    /// properties, and zero-GC night-boosted scene point light scaling.
    /// </summary>
    public sealed class DayNightCycleController : MonoBehaviour
    {
        public static DayNightCycleController Instance { get; private set; }

        public static readonly int NightFactorShaderId = Shader.PropertyToID("_AetherNightFactor");
        public static readonly int SpriteLightTintShaderId = Shader.PropertyToID("_AetherSpriteLightTint");
        public static readonly int AmbientTintShaderId = Shader.PropertyToID("_AetherAmbientTint");
        public static readonly int RimColorShaderId = Shader.PropertyToID("_AetherRimColor");

        private const float DayPointLightScale = 0.45f;
        private const float NightPointLightScale = 1.85f;

        [Range(0f, 24f)]
        public float timeOfDayHours = 10.5f;

        [Min(1f)]
        public float dayDurationSeconds = 240f;

        public bool pauseCycle;
        public bool externalTimeDriven;

        public float TimeOfDayHours => timeOfDayHours;
        public float NightFactor { get; private set; }
        public DayPhase CurrentPhase { get; private set; } = DayPhase.Day;

        public static event Action<DayPhase> OnPhaseChanged;

        private struct PointLightEntry
        {
            public Light Light;
            public float BaseIntensity;
        }

        private struct TimePalette
        {
            public Color LightColor;
            public float LightIntensity;
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            public Color FogColor;
            public Color SkyColor;
            public Color SpriteTint;
            public Color ShaderAmbientTint;
            public Color RimColor;
        }

        private static readonly float[] KeyframeHours =
        {
            0.0f,   // Midnight
            4.5f,   // Late Night / Pre-Dawn
            6.25f,  // Dawn Peak
            8.0f,   // Morning
            12.5f,  // Midday
            16.5f,  // Late Afternoon
            18.25f, // Sunset Peak
            20.5f,  // Nightfall
            24.0f   // Midnight wrap
        };

        private static readonly TimePalette[] KeyframePalettes =
        {
            // 0.0h - Midnight
            new TimePalette
            {
                LightColor = new Color(0.42f, 0.56f, 0.88f, 1f),
                LightIntensity = 0.58f,
                AmbientSky = new Color(0.14f, 0.20f, 0.36f, 1f),
                AmbientEquator = new Color(0.11f, 0.16f, 0.28f, 1f),
                AmbientGround = new Color(0.07f, 0.09f, 0.16f, 1f),
                FogColor = new Color(0.08f, 0.13f, 0.24f, 1f),
                SkyColor = new Color(0.05f, 0.08f, 0.18f, 1f),
                SpriteTint = new Color(0.70f, 0.78f, 0.96f, 1f),
                ShaderAmbientTint = new Color(0.19f, 0.25f, 0.40f, 1f),
                RimColor = new Color(0.48f, 0.68f, 1.00f, 0.35f)
            },
            // 4.5h - Pre-Dawn
            new TimePalette
            {
                LightColor = new Color(0.48f, 0.56f, 0.84f, 1f),
                LightIntensity = 0.62f,
                AmbientSky = new Color(0.18f, 0.22f, 0.38f, 1f),
                AmbientEquator = new Color(0.16f, 0.18f, 0.30f, 1f),
                AmbientGround = new Color(0.10f, 0.11f, 0.18f, 1f),
                FogColor = new Color(0.14f, 0.17f, 0.29f, 1f),
                SkyColor = new Color(0.10f, 0.12f, 0.24f, 1f),
                SpriteTint = new Color(0.74f, 0.80f, 0.95f, 1f),
                ShaderAmbientTint = new Color(0.22f, 0.27f, 0.42f, 1f),
                RimColor = new Color(0.56f, 0.66f, 0.96f, 0.38f)
            },
            // 6.25h - Dawn Peak
            new TimePalette
            {
                LightColor = new Color(1.00f, 0.74f, 0.54f, 1f),
                LightIntensity = 0.96f,
                AmbientSky = new Color(0.62f, 0.56f, 0.68f, 1f),
                AmbientEquator = new Color(0.76f, 0.56f, 0.48f, 1f),
                AmbientGround = new Color(0.36f, 0.28f, 0.26f, 1f),
                FogColor = new Color(0.84f, 0.66f, 0.58f, 1f),
                SkyColor = new Color(0.72f, 0.54f, 0.58f, 1f),
                SpriteTint = new Color(1.00f, 0.91f, 0.84f, 1f),
                ShaderAmbientTint = new Color(0.58f, 0.48f, 0.54f, 1f),
                RimColor = new Color(1.00f, 0.76f, 0.54f, 0.78f)
            },
            // 8.0h - Bright Morning
            new TimePalette
            {
                LightColor = new Color(1.00f, 0.95f, 0.86f, 1f),
                LightIntensity = 1.22f,
                AmbientSky = new Color(0.62f, 0.78f, 0.92f, 1f),
                AmbientEquator = new Color(0.58f, 0.64f, 0.64f, 1f),
                AmbientGround = new Color(0.38f, 0.34f, 0.28f, 1f),
                FogColor = new Color(0.72f, 0.87f, 0.92f, 1f),
                SkyColor = new Color(0.48f, 0.74f, 0.92f, 1f),
                SpriteTint = Color.white,
                ShaderAmbientTint = new Color(0.50f, 0.55f, 0.62f, 1f),
                RimColor = new Color(1.00f, 0.96f, 0.86f, 0.18f)
            },
            // 12.5h - Midday
            new TimePalette
            {
                LightColor = new Color(1.00f, 0.97f, 0.90f, 1f),
                LightIntensity = 1.30f,
                AmbientSky = new Color(0.66f, 0.82f, 0.94f, 1f),
                AmbientEquator = new Color(0.62f, 0.66f, 0.62f, 1f),
                AmbientGround = new Color(0.42f, 0.36f, 0.28f, 1f),
                FogColor = new Color(0.75f, 0.88f, 0.92f, 1f),
                SkyColor = new Color(0.44f, 0.74f, 0.94f, 1f),
                SpriteTint = Color.white,
                ShaderAmbientTint = new Color(0.52f, 0.56f, 0.62f, 1f),
                RimColor = new Color(1.00f, 0.97f, 0.88f, 0.12f)
            },
            // 16.5h - Late Afternoon
            new TimePalette
            {
                LightColor = new Color(1.00f, 0.90f, 0.74f, 1f),
                LightIntensity = 1.18f,
                AmbientSky = new Color(0.64f, 0.74f, 0.84f, 1f),
                AmbientEquator = new Color(0.68f, 0.60f, 0.50f, 1f),
                AmbientGround = new Color(0.40f, 0.32f, 0.24f, 1f),
                FogColor = new Color(0.80f, 0.80f, 0.76f, 1f),
                SkyColor = new Color(0.56f, 0.70f, 0.82f, 1f),
                SpriteTint = new Color(1.00f, 0.96f, 0.90f, 1f),
                ShaderAmbientTint = new Color(0.54f, 0.52f, 0.54f, 1f),
                RimColor = new Color(1.00f, 0.84f, 0.58f, 0.35f)
            },
            // 18.25h - Sunset Peak
            new TimePalette
            {
                LightColor = new Color(1.00f, 0.58f, 0.36f, 1f),
                LightIntensity = 0.98f,
                AmbientSky = new Color(0.54f, 0.38f, 0.52f, 1f),
                AmbientEquator = new Color(0.82f, 0.46f, 0.34f, 1f),
                AmbientGround = new Color(0.32f, 0.20f, 0.22f, 1f),
                FogColor = new Color(0.76f, 0.46f, 0.40f, 1f),
                SkyColor = new Color(0.58f, 0.32f, 0.40f, 1f),
                SpriteTint = new Color(1.00f, 0.84f, 0.72f, 1f),
                ShaderAmbientTint = new Color(0.58f, 0.40f, 0.44f, 1f),
                RimColor = new Color(1.00f, 0.54f, 0.30f, 0.86f)
            },
            // 20.5h - Nightfall
            new TimePalette
            {
                LightColor = new Color(0.44f, 0.56f, 0.86f, 1f),
                LightIntensity = 0.60f,
                AmbientSky = new Color(0.16f, 0.21f, 0.37f, 1f),
                AmbientEquator = new Color(0.12f, 0.16f, 0.29f, 1f),
                AmbientGround = new Color(0.08f, 0.10f, 0.17f, 1f),
                FogColor = new Color(0.09f, 0.14f, 0.25f, 1f),
                SkyColor = new Color(0.06f, 0.09f, 0.19f, 1f),
                SpriteTint = new Color(0.71f, 0.78f, 0.96f, 1f),
                ShaderAmbientTint = new Color(0.20f, 0.25f, 0.40f, 1f),
                RimColor = new Color(0.50f, 0.68f, 0.98f, 0.36f)
            },
            // 24.0h - Midnight wrap (matches 0.0h)
            new TimePalette
            {
                LightColor = new Color(0.42f, 0.56f, 0.88f, 1f),
                LightIntensity = 0.58f,
                AmbientSky = new Color(0.14f, 0.20f, 0.36f, 1f),
                AmbientEquator = new Color(0.11f, 0.16f, 0.28f, 1f),
                AmbientGround = new Color(0.07f, 0.09f, 0.16f, 1f),
                FogColor = new Color(0.08f, 0.13f, 0.24f, 1f),
                SkyColor = new Color(0.05f, 0.08f, 0.18f, 1f),
                SpriteTint = new Color(0.70f, 0.78f, 0.96f, 1f),
                ShaderAmbientTint = new Color(0.19f, 0.25f, 0.40f, 1f),
                RimColor = new Color(0.48f, 0.68f, 1.00f, 0.35f)
            }
        };

        private readonly List<PointLightEntry> _pointLights = new List<PointLightEntry>(16);
        private Light _directionalLight;
        private Camera _mainCamera;
        private bool _lightsCached;
        private bool _hasInitializedPhase;

        private void Awake()
        {
            if (Instance == null || Instance == this)
            {
                Instance = this;
            }

            timeOfDayHours = WrapHours(timeOfDayHours);
            CacheSceneReferences();
            ApplyCurrentTimeImmediate();
        }

        private void OnEnable()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            timeOfDayHours = WrapHours(timeOfDayHours);
            CacheSceneReferences();
            ApplyCurrentTimeImmediate();
        }

        private void Update()
        {
            if (!Application.isPlaying || pauseCycle || externalTimeDriven || dayDurationSeconds <= 0.001f)
            {
                return;
            }

            float deltaHours = (Time.deltaTime / dayDurationSeconds) * 24f;
            timeOfDayHours = WrapHours(timeOfDayHours + deltaHours);
            ApplyCurrentTimeImmediate();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            ApplyPointLightScaling(NightFactor);
        }

        private void OnDestroy()
        {
            _pointLights.Clear();
            _directionalLight = null;
            _mainCamera = null;
            _lightsCached = false;

            if (Instance == this || Instance == null)
            {
                if (Instance == this)
                {
                    Instance = null;
                }
                ResetGlobalShaderDefaults();
            }
        }

        public static DayNightCycleController EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            DayNightCycleController existing = FindFirstObjectByType<DayNightCycleController>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("DayNightCycleController");
            DayNightCycleController created = go.AddComponent<DayNightCycleController>();
            Instance = created;
            return created;
        }

        public static DayPhase ClassifyPhase(float hours)
        {
            float h = WrapHours(hours);
            if (h >= 5.0f && h < 7.5f)
            {
                return DayPhase.Dawn;
            }

            if (h >= 7.5f && h < 17.0f)
            {
                return DayPhase.Day;
            }

            if (h >= 17.0f && h < 19.5f)
            {
                return DayPhase.Sunset;
            }

            return DayPhase.Night;
        }

        public static float ComputeNightFactor(float hours)
        {
            float h = WrapHours(hours);

            // Full daylight plateau: 08:00 .. 16:30
            if (h >= 8.0f && h <= 16.5f)
            {
                return 0f;
            }

            // Smooth sunset ramp: 16:30 .. 20:30 -> 0..1
            if (h > 16.5f && h < 20.5f)
            {
                return SmoothStep01((h - 16.5f) / 4.0f);
            }

            // Full night plateau: 20:30 .. 04:30
            if (h >= 20.5f || h <= 4.5f)
            {
                return 1f;
            }

            // Smooth dawn ramp: 04:30 .. 08:00 -> 1..0
            return 1f - SmoothStep01((h - 4.5f) / 3.5f);
        }

        public static string FormatClock(float hours)
        {
            float h = WrapHours(hours);
            int totalMinutes = Mathf.FloorToInt(h * 60f + 0.0001f) % (24 * 60);
            if (totalMinutes < 0)
            {
                totalMinutes += 24 * 60;
            }

            int hourPart = totalMinutes / 60;
            int minutePart = totalMinutes % 60;
            return string.Format("{0:00}:{1:00}", hourPart, minutePart);
        }

        public void SetTimeOfDay(float hours)
        {
            if (!_hasInitializedPhase)
            {
                CurrentPhase = ClassifyPhase(timeOfDayHours);
                _hasInitializedPhase = true;
            }

            timeOfDayHours = WrapHours(hours);
            ApplyCurrentTimeImmediate();
        }

        public void ApplyCurrentTimeImmediate()
        {
            timeOfDayHours = WrapHours(timeOfDayHours);
            NightFactor = ComputeNightFactor(timeOfDayHours);

            DayPhase nextPhase = ClassifyPhase(timeOfDayHours);
            bool phaseChanged = _hasInitializedPhase && nextPhase != CurrentPhase;
            CurrentPhase = nextPhase;
            _hasInitializedPhase = true;

            if (!_lightsCached)
            {
                CacheSceneReferences();
            }

            TimePalette palette = EvaluatePalette(timeOfDayHours);

            // 1. Directional sun/moon light
            if (_directionalLight != null)
            {
                _directionalLight.transform.rotation = ComputeLightRotation(timeOfDayHours);
                _directionalLight.color = palette.LightColor;
                _directionalLight.intensity = palette.LightIntensity;
            }

            // 2. RenderSettings ambient & fog
            RenderSettings.ambientSkyColor = palette.AmbientSky;
            RenderSettings.ambientEquatorColor = palette.AmbientEquator;
            RenderSettings.ambientGroundColor = palette.AmbientGround;
            RenderSettings.ambientLight = palette.AmbientSky;
            RenderSettings.fogColor = palette.FogColor;

            // 3. Camera background sky color
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }

            if (_mainCamera != null)
            {
                _mainCamera.backgroundColor = palette.SkyColor;
            }

            // 4. Global URP shader properties
            Shader.SetGlobalFloat(NightFactorShaderId, NightFactor);
            Shader.SetGlobalColor(SpriteLightTintShaderId, palette.SpriteTint);
            Shader.SetGlobalColor(AmbientTintShaderId, palette.ShaderAmbientTint);
            Shader.SetGlobalColor(RimColorShaderId, palette.RimColor);

            // 5. Scene point lights (zero-GC)
            ApplyPointLightScaling(NightFactor);

            if (phaseChanged)
            {
                OnPhaseChanged?.Invoke(CurrentPhase);
            }
        }

        private void CacheSceneReferences()
        {
            _pointLights.Clear();
            _directionalLight = null;

            Light[] sceneLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < sceneLights.Length; i++)
            {
                Light light = sceneLights[i];
                if (light == null)
                {
                    continue;
                }

                if (light.type == LightType.Directional && _directionalLight == null)
                {
                    _directionalLight = light;
                }
                else if (light.type == LightType.Point)
                {
                    _pointLights.Add(new PointLightEntry
                    {
                        Light = light,
                        BaseIntensity = Mathf.Max(0.05f, light.intensity)
                    });
                }
            }

            _mainCamera = Camera.main;
            if (_mainCamera == null)
            {
                _mainCamera = FindFirstObjectByType<Camera>();
            }

            _lightsCached = true;
        }

        private void ApplyPointLightScaling(float nightFactor)
        {
            float scale = Mathf.Lerp(DayPointLightScale, NightPointLightScale, nightFactor);
            for (int i = 0; i < _pointLights.Count; i++)
            {
                PointLightEntry entry = _pointLights[i];
                if (entry.Light == null)
                {
                    continue;
                }

                entry.Light.intensity = Mathf.Max(0.05f, entry.BaseIntensity * scale);
            }
        }

        private static Quaternion ComputeLightRotation(float hours)
        {
            // Daytime sun arc (05:00..19:30): rises east -> high midday pitch -> sets west.
            // Nighttime moon arc (19:30..05:00): gentle elevated moonlight arc so HD-2D shadows stay readable.
            if (hours >= 5.0f && hours <= 19.5f)
            {
                float dayT = (hours - 5.0f) / 14.5f;
                float pitch = Mathf.Lerp(18f, 62f, Mathf.Sin(dayT * Mathf.PI));
                float yaw = Mathf.Lerp(-72f, 72f, dayT);
                return Quaternion.Euler(pitch, yaw, 0f);
            }

            float nightElapsed = hours > 19.5f ? (hours - 19.5f) : (hours + 4.5f);
            float nightT = Mathf.Clamp01(nightElapsed / 9.5f);
            float moonPitch = Mathf.Lerp(26f, 50f, Mathf.Sin(nightT * Mathf.PI));
            float moonYaw = Mathf.Lerp(-48f, 48f, nightT);
            return Quaternion.Euler(moonPitch, moonYaw, 0f);
        }

        private static TimePalette EvaluatePalette(float hours)
        {
            int count = KeyframeHours.Length;
            for (int i = 0; i < count - 1; i++)
            {
                float h0 = KeyframeHours[i];
                float h1 = KeyframeHours[i + 1];
                if (hours >= h0 && hours <= h1)
                {
                    float span = h1 - h0;
                    float t = span > 0.0001f ? SmoothStep01((hours - h0) / span) : 0f;
                    return LerpPalette(KeyframePalettes[i], KeyframePalettes[i + 1], t);
                }
            }

            return KeyframePalettes[0];
        }

        private static TimePalette LerpPalette(in TimePalette a, in TimePalette b, float t)
        {
            return new TimePalette
            {
                LightColor = Color.Lerp(a.LightColor, b.LightColor, t),
                LightIntensity = Mathf.Lerp(a.LightIntensity, b.LightIntensity, t),
                AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
                AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t),
                AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
                FogColor = Color.Lerp(a.FogColor, b.FogColor, t),
                SkyColor = Color.Lerp(a.SkyColor, b.SkyColor, t),
                SpriteTint = Color.Lerp(a.SpriteTint, b.SpriteTint, t),
                ShaderAmbientTint = Color.Lerp(a.ShaderAmbientTint, b.ShaderAmbientTint, t),
                RimColor = Color.Lerp(a.RimColor, b.RimColor, t)
            };
        }

        public static void ResetGlobalShaderDefaults()
        {
            Shader.SetGlobalFloat(NightFactorShaderId, 0f);
            Shader.SetGlobalColor(SpriteLightTintShaderId, Color.white);
            Shader.SetGlobalColor(AmbientTintShaderId, Color.clear);
            Shader.SetGlobalColor(RimColorShaderId, Color.clear);
        }

        private static float WrapHours(float hours)
        {
            if (float.IsNaN(hours) || float.IsInfinity(hours))
            {
                return 10.5f;
            }

            float wrapped = hours % 24f;
            if (wrapped < 0f)
            {
                wrapped += 24f;
            }

            if (wrapped >= 24f)
            {
                wrapped = 0f;
            }

            return wrapped;
        }

        private static float SmoothStep01(float t)
        {
            float clamped = Mathf.Clamp01(t);
            return clamped * clamped * (3f - 2f * clamped);
        }
    }
}
