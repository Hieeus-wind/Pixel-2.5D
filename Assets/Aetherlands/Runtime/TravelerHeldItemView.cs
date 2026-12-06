using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherlands.Coast
{
    /// <summary>
    /// Displays the traveler's currently selected hotbar item in world space at their hand.
    /// Uses the same single-pass Aetherlands/TravelerSprite alpha-cutout shader (ZWrite On, ZTest LEqual)
    /// so the held item depth-sorts cleanly with both the traveler and surrounding 2.5D geometry.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TravelerHeldItemView : MonoBehaviour
    {
        private const string HeldItemChildName = "HeldItem";
        private const string LanternLightChildName = "AetherLanternLight";
        private const string AetherLanternItemId = "aether_lantern";
        private const float DefaultHandPixelsPerUnit = 26f;
        private const float LanternBaseRange = 7.5f;
        private const float LanternNightRange = 9.0f;
        private const float LanternBaseIntensity = 2.4f;
        private const float LanternNightIntensityBoost = 1.55f;

        private static readonly Color LanternWarmAmberColor = new Color(1.00f, 0.80f, 0.48f, 1f);
        private static readonly Color LanternAetherCyanColor = new Color(0.58f, 0.94f, 1.00f, 1f);

        // Exact rod-tip pixel in ItemPixelArt.PatternFishingRod (16x16, pivot (0.25, 0.25), PPU 26):
        // row 1 (tex y=14) ends rod shaft wood 'W' at x=12; row 2 (tex y=13) starts line 's' at x=13.
        public const float RodTipPixelX = 12.8f;
        public const float RodTipPixelY = 14.0f;

        // Matches Aetherlands.Fishing.FishingState enum values without adding an assembly dependency.
        private const int FishingStateIdle = 0;
        private const int FishingStateChargingCast = 1;
        private const int FishingStateCasting = 2;
        private const int FishingStateWaitingForBite = 3;
        private const int FishingStateHookedMinigame = 4;
        private const int FishingStateCaught = 5;
        private const int FishingStateEscaped = 6;

        private const float WhipDurationSeconds = 0.25f;

        private static readonly Quaternion YawBasis = Quaternion.Euler(0f, TravelerView.CameraYawDegrees, 0f);
        private static readonly Vector3 UprightScale = new Vector3(1f, TravelerView.UprightPitchScaleCompensation, 1f);

        private static Material s_sharedHeldItemMaterial;
        private static int s_sharedMaterialRefCount;

        [SerializeField] private TravelerView travelerView;

        private Transform _heldItemTransform;
        private SpriteRenderer _heldItemRenderer;
        private Light _lanternLight;
        private bool _isTool;
        private bool _isHoldingLantern;
        private bool _hasSprite;
        private bool _hasSharedMaterialRef;
        private float _bobPhase;
        private float _lanternFlickerSeed;

        // Zero-allocation fishing animation state.
        private int _fishingState;
        private float _fishingStateTimer;
        private float _castPower;
        private float _releaseChargePower;
        private bool _isReelHeld;
        private bool _isBiteCueActive;
        private float _fishPullTension;
        private Vector3 _castDirection;

        // Smoothed animation channels so transitions between charge/whip/wait/reel/idle feel crisp.
        private float _smoothedAnimAngle;
        private float _smoothedForwardOffset;
        private float _smoothedLiftOffset;
        private int _lastPoseFrame = -1;

        public bool HasHeldItem => _hasSprite;
        public bool IsHoldingTool => _hasSprite && _isTool;
        public bool IsHoldingAetherLantern => _hasSprite && _isHoldingLantern;

        private void Awake()
        {
            _lanternFlickerSeed = (GetInstanceID() & 0xFF) * 0.37f;
            CacheReferences();
            EnsureHeldItemRenderer();
            ApplyRendererVisibility();
        }

        private void OnEnable()
        {
            CacheReferences();
            EnsureHeldItemRenderer();
            ApplyRendererVisibility();
            if (_hasSprite)
            {
                UpdateHandPose(0f);
            }
        }

        private void OnDisable()
        {
            if (_lanternLight != null)
            {
                _lanternLight.enabled = false;
            }
        }

        private void OnDestroy()
        {
            ReleaseSharedMaterial();
        }

        /// <summary>
        /// Sets the world-space held item sprite. Passing null hides the held item renderer.
        /// Automatically activates the handheld Aether Lantern URP Point Light when holding "aether_lantern".
        /// </summary>
        public void SetHeldItem(Sprite sprite, bool isTool)
        {
            bool isLantern = sprite != null
                && !string.IsNullOrEmpty(sprite.name)
                && sprite.name.IndexOf(AetherLanternItemId, StringComparison.OrdinalIgnoreCase) >= 0;
            SetHeldItemInternal(sprite, isTool, isLantern);
        }

        /// <summary>
        /// Sets the world-space held item sprite with an explicit canonical item ID.
        /// </summary>
        public void SetHeldItem(Sprite sprite, bool isTool, string itemId)
        {
            bool isLantern = sprite != null
                && string.Equals(itemId, AetherLanternItemId, StringComparison.Ordinal);
            SetHeldItemInternal(sprite, isTool, isLantern);
        }

        private void SetHeldItemInternal(Sprite sprite, bool isTool, bool isLantern)
        {
            CacheReferences();
            EnsureHeldItemRenderer();

            _isTool = isTool;
            _hasSprite = sprite != null;
            _isHoldingLantern = _hasSprite && isLantern;

            if (_heldItemRenderer != null)
            {
                _heldItemRenderer.sprite = sprite;
                _heldItemRenderer.enabled = _hasSprite;
            }

            if (_isHoldingLantern)
            {
                EnsureLanternLight();
            }

            UpdateLanternLightState();

            if (!_isTool)
            {
                _fishingState = FishingStateIdle;
                _smoothedAnimAngle = 0f;
                _smoothedForwardOffset = 0f;
                _smoothedLiftOffset = 0f;
            }

            if (_hasSprite)
            {
                UpdateHandPose(0f);
            }
        }

        /// <summary>
        /// Drives procedural fishing rod animations (wind-up, whip swing, bite twitch, Stardew-style
        /// reeling & fish-pull tugging, catch celebration, and escape recoil) using plain primitives
        /// so Aetherlands.Coast stays decoupled from Aetherlands.Fishing.
        /// </summary>
        public void SetFishingAnimation(
            int state,
            float castPower,
            bool isReelHeld,
            bool isBiteCueActive,
            float fishPullTension,
            Vector3 castDirection)
        {
            if (state != _fishingState)
            {
                if (_fishingState == FishingStateChargingCast && state == FishingStateCasting)
                {
                    _releaseChargePower = Mathf.Clamp01(_castPower);
                }
                else if (state == FishingStateCasting)
                {
                    _releaseChargePower = 0.65f;
                }

                _fishingState = state;
                _fishingStateTimer = 0f;
            }

            _castPower = Mathf.Clamp01(castPower);
            _isReelHeld = isReelHeld;
            _isBiteCueActive = isBiteCueActive;
            _fishPullTension = Mathf.Clamp01(fishPullTension);
            if (castDirection.sqrMagnitude > 0.0001f)
            {
                _castDirection = castDirection;
            }
        }

        /// <summary>
        /// Immediately updates the held item transform for the current frame so callers such as
        /// FishingController can query TryGetRodTipWorldPosition with zero 1-frame lag.
        /// </summary>
        public void SyncPoseImmediate(float deltaTime)
        {
            if (!_hasSprite || _heldItemRenderer == null || !_heldItemRenderer.enabled)
            {
                return;
            }

            int frame = Time.frameCount;
            if (_lastPoseFrame == frame)
            {
                UpdateHandPose(0f);
                return;
            }

            _lastPoseFrame = frame;
            UpdateHandPose(deltaTime);
        }

        /// <summary>
        /// Computes the exact world-space position of the fishing rod's tip pixel, accounting for
        /// sprite pivot, PPU, flipX, facing direction, walk bob, and all active fishing animations.
        /// </summary>
        public bool TryGetRodTipWorldPosition(out Vector3 worldTip)
        {
            if (!_hasSprite || !_isTool || _heldItemRenderer == null || _heldItemTransform == null || _heldItemRenderer.sprite == null)
            {
                worldTip = Vector3.zero;
                return false;
            }

            Sprite sprite = _heldItemRenderer.sprite;
            float ppu = sprite.pixelsPerUnit > 0f ? sprite.pixelsPerUnit : DefaultHandPixelsPerUnit;
            Vector2 pivotPx = sprite.pivot;
            float localX = (RodTipPixelX - pivotPx.x) / ppu;
            float localY = (RodTipPixelY - pivotPx.y) / ppu;
            if (_heldItemRenderer.flipX)
            {
                localX = -localX;
            }

            worldTip = _heldItemTransform.TransformPoint(new Vector3(localX, localY, 0f));
            return true;
        }

        private void LateUpdate()
        {
            if (!_hasSprite || _heldItemRenderer == null || !_heldItemRenderer.enabled)
            {
                if (_lanternLight != null && _lanternLight.enabled)
                {
                    _lanternLight.enabled = false;
                }
                return;
            }

            UpdateLanternLightState();

            int frame = Time.frameCount;
            if (_lastPoseFrame == frame)
            {
                return;
            }

            _lastPoseFrame = frame;
            UpdateHandPose(Time.deltaTime);
        }

        private void UpdateHandPose(float deltaTime)
        {
            if (_heldItemTransform == null || _heldItemRenderer == null)
            {
                return;
            }

            if (travelerView == null)
            {
                CacheReferences();
            }

            bool isActivelyFishing = _isTool && _fishingState != FishingStateIdle;
            if (isActivelyFishing && deltaTime > 0f)
            {
                _fishingStateTimer += deltaTime;
            }

            int facing;
            if (isActivelyFishing && _castDirection.sqrMagnitude > 0.0001f)
            {
                facing = TravelerView.FacingFromWorldDirection(_castDirection);
            }
            else
            {
                facing = travelerView != null ? travelerView.CurrentFacing : 0;
            }

            bool moving = !isActivelyFishing && travelerView != null && travelerView.IsMoving;

            float bobY;
            float bobRoll;
            if (isActivelyFishing)
            {
                _bobPhase = 0f;
                bobY = 0f;
                bobRoll = 0f;
            }
            else if (moving)
            {
                _bobPhase += deltaTime * 11f;
                float s = Mathf.Sin(_bobPhase);
                bobY = s * 0.026f;
                bobRoll = s * (_isTool ? 4.5f : 3f);
            }
            else
            {
                _bobPhase = 0f;
                bobY = Mathf.Sin(Time.time * 2.1f) * 0.007f;
                bobRoll = 0f;
            }

            float hx;
            float hy;
            float hz;
            float basePitchX;
            float baseRollZ;
            bool flipX;

            switch (facing)
            {
                case 1: // North (+Z, away from camera) — handle behind back, rod angled up & away toward +Z
                    hx = 0.16f;
                    hy = 0.56f + bobY;
                    hz = 0.05f;
                    basePitchX = _isTool ? 22f : 8f;
                    baseRollZ = (_isTool ? 24f : 4f) + bobRoll;
                    flipX = false;
                    break;

                case 2: // East (+X, right) — extended right, unflipped
                    hx = 0.26f;
                    hy = 0.54f + bobY;
                    hz = -0.025f;
                    basePitchX = 0f;
                    baseRollZ = (_isTool ? -20f : -8f) + bobRoll;
                    flipX = false;
                    break;

                case 3: // West (-X, left) — extended left, horizontally mirrored
                    hx = -0.26f;
                    hy = 0.54f + bobY;
                    hz = -0.025f;
                    basePitchX = 0f;
                    baseRollZ = (_isTool ? 20f : 8f) - bobRoll;
                    flipX = true;
                    break;

                default: // 0: South (-Z, toward camera) — held in front, angled downward-forward toward -Z
                    hx = 0.20f;
                    hy = 0.49f + bobY;
                    hz = -0.055f;
                    basePitchX = _isTool ? -18f : -6f;
                    baseRollZ = (_isTool ? -30f : -6f) + bobRoll;
                    flipX = false;
                    break;
            }

            float pitchX = basePitchX;
            float rollZ = baseRollZ;

            if (_isTool)
            {
                EvaluateFishingAnimation(
                    deltaTime,
                    out float animAngle,
                    out float animForwardOffset,
                    out float animLiftOffset);

                hy += animLiftOffset;

                switch (facing)
                {
                    case 2: // East (+X): negative animAngle pulls back over shoulder (+Z roll), positive whips forward (-Z roll)
                        rollZ -= animAngle;
                        hx += animForwardOffset;
                        break;

                    case 3: // West (-X): mirrored
                        rollZ += animAngle;
                        hx -= animForwardOffset;
                        break;

                    case 1: // North (+Z): positive animAngle whips forward (+pitchX, +Z), negative pulls back (-pitchX, -Z)
                        pitchX += animAngle * 0.48f;
                        rollZ -= animAngle * 0.30f;
                        hz += animForwardOffset;
                        break;

                    default: // 0: South (-Z): positive animAngle whips forward toward camera (-pitchX, -Z), negative pulls back (+pitchX, +Z)
                        pitchX -= animAngle * 0.48f;
                        rollZ -= animAngle * 0.52f;
                        hz -= animForwardOffset;
                        break;
                }
            }

            Vector3 planeOffset = new Vector3(hx, hy * TravelerView.UprightPitchScaleCompensation, hz);
            _heldItemTransform.localPosition = YawBasis * planeOffset;
            _heldItemTransform.localRotation = YawBasis * Quaternion.Euler(pitchX, 0f, rollZ);
            Vector3 handScale = UprightScale;
            if (flipX)
            {
                handScale.x = -handScale.x;
            }
            _heldItemTransform.localScale = handScale;
            _heldItemRenderer.flipX = false;
        }

        private void EvaluateFishingAnimation(
            float deltaTime,
            out float animAngle,
            out float forwardOffset,
            out float liftOffset)
        {
            float targetAngle = 0f;
            float targetForward = 0f;
            float targetLift = 0f;
            float jitterAngle = 0f;
            float jitterLift = 0f;
            float smoothRate = 16f;
            float now = Time.time;

            switch (_fishingState)
            {
                case FishingStateChargingCast:
                {
                    float p = _castPower;
                    targetAngle = Mathf.Lerp(-55f, -102f, p);
                    targetForward = -Mathf.Lerp(0.03f, 0.085f, p);
                    targetLift = Mathf.Lerp(0.03f, 0.085f, p);
                    smoothRate = 22f;

                    if (p > 0.7f)
                    {
                        float q = (p - 0.7f) / 0.3f;
                        jitterAngle = Mathf.Sin(now * 50f) * (3.2f * q);
                        jitterLift = Mathf.Cos(now * 56f) * (0.008f * q);
                    }
                    break;
                }

                case FishingStateCasting:
                {
                    float u = Mathf.Clamp01(_fishingStateTimer / WhipDurationSeconds);
                    float startAngle = Mathf.Lerp(-55f, -102f, _releaseChargePower);
                    if (u < 0.42f)
                    {
                        // Fast, snappy forward whip swing.
                        float k = u / 0.42f;
                        float eased = 1f - (1f - k) * (1f - k) * (1f - k);
                        targetAngle = Mathf.Lerp(startAngle, 46f, eased);
                        targetForward = Mathf.Lerp(-0.07f, 0.065f, eased);
                        targetLift = Mathf.Lerp(0.07f, -0.01f, eased);
                    }
                    else
                    {
                        // Crisp overshoot & settle into forward hold.
                        float k = (u - 0.42f) / 0.58f;
                        float settle = 1f - (1f - k) * (1f - k);
                        float overshootWave = Mathf.Sin(k * Mathf.PI) * 5.5f * (1f - k);
                        targetAngle = Mathf.Lerp(46f, 12f, settle) - overshootWave;
                        targetForward = Mathf.Lerp(0.065f, 0.025f, settle);
                        targetLift = Mathf.Lerp(-0.01f, 0f, settle);
                    }

                    smoothRate = 48f;
                    break;
                }

                case FishingStateWaitingForBite:
                {
                    targetAngle = 12f + Mathf.Sin(now * 2.2f) * 2.4f;
                    targetForward = 0.025f;
                    targetLift = Mathf.Sin(now * 2.2f) * 0.006f;
                    smoothRate = 18f;

                    if (_isBiteCueActive)
                    {
                        // Sharp hook-bite tug dip + rapid jitter!
                        targetAngle += 18f;
                        targetForward += 0.025f;
                        targetLift -= 0.024f;
                        jitterAngle = Mathf.Sin(now * 44f) * 6.5f;
                        jitterLift = Mathf.Cos(now * 48f) * 0.012f;
                        smoothRate = 36f;
                    }
                    break;
                }

                case FishingStateHookedMinigame:
                {
                    float tension = _fishPullTension;
                    if (_isReelHeld)
                    {
                        // Active Stardew-style reeling: rhythmic upward/back pull at ~5.5 Hz.
                        float reelWave = Mathf.Sin(now * 34.5575f); // 5.5 Hz * 2*PI
                        targetAngle = -42f + reelWave * 10f;
                        targetForward = -0.045f + reelWave * 0.012f;
                        targetLift = 0.042f + reelWave * 0.016f;
                        jitterAngle = Mathf.Sin(now * 42f) * (3.2f * tension);
                        smoothRate = 28f;
                    }
                    else
                    {
                        // Fish fighting / off-bar: sharp downward yanks toward water + strain tremble.
                        float yankPulse = Mathf.Sin(now * 17.5f) * Mathf.Cos(now * 7.3f);
                        targetAngle = 22f + tension * 12f + yankPulse * (7.5f + 6.5f * tension);
                        targetForward = 0.042f + tension * 0.02f;
                        targetLift = -0.024f - tension * 0.012f;
                        jitterAngle = Mathf.Sin(now * 46f) * (2.5f + 3.5f * tension);
                        jitterLift = Mathf.Cos(now * 52f) * (0.006f + 0.006f * tension);
                        smoothRate = 32f;
                    }
                    break;
                }

                case FishingStateCaught:
                {
                    float bounce = Mathf.Exp(-_fishingStateTimer * 6f) * Mathf.Sin(_fishingStateTimer * 24f) * 9f;
                    targetAngle = -50f + bounce;
                    targetForward = -0.02f;
                    targetLift = 0.075f;
                    smoothRate = 24f;
                    break;
                }

                case FishingStateEscaped:
                {
                    float decay = Mathf.Exp(-_fishingStateTimer * 7f);
                    targetAngle = -14f * decay;
                    targetForward = -0.02f * decay;
                    targetLift = 0.015f * decay;
                    smoothRate = 20f;
                    break;
                }

                default: // Idle
                    targetAngle = 0f;
                    targetForward = 0f;
                    targetLift = 0f;
                    smoothRate = 16f;
                    break;
            }

            if (deltaTime > 0f)
            {
                float blend = 1f - Mathf.Exp(-smoothRate * deltaTime);
                _smoothedAnimAngle = Mathf.Lerp(_smoothedAnimAngle, targetAngle, blend);
                _smoothedForwardOffset = Mathf.Lerp(_smoothedForwardOffset, targetForward, blend);
                _smoothedLiftOffset = Mathf.Lerp(_smoothedLiftOffset, targetLift, blend);
            }
            else if (_fishingState == FishingStateIdle)
            {
                _smoothedAnimAngle = 0f;
                _smoothedForwardOffset = 0f;
                _smoothedLiftOffset = 0f;
            }

            animAngle = _smoothedAnimAngle + jitterAngle;
            forwardOffset = _smoothedForwardOffset;
            liftOffset = _smoothedLiftOffset + jitterLift;
        }

        private void CacheReferences()
        {
            if (travelerView == null)
            {
                travelerView = GetComponent<TravelerView>();
                if (travelerView == null)
                {
                    travelerView = GetComponentInParent<TravelerView>();
                }
                if (travelerView == null)
                {
                    travelerView = GetComponentInChildren<TravelerView>();
                }
            }
        }

        private void EnsureHeldItemRenderer()
        {
            if (_heldItemRenderer == null)
            {
                Transform existing = transform.Find(HeldItemChildName);
                GameObject childGo;
                if (existing != null)
                {
                    childGo = existing.gameObject;
                }
                else
                {
                    childGo = new GameObject(HeldItemChildName);
                    childGo.transform.SetParent(transform, false);
                }

                _heldItemTransform = childGo.transform;
                _heldItemRenderer = childGo.GetComponent<SpriteRenderer>();
                if (_heldItemRenderer == null)
                {
                    _heldItemRenderer = childGo.AddComponent<SpriteRenderer>();
                }

                _heldItemRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _heldItemRenderer.receiveShadows = false;
            }

            Material mat = AcquireSharedMaterial();
            if (mat != null && _heldItemRenderer.sharedMaterial != mat)
            {
                _heldItemRenderer.sharedMaterial = mat;
            }
        }

        private void ApplyRendererVisibility()
        {
            if (_heldItemRenderer != null)
            {
                _heldItemRenderer.enabled = _hasSprite;
            }

            UpdateLanternLightState();
        }

        private void EnsureLanternLight()
        {
            if (_lanternLight != null || _heldItemTransform == null)
            {
                return;
            }

            Transform existing = _heldItemTransform.Find(LanternLightChildName);
            GameObject lightGo;
            if (existing != null)
            {
                lightGo = existing.gameObject;
            }
            else
            {
                lightGo = new GameObject(LanternLightChildName);
                lightGo.transform.SetParent(_heldItemTransform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.14f, -0.05f);
            }

            _lanternLight = lightGo.GetComponent<Light>();
            if (_lanternLight == null)
            {
                _lanternLight = lightGo.AddComponent<Light>();
            }

            _lanternLight.type = LightType.Point;
            _lanternLight.range = LanternBaseRange;
            _lanternLight.intensity = LanternBaseIntensity;
            _lanternLight.color = Color.Lerp(LanternWarmAmberColor, LanternAetherCyanColor, 0.25f);
            _lanternLight.shadows = LightShadows.None;
            _lanternLight.renderMode = LightRenderMode.Auto;
            _lanternLight.enabled = false;
        }

        private void UpdateLanternLightState()
        {
            bool isDowned = travelerView != null && travelerView.IsDownedVisual;
            bool shouldGlow = isActiveAndEnabled
                && _hasSprite
                && _isHoldingLantern
                && !isDowned
                && _heldItemRenderer != null
                && _heldItemRenderer.enabled
                && _heldItemTransform != null
                && _heldItemTransform.gameObject.activeInHierarchy;

            if (!shouldGlow)
            {
                if (_lanternLight != null && _lanternLight.enabled)
                {
                    _lanternLight.enabled = false;
                }
                return;
            }

            if (_lanternLight == null)
            {
                EnsureLanternLight();
                if (_lanternLight == null)
                {
                    return;
                }
            }

            if (!_lanternLight.enabled)
            {
                _lanternLight.enabled = true;
            }

            float nightFactor = DayNightCycleController.Instance != null
                ? DayNightCycleController.Instance.NightFactor
                : 0f;
            float nightNorm = nightFactor > 0.1f
                ? Mathf.Clamp01((nightFactor - 0.1f) / 0.9f)
                : 0f;

            float t = Time.time + _lanternFlickerSeed;
            float flicker = 1f + Mathf.Sin(t * 5.7f) * 0.055f + Mathf.Sin(t * 13.1f) * 0.030f;
            float nightBoost = Mathf.Lerp(1.0f, LanternNightIntensityBoost, nightNorm);

            _lanternLight.intensity = LanternBaseIntensity * nightBoost * flicker;
            _lanternLight.range = Mathf.Lerp(LanternBaseRange, LanternNightRange, nightNorm);

            float cyanBlend = 0.22f + 0.08f * Mathf.Sin(t * 2.9f) + nightNorm * 0.06f;
            _lanternLight.color = Color.Lerp(LanternWarmAmberColor, LanternAetherCyanColor, cyanBlend);
        }

        private Material AcquireSharedMaterial()
        {
            if (s_sharedHeldItemMaterial == null)
            {
                Shader shader = Shader.Find(TravelerView.TravelerShaderName);
                if (shader == null)
                {
                    return null;
                }

                s_sharedHeldItemMaterial = new Material(shader)
                {
                    name = "Aetherlands_HeldItemSprite_Shared",
                    hideFlags = HideFlags.DontSave
                };
                s_sharedMaterialRefCount = 0;
            }

            if (!_hasSharedMaterialRef)
            {
                s_sharedMaterialRefCount++;
                _hasSharedMaterialRef = true;
            }

            return s_sharedHeldItemMaterial;
        }

        private void ReleaseSharedMaterial()
        {
            if (!_hasSharedMaterialRef)
            {
                return;
            }

            _hasSharedMaterialRef = false;
            s_sharedMaterialRefCount = Mathf.Max(0, s_sharedMaterialRefCount - 1);

            if (s_sharedMaterialRefCount == 0 && s_sharedHeldItemMaterial != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(s_sharedHeldItemMaterial);
                }
                else
                {
                    DestroyImmediate(s_sharedHeldItemMaterial);
                }

                s_sharedHeldItemMaterial = null;
            }
        }
    }
}
