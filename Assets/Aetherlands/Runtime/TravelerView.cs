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

        static Material sharedTravelerMaterial;
        static int sharedMaterialRefCount;

        public SpriteRenderer portrait;
        public Sprite[] frames;

        int direction;
        float stride;
        bool isMoving;
        bool hasSharedMaterialRef;

        /// <summary>0 = South, 1 = North, 2 = East, 3 = West.</summary>
        public int CurrentFacing => direction;
        public bool IsMoving => isMoving;
        public float CurrentStride => stride;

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
            ApplyDepthBillboardAlignment();
        }

        void OnDestroy()
        {
            ReleaseTravelerMaterial();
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
