using Aetherlands.Combat;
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
        readonly Text downedSubText;

        bool hudVisible = true;
        bool bossActive;
        bool downedActive;
        int lastDownedSeconds = -1;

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

            var downedTitle = CoastalUiFactory.CreateText("DownedTitle", downedInner.transform, font, "DOWNED — AWAITING REVIVE", 14, CoastalUiPixelArt.CoralLight, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            downedTitle.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            downedTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            downedTitle.rectTransform.offsetMin = new Vector2(8f, 0f);
            downedTitle.rectTransform.offsetMax = new Vector2(-8f, -2f);

            downedSubText = CoastalUiFactory.CreateText("DownedSub", downedInner.transform, font, "[E] Ally Revive  |  Respawning at Coastal Village...", 12, CoastalUiPixelArt.LanternGlow, TextAnchor.MiddleCenter, FontStyle.Normal, false, true);
            downedSubText.rectTransform.anchorMin = new Vector2(0f, 0f);
            downedSubText.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            downedSubText.rectTransform.offsetMin = new Vector2(8f, 2f);
            downedSubText.rectTransform.offsetMax = new Vector2(-8f, 0f);

            downedRoot.SetActive(false);

            CombatEnemyController.OnBossStatusChanged += HandleBossStatusChanged;
            PlayerCombatController.OnLocalDownedChanged += HandleLocalDownedChanged;
        }

        public void SetVisible(bool visible)
        {
            hudVisible = visible;
            SyncVisibility();
        }

        public void Dispose()
        {
            CombatEnemyController.OnBossStatusChanged -= HandleBossStatusChanged;
            PlayerCombatController.OnLocalDownedChanged -= HandleLocalDownedChanged;
        }

        void HandleBossStatusChanged(bool visible, string bossName, int hp, int maxHp, int phase)
        {
            bossActive = visible && maxHp > 0 && hp > 0;
            if (bossActive)
            {
                string displayName = string.IsNullOrWhiteSpace(bossName) ? "BOSS" : bossName.ToUpperInvariant();
                bossTitleText.text = phase >= 2
                    ? string.Concat(displayName, "  [PHASE ", phase.ToString(), "]")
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
                    downedSubText.text = string.Concat("[E] Ally Revive  |  Respawning at Coastal Village in ", sec.ToString(), "s");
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
        }
    }
}
