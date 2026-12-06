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
            public CombatVfxKind Kind;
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
        private bool _prewarmedSprites;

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
            Prewarm();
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

        /// <summary>
        /// Pre-initializes all pooled SpriteRenderer slots and pre-generates every CombatVfxKind
        /// sprite strip up front so combat playback is 100% zero-GC with no first-hit texture hitch.
        /// </summary>
        public void Prewarm()
        {
            EnsureInitialized();
            if (_prewarmedSprites || _pixelArt == null)
            {
                return;
            }

            _prewarmedSprites = true;
            for (int i = 0; i <= (int)CombatVfxKind.ReviveRuneRing; i++)
            {
                _pixelArt.GetVfxFrames((CombatVfxKind)i);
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
                        || kind == CombatVfxKind.TelegraphRing
                        || kind == CombatVfxKind.BossShockwave
                        || kind == CombatVfxKind.ReviveRuneRing;
            float scale = kind switch
            {
                CombatVfxKind.WhirlwindRing => 2.2f,
                CombatVfxKind.TidalNova => 2.8f,
                CombatVfxKind.TelegraphRing => 2.0f,
                CombatVfxKind.BossShockwave => 3.0f,
                CombatVfxKind.ReviveRuneRing => 2.4f,
                CombatVfxKind.SlashArc => 1.5f,
                CombatVfxKind.CrossSlash => 1.35f,
                CombatVfxKind.CritStarburst => 1.45f,
                CombatVfxKind.RevivePillar => 1.8f,
                CombatVfxKind.DeathSoulWisp => 1.25f,
                CombatVfxKind.DustPuff => 0.95f,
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
            slot.Kind = kind;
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
                slot.Renderer.sortingOrder = 10;
            }
            else
            {
                slot.Transform.position = pos;
                slot.Transform.rotation = Quaternion.Euler(0f, TravelerView.CameraYawDegrees, angleDeg);
                slot.Renderer.sortingOrder = 28;
            }

            ApplyAnimationCurve(ref slot, 0f, 0f);
            slot.Renderer.sprite = frames[0];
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

                ApplyAnimationCurve(ref slot, norm, dt);
            }
        }

        private static void ApplyAnimationCurve(ref VfxSlot slot, float norm, float dt)
        {
            float scaleX = slot.BaseScale;
            float scaleY = slot.BaseScale;
            float alphaMult = 1f;

            switch (slot.Kind)
            {
                // Expanding ease-out ring + smooth alpha fade
                case CombatVfxKind.BossShockwave:
                {
                    float easeOut = 1f - (1f - norm) * (1f - norm);
                    float s = slot.BaseScale * Mathf.Lerp(0.45f, 1.55f, easeOut);
                    scaleX = s;
                    scaleY = s;
                    alphaMult = norm > 0.40f ? 1f - ((norm - 0.40f) / 0.60f) : 1f;
                    break;
                }

                case CombatVfxKind.ReviveRuneRing:
                {
                    float easeOut = 1f - (1f - norm) * (1f - norm);
                    float s = slot.BaseScale * Mathf.Lerp(0.65f, 1.25f, easeOut);
                    scaleX = s;
                    scaleY = s;
                    alphaMult = norm > 0.55f ? 1f - ((norm - 0.55f) / 0.45f) : 1f;
                    break;
                }

                case CombatVfxKind.TidalNova:
                case CombatVfxKind.WhirlwindRing:
                {
                    float easeOut = 1f - (1f - norm) * (1f - norm);
                    float s = slot.BaseScale * Mathf.Lerp(0.55f, 1.38f, easeOut);
                    scaleX = s;
                    scaleY = s;
                    alphaMult = norm > 0.48f ? 1f - ((norm - 0.48f) / 0.52f) : 1f;
                    break;
                }

                // Rising vertical float + gentle scale stretch + fade
                case CombatVfxKind.RevivePillar:
                {
                    float easeOut = 1f - (1f - norm) * (1f - norm);
                    if (dt > 0f)
                    {
                        Vector3 p = slot.Transform.position;
                        p.y += 0.55f * dt;
                        slot.Transform.position = p;
                    }
                    scaleX = slot.BaseScale * Mathf.Lerp(1.08f, 0.72f, norm);
                    scaleY = slot.BaseScale * Mathf.Lerp(0.85f, 1.35f, easeOut);
                    alphaMult = norm > 0.50f ? 1f - ((norm - 0.50f) / 0.50f) : 1f;
                    break;
                }

                case CombatVfxKind.DeathSoulWisp:
                {
                    if (dt > 0f)
                    {
                        Vector3 p = slot.Transform.position;
                        p.y += 1.15f * dt;
                        p.x += Mathf.Sin(norm * Mathf.PI * 3f) * 0.24f * dt;
                        slot.Transform.position = p;
                    }
                    scaleX = slot.BaseScale * (0.92f + 0.14f * Mathf.Sin(norm * Mathf.PI * 2f));
                    scaleY = slot.BaseScale * Mathf.Lerp(0.95f, 1.28f, norm);
                    alphaMult = norm > 0.52f ? 1f - ((norm - 0.52f) / 0.48f) : 1f;
                    break;
                }

                case CombatVfxKind.HealCrosses:
                case CombatVfxKind.ManaDiamonds:
                {
                    if (dt > 0f)
                    {
                        Vector3 p = slot.Transform.position;
                        p.y += 0.65f * dt;
                        slot.Transform.position = p;
                    }
                    float s = slot.BaseScale * Mathf.Lerp(0.88f, 1.12f, norm);
                    scaleX = s;
                    scaleY = s;
                    alphaMult = norm > 0.60f ? 1f - ((norm - 0.60f) / 0.40f) : 1f;
                    break;
                }

                // Fast punchy pop + quick fade
                case CombatVfxKind.HitSparks:
                case CombatVfxKind.SlashArc:
                case CombatVfxKind.CrossSlash:
                {
                    float pop = norm < 0.24f
                        ? Mathf.Lerp(0.62f, 1.20f, norm / 0.24f)
                        : Mathf.Lerp(1.20f, 1.00f, (norm - 0.24f) / 0.76f);
                    scaleX = slot.BaseScale * pop;
                    scaleY = slot.BaseScale * pop;
                    alphaMult = norm > 0.48f ? 1f - ((norm - 0.48f) / 0.52f) : 1f;
                    break;
                }

                case CombatVfxKind.CritStarburst:
                {
                    float pop = norm < 0.22f
                        ? Mathf.Lerp(0.55f, 1.32f, norm / 0.22f)
                        : Mathf.Lerp(1.32f, 1.04f, (norm - 0.22f) / 0.78f);
                    scaleX = slot.BaseScale * pop;
                    scaleY = slot.BaseScale * pop;
                    alphaMult = norm > 0.52f ? 1f - ((norm - 0.52f) / 0.48f) : 1f;
                    break;
                }

                case CombatVfxKind.DustPuff:
                {
                    float easeOut = 1f - (1f - norm) * (1f - norm);
                    if (dt > 0f)
                    {
                        Vector3 p = slot.Transform.position;
                        p.y += 0.35f * dt;
                        slot.Transform.position = p;
                    }
                    float s = slot.BaseScale * Mathf.Lerp(0.65f, 1.30f, easeOut);
                    scaleX = s;
                    scaleY = s;
                    alphaMult = norm > 0.38f ? 1f - ((norm - 0.38f) / 0.62f) : 1f;
                    break;
                }

                case CombatVfxKind.DodgeAfterimage:
                {
                    float s = slot.BaseScale * Mathf.Lerp(1.02f, 0.90f, norm);
                    scaleX = s;
                    scaleY = s;
                    alphaMult = 1f - norm;
                    break;
                }

                case CombatVfxKind.TelegraphRing:
                {
                    float pulse = 1f + 0.04f * Mathf.Sin(norm * Mathf.PI * 4f);
                    scaleX = slot.BaseScale * pulse;
                    scaleY = slot.BaseScale * pulse;
                    alphaMult = norm > 0.80f ? 1f - ((norm - 0.80f) / 0.20f) : 1f;
                    break;
                }

                default:
                {
                    float pulse = slot.Kind == CombatVfxKind.ArcaneOrb
                        ? (1f + 0.08f * Mathf.Sin(norm * Mathf.PI * 3f))
                        : 1f;
                    scaleX = slot.BaseScale * pulse;
                    scaleY = slot.BaseScale * pulse;
                    alphaMult = norm > 0.78f ? 1f - ((norm - 0.78f) / 0.22f) : 1f;
                    break;
                }
            }

            if (slot.FlatOnGround)
            {
                slot.Transform.localScale = new Vector3(scaleX, scaleY, 1f);
            }
            else
            {
                slot.Transform.localScale = new Vector3(scaleX, scaleY * TravelerView.UprightPitchScaleCompensation, 1f);
            }

            Color c = slot.BaseColor;
            c.a = slot.BaseColor.a * Mathf.Clamp01(alphaMult);
            slot.Renderer.color = c;
        }
    }
}
