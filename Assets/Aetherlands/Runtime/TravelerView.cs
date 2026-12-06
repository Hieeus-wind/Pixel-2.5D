using Aetherlands.Character;
using UnityEngine;

namespace Aetherlands.Coast
{
    public sealed class TravelerView : MonoBehaviour
    {
        public const string TravelerShaderName = "Aetherlands/TravelerSprite";
        public const float CameraPitchDegrees = 37f;
        public const float CameraYawDegrees = -9f;
        public static readonly float UprightPitchScaleCompensation = 1f / Mathf.Cos(CameraPitchDegrees * Mathf.Deg2Rad);

        public const float CollapseDurationSeconds = 0.35f;
        public const float ReviveDurationSeconds = 0.65f;
        private const float CollapseRollDegrees = 85f;
        private const float ResetBlendDurationSeconds = 0.20f;
        private const string HeldItemChildName = "HeldItem";

        private static readonly Color DownedTintLow = new Color(0.52f, 0.56f, 0.65f, 1f);
        private static readonly Color DownedTintHigh = new Color(0.66f, 0.70f, 0.78f, 1f);
        private static readonly Color ReviveFlashTint = new Color(1.25f, 1.16f, 0.82f, 1f);

        static Material sharedTravelerMaterial;
        static int sharedMaterialRefCount;

        public SpriteRenderer portrait;
        public Sprite[] frames;

        int direction;
        float stride;
        bool isMoving;
        bool hasSharedMaterialRef;

        // Zero-GC procedural Death/Downed & Revive animation state
        float collapseTimer;
        float downedPulseTime;
        float collapseRollSign = -1f;
        float currentRollDegrees;
        bool isResettingFromDowned;
        float resetTimer;
        float resetStartRoll;
        bool isReviving;
        float reviveTimer;
        float reviveStartRoll;
        bool visualAnimActive;
        Transform cachedHeldItemChild;
        bool hidHeldItemForDowned;

        /// <summary>0 = South, 1 = North, 2 = East, 3 = West.</summary>
        public int CurrentFacing => direction;
        public bool IsMoving => isMoving;
        public float CurrentStride => stride;
        public bool IsDownedVisual { get; private set; }

        /// <summary>
        /// Converts a world-space XZ direction into the 4-way facing index
        /// (0 = South/-Z, 1 = North/+Z, 2 = East/+X, 3 = West/-X).
        /// </summary>
        public static int FacingFromWorldDirection(Vector3 worldDirection)
        {
            if (Mathf.Abs(worldDirection.x) > Mathf.Abs(worldDirection.z))
            {
                return worldDirection.x > 0f ? 2 : 3;
            }

            return worldDirection.z > 0f ? 1 : 0;
        }

        /// <summary>
        /// Converts a 4-way facing index (0 = South, 1 = North, 2 = East, 3 = West)
        /// into a unit world-space XZ direction vector.
        /// </summary>
        public static Vector3 WorldDirectionFromFacing(int facing)
        {
            switch (facing)
            {
                case 1: return Vector3.forward;
                case 2: return Vector3.right;
                case 3: return Vector3.left;
                default: return Vector3.back;
            }
        }

        /// <summary>
        /// Explicitly sets the traveler's 4-way facing direction (0 = South, 1 = North, 2 = East, 3 = West)
        /// and refreshes the idle frame when not walking.
        /// </summary>
        public void SetFacing(int newFacing)
        {
            int clamped = newFacing >= 0 && newFacing <= 3 ? newFacing : 0;
            if (direction == clamped && portrait != null && portrait.sprite != null)
            {
                return;
            }

            direction = clamped;
            if (!isMoving && portrait != null && frames != null && frames.Length > 0)
            {
                int frameIndex = direction * 3;
                if (frameIndex >= 0 && frameIndex < frames.Length)
                {
                    portrait.sprite = frames[frameIndex];
                }
            }
        }

        void Awake()
        {
            ApplyTravelerMaterial();
            ApplyDepthBillboardAlignment();
        }

        void OnEnable()
        {
            ApplyTravelerMaterial();
            if (!visualAnimActive)
            {
                ApplyDepthBillboardAlignment();
            }
        }

        void OnDestroy()
        {
            RestoreHeldItemVisibility();
            ReleaseTravelerMaterial();
        }

        /// <summary>
        /// Enters or exits the procedural Downed/Death visual state (works with both default
        /// and custom Stardew CharacterAppearanceData sprites, zero per-frame allocations).
        /// </summary>
        public void SetDownedState(bool downed)
        {
            if (downed)
            {
                if (IsDownedVisual)
                {
                    return;
                }

                IsDownedVisual = true;
                isReviving = false;
                isResettingFromDowned = false;
                collapseTimer = 0f;
                downedPulseTime = 0f;
                collapseRollSign = direction == 3 ? 1f : -1f;
                visualAnimActive = true;
                isMoving = false;
                stride = 0f;

                if (portrait != null && frames != null && frames.Length > 0)
                {
                    int clampedDir = direction >= 0 && direction <= 3 ? direction : 0;
                    int idleIndex = clampedDir * 3;
                    if (idleIndex >= 0 && idleIndex < frames.Length)
                    {
                        portrait.sprite = frames[idleIndex];
                    }
                }

                HideHeldItemForDowned();
                ApplyDownedVisual(0f);
                return;
            }

            if (!IsDownedVisual && !isResettingFromDowned && !isReviving)
            {
                RestoreHeldItemVisibility();
                return;
            }

            IsDownedVisual = false;
            RestoreHeldItemVisibility();

            if (!isReviving)
            {
                if (Mathf.Abs(currentRollDegrees) > 0.5f)
                {
                    isResettingFromDowned = true;
                    resetTimer = 0f;
                    resetStartRoll = currentRollDegrees;
                    visualAnimActive = true;
                }
                else
                {
                    ClearVisualAnimToUpright();
                }
            }
        }

        /// <summary>
        /// Plays a celebratory 0.65s stand-up, upward hop/squash-stretch bounce, and golden-white
        /// flash tint easing cleanly back to the upright 2.5D billboard alignment.
        /// </summary>
        public void PlayReviveAnimation()
        {
            if (isReviving && reviveTimer < 0.10f)
            {
                return;
            }

            bool wasDowned = IsDownedVisual || isResettingFromDowned || Mathf.Abs(currentRollDegrees) > 1f;
            IsDownedVisual = false;
            isResettingFromDowned = false;
            RestoreHeldItemVisibility();

            isReviving = true;
            reviveTimer = 0f;
            reviveStartRoll = wasDowned
                ? (Mathf.Abs(currentRollDegrees) > 1f ? currentRollDegrees : collapseRollSign * CollapseRollDegrees)
                : 0f;
            visualAnimActive = true;
            ApplyReviveVisual(0f);
        }

        void LateUpdate()
        {
            if (!visualAnimActive || portrait == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (IsDownedVisual)
            {
                collapseTimer = Mathf.Min(CollapseDurationSeconds, collapseTimer + dt);
                downedPulseTime += dt;
                ApplyDownedVisual(collapseTimer);
                return;
            }

            if (isReviving)
            {
                reviveTimer += dt;
                if (reviveTimer >= ReviveDurationSeconds)
                {
                    ClearVisualAnimToUpright();
                    return;
                }

                ApplyReviveVisual(reviveTimer);
                return;
            }

            if (isResettingFromDowned)
            {
                resetTimer += dt;
                float u = Mathf.Clamp01(resetTimer / ResetBlendDurationSeconds);
                if (u >= 1f)
                {
                    ClearVisualAnimToUpright();
                    return;
                }

                float ease = 1f - (1f - u) * (1f - u);
                float roll = Mathf.Lerp(resetStartRoll, 0f, ease);
                currentRollDegrees = roll;

                Transform spriteTransform = portrait.transform;
                float rollRatio = Mathf.Abs(roll) / CollapseRollDegrees;
                spriteTransform.localPosition = new Vector3(-collapseRollSign * 0.16f * rollRatio, 0.05f * rollRatio, 0f);
                spriteTransform.localRotation = Quaternion.Euler(0f, CameraYawDegrees, roll);
                spriteTransform.localScale = new Vector3(1f, UprightPitchScaleCompensation, 1f);
                portrait.color = Color.Lerp(DownedTintHigh, Color.white, ease);
                return;
            }

            ClearVisualAnimToUpright();
        }

        void ApplyDownedVisual(float elapsed)
        {
            if (portrait == null)
            {
                return;
            }

            float u = Mathf.Clamp01(elapsed / CollapseDurationSeconds);
            float fallEase = u < 0.72f
                ? (u / 0.72f) * (u / 0.72f)
                : 1f;

            float roll = collapseRollSign * CollapseRollDegrees * fallEase;
            currentRollDegrees = roll;

            float impactWave = 0f;
            if (u >= 0.72f)
            {
                float impactT = (u - 0.72f) / 0.28f;
                impactWave = Mathf.Sin(impactT * Mathf.PI);
            }

            float scaleX = 1f + 0.13f * impactWave;
            float scaleY = UprightPitchScaleCompensation * (1f - 0.06f * fallEase - 0.12f * impactWave);

            float offsetX = -collapseRollSign * 0.16f * fallEase;
            float offsetY = 0.05f * fallEase - 0.035f * impactWave;

            Transform spriteTransform = portrait.transform;
            spriteTransform.localPosition = new Vector3(offsetX, offsetY, 0f);
            spriteTransform.localRotation = Quaternion.Euler(0f, CameraYawDegrees, roll);
            spriteTransform.localScale = new Vector3(scaleX, scaleY, 1f);

            float pulse = 0.5f + 0.5f * Mathf.Sin(downedPulseTime * 2.4f);
            Color targetDownedTint = Color.Lerp(DownedTintLow, DownedTintHigh, pulse);
            portrait.color = u < 1f ? Color.Lerp(Color.white, targetDownedTint, u) : targetDownedTint;
        }

        void ApplyReviveVisual(float elapsed)
        {
            if (portrait == null)
            {
                return;
            }

            float u = Mathf.Clamp01(elapsed / ReviveDurationSeconds);

            // Smoothly rotate upright over the first 62% of the animation
            float standT = Mathf.Clamp01(u / 0.62f);
            float standEase = 1f - (1f - standT) * (1f - standT) * (1f - standT);
            float roll = Mathf.Lerp(reviveStartRoll, 0f, standEase);
            currentRollDegrees = roll;

            // Energetic upward hop + squash-and-stretch bounce
            float hopY = Mathf.Sin(u * Mathf.PI) * 0.34f;
            float squashX;
            float squashY;
            if (u < 0.22f)
            {
                float k = Mathf.Sin((u / 0.22f) * Mathf.PI);
                squashX = 1f + 0.12f * k;
                squashY = 1f - 0.12f * k;
            }
            else if (u < 0.72f)
            {
                float k = Mathf.Sin(((u - 0.22f) / 0.50f) * Mathf.PI);
                squashX = 1f - 0.10f * k;
                squashY = 1f + 0.14f * k;
            }
            else
            {
                float k = Mathf.Sin(((u - 0.72f) / 0.28f) * Mathf.PI);
                squashX = 1f + 0.08f * k;
                squashY = 1f - 0.08f * k;
            }

            float rollRatio = Mathf.Abs(roll) / CollapseRollDegrees;
            float offsetX = -collapseRollSign * 0.16f * rollRatio;

            Transform spriteTransform = portrait.transform;
            spriteTransform.localPosition = new Vector3(offsetX, hopY + 0.05f * rollRatio, 0f);
            spriteTransform.localRotation = Quaternion.Euler(0f, CameraYawDegrees, roll);
            spriteTransform.localScale = new Vector3(squashX, UprightPitchScaleCompensation * squashY, 1f);

            // Bright golden-white flash easing smoothly back to crisp white (alpha stays 1.0 for cutout shader)
            float flashFade = 1f - (1f - u) * (1f - u);
            portrait.color = Color.Lerp(ReviveFlashTint, Color.white, flashFade);
        }

        void ClearVisualAnimToUpright()
        {
            isReviving = false;
            isResettingFromDowned = false;
            visualAnimActive = false;
            currentRollDegrees = 0f;
            ApplyDepthBillboardAlignment();
            if (portrait != null)
            {
                portrait.color = Color.white;
            }
        }

        void HideHeldItemForDowned()
        {
            if (cachedHeldItemChild == null)
            {
                cachedHeldItemChild = transform.Find(HeldItemChildName);
            }

            if (cachedHeldItemChild != null && cachedHeldItemChild.gameObject.activeSelf)
            {
                cachedHeldItemChild.gameObject.SetActive(false);
                hidHeldItemForDowned = true;
            }
        }

        void RestoreHeldItemVisibility()
        {
            if (!hidHeldItemForDowned)
            {
                return;
            }

            hidHeldItemForDowned = false;
            if (cachedHeldItemChild == null)
            {
                cachedHeldItemChild = transform.Find(HeldItemChildName);
            }

            if (cachedHeldItemChild != null)
            {
                cachedHeldItemChild.gameObject.SetActive(true);
            }
        }

        /// <summary>
        /// Keeps the traveler sprite standing upright (0 deg X-pitch, matching the camera's
        /// horizontal yaw) with Y-scale pitch compensation so its head does not lean backward (+Z)
        /// into walls, railings, barrels, or posts when standing in front of them, while still
        /// being naturally occluded when standing behind them.
        /// </summary>
        public void ApplyDepthBillboardAlignment()
        {
            if (portrait == null)
            {
                return;
            }

            Transform spriteTransform = portrait.transform;
            spriteTransform.localPosition = Vector3.zero;
            spriteTransform.localRotation = Quaternion.Euler(0f, CameraYawDegrees, 0f);
            spriteTransform.localScale = new Vector3(1f, UprightPitchScaleCompensation, 1f);
        }

        public void ApplyTravelerMaterial()
        {
            if (portrait == null)
            {
                return;
            }

            Material mat = AcquireSharedTravelerMaterial();
            if (mat != null && portrait.sharedMaterial != mat)
            {
                portrait.sharedMaterial = mat;
            }
        }

        Material AcquireSharedTravelerMaterial()
        {
            if (sharedTravelerMaterial == null)
            {
                Shader shader = Shader.Find(TravelerShaderName);
                if (shader == null)
                {
                    return null;
                }

                sharedTravelerMaterial = new Material(shader)
                {
                    name = "Aetherlands_TravelerSprite_Shared",
                    hideFlags = HideFlags.DontSave
                };
                sharedMaterialRefCount = 0;
            }

            if (!hasSharedMaterialRef)
            {
                sharedMaterialRefCount++;
                hasSharedMaterialRef = true;
            }

            return sharedTravelerMaterial;
        }

        void ReleaseTravelerMaterial()
        {
            if (!hasSharedMaterialRef)
            {
                return;
            }

            hasSharedMaterialRef = false;
            sharedMaterialRefCount = Mathf.Max(0, sharedMaterialRefCount - 1);

            if (sharedMaterialRefCount == 0 && sharedTravelerMaterial != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(sharedTravelerMaterial);
                }
                else
                {
                    DestroyImmediate(sharedTravelerMaterial);
                }

                sharedTravelerMaterial = null;
            }
        }

        /// <summary>
        /// Replaces this traveler's 12 directional frames from the runtime procedural sprite cache
        /// and immediately refreshes the active displayed sprite.
        /// </summary>
        public void ApplyAppearance(CharacterAppearanceData appearance)
        {
            var set = CharacterSpriteCache.GetOrBuild(appearance);
            if (set == null || set.WalkFrames == null || set.WalkFrames.Length < 12)
            {
                return;
            }

            frames = set.WalkFrames;
            if (portrait != null)
            {
                int pose = isMoving ? 1 + (Mathf.FloorToInt(stride * 3) % 2) : 0;
                int clampedDir = direction >= 0 && direction <= 3 ? direction : 0;
                int frameIndex = clampedDir * 3 + pose;
                if (frameIndex >= 0 && frameIndex < frames.Length)
                {
                    portrait.sprite = frames[frameIndex];
                }
            }
        }

        public void Animate(Vector2 intent, float distance)
        {
            if (portrait == null || frames == null || frames.Length == 0)
            {
                return;
            }

            if (IsDownedVisual)
            {
                isMoving = false;
                stride = 0f;
                int idleIndex = direction * 3;
                if (idleIndex >= 0 && idleIndex < frames.Length)
                {
                    portrait.sprite = frames[idleIndex];
                }
                return;
            }

            if (intent.sqrMagnitude > 0)
            {
                direction = Mathf.Abs(intent.x) > Mathf.Abs(intent.y) ? (intent.x > 0 ? 2 : 3) : (intent.y > 0 ? 1 : 0);
            }

            isMoving = distance > .0001f;
            stride = isMoving ? stride + distance : 0;
            int pose = isMoving ? 1 + (Mathf.FloorToInt(stride * 3) % 2) : 0;
            int frameIndex = direction * 3 + pose;
            if (frameIndex >= 0 && frameIndex < frames.Length)
            {
                portrait.sprite = frames[frameIndex];
            }
        }
    }
}
