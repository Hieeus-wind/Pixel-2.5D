using UnityEngine;

namespace Aetherlands.Vitals
{
    /// <summary>
    /// Runtime MonoBehaviour wrapper for PlayerVitalsModel and VitalsConfig.
    /// Automatically falls back to a runtime default VitalsConfig when unassigned,
    /// ticks regeneration in Update, and cleans up fallback resources on destroy.
    /// </summary>
    public sealed class PlayerVitals : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private VitalsConfig config;

        private PlayerVitalsModel _model;
        private VitalsConfig _runtimeFallbackConfig;
        private bool _initialized;

        public PlayerVitalsModel Model
        {
            get
            {
                EnsureInitialized();
                return _model;
            }
        }

        public VitalsConfig Config
        {
            get
            {
                EnsureInitialized();
                return config != null ? config : _runtimeFallbackConfig;
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            EnsureInitialized();
            _model.TickRegen(Time.deltaTime);
        }

        private void OnDestroy()
        {
            ReleaseRuntimeFallback();
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            if (config == null && _runtimeFallbackConfig == null)
            {
                _runtimeFallbackConfig = VitalsConfig.CreateRuntimeDefault();
            }

            VitalsConfig activeConfig = config != null ? config : _runtimeFallbackConfig;
            VitalsSettings settings = activeConfig != null ? activeConfig.ToSettings() : VitalsSettings.Default;
            _model = new PlayerVitalsModel(settings);
        }

        public void SetConfig(VitalsConfig newConfig)
        {
            config = newConfig;
            if (config != null)
            {
                ReleaseRuntimeFallback();
            }
            else if (_initialized && _runtimeFallbackConfig == null)
            {
                _runtimeFallbackConfig = VitalsConfig.CreateRuntimeDefault();
            }

            if (_initialized && _model != null)
            {
                VitalsConfig activeConfig = config != null ? config : _runtimeFallbackConfig;
                _model.ApplySettings(activeConfig != null ? activeConfig.ToSettings() : VitalsSettings.Default, resetState: false);
            }
        }

        public void RestoreState(int level, int xp, int hp, int mana)
        {
            EnsureInitialized();
            _model.RestoreState(level, xp, hp, mana);
        }

        public bool TrySpendFishingCastMana()
        {
            EnsureInitialized();
            return _model.TrySpendMana(_model.Settings.FishingCastManaCost);
        }

        public void GrantFishingXp(int rarityTier, bool isPerfect, out int xpGained, out bool leveledUp)
        {
            EnsureInitialized();
            xpGained = _model.CalculateFishingXp(rarityTier, isPerfect);
            leveledUp = _model.AddExperience(xpGained) > 0;
        }

        public bool IsDowned
        {
            get
            {
                EnsureInitialized();
                return _model.IsDowned;
            }
        }

        public int TakeDamage(int amount)
        {
            EnsureInitialized();
            return _model.TakeDamage(amount);
        }

        public void Revive(float hpFraction = 0.4f)
        {
            EnsureInitialized();
            _model.Revive(hpFraction);
        }

        public bool ConsumePotionEffect(out int healedHp, out int restoredMana)
        {
            EnsureInitialized();
            healedHp = _model.Heal(_model.Settings.PotionHealHp);
            restoredMana = _model.RestoreMana(_model.Settings.PotionRestoreMana);
            return healedHp > 0 || restoredMana > 0;
        }

        public bool ConsumeManaElixirEffect(out int restoredMana)
        {
            EnsureInitialized();
            restoredMana = _model.RestoreMana(40);
            return restoredMana > 0;
        }

        private void ReleaseRuntimeFallback()
        {
            if (_runtimeFallbackConfig == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(_runtimeFallbackConfig);
            }
            else
            {
                DestroyImmediate(_runtimeFallbackConfig);
            }

            _runtimeFallbackConfig = null;
        }
    }
}
