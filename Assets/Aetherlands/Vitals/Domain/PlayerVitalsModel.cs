using System;

namespace Aetherlands.Vitals
{
    /// <summary>
    /// Pure C# domain model tracking player level, experience, health, mana,
    /// and zero-allocation fractional regeneration.
    /// </summary>
    public sealed class PlayerVitalsModel
    {
        private float _hpRegenAccumulator;
        private float _manaRegenAccumulator;

        public VitalsSettings Settings { get; private set; }
        public int Level { get; private set; }
        public int CurrentXp { get; private set; }
        public int XpToNextLevel { get; private set; }
        public int CurrentHp { get; private set; }
        public int MaxHp { get; private set; }
        public int CurrentMana { get; private set; }
        public int MaxMana { get; private set; }

        public bool IsMaxLevel => Level >= Settings.MaxLevel;
        public bool IsDowned => CurrentHp <= 0;
        public float HpRatio => MaxHp > 0 ? Clamp01((float)CurrentHp / MaxHp) : 0f;
        public float ManaRatio => MaxMana > 0 ? Clamp01((float)CurrentMana / MaxMana) : 0f;
        public float XpRatio => IsMaxLevel ? 1f : (XpToNextLevel > 0 ? Clamp01((float)CurrentXp / XpToNextLevel) : 0f);

        public event Action OnVitalsChanged;
        public event Action<int> OnLevelUp;
        public event Action<int> OnDamageTaken;

        public PlayerVitalsModel()
            : this(VitalsSettings.Default)
        {
        }

        public PlayerVitalsModel(VitalsSettings settings)
        {
            Settings = settings.Sanitized();
            ResetToLevelOne(notify: false);
        }

        public void RestoreState(int level, int xp, int hp, int mana)
        {
            Level = VitalsRules.ClampLevel(Settings, level);
            MaxHp = VitalsRules.GetMaxHp(Settings, Level);
            MaxMana = VitalsRules.GetMaxMana(Settings, Level);
            XpToNextLevel = VitalsRules.GetXpToNextLevel(Settings, Level);
            CurrentXp = Level >= Settings.MaxLevel ? 0 : Math.Max(0, Math.Min(xp, XpToNextLevel - 1));
            CurrentHp = Math.Max(1, Math.Min(hp, MaxHp));
            CurrentMana = Math.Max(0, Math.Min(mana, MaxMana));
            _hpRegenAccumulator = 0f;
            _manaRegenAccumulator = 0f;
            OnVitalsChanged?.Invoke();
        }

        public void ApplySettings(VitalsSettings settings, bool resetState = false)
        {
            Settings = settings.Sanitized();
            if (resetState)
            {
                ResetToLevelOne(notify: true);
                return;
            }

            int prevLevel = Level;
            int prevXp = CurrentXp;
            int prevXpToNext = XpToNextLevel;
            int prevHp = CurrentHp;
            int prevMaxHp = MaxHp;
            int prevMana = CurrentMana;
            int prevMaxMana = MaxMana;

            Level = VitalsRules.ClampLevel(Settings, Level);
            MaxHp = VitalsRules.GetMaxHp(Settings, Level);
            MaxMana = VitalsRules.GetMaxMana(Settings, Level);
            XpToNextLevel = VitalsRules.GetXpToNextLevel(Settings, Level);

            CurrentHp = Math.Min(CurrentHp, MaxHp);
            CurrentMana = Math.Min(CurrentMana, MaxMana);
            if (Level >= Settings.MaxLevel)
            {
                CurrentXp = 0;
            }
            else if (CurrentXp >= XpToNextLevel)
            {
                CurrentXp = XpToNextLevel - 1;
            }

            if (CurrentHp >= MaxHp)
            {
                _hpRegenAccumulator = 0f;
            }

            if (CurrentMana >= MaxMana)
            {
                _manaRegenAccumulator = 0f;
            }

            if (prevLevel != Level ||
                prevXp != CurrentXp ||
                prevXpToNext != XpToNextLevel ||
                prevHp != CurrentHp ||
                prevMaxHp != MaxHp ||
                prevMana != CurrentMana ||
                prevMaxMana != MaxMana)
            {
                OnVitalsChanged?.Invoke();
            }
        }

        public void TickRegen(float deltaTime)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                return;
            }

            bool changed = false;

            if (CurrentHp > 0 && CurrentHp < MaxHp && Settings.HpRegenPerSecond > 0f)
            {
                _hpRegenAccumulator += Settings.HpRegenPerSecond * deltaTime;
                int hpGain = (int)_hpRegenAccumulator;
                if (hpGain > 0)
                {
                    _hpRegenAccumulator -= hpGain;
                    int nextHp = Math.Min(MaxHp, CurrentHp + hpGain);
                    if (nextHp != CurrentHp)
                    {
                        CurrentHp = nextHp;
                        changed = true;
                    }
                }

                if (CurrentHp >= MaxHp)
                {
                    _hpRegenAccumulator = 0f;
                }
            }
            else
            {
                _hpRegenAccumulator = 0f;
            }

            if (CurrentMana < MaxMana && Settings.ManaRegenPerSecond > 0f)
            {
                _manaRegenAccumulator += Settings.ManaRegenPerSecond * deltaTime;
                int manaGain = (int)_manaRegenAccumulator;
                if (manaGain > 0)
                {
                    _manaRegenAccumulator -= manaGain;
                    int nextMana = Math.Min(MaxMana, CurrentMana + manaGain);
                    if (nextMana != CurrentMana)
                    {
                        CurrentMana = nextMana;
                        changed = true;
                    }
                }

                if (CurrentMana >= MaxMana)
                {
                    _manaRegenAccumulator = 0f;
                }
            }
            else
            {
                _manaRegenAccumulator = 0f;
            }

            if (changed)
            {
                OnVitalsChanged?.Invoke();
            }
        }

        public int TakeDamage(int amount)
        {
            if (amount <= 0 || CurrentHp <= 0)
            {
                return 0;
            }

            int nextHp = Math.Max(0, CurrentHp - amount);
            int actualDamage = CurrentHp - nextHp;
            if (actualDamage <= 0)
            {
                return 0;
            }

            CurrentHp = nextHp;
            OnVitalsChanged?.Invoke();
            OnDamageTaken?.Invoke(actualDamage);
            return actualDamage;
        }

        public void Revive(float hpFraction = 0.4f)
        {
            float clamped = Clamp01(hpFraction);
            int targetHp = Math.Max(1, (int)Math.Round(MaxHp * clamped, MidpointRounding.AwayFromZero));
            CurrentHp = Math.Min(MaxHp, targetHp);
            _hpRegenAccumulator = 0f;
            OnVitalsChanged?.Invoke();
        }

        public int Heal(int amount)
        {
            if (amount <= 0 || CurrentHp >= MaxHp)
            {
                return 0;
            }

            int nextHp = Math.Min(MaxHp, CurrentHp + amount);
            int actualHealed = nextHp - CurrentHp;
            if (actualHealed <= 0)
            {
                return 0;
            }

            CurrentHp = nextHp;
            if (CurrentHp >= MaxHp)
            {
                _hpRegenAccumulator = 0f;
            }

            OnVitalsChanged?.Invoke();
            return actualHealed;
        }

        public bool TrySpendMana(int amount)
        {
            if (amount < 0)
            {
                return false;
            }

            if (amount == 0)
            {
                return true;
            }

            if (CurrentMana < amount)
            {
                return false;
            }

            CurrentMana -= amount;
            OnVitalsChanged?.Invoke();
            return true;
        }

        public int RestoreMana(int amount)
        {
            if (amount <= 0 || CurrentMana >= MaxMana)
            {
                return 0;
            }

            int nextMana = Math.Min(MaxMana, CurrentMana + amount);
            int actualRestored = nextMana - CurrentMana;
            if (actualRestored <= 0)
            {
                return 0;
            }

            CurrentMana = nextMana;
            if (CurrentMana >= MaxMana)
            {
                _manaRegenAccumulator = 0f;
            }

            OnVitalsChanged?.Invoke();
            return actualRestored;
        }

        /// <summary>
        /// Adds experience points, handling multi-level-ups, stat growth,
        /// and full HP/Mana refill on level-up. Returns the number of levels gained.
        /// </summary>
        public int AddExperience(int amount)
        {
            if (amount <= 0 || Level >= Settings.MaxLevel)
            {
                return 0;
            }

            int startLevel = Level;
            CurrentXp += amount;

            while (Level < Settings.MaxLevel && CurrentXp >= XpToNextLevel)
            {
                CurrentXp -= XpToNextLevel;
                Level++;
                MaxHp = VitalsRules.GetMaxHp(Settings, Level);
                MaxMana = VitalsRules.GetMaxMana(Settings, Level);
                XpToNextLevel = VitalsRules.GetXpToNextLevel(Settings, Level);
            }

            if (Level >= Settings.MaxLevel)
            {
                CurrentXp = 0;
            }

            int levelsGained = Level - startLevel;
            if (levelsGained > 0)
            {
                CurrentHp = MaxHp;
                CurrentMana = MaxMana;
                _hpRegenAccumulator = 0f;
                _manaRegenAccumulator = 0f;
            }

            OnVitalsChanged?.Invoke();

            if (levelsGained > 0 && OnLevelUp != null)
            {
                for (int newLevel = startLevel + 1; newLevel <= Level; newLevel++)
                {
                    OnLevelUp.Invoke(newLevel);
                }
            }

            return levelsGained;
        }

        public int CalculateFishingXp(int rarityTier, bool isPerfect)
        {
            return VitalsRules.CalculateFishingXp(rarityTier, isPerfect);
        }

        private void ResetToLevelOne(bool notify)
        {
            Level = 1;
            CurrentXp = 0;
            MaxHp = VitalsRules.GetMaxHp(Settings, Level);
            MaxMana = VitalsRules.GetMaxMana(Settings, Level);
            XpToNextLevel = VitalsRules.GetXpToNextLevel(Settings, Level);
            CurrentHp = MaxHp;
            CurrentMana = MaxMana;
            _hpRegenAccumulator = 0f;
            _manaRegenAccumulator = 0f;

            if (notify)
            {
                OnVitalsChanged?.Invoke();
            }
        }

        private static float Clamp01(float value)
        {
            if (value <= 0f)
            {
                return 0f;
            }

            return value >= 1f ? 1f : value;
        }
    }
}
