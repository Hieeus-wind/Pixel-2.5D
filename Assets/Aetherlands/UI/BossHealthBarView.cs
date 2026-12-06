using Aetherlands.Coast;
using Aetherlands.Combat;
using Aetherlands.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Silver-Steel &amp; Slate-Navy top-center Boss Health Bar (positioned cleanly below the hotbar)
    /// plus a Downed / Respawn status banner. Listens to CombatEnemyController.OnBossStatusChanged
    /// and PlayerCombatController.OnLocalDownedChanged with zero per-frame allocations.
    /// </summary>
    public sealed class BossHealthBarView
    {
        readonly GameObject bossRoot;
        readonly Text bossTitleText;
        readonly Text bossHpText;
        readonly RectTransform bossFillRect;

        readonly GameObject downedRoot;
        readonly Text downedTitleText;
        readonly Text downedSubText;

        readonly GameObject victoryRoot;
        readonly Text victoryTitleText;
        readonly Text victorySubText;
        readonly VictoryBannerFader victoryFader;

        bool hudVisible = true;
        bool bossActive;
        bool downedActive;
        int lastDownedSeconds = -1;
        string lastBossName;
        int lastBossPhase = 1;

        public BossHealthBarView(Transform canvasRoot, CoastalUiSpriteBank sprites, Font font)
        {
            // Top-center Boss Health Bar (below the 9-slot Hotbar).
            bossRoot = CoastalUiFactory.CreatePanel("BossHealthBarRoot", canvasRoot, sprites.SilverPanel, Image.Type.Sliced, false, out var bossRect);
            bossRect.anchorMin = new Vector2(0.5f, 1f);
            bossRect.anchorMax = new Vector2(0.5f, 1f);
            bossRect.pivot = new Vector2(0.5f, 1f);
            bossRect.anchoredPosition = new Vector2(0f, -96f);
            bossRect.sizeDelta = new Vector2(468f, 54f);

            var bossInner = CoastalUiFactory.CreatePanel("BossInner", bossRoot.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var biRect);
            CoastalUiFactory.Stretch(biRect, 5f, 5f, 5f, 5f);

            bossTitleText = CoastalUiFactory.CreateText("BossName", bossInner.transform, font, "REEF WARDEN", 13, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            bossTitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            bossTitleText.rectTransform.anchorMax = new Vector2(0.72f, 1f);
            bossTitleText.rectTransform.pivot = new Vector2(0f, 1f);
            bossTitleText.rectTransform.anchoredPosition = new Vector2(10f, -3f);
            bossTitleText.rectTransform.sizeDelta = new Vector2(-10f, 20f);

            bossHpText = CoastalUiFactory.CreateText("BossHp", bossInner.transform, font, "0 / 0", 12, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleRight, FontStyle.Bold, false, true);
            bossHpText.rectTransform.anchorMin = new Vector2(0.72f, 1f);
            bossHpText.rectTransform.anchorMax = new Vector2(1f, 1f);
            bossHpText.rectTransform.pivot = new Vector2(1f, 1f);
            bossHpText.rectTransform.anchoredPosition = new Vector2(-10f, -3f);
            bossHpText.rectTransform.sizeDelta = new Vector2(-10f, 20f);

            var barFrame = CoastalUiFactory.CreatePanel("BossBarFrame", bossInner.transform, sprites.VitalsBarFrame, Image.Type.Sliced, false, out var bfRect);
            bfRect.anchorMin = new Vector2(0f, 0f);
            bfRect.anchorMax = new Vector2(1f, 0f);
            bfRect.pivot = new Vector2(0.5f, 0f);
            bfRect.anchoredPosition = new Vector2(0f, 6f);
            bfRect.sizeDelta = new Vector2(-18f, 14f);

            var barFill = CoastalUiFactory.CreatePanel("BossBarFill", barFrame.transform, sprites.HpBarFill, Image.Type.Sliced, false, out bossFillRect);
            barFill.GetComponent<Image>().color = Color.white;
            bossFillRect.anchorMin = new Vector2(0f, 0f);
            bossFillRect.anchorMax = new Vector2(1f, 1f);
            bossFillRect.offsetMin = new Vector2(2f, 2f);
            bossFillRect.offsetMax = new Vector2(-2f, -2f);

            bossRoot.SetActive(false);

            // Downed / Respawn Banner (above the bottom-center portal prompt).
            downedRoot = CoastalUiFactory.CreatePanel("DownedBannerRoot", canvasRoot, sprites.SilverPanel, Image.Type.Sliced, false, out var downedRect);
            downedRect.anchorMin = new Vector2(0.5f, 0f);
            downedRect.anchorMax = new Vector2(0.5f, 0f);
            downedRect.pivot = new Vector2(0.5f, 0f);
            downedRect.anchoredPosition = new Vector2(0f, 92f);
            downedRect.sizeDelta = new Vector2(468f, 62f);

            var downedInner = CoastalUiFactory.CreatePanel("DownedInner", downedRoot.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var diRect);
            CoastalUiFactory.Stretch(diRect, 5f, 5f, 5f, 5f);

            downedTitleText = CoastalUiFactory.CreateText("DownedTitle", downedInner.transform, font, GameLocalization.T("DOWNED — AWAITING REVIVE", "GỤC NGÃ — CHỜ HỒI SINH"), 14, CoastalUiPixelArt.CoralLight, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            downedTitleText.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            downedTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            downedTitleText.rectTransform.offsetMin = new Vector2(8f, 0f);
            downedTitleText.rectTransform.offsetMax = new Vector2(-8f, -2f);

            downedSubText = CoastalUiFactory.CreateText("DownedSub", downedInner.transform, font, GameLocalization.T("[E] Ally Revive  |  Respawning at Coastal Village...", "[E] Hồi sinh đồng đội  |  Đang hồi sinh tại Làng Ven Biển..."), 12, CoastalUiPixelArt.LanternGlow, TextAnchor.MiddleCenter, FontStyle.Normal, false, true);
            downedSubText.rectTransform.anchorMin = new Vector2(0f, 0f);
            downedSubText.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            downedSubText.rectTransform.offsetMin = new Vector2(8f, 2f);
            downedSubText.rectTransform.offsetMax = new Vector2(-8f, 0f);

            downedRoot.SetActive(false);

            // Silver-Steel & Gold Boss Defeated Victory Banner (auto-fades after 4 seconds).
            victoryRoot = CoastalUiFactory.CreatePanel("BossVictoryBannerRoot", canvasRoot, sprites.SilverPanel, Image.Type.Sliced, false, out var victoryRect);
            victoryRect.anchorMin = new Vector2(0.5f, 1f);
            victoryRect.anchorMax = new Vector2(0.5f, 1f);
            victoryRect.pivot = new Vector2(0.5f, 1f);
            victoryRect.anchoredPosition = new Vector2(0f, -158f);
            victoryRect.sizeDelta = new Vector2(468f, 66f);

            var victoryInner = CoastalUiFactory.CreatePanel("BossVictoryInner", victoryRoot.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var viRect);
            CoastalUiFactory.Stretch(viRect, 5f, 5f, 5f, 5f);

            victoryTitleText = CoastalUiFactory.CreateText("BossVictoryTitle", victoryInner.transform, font, GameLocalization.T("BOSS DEFEATED!", "ĐÃ HẠ GỤC BOSS!"), 16, CoastalUiPixelArt.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            victoryTitleText.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            victoryTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            victoryTitleText.rectTransform.offsetMin = new Vector2(8f, 0f);
            victoryTitleText.rectTransform.offsetMax = new Vector2(-8f, -2f);

            victorySubText = CoastalUiFactory.CreateText("BossVictorySub", victoryInner.transform, font, string.Empty, 12, CoastalUiPixelArt.LanternGlow, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            victorySubText.rectTransform.anchorMin = new Vector2(0f, 0f);
            victorySubText.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            victorySubText.rectTransform.offsetMin = new Vector2(8f, 3f);
            victorySubText.rectTransform.offsetMax = new Vector2(-8f, 0f);

            victoryFader = victoryRoot.AddComponent<VictoryBannerFader>();
            victoryRoot.SetActive(false);

            CombatEnemyController.OnBossStatusChanged += HandleBossStatusChanged;
            CombatEnemyController.OnBossDefeatedGlobal += HandleBossDefeatedGlobal;
            PlayerCombatController.OnLocalDownedChanged += HandleLocalDownedChanged;
        }

        public void ShowBossDefeatedBanner(string bossName, string lootSummary)
        {
            if (victoryRoot == null || victoryFader == null)
            {
                return;
            }

            string cleanName = string.IsNullOrWhiteSpace(bossName) ? "BOSS" : bossName.Trim().ToUpperInvariant();
            string cleanLoot = string.IsNullOrWhiteSpace(lootSummary) ? string.Empty : lootSummary.Trim();
            victoryTitleText.text = GameLocalization.T("BOSS DEFEATED!", "ĐÃ HẠ GỤC BOSS!");
            victorySubText.text = string.IsNullOrEmpty(cleanLoot)
                ? cleanName
                : string.Concat(cleanName, "  |  ", cleanLoot);

            if (hudVisible)
            {
                victoryRoot.SetActive(true);
            }

            victoryFader.Show(4f);
        }

        public void RefreshLocalization()
        {
            if (downedTitleText != null)
            {
                downedTitleText.text = GameLocalization.T("DOWNED — AWAITING REVIVE", "GỤC NGÃ — CHỜ HỒI SINH");
            }

            if (downedSubText != null)
            {
                downedSubText.text = downedActive && lastDownedSeconds >= 0
                    ? GameLocalization.TF("[E] Ally Revive  |  Respawning at Coastal Village in {0}s", "[E] Hồi sinh đồng đội  |  Hồi sinh tại Làng Ven Biển sau {0}s", lastDownedSeconds)
                    : GameLocalization.T("[E] Ally Revive  |  Respawning at Coastal Village...", "[E] Hồi sinh đồng đội  |  Đang hồi sinh tại Làng Ven Biển...");
            }

            if (victoryTitleText != null)
            {
                victoryTitleText.text = GameLocalization.T("BOSS DEFEATED!", "ĐÃ HẠ GỤC BOSS!");
            }

            if (bossActive && bossTitleText != null)
            {
                string displayName = string.IsNullOrWhiteSpace(lastBossName) ? "BOSS" : lastBossName.ToUpperInvariant();
                bossTitleText.text = lastBossPhase >= 2
                    ? GameLocalization.TF("{0}  [PHASE {1}]", "{0}  [GIAI ĐOẠN {1}]", displayName, lastBossPhase)
                    : displayName;
            }
        }

        public void SetVisible(bool visible)
        {
            hudVisible = visible;
            SyncVisibility();
        }

        public void Dispose()
        {
            CombatEnemyController.OnBossStatusChanged -= HandleBossStatusChanged;
            CombatEnemyController.OnBossDefeatedGlobal -= HandleBossDefeatedGlobal;
            PlayerCombatController.OnLocalDownedChanged -= HandleLocalDownedChanged;
        }

        void HandleBossDefeatedGlobal(CombatEnemyController boss)
        {
            string bossName = boss != null ? boss.Stats.DisplayName : "Reef Warden";
            string lootSummary = GameLocalization.TF(
                "+2 {0}, +3 {1}",
                "+2 {0}, +3 {1}",
                GameLocalization.GetItemName(ItemIds.TidalPearl, "Tidal Pearl"),
                GameLocalization.GetItemName(ItemIds.BlueCrystal, "Blue Crystal"));
            ShowBossDefeatedBanner(bossName, lootSummary);
        }

        void HandleBossStatusChanged(bool visible, string bossName, int hp, int maxHp, int phase)
        {
            bossActive = visible && maxHp > 0 && hp > 0;
            if (bossActive)
            {
                lastBossName = bossName;
                lastBossPhase = phase;
                string displayName = string.IsNullOrWhiteSpace(bossName) ? "BOSS" : bossName.ToUpperInvariant();
                bossTitleText.text = phase >= 2
                    ? GameLocalization.TF("{0}  [PHASE {1}]", "{0}  [GIAI ĐOẠN {1}]", displayName, phase)
                    : displayName;
                bossHpText.text = string.Concat(hp.ToString(), " / ", maxHp.ToString());

                float ratio = Mathf.Clamp01((float)hp / maxHp);
                bossFillRect.anchorMax = new Vector2(ratio, 1f);
            }

            SyncVisibility();
        }

        void HandleLocalDownedChanged(bool downed, float remainingSeconds)
        {
            downedActive = downed;
            if (downedActive)
            {
                int sec = Mathf.Max(0, Mathf.CeilToInt(remainingSeconds));
                if (sec != lastDownedSeconds)
                {
                    lastDownedSeconds = sec;
                    downedSubText.text = GameLocalization.TF(
                        "[E] Ally Revive  |  Respawning at Coastal Village in {0}s",
                        "[E] Hồi sinh đồng đội  |  Hồi sinh tại Làng Ven Biển sau {0}s",
                        sec);
                }
            }
            else
            {
                lastDownedSeconds = -1;
            }

            SyncVisibility();
        }

        void SyncVisibility()
        {
            if (bossRoot != null)
            {
                bool showBoss = hudVisible && bossActive;
                if (bossRoot.activeSelf != showBoss)
                {
                    bossRoot.SetActive(showBoss);
                }
            }

            if (downedRoot != null)
            {
                bool showDowned = hudVisible && downedActive;
                if (downedRoot.activeSelf != showDowned)
                {
                    downedRoot.SetActive(showDowned);
                }
            }

            if (victoryRoot != null && victoryFader != null)
            {
                bool showVictory = hudVisible && victoryFader.IsShowing;
                if (victoryRoot.activeSelf != showVictory)
                {
                    victoryRoot.SetActive(showVictory);
                }
            }
        }

        sealed class VictoryBannerFader : MonoBehaviour
        {
            const float FadeOutSeconds = 0.8f;

            CanvasGroup canvasGroup;
            float remaining;

            public bool IsShowing => remaining > 0f;

            public void Show(float durationSeconds)
            {
                if (canvasGroup == null)
                {
                    canvasGroup = GetComponent<CanvasGroup>();
                    if (canvasGroup == null)
                    {
                        canvasGroup = gameObject.AddComponent<CanvasGroup>();
                    }
                    canvasGroup.blocksRaycasts = false;
                    canvasGroup.interactable = false;
                }

                remaining = Mathf.Max(0.25f, durationSeconds);
                canvasGroup.alpha = 1f;
            }

            void Update()
            {
                if (remaining <= 0f)
                {
                    return;
                }

                remaining -= Time.unscaledDeltaTime;
                if (remaining <= 0f)
                {
                    remaining = 0f;
                    if (canvasGroup != null)
                    {
                        canvasGroup.alpha = 0f;
                    }
                    gameObject.SetActive(false);
                    return;
                }

                if (canvasGroup != null)
                {
                    canvasGroup.alpha = remaining < FadeOutSeconds
                        ? Mathf.Clamp01(remaining / FadeOutSeconds)
                        : 1f;
                }
            }
        }
    }
}
