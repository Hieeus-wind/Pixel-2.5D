using System.Collections.Generic;
using Aetherlands.Economy;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Shared cache of procedurally generated Silver-Steel & Deep Slate-Navy pixel-art UI sprites,
    /// ornate RPG frames, Traveler portrait/full-body sprites, silhouettes, stat/tab icons,
    /// and item icons. Owned and disposed by CoastalGameHudController in OnDestroy.
    /// </summary>
    public sealed class CoastalUiSpriteBank
    {
        readonly List<Object> ownedResources = new List<Object>(128);
        readonly Dictionary<string, Sprite> itemIcons = new Dictionary<string, Sprite>(16);

        // Core 9-slice frames & slots
        public Sprite SolidWhite { get; private set; }
        public Sprite SilverPanel { get; private set; }
        public Sprite SlateInnerBox { get; private set; }
        public Sprite SilverHeader { get; private set; }
        public Sprite RecessedSlot { get; private set; }
        public Sprite EquipmentSlot { get; private set; }
        public Sprite ActiveSlotFrame { get; private set; }

        // Compatibility aliases (mapped to unified Silver-Steel & Slate-Navy sprites)
        public Sprite TimberPanel => SilverPanel;
        public Sprite ParchmentCard => SlateInnerBox;
        public Sprite NavyHeader => SilverHeader;

        // Buttons & controls
        public Sprite SilverButton { get; private set; }
        public Sprite SlateButton { get; private set; }
        public Sprite WoodButton => SilverButton;
        public Sprite TealButton { get; private set; }
        public Sprite GoldButton { get; private set; }
        public Sprite CoralButton { get; private set; }
        public Sprite TabActiveButton { get; private set; }
        public Sprite TabInactiveButton { get; private set; }
        public Sprite InputFieldBg { get; private set; }
        public Sprite CloseBadge { get; private set; }

        // Ornamental RPG chrome & traveler portraits
        public Sprite HotbarWingLeft { get; private set; }
        public Sprite HotbarWingRight { get; private set; }
        public Sprite DiamondClasp { get; private set; }
        public Sprite PortraitFrame { get; private set; }
        public Sprite TravelerPortrait { get; private set; }
        public Sprite TravelerFullBody { get; private set; }

        // Equipment silhouettes
        public Sprite SilhouetteHat { get; private set; }
        public Sprite SilhouetteTunic { get; private set; }
        public Sprite SilhouetteLegs { get; private set; }
        public Sprite SilhouetteBoots { get; private set; }
        public Sprite SilhouetteRod { get; private set; }
        public Sprite SilhouetteRing { get; private set; }

        // Stat, currency & tab icons
        public Sprite GoldCoinIcon { get; private set; }
        public Sprite DollarCoinIcon { get; private set; }
        public Sprite HeartIcon { get; private set; }
        public Sprite ManaIcon { get; private set; }
        public Sprite LightningIcon { get; private set; }
        public Sprite SwordIcon { get; private set; }
        public Sprite ShieldIcon { get; private set; }
        public Sprite LevelCrestIcon { get; private set; }
        public Sprite BackpackTabIcon { get; private set; }
        public Sprite AnvilTabIcon { get; private set; }
        public Sprite SocialTabIcon { get; private set; }

        // Vitals bars & banners
        public Sprite VitalsBarFrame { get; private set; }
        public Sprite HpBarFill { get; private set; }
        public Sprite ManaBarFill { get; private set; }
        public Sprite XpBarFill { get; private set; }
        public Sprite LevelBadge { get; private set; }
        public Sprite LevelUpBanner { get; private set; }

        public CoastalUiSpriteBank()
        {
            SolidWhite = CoastalUiPixelArt.CreateSolidSprite(Color.white, ownedResources);
            SilverPanel = CoastalUiPixelArt.CreateSilverFramePanel(ownedResources);
            SlateInnerBox = CoastalUiPixelArt.CreateSlateInnerBox(ownedResources);
            SilverHeader = CoastalUiPixelArt.CreateSilverHeaderPanel(ownedResources);
            RecessedSlot = CoastalUiPixelArt.CreateRecessedSlotSprite(ownedResources);
            EquipmentSlot = CoastalUiPixelArt.CreateEquipmentSlotSprite(ownedResources);
            ActiveSlotFrame = CoastalUiPixelArt.CreateActiveSlotFrameSprite(ownedResources);

            SilverButton = CoastalUiPixelArt.CreateSilverButton(ownedResources);
            SlateButton = CoastalUiPixelArt.CreateSlateButton(ownedResources);
            TealButton = CoastalUiPixelArt.CreateTealButton(ownedResources);
            GoldButton = CoastalUiPixelArt.CreateGoldButton(ownedResources);
            CoralButton = CoastalUiPixelArt.CreateCoralButton(ownedResources);
            TabActiveButton = CoastalUiPixelArt.CreateTabActiveButton(ownedResources);
            TabInactiveButton = CoastalUiPixelArt.CreateTabInactiveButton(ownedResources);
            InputFieldBg = CoastalUiPixelArt.CreateInputFieldSprite(ownedResources);
            CloseBadge = CoastalUiPixelArt.CreateCloseBadgeSprite(ownedResources);

            HotbarWingLeft = CoastalUiPixelArt.CreateHotbarWingSprite(false, ownedResources);
            HotbarWingRight = CoastalUiPixelArt.CreateHotbarWingSprite(true, ownedResources);
            DiamondClasp = CoastalUiPixelArt.CreateDiamondClaspSprite(ownedResources);
            PortraitFrame = CoastalUiPixelArt.CreatePortraitFrameSprite(ownedResources);
            TravelerPortrait = CoastalUiPixelArt.CreateTravelerPortraitSprite(ownedResources);
            TravelerFullBody = CoastalUiPixelArt.CreateTravelerFullBodySprite(ownedResources);

            SilhouetteHat = CoastalUiPixelArt.CreateSilhouetteIcon("hat", ownedResources);
            SilhouetteTunic = CoastalUiPixelArt.CreateSilhouetteIcon("tunic", ownedResources);
            SilhouetteLegs = CoastalUiPixelArt.CreateSilhouetteIcon("legs", ownedResources);
            SilhouetteBoots = CoastalUiPixelArt.CreateSilhouetteIcon("boots", ownedResources);
            SilhouetteRod = CoastalUiPixelArt.CreateSilhouetteIcon("rod", ownedResources);
            SilhouetteRing = CoastalUiPixelArt.CreateSilhouetteIcon("ring", ownedResources);

            GoldCoinIcon = CoastalUiPixelArt.CreateGoldCoinIcon(ownedResources);
            DollarCoinIcon = CoastalUiPixelArt.CreateDollarCoinIcon(ownedResources);
            HeartIcon = CoastalUiPixelArt.CreateHeartIcon(ownedResources);
            ManaIcon = CoastalUiPixelArt.CreateManaIcon(ownedResources);
            LightningIcon = CoastalUiPixelArt.CreateLightningIcon(ownedResources);
            SwordIcon = CoastalUiPixelArt.CreateSwordIcon(ownedResources);
            ShieldIcon = CoastalUiPixelArt.CreateShieldIcon(ownedResources);
            LevelCrestIcon = CoastalUiPixelArt.CreateLevelCrestIcon(ownedResources);
            BackpackTabIcon = CoastalUiPixelArt.CreateBackpackTabIcon(ownedResources);
            AnvilTabIcon = CoastalUiPixelArt.CreateAnvilTabIcon(ownedResources);
            SocialTabIcon = CoastalUiPixelArt.CreateSocialTabIcon(ownedResources);

            VitalsBarFrame = CoastalUiPixelArt.CreateVitalsBarFrameSprite(ownedResources);
            HpBarFill = CoastalUiPixelArt.CreateVitalsBarFillSprite(
                CoastalUiPixelArt.HpRed, CoastalUiPixelArt.HpRedLight, CoastalUiPixelArt.HpRedDark, ownedResources);
            ManaBarFill = CoastalUiPixelArt.CreateVitalsBarFillSprite(
                CoastalUiPixelArt.ManaBlue, CoastalUiPixelArt.ManaBlueLight, CoastalUiPixelArt.ManaBlueDark, ownedResources);
            XpBarFill = CoastalUiPixelArt.CreateVitalsBarFillSprite(
                CoastalUiPixelArt.XpGreen, CoastalUiPixelArt.XpGreenLight, CoastalUiPixelArt.XpGreenDark, ownedResources);
            LevelBadge = CoastalUiPixelArt.CreateLevelBadgeSprite(ownedResources);
            LevelUpBanner = CoastalUiPixelArt.CreateLevelUpBannerSprite(ownedResources);
        }

        public Sprite GetItemIcon(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            if (itemIcons.TryGetValue(itemId, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite created = ItemPixelArt.CreateUiSprite(itemId, ownedResources);
            if (created == null)
            {
                created = CoastalUiPixelArt.CreateItemIcon(itemId, ownedResources);
            }
            itemIcons[itemId] = created;
            return created;
        }

        public void Dispose()
        {
            itemIcons.Clear();
            for (int i = 0; i < ownedResources.Count; i++)
            {
                Object res = ownedResources[i];
                if (res == null) continue;
                if (Application.isPlaying)
                {
                    Object.Destroy(res);
                }
                else
                {
                    Object.DestroyImmediate(res);
                }
            }
            ownedResources.Clear();
        }
    }
}
