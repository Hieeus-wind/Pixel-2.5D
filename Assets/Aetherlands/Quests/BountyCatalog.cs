using System;
using System.Collections.Generic;

namespace Aetherlands.Quests
{
    /// <summary>
    /// Deterministic catalog of 6 Village Noticeboard bounties rotating 3 active daily
    /// bounties per in-game day (1 Fishing, 1 Forest Gathering, 1 Co-op Combat/Boss).
    /// </summary>
    public static class BountyCatalog
    {
        private static readonly BountyDefinition[] FishingBounties =
        {
            new BountyDefinition(
                id: "bounty_fish_harbor",
                kind: BountyKind.CatchFish,
                titleEn: "Harbor Angler's Quota",
                titleVi: "Chỉ Tiêu Câu Cá Bến Cảng",
                descriptionEn: "Catch 3 coastal fish along the pier or shoreline.",
                descriptionVi: "Câu 3 con cá ven biển tại cầu cảng hoặc bờ cát.",
                targetCount: 3,
                goldReward: 45,
                xpReward: 40,
                bonusItemId: "coastal_bait",
                bonusItemCount: 3,
                isCoopBounty: false),
            new BountyDefinition(
                id: "bounty_fish_nocturnal",
                kind: BountyKind.CatchFish,
                titleEn: "Tide & Starlight Catch",
                titleVi: "Mẻ Cá Thủy Triều & Ánh Sao",
                descriptionEn: "Reel in 5 fish from coastal waters (day or night).",
                descriptionVi: "Câu thành công 5 con cá ở vùng biển (ngày hoặc đêm).",
                targetCount: 5,
                goldReward: 85,
                xpReward: 70,
                bonusItemId: "moonshard",
                bonusItemCount: 1,
                isCoopBounty: false)
        };

        private static readonly BountyDefinition[] GatheringBounties =
        {
            new BountyDefinition(
                id: "bounty_harvest_grove",
                kind: BountyKind.HarvestResource,
                titleEn: "Whispering Grove Supplies",
                titleVi: "Thu Hoạch Rừng Thì Thầm",
                descriptionEn: "Harvest 3 resource nodes in Whispering Forest.",
                descriptionVi: "Thu hoạch 3 điểm tài nguyên tại Rừng Thì Thầm.",
                targetCount: 3,
                goldReward: 40,
                xpReward: 35,
                bonusItemId: "herbal_tonic",
                bonusItemCount: 1,
                isCoopBounty: false),
            new BountyDefinition(
                id: "bounty_harvest_expedition",
                kind: BountyKind.HarvestResource,
                titleEn: "Crystal & Timber Expedition",
                titleVi: "Chuyến Thám Hiểm Gỗ & Pha Lê",
                descriptionEn: "Harvest 5 forest timber, herb, or crystal nodes.",
                descriptionVi: "Thu hoạch 5 điểm gỗ, thảo dược hoặc pha lê trong rừng.",
                targetCount: 5,
                goldReward: 75,
                xpReward: 65,
                bonusItemId: "blue_crystal",
                bonusItemCount: 2,
                isCoopBounty: false)
        };

        private static readonly BountyDefinition[] CoopCombatBounties =
        {
            new BountyDefinition(
                id: "bounty_coop_patrol",
                kind: BountyKind.DefeatEnemy,
                titleEn: "Co-op Coastal Patrol",
                titleVi: "Tuần Tra Hợp Tác Ven Biển",
                descriptionEn: "Defeat 4 hostile creatures solo or with allies.",
                descriptionVi: "Đánh bại 4 quái vật một mình hoặc cùng đồng đội.",
                targetCount: 4,
                goldReward: 95,
                xpReward: 85,
                bonusItemId: "coastal_potion",
                bonusItemCount: 2,
                isCoopBounty: true),
            new BountyDefinition(
                id: "bounty_coop_reef_warden",
                kind: BountyKind.DefeatBoss,
                titleEn: "Co-op Raid: Reef Warden",
                titleVi: "Đột Kích Hợp Tác: Vệ Thần Đá Ngầm",
                descriptionEn: "Defeat the Reef Warden Boss in Sunken Reef Arena.",
                descriptionVi: "Đánh bại Boss Vệ Thần Đá Ngầm tại Đấu Trường Đá Ngầm.",
                targetCount: 1,
                goldReward: 180,
                xpReward: 160,
                bonusItemId: "tidal_pearl",
                bonusItemCount: 2,
                isCoopBounty: true)
        };

        private static readonly BountyDefinition[] AllCatalogBounties =
        {
            FishingBounties[0],
            FishingBounties[1],
            GatheringBounties[0],
            GatheringBounties[1],
            CoopCombatBounties[0],
            CoopCombatBounties[1]
        };

        public static IReadOnlyList<BountyDefinition> AllBounties => AllCatalogBounties;

        public static BountyDefinition[] GetDailyBounties(int dayIndex)
        {
            int fishIdx = PositiveMod(dayIndex, FishingBounties.Length);
            int gatherIdx = PositiveMod(dayIndex, GatheringBounties.Length);
            int combatIdx = PositiveMod(dayIndex, CoopCombatBounties.Length);

            return new[]
            {
                FishingBounties[fishIdx],
                GatheringBounties[gatherIdx],
                CoopCombatBounties[combatIdx]
            };
        }

        private static int PositiveMod(int value, int modulus)
        {
            if (modulus <= 0) return 0;
            int rem = value % modulus;
            return rem < 0 ? rem + modulus : rem;
        }
    }
}
