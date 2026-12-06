using System;
using System.Collections.Generic;

namespace Aetherlands.Quests
{
    /// <summary>
    /// Pure C# tracker for the active in-game day's 3 Noticeboard bounties.
    /// Supports progress clamping, idempotent reward claiming, and clean day rollover reset.
    /// </summary>
    public sealed class BountyTrackerModel
    {
        private readonly List<ActiveBountyState> _activeBounties = new List<ActiveBountyState>(3);

        public int CurrentDayIndex { get; private set; } = -1;
        public IReadOnlyList<ActiveBountyState> ActiveBounties => _activeBounties;

        public event Action OnBountiesChanged;

        public BountyTrackerModel(int initialDayIndex = 0)
        {
            LoadDayInternal(initialDayIndex, notify: false);
        }

        public bool EnsureDay(int dayIndex)
        {
            if (dayIndex == CurrentDayIndex && _activeBounties.Count > 0)
            {
                return false;
            }

            LoadDayInternal(dayIndex, notify: true);
            return true;
        }

        public int RecordProgress(BountyKind kind, int amount = 1)
        {
            if (amount <= 0)
            {
                return 0;
            }

            int updated = 0;
            for (int i = 0; i < _activeBounties.Count; i++)
            {
                ActiveBountyState state = _activeBounties[i];
                if (state.Definition.Kind != kind || state.IsClaimed)
                {
                    continue;
                }

                if (state.Progress >= state.Definition.TargetCount)
                {
                    continue;
                }

                int nextProgress = Math.Min(state.Definition.TargetCount, state.Progress + amount);
                if (nextProgress != state.Progress)
                {
                    state.Progress = nextProgress;
                    updated++;
                }
            }

            if (updated > 0)
            {
                OnBountiesChanged?.Invoke();
            }

            return updated;
        }

        public bool TryClaimReward(string bountyId, out BountyDefinition reward)
        {
            reward = null;
            if (string.IsNullOrEmpty(bountyId))
            {
                return false;
            }

            for (int i = 0; i < _activeBounties.Count; i++)
            {
                ActiveBountyState state = _activeBounties[i];
                if (!string.Equals(state.Definition.Id, bountyId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!state.CanClaim)
                {
                    return false;
                }

                state.IsClaimed = true;
                reward = state.Definition;
                OnBountiesChanged?.Invoke();
                return true;
            }

            return false;
        }

        public int ClaimableCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _activeBounties.Count; i++)
                {
                    if (_activeBounties[i].CanClaim)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public bool HasAnyClaimable()
        {
            return ClaimableCount > 0;
        }

        private void LoadDayInternal(int dayIndex, bool notify)
        {
            CurrentDayIndex = dayIndex;
            _activeBounties.Clear();

            BountyDefinition[] daily = BountyCatalog.GetDailyBounties(dayIndex);
            for (int i = 0; i < daily.Length; i++)
            {
                _activeBounties.Add(new ActiveBountyState(daily[i]));
            }

            if (notify)
            {
                OnBountiesChanged?.Invoke();
            }
        }
    }
}
