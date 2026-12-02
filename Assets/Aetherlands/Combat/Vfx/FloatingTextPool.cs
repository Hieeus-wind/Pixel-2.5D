using Aetherlands.Coast;
using UnityEngine;

namespace Aetherlands.Combat
{
    /// <summary>
    /// Pre-warmed zero-GC floating combat text pool for damage, crit, heal, and mana numbers.
    /// Uses pre-cached strings for integers 0..999 so active combat produces zero string allocations.
    /// </summary>
    public sealed class FloatingTextPool : MonoBehaviour
    {
        public static FloatingTextPool Active { get; private set; }

        private const int CachedNumberLimit = 1000;
        private static readonly Color NormalDamageColor = new Color(0.957f, 0.969f, 0.980f, 1f); // #F4F7FA
        private static readonly Color CritDamageColor = new Color(1.000f, 0.820f, 0.361f, 1f);   // #FFD15C
        private static readonly Color HealColor = new Color(0.369f, 0.910f, 0.482f, 1f);         // #5EE87B
        private static readonly Color ManaColor = new Color(0.400f, 0.780f, 1.000f, 1f);         // #66C7FF

        private static string[] s_damageStrings;
        private static string[] s_critStrings;
        private static string[] s_healStrings;
        private static string[] s_manaStrings;

        [SerializeField, Min(8)] private int poolCapacity = 24;

        private struct TextSlot
        {
            public GameObject Go;
            public Transform Transform;
            public TextMesh Mesh;
            public Color BaseColor;
            public float Elapsed;
            public float Duration;
            public float BaseScale;
            public float RiseSpeed;
            public bool Active;
        }

        private TextSlot[] _slots;
        private int _nextStealIndex;
        private bool _initialized;

        public int Capacity => _slots != null ? _slots.Length : 0;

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
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            EnsureStringTables();

            int count = Mathf.Max(8, poolCapacity);
            _slots = new TextSlot[count];
            Quaternion facing = Quaternion.Euler(TravelerView.CameraPitchDegrees, TravelerView.CameraYawDegrees, 0f);

            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"FloatingText_{i:00}");
                go.transform.SetParent(transform, false);
                go.transform.rotation = facing;

                TextMesh tm = go.AddComponent<TextMesh>();
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontSize = 36;
                tm.characterSize = 0.085f;
                tm.fontStyle = FontStyle.Bold;

                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sortingOrder = 40;
                }

                go.SetActive(false);
                _slots[i] = new TextSlot
                {
                    Go = go,
                    Transform = go.transform,
                    Mesh = tm,
                    Active = false
                };
            }
        }

        public void SpawnDamage(Vector3 pos, int amount, bool isCrit)
        {
            EnsureInitialized();
            int clamped = Mathf.Max(1, amount);
            string text = clamped < CachedNumberLimit
                ? (isCrit ? s_critStrings[clamped] : s_damageStrings[clamped])
                : (isCrit ? clamped + "!" : clamped.ToString());

            SpawnInternal(
                pos + new Vector3(0f, 1.25f, 0f),
                text,
                isCrit ? CritDamageColor : NormalDamageColor,
                isCrit ? 1.35f : 1.0f,
                isCrit ? 0.85f : 0.65f,
                isCrit ? 1.15f : 0.90f);
        }

        public void SpawnHeal(Vector3 pos, int amount)
        {
            EnsureInitialized();
            int clamped = Mathf.Max(1, amount);
            string text = clamped < CachedNumberLimit ? s_healStrings[clamped] : "+" + clamped;
            SpawnInternal(pos + new Vector3(0f, 1.35f, 0f), text, HealColor, 1.05f, 0.80f, 0.85f);
        }

        public void SpawnMana(Vector3 pos, int amount)
        {
            EnsureInitialized();
            int clamped = Mathf.Max(1, amount);
            string text = clamped < CachedNumberLimit ? s_manaStrings[clamped] : "+" + clamped + " MP";
            SpawnInternal(pos + new Vector3(0f, 1.30f, 0f), text, ManaColor, 0.98f, 0.75f, 0.80f);
        }

        private void SpawnInternal(Vector3 pos, string text, Color color, float scale, float duration, float riseSpeed)
        {
            if (_slots == null || _slots.Length == 0)
            {
                return;
            }

            int idx = AcquireSlotIndex();
            ref TextSlot slot = ref _slots[idx];
            slot.Mesh.text = text;
            slot.Mesh.color = color;
            slot.BaseColor = color;
            slot.Elapsed = 0f;
            slot.Duration = duration;
            slot.BaseScale = scale;
            slot.RiseSpeed = riseSpeed;
            slot.Active = true;

            // Slight deterministic horizontal jitter using slot index so stacked numbers stay readable.
            float xJitter = ((idx % 5) - 2) * 0.14f;
            slot.Transform.position = pos + new Vector3(xJitter, 0f, 0f);
            slot.Transform.localScale = Vector3.one * scale;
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

                ref TextSlot slot = ref _slots[i];
                slot.Elapsed += dt;
                if (slot.Elapsed >= slot.Duration)
                {
                    slot.Active = false;
                    slot.Go.SetActive(false);
                    continue;
                }

                float norm = slot.Elapsed / slot.Duration;
                slot.Transform.position += Vector3.up * (slot.RiseSpeed * dt);

                float pop = norm < 0.15f ? Mathf.Lerp(0.75f, 1.15f, norm / 0.15f) : 1f;
                slot.Transform.localScale = Vector3.one * (slot.BaseScale * pop);

                Color c = slot.BaseColor;
                c.a = norm > 0.6f ? 1f - ((norm - 0.6f) / 0.4f) : 1f;
                slot.Mesh.color = c;
            }
        }

        private static void EnsureStringTables()
        {
            if (s_damageStrings != null)
            {
                return;
            }

            s_damageStrings = new string[CachedNumberLimit];
            s_critStrings = new string[CachedNumberLimit];
            s_healStrings = new string[CachedNumberLimit];
            s_manaStrings = new string[CachedNumberLimit];

            for (int i = 0; i < CachedNumberLimit; i++)
            {
                string n = i.ToString();
                s_damageStrings[i] = n;
                s_critStrings[i] = n + "!";
                s_healStrings[i] = "+" + n;
                s_manaStrings[i] = "+" + n + " MP";
            }
        }
    }
}
