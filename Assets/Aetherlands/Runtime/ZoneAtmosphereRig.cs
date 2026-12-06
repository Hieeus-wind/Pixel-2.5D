using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Aetherlands.Coast
{
    public enum ZoneAtmospherePreset
    {
        CoastalCrossing = 0,
        CoastalVillage = 1,
        WhisperingForest = 2,
        SunkenReefArena = 3
    }

    /// <summary>
    /// Configures URP HD-2D post-processing (Bloom, ACES Tonemapping, ColorAdjustments, Vignette),
    /// zone-matched fog & ambient lighting, zero-GC procedural ambient particles / sunbeams,
    /// and subtle organic point-light flickering.
    /// Safe in both EditMode and PlayMode; all runtime-created objects use HideFlags.DontSave
    /// and are cleanly disposed in OnDestroy().
    /// </summary>
    public sealed class ZoneAtmosphereRig : MonoBehaviour
    {
        public ZoneAtmospherePreset preset = ZoneAtmospherePreset.CoastalVillage;
        public bool enablePostProcessing = true;
        public bool enableAmbientParticles = true;
        public bool enableSunbeams = true;

        private struct FlickerEntry
        {
            public Light Light;
            public float BaseIntensity;
            public float Phase;
            public float Speed;
            public float Amplitude;
        }

        private struct AmbientEmissionEntry
        {
            public ParticleSystem System;
            public float BaseRate;
            public float NightRateMultiplier;
        }

        private readonly List<FlickerEntry> _flickerLights = new List<FlickerEntry>(16);
        private readonly List<GameObject> _runtimeObjects = new List<GameObject>(12);
        private readonly List<Renderer> _sunbeamRenderers = new List<Renderer>(4);
        private readonly List<AmbientEmissionEntry> _ambientEmissions = new List<AmbientEmissionEntry>(4);

        private VolumeProfile _runtimeProfile;
        private Bloom _runtimeBloom;
        private ColorAdjustments _runtimeColorAdjustments;
        private Vignette _runtimeVignette;
        private float _baseBloomIntensity;
        private float _basePostExposure;
        private Color _baseColorFilter = Color.white;
        private float _baseVignetteIntensity;
        private float _baseFogStart = 30f;
        private float _baseFogEnd = 76f;
        private float _baseFogDensity = 0.008f;
        private float _currentFogDensity = 0.008f;
        private float _currentFogScale = 1f;
        private float _lastAppliedNightFactor = -1f;
        private Texture2D _glowTexture;
        private Texture2D _rainStreakTexture;
        private Texture2D _rainSplashTexture;
        private Texture2D _sunbeamTexture;
        private Material _particleAlphaMat;
        private Material _particleAdditiveMat;
        private Material _rainMat;
        private Material _rainSplashMat;
        private Material _sunbeamMat;
        private Mesh _sunbeamQuadMesh;
        private MaterialPropertyBlock _sunbeamMpb;
        private ParticleSystem _rainSystem;
        private Transform _rainTransform;
        private ParticleSystem _rainSplashSystem;
        private Transform _rainSplashTransform;
        private int _lastRainTintState = -1;
        private Camera _cachedMainCam;
        private float _lightningTimer = 7.5f;
        private float _lightningFlash;
        private uint _weatherRng = 0x7F4A7C15u;
        private bool _applied;

        private static bool _audioBridgeResolved;
        private static PropertyInfo _audioInstanceProp;
        private static MethodInfo _audioPlaySfxMethod;
        private static object[] _thunderInvokeArgs;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int CullId = Shader.PropertyToID("_Cull");

        private void OnEnable()
        {
            if (!_applied)
            {
                ApplyImmediately();
            }
        }

        private void Start()
        {
            if (!_applied)
            {
                ApplyImmediately();
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            float t = Time.time;
            DayNightCycleController cycle = DayNightCycleController.Instance;
            bool hasCycle = cycle != null;
            float rawNightFactor = hasCycle ? Mathf.Clamp01(cycle.NightFactor) : 0f;
            float effectiveNight = GetEffectiveNightFactor(rawNightFactor, hasCycle);

            // Zero-GC Day/Night modulation of Bloom, Vignette, and ambient firefly/mote emission rates.
            ApplyDayNightModulation(effectiveNight, force: false);

            // Zero-GC Dynamic Weather & Aether Storm modulation (rain streaks, fog density, lightning).
            UpdateWeatherAtmosphere(Time.deltaTime, effectiveNight);

            // Zero-GC organic light flicker for registered / auto-discovered point lights,
            // scaled up smoothly at night so lanterns & crystals glow warmly after dusk.
            float nightLightScale = hasCycle ? Mathf.Lerp(0.55f, 1.85f, effectiveNight) : 1f;
            for (int i = 0; i < _flickerLights.Count; i++)
            {
                FlickerEntry entry = _flickerLights[i];
                if (entry.Light == null)
                {
                    continue;
                }

                float wave = 0.65f * Mathf.Sin(t * entry.Speed + entry.Phase)
                           + 0.35f * Mathf.Sin(t * entry.Speed * 2.13f + entry.Phase * 1.71f);
                entry.Light.intensity = Mathf.Max(0.05f, entry.BaseIntensity * nightLightScale * (1f + entry.Amplitude * wave));
            }

            // Zero-GC gentle breathing pulse on sunbeam quads (WhisperingForest),
            // fading down smoothly as night falls.
            if (_sunbeamRenderers.Count > 0 && _sunbeamMpb != null)
            {
                float sunbeamAlphaScale = hasCycle ? (1f - rawNightFactor * 0.85f) : 1f;
                for (int i = 0; i < _sunbeamRenderers.Count; i++)
                {
                    Renderer r = _sunbeamRenderers[i];
                    if (r == null)
                    {
                        continue;
                    }

                    float pulse = (0.14f + 0.045f * Mathf.Sin(t * 0.55f + i * 1.45f)) * sunbeamAlphaScale;
                    Color beamColor = new Color(0.96f, 1.00f, 0.76f, pulse);
                    _sunbeamMpb.SetColor(BaseColorId, beamColor);
                    _sunbeamMpb.SetColor(ColorId, beamColor);
                    r.SetPropertyBlock(_sunbeamMpb);
                }
            }
        }

        private float GetEffectiveNightFactor(float rawNightFactor, bool hasCycle)
        {
            if (!hasCycle)
            {
                return 0f;
            }

            if (preset == ZoneAtmospherePreset.SunkenReefArena)
            {
                // Keep a moodier twilight floor in the sea-temple Boss Arena while letting the full 24h cycle breathe.
                return Mathf.Clamp01(0.25f + rawNightFactor * 0.75f);
            }

            return rawNightFactor;
        }

        private void ApplyDayNightModulation(float effectiveNight, bool force)
        {
            if (!force && Mathf.Abs(effectiveNight - _lastAppliedNightFactor) < 0.002f)
            {
                return;
            }

            _lastAppliedNightFactor = effectiveNight;

            if (_runtimeBloom != null)
            {
                _runtimeBloom.intensity.value = _baseBloomIntensity + effectiveNight * 0.35f;
            }

            if (_runtimeVignette != null)
            {
                _runtimeVignette.intensity.value = _baseVignetteIntensity + effectiveNight * 0.10f;
            }

            for (int i = 0; i < _ambientEmissions.Count; i++)
            {
                AmbientEmissionEntry entry = _ambientEmissions[i];
                if (entry.System == null)
                {
                    continue;
                }

                ParticleSystem.EmissionModule emission = entry.System.emission;
                emission.rateOverTime = entry.BaseRate * Mathf.Lerp(1f, entry.NightRateMultiplier, effectiveNight);
            }
        }

        private void OnDestroy()
        {
            CleanupRuntimeObjects();
            _flickerLights.Clear();
            _applied = false;
        }

        /// <summary>
        /// Registers a Light for gentle zero-GC flickering in Update().
        /// Safe to call before or after ApplyImmediately().
        /// </summary>
        public void RegisterFlickerLight(Light light, float baseIntensity)
        {
            if (light == null)
            {
                return;
            }

            float safeBase = Mathf.Max(0.05f, baseIntensity);
            for (int i = 0; i < _flickerLights.Count; i++)
            {
                if (_flickerLights[i].Light == light)
                {
                    FlickerEntry existing = _flickerLights[i];
                    existing.BaseIntensity = safeBase;
                    _flickerLights[i] = existing;
                    return;
                }
            }

            int seed = light.GetInstanceID();
            float hash01 = Mathf.Abs((seed * 1103515245 + 12345) & 0x7FFF) / 32767f;
            float hash02 = Mathf.Abs((seed * 214013 + 2531011) & 0x7FFF) / 32767f;

            _flickerLights.Add(new FlickerEntry
            {
                Light = light,
                BaseIntensity = safeBase,
                Phase = hash01 * Mathf.PI * 2f,
                Speed = 2.6f + hash02 * 2.2f,
                Amplitude = 0.075f + hash01 * 0.035f
            });
        }

        /// <summary>
        /// Applies camera post-processing, global URP Volume profile, fog & ambient lighting,
        /// and (in PlayMode) procedural ambient particles, sunbeams, and point-light flicker discovery.
        /// Idempotent and safe in both EditMode and PlayMode.
        /// </summary>
        public void ApplyImmediately()
        {
            CleanupRuntimeObjects();
            _applied = true;

            ApplyCameraPostProcessing();
            ApplyFogAndAmbient();

            if (enablePostProcessing)
            {
                CreateRuntimeVolume();
            }

            if (Application.isPlaying)
            {
                // Discover baked point lights BEFORE DayNightCycleController scales them so BaseIntensity stays accurate.
                DiscoverScenePointLights();

                DayNightCycleController cycle = DayNightCycleController.EnsureInstance();
                WeatherController.EnsureInstance();
                if (cycle != null
                    && preset == ZoneAtmospherePreset.SunkenReefArena
                    && !cycle.externalTimeDriven
                    && Mathf.Abs(cycle.TimeOfDayHours - 10.5f) < 0.01f)
                {
                    // Start Sunken Reef Boss Arena with a moodier twilight feel while keeping the full Day/Night cycle live.
                    cycle.SetTimeOfDay(17.5f);
                }

                EnsureProceduralResources();

                if (enableAmbientParticles)
                {
                    SpawnAmbientParticles();
                }

                SpawnWeatherRainSystem();

                if (enableSunbeams && preset == ZoneAtmospherePreset.WhisperingForest)
                {
                    SpawnForestSunbeams();
                }

                if (cycle != null)
                {
                    float effectiveNight = GetEffectiveNightFactor(Mathf.Clamp01(cycle.NightFactor), hasCycle: true);
                    ApplyDayNightModulation(effectiveNight, force: true);
                }
            }
        }

        private void ApplyCameraPostProcessing()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                cam = FindFirstObjectByType<Camera>();
            }

            if (cam == null)
            {
                return;
            }

            UniversalAdditionalCameraData uacd = cam.GetUniversalAdditionalCameraData();
            if (uacd != null)
            {
                uacd.renderPostProcessing = enablePostProcessing;
            }
        }

        private void ApplyFogAndAmbient()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = AmbientMode.Trilight;

            switch (preset)
            {
                case ZoneAtmospherePreset.CoastalCrossing:
                    RenderSettings.fogColor = new Color(0.68f, 0.87f, 0.92f, 1f);
                    RenderSettings.fogStartDistance = 30f;
                    RenderSettings.fogEndDistance = 76f;
                    RenderSettings.ambientSkyColor = new Color(0.62f, 0.78f, 0.92f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.56f, 0.64f, 0.66f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.28f, 1f);
                    RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
                    break;

                case ZoneAtmospherePreset.CoastalVillage:
                    RenderSettings.fogColor = new Color(0.76f, 0.88f, 0.90f, 1f);
                    RenderSettings.fogStartDistance = 30f;
                    RenderSettings.fogEndDistance = 78f;
                    RenderSettings.ambientSkyColor = new Color(0.66f, 0.80f, 0.90f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.62f, 0.64f, 0.58f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.42f, 0.35f, 0.26f, 1f);
                    RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
                    break;

                case ZoneAtmospherePreset.WhisperingForest:
                    RenderSettings.fogColor = new Color(0.38f, 0.58f, 0.52f, 1f);
                    RenderSettings.fogStartDistance = 28f;
                    RenderSettings.fogEndDistance = 70f;
                    RenderSettings.ambientSkyColor = new Color(0.48f, 0.72f, 0.58f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.38f, 0.52f, 0.44f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.22f, 0.28f, 0.20f, 1f);
                    RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
                    break;

                case ZoneAtmospherePreset.SunkenReefArena:
                    RenderSettings.fogColor = new Color(0.09f, 0.24f, 0.34f, 1f);
                    RenderSettings.fogStartDistance = 26f;
                    RenderSettings.fogEndDistance = 66f;
                    RenderSettings.ambientSkyColor = new Color(0.22f, 0.48f, 0.62f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.16f, 0.34f, 0.46f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.09f, 0.16f, 0.24f, 1f);
                    RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
                    break;
            }

            _baseFogStart = RenderSettings.fogStartDistance;
            _baseFogEnd = RenderSettings.fogEndDistance;
            _baseFogDensity = 0.008f;
            _currentFogDensity = _baseFogDensity;
            _currentFogScale = 1f;
            RenderSettings.fogDensity = _baseFogDensity;
        }

        private void CreateRuntimeVolume()
        {
            GameObject volGo = new GameObject("RuntimeAtmosphereVolume");
            volGo.hideFlags = HideFlags.DontSave;
            volGo.transform.SetParent(transform, false);
            _runtimeObjects.Add(volGo);

            Volume volume = volGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;

            _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _runtimeProfile.name = "RuntimeAtmosphereProfile_" + preset;
            _runtimeProfile.hideFlags = HideFlags.DontSave;

            // 1. Bloom
            Bloom bloom = _runtimeProfile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.scatter.Override(0.65f);
            _baseBloomIntensity = GetBloomIntensity(preset);
            bloom.intensity.Override(_baseBloomIntensity);
            _runtimeBloom = bloom;

            // 2. ACES Tonemapping
            Tonemapping tonemapping = _runtimeProfile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            // 3. ColorAdjustments
            ColorAdjustments colorAdj = _runtimeProfile.Add<ColorAdjustments>(true);
            switch (preset)
            {
                case ZoneAtmospherePreset.CoastalCrossing:
                    _basePostExposure = 0.08f;
                    _baseColorFilter = new Color(1.00f, 0.96f, 0.89f, 1f);
                    colorAdj.postExposure.Override(_basePostExposure);
                    colorAdj.saturation.Override(12f);
                    colorAdj.colorFilter.Override(_baseColorFilter);
                    break;

                case ZoneAtmospherePreset.CoastalVillage:
                    _basePostExposure = 0.10f;
                    _baseColorFilter = new Color(1.00f, 0.94f, 0.85f, 1f);
                    colorAdj.postExposure.Override(_basePostExposure);
                    colorAdj.saturation.Override(14f);
                    colorAdj.colorFilter.Override(_baseColorFilter);
                    break;

                case ZoneAtmospherePreset.WhisperingForest:
                    _basePostExposure = 0.04f;
                    _baseColorFilter = new Color(0.93f, 1.00f, 0.90f, 1f);
                    colorAdj.postExposure.Override(_basePostExposure);
                    colorAdj.saturation.Override(16f);
                    colorAdj.colorFilter.Override(_baseColorFilter);
                    break;

                case ZoneAtmospherePreset.SunkenReefArena:
                    _basePostExposure = -0.04f;
                    _baseColorFilter = new Color(0.82f, 0.95f, 1.00f, 1f);
                    colorAdj.postExposure.Override(_basePostExposure);
                    colorAdj.saturation.Override(10f);
                    colorAdj.colorFilter.Override(_baseColorFilter);
                    break;
            }
            _runtimeColorAdjustments = colorAdj;

            // 4. Vignette
            Vignette vignette = _runtimeProfile.Add<Vignette>(true);
            vignette.smoothness.Override(0.45f);
            switch (preset)
            {
                case ZoneAtmospherePreset.CoastalCrossing:
                    _baseVignetteIntensity = 0.18f;
                    vignette.intensity.Override(_baseVignetteIntensity);
                    vignette.color.Override(new Color(0.06f, 0.14f, 0.22f, 1f));
                    break;

                case ZoneAtmospherePreset.CoastalVillage:
                    _baseVignetteIntensity = 0.20f;
                    vignette.intensity.Override(_baseVignetteIntensity);
                    vignette.color.Override(new Color(0.12f, 0.11f, 0.18f, 1f));
                    break;

                case ZoneAtmospherePreset.WhisperingForest:
                    _baseVignetteIntensity = 0.24f;
                    vignette.intensity.Override(_baseVignetteIntensity);
                    vignette.color.Override(new Color(0.04f, 0.14f, 0.10f, 1f));
                    break;

                case ZoneAtmospherePreset.SunkenReefArena:
                    _baseVignetteIntensity = 0.28f;
                    vignette.intensity.Override(_baseVignetteIntensity);
                    vignette.color.Override(new Color(0.02f, 0.08f, 0.16f, 1f));
                    break;
            }

            _runtimeVignette = vignette;
            volume.sharedProfile = _runtimeProfile;
        }

        private static float GetBloomIntensity(ZoneAtmospherePreset targetPreset)
        {
            switch (targetPreset)
            {
                case ZoneAtmospherePreset.WhisperingForest:
                    return 0.70f;
                case ZoneAtmospherePreset.SunkenReefArena:
                    return 0.95f;
                case ZoneAtmospherePreset.CoastalCrossing:
                case ZoneAtmospherePreset.CoastalVillage:
                default:
                    return 0.55f;
            }
        }

        private void DiscoverScenePointLights()
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l != null && l.type == LightType.Point)
                {
                    RegisterFlickerLight(l, l.intensity);
                }
            }
        }

        private void EnsureProceduralResources()
        {
            if (_glowTexture == null)
            {
                _glowTexture = BuildSoftGlowPixelTexture();
            }

            if (_particleAlphaMat == null)
            {
                _particleAlphaMat = CreateParticleMaterial(_glowTexture, additive: false);
            }

            if (_particleAdditiveMat == null)
            {
                _particleAdditiveMat = CreateParticleMaterial(_glowTexture, additive: true);
            }

            if (_rainStreakTexture == null)
            {
                _rainStreakTexture = BuildRainStreakPixelTexture();
            }

            if (_rainMat == null)
            {
                _rainMat = CreateParticleMaterial(_rainStreakTexture, additive: false);
            }

            if (_rainSplashTexture == null)
            {
                _rainSplashTexture = BuildRainSplashPixelTexture();
            }

            if (_rainSplashMat == null)
            {
                _rainSplashMat = CreateParticleMaterial(_rainSplashTexture, additive: false);
            }

            if (preset == ZoneAtmospherePreset.WhisperingForest && enableSunbeams)
            {
                if (_sunbeamTexture == null)
                {
                    _sunbeamTexture = BuildSunbeamPixelTexture();
                }

                if (_sunbeamMat == null)
                {
                    _sunbeamMat = CreateParticleMaterial(_sunbeamTexture, additive: true);
                    Color initBeam = new Color(0.96f, 1.00f, 0.76f, 0.16f);
                    _sunbeamMat.SetColor(BaseColorId, initBeam);
                    _sunbeamMat.SetColor(ColorId, initBeam);
                }

                if (_sunbeamQuadMesh == null)
                {
                    _sunbeamQuadMesh = BuildUnitQuadMesh();
                }

                if (_sunbeamMpb == null)
                {
                    _sunbeamMpb = new MaterialPropertyBlock();
                }
            }
        }

        private static Texture2D BuildSoftGlowPixelTexture()
        {
            const int size = 8;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = "AtmosphereGlow8x8",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            Color[] pixels = new Color[size * size];
            float center = (size - 1) * 0.5f;
            float maxDist = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) / maxDist;
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha;
                    // Crisp bright 2x2 pixel core
                    if (dist < 0.30f)
                    {
                        alpha = 1f;
                    }

                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildSunbeamPixelTexture()
        {
            const int width = 16;
            const int height = 32;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = "AtmosphereSunbeam16x32",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                // Smooth fade-out at top and bottom of shaft
                float verticalFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v * 2.4f))
                                   * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) * 2.2f));
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float edgeDist = Mathf.Abs(u - 0.5f) * 2f;
                    float horizFade = Mathf.Clamp01(1f - edgeDist);
                    horizFade = horizFade * horizFade;
                    // Subtle vertical ray striations
                    float streak = 0.85f + 0.15f * Mathf.Sin(u * Mathf.PI * 5f);
                    float a = Mathf.Clamp01(verticalFade * horizFade * streak);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Mesh BuildUnitQuadMesh()
        {
            Mesh mesh = new Mesh
            {
                name = "AtmosphereSunbeamQuad",
                hideFlags = HideFlags.DontSave
            };

            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateParticleMaterial(Texture2D texture, bool additive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material mat = new Material(shader)
            {
                name = additive ? "AtmosphereParticleAdditive" : "AtmosphereParticleAlpha",
                hideFlags = HideFlags.DontSave
            };

            mat.mainTexture = texture;
            if (mat.HasProperty(BaseMapId))
            {
                mat.SetTexture(BaseMapId, texture);
            }
            if (mat.HasProperty(BaseColorId))
            {
                mat.SetColor(BaseColorId, Color.white);
            }
            if (mat.HasProperty(ColorId))
            {
                mat.SetColor(ColorId, Color.white);
            }
            if (mat.HasProperty(SurfaceId))
            {
                mat.SetFloat(SurfaceId, 1f);
            }
            if (mat.HasProperty(BlendId))
            {
                mat.SetFloat(BlendId, additive ? 2f : 0f);
            }
            if (mat.HasProperty(SrcBlendId))
            {
                mat.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
            }
            if (mat.HasProperty(DstBlendId))
            {
                mat.SetInt(DstBlendId, (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            }
            if (mat.HasProperty(ZWriteId))
            {
                mat.SetFloat(ZWriteId, 0f);
            }
            if (mat.HasProperty(CullId))
            {
                mat.SetFloat(CullId, 0f);
            }

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + (additive ? 2 : 1);
            return mat;
        }

        private void SpawnAmbientParticles()
        {
            switch (preset)
            {
                case ZoneAtmospherePreset.CoastalCrossing:
                    // Warm sunlit pollen motes
                    CreateAmbientSystem(
                        "Fx_CrossingPollen",
                        new Vector3(0f, 2.2f, 0f),
                        new Vector3(16f, 3.6f, 26f),
                        maxParticles: 40,
                        rateOverTime: 7f,
                        minLifetime: 4.5f,
                        maxLifetime: 7.5f,
                        minSize: 0.12f,
                        maxSize: 0.22f,
                        colorA: new Color(1.00f, 0.94f, 0.68f, 0.72f),
                        colorB: new Color(1.00f, 0.86f, 0.50f, 0.58f),
                        velocity: new Vector3(0.30f, 0.14f, 0.18f),
                        noiseStrength: 0.28f,
                        additive: true);

                    // Sea-spray sparkles near water
                    CreateAmbientSystem(
                        "Fx_CrossingSeaSpray",
                        new Vector3(0f, 0.55f, 0f),
                        new Vector3(24f, 1.0f, 28f),
                        maxParticles: 32,
                        rateOverTime: 9f,
                        minLifetime: 1.4f,
                        maxLifetime: 2.6f,
                        minSize: 0.10f,
                        maxSize: 0.18f,
                        colorA: new Color(0.86f, 0.98f, 1.00f, 0.80f),
                        colorB: new Color(0.62f, 0.92f, 0.96f, 0.65f),
                        velocity: new Vector3(0.18f, 0.26f, 0.08f),
                        noiseStrength: 0.18f,
                        additive: true);
                    break;

                case ZoneAtmospherePreset.CoastalVillage:
                    // Golden afternoon dust motes
                    CreateAmbientSystem(
                        "Fx_VillageGoldenMotes",
                        new Vector3(0f, 2.4f, 0f),
                        new Vector3(24f, 4.2f, 22f),
                        maxParticles: 48,
                        rateOverTime: 8f,
                        minLifetime: 5.0f,
                        maxLifetime: 8.5f,
                        minSize: 0.11f,
                        maxSize: 0.22f,
                        colorA: new Color(1.00f, 0.91f, 0.60f, 0.70f),
                        colorB: new Color(1.00f, 0.80f, 0.45f, 0.55f),
                        velocity: new Vector3(0.24f, 0.10f, 0.15f),
                        noiseStrength: 0.25f,
                        additive: true);

                    // Soft drifting chimney smoke wisps
                    CreateAmbientSystem(
                        "Fx_VillageChimneySmoke",
                        new Vector3(-5.5f, 3.8f, 5.5f),
                        new Vector3(12f, 0.6f, 9f),
                        maxParticles: 24,
                        rateOverTime: 3.5f,
                        minLifetime: 4.5f,
                        maxLifetime: 7.0f,
                        minSize: 0.65f,
                        maxSize: 1.25f,
                        colorA: new Color(0.92f, 0.90f, 0.86f, 0.22f),
                        colorB: new Color(0.82f, 0.84f, 0.88f, 0.16f),
                        velocity: new Vector3(0.32f, 0.55f, 0.20f),
                        noiseStrength: 0.22f,
                        additive: false);

                    // Fountain sparkles at central plaza
                    CreateAmbientSystem(
                        "Fx_VillageFountainSparkles",
                        new Vector3(0f, 1.15f, 0f),
                        new Vector3(2.2f, 0.9f, 2.2f),
                        maxParticles: 24,
                        rateOverTime: 9f,
                        minLifetime: 1.0f,
                        maxLifetime: 2.0f,
                        minSize: 0.09f,
                        maxSize: 0.16f,
                        colorA: new Color(0.88f, 0.98f, 1.00f, 0.85f),
                        colorB: new Color(0.60f, 0.94f, 1.00f, 0.70f),
                        velocity: new Vector3(0.0f, 0.42f, 0.0f),
                        noiseStrength: 0.20f,
                        additive: true);
                    break;

                case ZoneAtmospherePreset.WhisperingForest:
                    // Glowing cyan-gold fireflies (boosted at night for magical forest atmosphere)
                    CreateAmbientSystem(
                        "Fx_ForestFireflies",
                        new Vector3(0f, 2.1f, 0f),
                        new Vector3(28f, 3.8f, 24f),
                        maxParticles: 72,
                        rateOverTime: 10f,
                        minLifetime: 4.5f,
                        maxLifetime: 8.0f,
                        minSize: 0.14f,
                        maxSize: 0.26f,
                        colorA: new Color(0.42f, 0.98f, 0.90f, 0.92f),
                        colorB: new Color(1.00f, 0.90f, 0.46f, 0.90f),
                        velocity: new Vector3(0.10f, 0.12f, 0.10f),
                        noiseStrength: 0.48f,
                        additive: true,
                        nightRateMultiplier: 1.65f);
                    break;

                case ZoneAtmospherePreset.SunkenReefArena:
                    // Rising bioluminescent cyan aether energy motes
                    CreateAmbientSystem(
                        "Fx_ReefAetherMotes",
                        new Vector3(0f, 1.4f, 0f),
                        new Vector3(22f, 2.6f, 20f),
                        maxParticles: 68,
                        rateOverTime: 11f,
                        minLifetime: 3.5f,
                        maxLifetime: 6.5f,
                        minSize: 0.14f,
                        maxSize: 0.28f,
                        colorA: new Color(0.28f, 0.96f, 1.00f, 0.92f),
                        colorB: new Color(0.14f, 0.72f, 0.92f, 0.82f),
                        velocity: new Vector3(0.06f, 0.55f, 0.06f),
                        noiseStrength: 0.35f,
                        additive: true,
                        nightRateMultiplier: 1.35f);

                    // Low drifting teal sea mist around the arena rim
                    CreateRimMistSystem("Fx_ReefSeaMist");
                    break;
            }
        }

        private void CreateAmbientSystem(
            string goName,
            Vector3 localPosition,
            Vector3 boxSize,
            int maxParticles,
            float rateOverTime,
            float minLifetime,
            float maxLifetime,
            float minSize,
            float maxSize,
            Color colorA,
            Color colorB,
            Vector3 velocity,
            float noiseStrength,
            bool additive,
            float nightRateMultiplier = 1f)
        {
            GameObject go = new GameObject(goName);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            _runtimeObjects.Add(go);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLifetime, maxLifetime);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rateOverTime;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(velocity.x - 0.12f, velocity.x + 0.12f);
            vel.y = new ParticleSystem.MinMaxCurve(velocity.y - 0.08f, velocity.y + 0.08f);
            vel.z = new ParticleSystem.MinMaxCurve(velocity.z - 0.12f, velocity.z + 0.12f);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.22f),
                    new GradientAlphaKey(1f, 0.78f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = fade;

            if (noiseStrength > 0.001f)
            {
                ParticleSystem.NoiseModule noise = ps.noise;
                noise.enabled = true;
                noise.strength = noiseStrength;
                noise.frequency = 0.35f;
                noise.scrollSpeed = 0.22f;
                noise.damping = true;
            }

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = additive ? _particleAdditiveMat : _particleAlphaMat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            if (Mathf.Abs(nightRateMultiplier - 1f) > 0.01f)
            {
                _ambientEmissions.Add(new AmbientEmissionEntry
                {
                    System = ps,
                    BaseRate = rateOverTime,
                    NightRateMultiplier = nightRateMultiplier
                });
            }
        }

        private void CreateRimMistSystem(string goName)
        {
            GameObject go = new GameObject(goName);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _runtimeObjects.Add(go);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 9.5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.16f, 0.56f, 0.64f, 0.20f),
                new Color(0.10f, 0.42f, 0.54f, 0.14f));

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 4.5f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 10.5f;
            shape.radiusThickness = 0.22f;

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            vel.y = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.28f),
                    new GradientAlphaKey(1f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = fade;

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = _particleAlphaMat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void SpawnForestSunbeams()
        {
            // 4 soft diagonal golden-emerald God Ray quads angled gently from upper-left.
            Vector3[] positions =
            {
                new Vector3(-6.2f, 4.4f,  3.2f),
                new Vector3(-0.8f, 4.6f, -2.0f),
                new Vector3( 5.4f, 4.3f,  2.4f),
                new Vector3( 1.2f, 4.5f,  7.2f)
            };

            Vector3[] scales =
            {
                new Vector3(3.2f, 10.5f, 1f),
                new Vector3(3.8f, 11.2f, 1f),
                new Vector3(3.0f, 10.0f, 1f),
                new Vector3(3.4f, 10.8f, 1f)
            };

            Quaternion beamRot = Quaternion.Euler(22f, -12f, -28f);

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject go = new GameObject("Fx_ForestSunbeam_" + i);
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(transform, false);
                go.transform.localPosition = positions[i];
                go.transform.localRotation = beamRot;
                go.transform.localScale = scales[i];
                _runtimeObjects.Add(go);

                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _sunbeamQuadMesh;

                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _sunbeamMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                _sunbeamRenderers.Add(mr);
            }
        }

        private void CleanupRuntimeObjects()
        {
            _sunbeamRenderers.Clear();
            _ambientEmissions.Clear();
            _runtimeBloom = null;
            _runtimeColorAdjustments = null;
            _runtimeVignette = null;
            _rainSystem = null;
            _rainTransform = null;
            _rainSplashSystem = null;
            _rainSplashTransform = null;
            _lastRainTintState = -1;
            _cachedMainCam = null;
            _lightningFlash = 0f;
            _lastAppliedNightFactor = -1f;

            for (int i = 0; i < _runtimeObjects.Count; i++)
            {
                DestroyRuntimeObject(_runtimeObjects[i]);
            }
            _runtimeObjects.Clear();

            DestroyRuntimeObject(_runtimeProfile);
            _runtimeProfile = null;

            DestroyRuntimeObject(_particleAlphaMat);
            _particleAlphaMat = null;

            DestroyRuntimeObject(_particleAdditiveMat);
            _particleAdditiveMat = null;

            DestroyRuntimeObject(_rainMat);
            _rainMat = null;

            DestroyRuntimeObject(_rainSplashMat);
            _rainSplashMat = null;

            DestroyRuntimeObject(_sunbeamMat);
            _sunbeamMat = null;

            DestroyRuntimeObject(_glowTexture);
            _glowTexture = null;

            DestroyRuntimeObject(_rainStreakTexture);
            _rainStreakTexture = null;

            DestroyRuntimeObject(_rainSplashTexture);
            _rainSplashTexture = null;

            DestroyRuntimeObject(_sunbeamTexture);
            _sunbeamTexture = null;

            DestroyRuntimeObject(_sunbeamQuadMesh);
            _sunbeamQuadMesh = null;
        }

        private static Texture2D BuildRainStreakPixelTexture()
        {
            const int width = 16;
            const int height = 24;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = "WeatherRainStreak16x24",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            Color[] pixels = new Color[width * height];
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            // Razor-thin 1px-wide crisp diagonal Stardew-style pixel raindrop (~15 deg top-right to bottom-left).
            // Bottom tip: bright pale ice-blue (#e6f6ff, alpha ~0.85) tapering gently up to soft sky-blue (#7eb8e8, alpha ~0.20).
            Color tipColor = new Color(0.902f, 0.965f, 1.000f, 0.85f);
            Color tailColor = new Color(0.494f, 0.722f, 0.910f, 0.20f);
            const int yMin = 2;
            const int yMax = 21;
            const float xBottom = 5f;
            const float xTop = 10f;

            for (int y = yMin; y <= yMax; y++)
            {
                float t = (float)(y - yMin) / (yMax - yMin);
                int px = Mathf.RoundToInt(Mathf.Lerp(xBottom, xTop, t));
                if (px >= 0 && px < width)
                {
                    pixels[y * width + px] = Color.Lerp(tipColor, tailColor, t);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildRainSplashPixelTexture()
        {
            const int size = 12;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = "WeatherRainSplash12x12",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            Color[] pixels = new Color[size * size];
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            // Crisp Stardew ground rain-splash crown: horizontal splash arc + 2 bouncing micro-droplets.
            Color bright = new Color(0.933f, 0.976f, 1.000f, 0.92f); // #eef9ff
            Color pale = new Color(0.800f, 0.925f, 1.000f, 0.78f);   // #ccecff
            Color soft = new Color(0.494f, 0.722f, 0.910f, 0.50f);   // #7eb8e8

            // Subtle contact shimmer base (y = 1)
            pixels[1 * size + 5] = soft;
            pixels[1 * size + 6] = soft;

            // Main horizontal splash arc (y = 2)
            pixels[2 * size + 4] = pale;
            pixels[2 * size + 5] = bright;
            pixels[2 * size + 6] = bright;
            pixels[2 * size + 7] = pale;

            // Upturned crown edges (y = 3)
            pixels[3 * size + 3] = soft;
            pixels[3 * size + 4] = pale;
            pixels[3 * size + 7] = pale;
            pixels[3 * size + 8] = soft;

            // 2 tiny bouncing micro-droplets (y = 5..6)
            pixels[5 * size + 2] = bright;
            pixels[6 * size + 3] = soft;
            pixels[5 * size + 9] = bright;
            pixels[6 * size + 8] = soft;

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private void SpawnWeatherRainSystem()
        {
            // 1. Delicate Stardew Diagonal Pixel Rain Streaks (Billboard, crisp 1px diagonal drops)
            GameObject streakGo = new GameObject("Fx_WeatherRainStreaks");
            streakGo.hideFlags = HideFlags.DontSave;
            streakGo.transform.SetParent(transform, false);
            streakGo.transform.localPosition = new Vector3(0f, 11.5f, 0f);
            _runtimeObjects.Add(streakGo);
            _rainTransform = streakGo.transform;

            ParticleSystem streakPs = streakGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule streakMain = streakPs.main;
            streakMain.loop = true;
            streakMain.playOnAwake = true;
            streakMain.prewarm = false;
            streakMain.maxParticles = 420;
            streakMain.simulationSpace = ParticleSystemSimulationSpace.World;
            streakMain.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 0.85f);
            streakMain.startSpeed = 0f;
            streakMain.startSize3D = true;
            streakMain.startSizeX = new ParticleSystem.MinMaxCurve(0.15f, 0.23f);
            streakMain.startSizeY = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
            streakMain.startSizeZ = 1f;
            streakMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.96f, 0.99f, 1.00f, 0.62f),
                new Color(0.84f, 0.94f, 1.00f, 0.42f));
            streakMain.gravityModifier = 0f;

            ParticleSystem.EmissionModule streakEmission = streakPs.emission;
            streakEmission.enabled = true;
            streakEmission.rateOverTime = 0f;

            ParticleSystem.ShapeModule streakShape = streakPs.shape;
            streakShape.enabled = true;
            streakShape.shapeType = ParticleSystemShapeType.Box;
            streakShape.scale = new Vector3(26f, 1.5f, 22f);

            ParticleSystem.VelocityOverLifetimeModule streakVel = streakPs.velocityOverLifetime;
            streakVel.enabled = true;
            streakVel.space = ParticleSystemSimulationSpace.World;
            streakVel.x = new ParticleSystem.MinMaxCurve(-4.2f, -3.2f);
            streakVel.y = new ParticleSystem.MinMaxCurve(-18.0f, -14.0f);
            streakVel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.2f);

            ParticleSystem.ColorOverLifetimeModule streakCol = streakPs.colorOverLifetime;
            streakCol.enabled = true;
            Gradient streakFade = new Gradient();
            streakFade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.08f),
                    new GradientAlphaKey(1f, 0.88f),
                    new GradientAlphaKey(0f, 1f)
                });
            streakCol.color = streakFade;

            ParticleSystemRenderer streakRenderer = streakGo.GetComponent<ParticleSystemRenderer>();
            streakRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            streakRenderer.sharedMaterial = _rainMat;
            streakRenderer.shadowCastingMode = ShadowCastingMode.Off;
            streakRenderer.receiveShadows = false;

            _rainSystem = streakPs;

            // 2. Stardew Ground Splash Ripples (snappy crisp 12x12 splash crowns near ground level)
            GameObject splashGo = new GameObject("Fx_WeatherRainSplashes");
            splashGo.hideFlags = HideFlags.DontSave;
            splashGo.transform.SetParent(transform, false);
            splashGo.transform.localPosition = new Vector3(0f, 0.13f, 0f);
            _runtimeObjects.Add(splashGo);
            _rainSplashTransform = splashGo.transform;

            ParticleSystem splashPs = splashGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule splashMain = splashPs.main;
            splashMain.loop = true;
            splashMain.playOnAwake = true;
            splashMain.prewarm = false;
            splashMain.maxParticles = 140;
            splashMain.simulationSpace = ParticleSystemSimulationSpace.World;
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.22f);
            splashMain.startSpeed = 0f;
            splashMain.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
            splashMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.99f, 1.00f, 0.55f),
                new Color(0.82f, 0.93f, 1.00f, 0.44f));
            splashMain.gravityModifier = 0f;

            ParticleSystem.EmissionModule splashEmission = splashPs.emission;
            splashEmission.enabled = true;
            splashEmission.rateOverTime = 0f;

            ParticleSystem.ShapeModule splashShape = splashPs.shape;
            splashShape.enabled = true;
            splashShape.shapeType = ParticleSystemShapeType.Box;
            splashShape.scale = new Vector3(24f, 0.10f, 20f);

            ParticleSystem.SizeOverLifetimeModule splashSize = splashPs.sizeOverLifetime;
            splashSize.enabled = true;
            AnimationCurve popCurve = new AnimationCurve(
                new Keyframe(0.0f, 0.60f),
                new Keyframe(0.4f, 1.15f),
                new Keyframe(1.0f, 0.40f));
            splashSize.size = new ParticleSystem.MinMaxCurve(1f, popCurve);

            ParticleSystem.ColorOverLifetimeModule splashCol = splashPs.colorOverLifetime;
            splashCol.enabled = true;
            Gradient splashFade = new Gradient();
            splashFade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(1.00f, 0.00f),
                    new GradientAlphaKey(0.95f, 0.35f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            splashCol.color = splashFade;

            ParticleSystemRenderer splashRenderer = splashGo.GetComponent<ParticleSystemRenderer>();
            splashRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            splashRenderer.sharedMaterial = _rainSplashMat;
            splashRenderer.shadowCastingMode = ShadowCastingMode.Off;
            splashRenderer.receiveShadows = false;

            _rainSplashSystem = splashPs;
            _lastRainTintState = -1;
        }

        private void UpdateWeatherAtmosphere(float dt, float effectiveNight)
        {
            WeatherController weather = WeatherController.Instance;
            WeatherKind kind = weather != null ? weather.CurrentWeather : WeatherKind.Clear;
            float rainIntensity = weather != null ? Mathf.Clamp01(weather.RainIntensity) : 0f;

            // 1. Update Stardew pixel rain streaks & ground splash ripples (zero-GC)
            if (_rainSystem != null || _rainSplashSystem != null)
            {
                if (_cachedMainCam == null)
                {
                    _cachedMainCam = Camera.main;
                }

                if (_cachedMainCam != null)
                {
                    Vector3 camPos = _cachedMainCam.transform.position;
                    if (_rainTransform != null)
                    {
                        _rainTransform.position = new Vector3(camPos.x + 1.5f, 11.5f, camPos.z + 7f);
                    }

                    if (_rainSplashTransform != null)
                    {
                        _rainSplashTransform.position = new Vector3(camPos.x, 0.13f, camPos.z + 7f);
                    }
                }

                bool raining = kind == WeatherKind.Rain || kind == WeatherKind.AetherStorm || rainIntensity > 0.25f;
                bool isStorm = kind == WeatherKind.AetherStorm;
                float rainFactor = Mathf.Clamp01(rainIntensity / 0.75f);

                float targetStreakRate = 0f;
                float targetSplashRate = 0f;
                if (raining)
                {
                    targetStreakRate = isStorm
                        ? Mathf.Lerp(170f, 240f, rainIntensity)
                        : 140f * rainFactor;
                    targetSplashRate = isStorm
                        ? Mathf.Lerp(58f, 85f, rainIntensity)
                        : 45f * rainFactor;
                }

                int desiredTintState = isStorm ? 1 : 0;
                bool tintChanged = desiredTintState != _lastRainTintState;

                if (_rainSystem != null)
                {
                    ParticleSystem.EmissionModule emission = _rainSystem.emission;
                    emission.rateOverTime = targetStreakRate;

                    if (tintChanged)
                    {
                        ParticleSystem.MainModule main = _rainSystem.main;
                        main.startColor = isStorm
                            ? new ParticleSystem.MinMaxGradient(
                                new Color(0.76f, 0.98f, 1.00f, 0.76f),
                                new Color(0.56f, 0.90f, 1.00f, 0.56f))
                            : new ParticleSystem.MinMaxGradient(
                                new Color(0.96f, 0.99f, 1.00f, 0.62f),
                                new Color(0.84f, 0.94f, 1.00f, 0.42f));
                    }
                }

                if (_rainSplashSystem != null)
                {
                    ParticleSystem.EmissionModule splashEmission = _rainSplashSystem.emission;
                    splashEmission.rateOverTime = targetSplashRate;

                    if (tintChanged)
                    {
                        ParticleSystem.MainModule splashMain = _rainSplashSystem.main;
                        splashMain.startColor = isStorm
                            ? new ParticleSystem.MinMaxGradient(
                                new Color(0.76f, 0.98f, 1.00f, 0.68f),
                                new Color(0.56f, 0.90f, 1.00f, 0.52f))
                            : new ParticleSystem.MinMaxGradient(
                                new Color(0.95f, 0.99f, 1.00f, 0.55f),
                                new Color(0.82f, 0.93f, 1.00f, 0.44f));
                    }
                }

                if (tintChanged)
                {
                    _lastRainTintState = desiredTintState;
                }
            }

            // 2. Smoothly modulate RenderSettings.fogDensity and linear fog distances
            float targetFogDensity;
            float targetFogScale;
            switch (kind)
            {
                case WeatherKind.CoastalFog:
                    targetFogDensity = _baseFogDensity * 3.2f;
                    targetFogScale = 0.58f;
                    break;
                case WeatherKind.Rain:
                    targetFogDensity = _baseFogDensity * 2.0f;
                    targetFogScale = 0.76f;
                    break;
                case WeatherKind.AetherStorm:
                    targetFogDensity = _baseFogDensity * 2.6f;
                    targetFogScale = 0.66f;
                    break;
                case WeatherKind.Clear:
                default:
                    targetFogDensity = _baseFogDensity;
                    targetFogScale = 1.0f;
                    break;
            }

            float fogT = 1f - Mathf.Exp(-1.8f * dt);
            _currentFogDensity = Mathf.Lerp(_currentFogDensity, targetFogDensity, fogT);
            _currentFogScale = Mathf.Lerp(_currentFogScale, targetFogScale, fogT);
            RenderSettings.fogDensity = _currentFogDensity;
            RenderSettings.fogStartDistance = _baseFogStart * _currentFogScale;
            RenderSettings.fogEndDistance = _baseFogEnd * _currentFogScale;

            // 3. Occasional subtle cyan-white lightning/aether flash in AetherStorm
            if (kind == WeatherKind.AetherStorm)
            {
                _lightningTimer -= dt;
                if (_lightningTimer <= 0f)
                {
                    _lightningFlash = 1f;
                    _lightningTimer = Mathf.Lerp(7.5f, 15.5f, NextWeatherFloat01());
                    TryPlayThunderSfx();
                }
            }

            if (_lightningFlash > 0.001f)
            {
                _lightningFlash = Mathf.MoveTowards(_lightningFlash, 0f, dt * 2.8f);
                float flashCurve = _lightningFlash * _lightningFlash;

                if (_runtimeBloom != null)
                {
                    _runtimeBloom.intensity.value = _baseBloomIntensity + effectiveNight * 0.35f + flashCurve * 0.85f;
                }

                if (_runtimeColorAdjustments != null)
                {
                    _runtimeColorAdjustments.postExposure.value = _basePostExposure + flashCurve * 0.65f;
                    _runtimeColorAdjustments.colorFilter.value = Color.Lerp(
                        _baseColorFilter,
                        new Color(0.84f, 0.98f, 1.00f, 1f),
                        flashCurve * 0.55f);
                }
            }
            else if (_runtimeColorAdjustments != null
                     && Mathf.Abs(_runtimeColorAdjustments.postExposure.value - _basePostExposure) > 0.001f)
            {
                _runtimeColorAdjustments.postExposure.value = _basePostExposure;
                _runtimeColorAdjustments.colorFilter.value = _baseColorFilter;
                if (_runtimeBloom != null)
                {
                    _runtimeBloom.intensity.value = _baseBloomIntensity + effectiveNight * 0.35f;
                }
            }
        }

        private float NextWeatherFloat01()
        {
            uint s = _weatherRng;
            if (s == 0u) s = 0x7F4A7C15u;
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            _weatherRng = s;
            return (s & 0xFFFFu) / 65535f;
        }

        private static void TryPlayThunderSfx()
        {
            if (!_audioBridgeResolved)
            {
                _audioBridgeResolved = true;
                Type managerType = Type.GetType("Aetherlands.Audio.CoastalAudioManager, Aetherlands.Audio");
                Type sfxKindType = Type.GetType("Aetherlands.Audio.SfxKind, Aetherlands.Audio");
                if (managerType != null && sfxKindType != null)
                {
                    _audioInstanceProp = managerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                    _audioPlaySfxMethod = managerType.GetMethod("PlaySfx", new[] { sfxKindType, typeof(float) });
                    if (Enum.IsDefined(sfxKindType, "Thunder"))
                    {
                        _thunderInvokeArgs = new object[] { Enum.Parse(sfxKindType, "Thunder"), 0.85f };
                    }
                }
            }

            if (_audioInstanceProp == null || _audioPlaySfxMethod == null || _thunderInvokeArgs == null)
            {
                return;
            }

            object manager = _audioInstanceProp.GetValue(null);
            if (manager != null)
            {
                _audioPlaySfxMethod.Invoke(manager, _thunderInvokeArgs);
            }
        }

        private static void DestroyRuntimeObject(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
