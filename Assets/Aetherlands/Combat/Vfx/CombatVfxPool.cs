using Aetherlands.Coast;
using UnityEngine;

namespace Aetherlands.Combat
{
    /// <summary>
    /// Pre-warmed zero-GC world-space procedural pixel-art VFX pool.
    /// Uses ring-buffer stealing when full and disposes all owned Texture2D/Sprite resources in OnDestroy().
    /// </summary>
    public sealed class CombatVfxPool : MonoBehaviour
    {
        public static CombatVfxPool Active { get; private set; }

        [SerializeField, Min(8)] private int poolCapacity = 40;

        private struct VfxSlot
        {
            public GameObject Go;
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public Color BaseColor;
            public float Elapsed;
            public float Duration;
            public float BaseScale;
            public bool Active;
            public bool FlatOnGround;
            public Vector3 DriftVelocity;
        }

        private CombatVfxPixelArt _pixelArt;
        private VfxSlot[] _slots;
        private int _nextStealIndex;
        private bool _initialized;

        public int Capacity => _slots != null ? _slots.Length : 0;

        public CombatVfxPixelArt PixelArt
        {
            get
            {
                EnsureInitialized();
                return _pixelArt;
            }
        }

        private void Awake()
        {
            Active = this;
            EnsureInitialized();
        }

        private void OnEnable()
        {
            if (Active == null)
            {
                Active = this;
            }
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
            }

            if (_pixelArt != null)
            {
                _pixelArt.Dispose();
                _pixelArt = null;
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _pixelArt = new CombatVfxPixelArt();
            int count = Mathf.Max(8, poolCapacity);
            _slots = new VfxSlot[count];

            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"VfxSlot_{i:00}");
                go.transform.SetParent(transform, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 25;
                go.SetActive(false);

                _slots[i] = new VfxSlot
                {
                    Go = go,
                    Transform = go.transform,
                    Renderer = sr,
                    Active = false
                };
            }
        }

        public void PlayVfx(CombatVfxKind kind, Vector3 pos, float angleDeg, float duration)
        {
            bool flat = kind == CombatVfxKind.WhirlwindRing
                        || kind == CombatVfxKind.TidalNova
                        || kind == CombatVfxKind.TelegraphRing;
            float scale = kind switch
            {
                CombatVfxKind.WhirlwindRing => 2.2f,
                CombatVfxKind.TidalNova => 2.8f,
                CombatVfxKind.TelegraphRing => 2.0f,
                CombatVfxKind.SlashArc => 1.5f,
                CombatVfxKind.CritStarburst => 1.4f,
                CombatVfxKind.RevivePillar => 1.8f,
                _ => 1.15f
            };
            PlayVfx(kind, pos, angleDeg, duration, scale, Color.white, flat);
        }

        public void PlayVfx(
            CombatVfxKind kind,
            Vector3 pos,
            float angleDeg,
            float duration,
            float scale,
            Color tint,
            bool flatOnGround,
            Vector3 driftVelocity = default)
        {
            EnsureInitialized();
            if (_slots == null || _slots.Length == 0)
            {
                return;
            }

            Sprite[] frames = _pixelArt.GetVfxFrames(kind);
            if (frames == null || frames.Length == 0)
            {
                return;
            }

            int slotIndex = AcquireSlotIndex();
            ref VfxSlot slot = ref _slots[slotIndex];
            slot.Frames = frames;
            slot.BaseColor = tint;
            slot.Elapsed = 0f;
            slot.Duration = Mathf.Max(0.06f, duration);
            slot.BaseScale = Mathf.Max(0.1f, scale);
            slot.FlatOnGround = flatOnGround;
            slot.DriftVelocity = driftVelocity;
            slot.Active = true;

            if (flatOnGround)
            {
                slot.Transform.position = new Vector3(pos.x, pos.y + 0.05f, pos.z);
                slot.Transform.rotation = Quaternion.Euler(90f, angleDeg, 0f);
                slot.Transform.localScale = new Vector3(slot.BaseScale, slot.BaseScale, 1f);
                slot.Renderer.sortingOrder = 10;
            }
            else
            {
                slot.Transform.position = pos;
                slot.Transform.rotation = Quaternion.Euler(0f, TravelerView.CameraYawDegrees, angleDeg);
                slot.Transform.localScale = new Vector3(slot.BaseScale, slot.BaseScale * TravelerView.UprightPitchScaleCompensation, 1f);
                slot.Renderer.sortingOrder = 28;
            }

            slot.Renderer.sprite = frames[0];
            slot.Renderer.color = tint;
            if (!slot.Go.activeSelf)
            {
                slot.Go.SetActive(true);
            }
        }

        private int AcquireSlotIndex()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active)
                {
                    return i;
                }
            }

            int stolen = _nextStealIndex;
            _nextStealIndex = (_nextStealIndex + 1) % _slots.Length;
            return stolen;
        }

        private void Update()
        {
            if (!_initialized || _slots == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active)
                {
                    continue;
                }

                ref VfxSlot slot = ref _slots[i];
                slot.Elapsed += dt;
                if (slot.Elapsed >= slot.Duration)
                {
                    slot.Active = false;
                    slot.Go.SetActive(false);
                    continue;
                }

                float norm = slot.Elapsed / slot.Duration;
                int frameCount = slot.Frames.Length;
                int frameIdx = Mathf.Clamp((int)(norm * frameCount), 0, frameCount - 1);
                slot.Renderer.sprite = slot.Frames[frameIdx];

                if (slot.DriftVelocity.sqrMagnitude > 0.0001f)
                {
                    slot.Transform.position += slot.DriftVelocity * dt;
                }

                Color c = slot.BaseColor;
                c.a = slot.BaseColor.a * (norm > 0.65f ? 1f - ((norm - 0.65f) / 0.35f) : 1f);
                slot.Renderer.color = c;
            }
        }
    }
}
