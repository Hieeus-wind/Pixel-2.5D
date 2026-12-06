using System;

namespace Aetherlands.Quests
{
    public enum BountyKind
    {
        CatchFish = 0,
        HarvestResource = 1,
        DefeatEnemy = 2,
        DefeatBoss = 3
    }

    public sealed class BountyDefinition
    {
        public string Id { get; }
        public BountyKind Kind { get; }
        public string TitleEn { get; }
        public string TitleVi { get; }
        public string DescriptionEn { get; }
        public string DescriptionVi { get; }
        public int TargetCount { get; }
        public int GoldReward { get; }
        public int XpReward { get; }
        public string BonusItemId { get; }
        public int BonusItemCount { get; }
        public bool IsCoopBounty { get; }

        public BountyDefinition(
            string id,
            BountyKind kind,
            string titleEn,
            string titleVi,
            string descriptionEn,
            string descriptionVi,
            int targetCount,
            int goldReward,
            int xpReward,
            string bonusItemId,
            int bonusItemCount,
            bool isCoopBounty)
        {
            Id = id ?? string.Empty;
            Kind = kind;
            TitleEn = titleEn ?? string.Empty;
            TitleVi = titleVi ?? string.Empty;
            DescriptionEn = descriptionEn ?? string.Empty;
            DescriptionVi = descriptionVi ?? string.Empty;
            TargetCount = Math.Max(1, targetCount);
            GoldReward = Math.Max(0, goldReward);
            XpReward = Math.Max(0, xpReward);
            BonusItemId = bonusItemId ?? string.Empty;
            BonusItemCount = Math.Max(0, bonusItemCount);
            IsCoopBounty = isCoopBounty;
        }
    }

    public sealed class ActiveBountyState
    {
        public BountyDefinition Definition { get; }
        public int Progress { get; internal set; }
        public bool IsClaimed { get; internal set; }

        public bool IsCompleted => Progress >= Definition.TargetCount;
        public bool CanClaim => IsCompleted && !IsClaimed;

        public float CompletionRatio => Definition.TargetCount > 0
            ? Math.Min(1f, (float)Progress / Definition.TargetCount)
            : 1f;

        public ActiveBountyState(BountyDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Progress = 0;
            IsClaimed = false;
        }
    }
}
