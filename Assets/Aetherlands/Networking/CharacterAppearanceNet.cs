using Aetherlands.Character;
using Fusion;

namespace Aetherlands.Networking
{
    /// <summary>
    /// Compact 28-byte INetworkStruct replicating a player's Stardew-style appearance
    /// over Photon Fusion 2 Shared Mode (State Authority writes once on spawn/change;
    /// remote peers reconstruct 32x48 sprites locally via CharacterSpriteCache).
    /// </summary>
    public struct CharacterAppearanceNet : INetworkStruct
    {
        public byte IsInitialized;
        public byte BodyType;
        public byte SkinToneIndex;
        public byte EyeStyle;
        public byte HairStyle;
        public byte ShirtStyle;
        public byte PantsStyle;
        public byte BootsStyle;
        public byte HatStyle;
        public byte AccessoryStyle;

        public ushort EyeColor565;
        public ushort HairColor565;
        public ushort ShirtColor565;
        public ushort PantsColor565;
        public ushort BootsColor565;
        public ushort HatColor565;
        public ushort AccessoryColor565;

        public static CharacterAppearanceNet FromData(CharacterAppearanceData raw)
        {
            var d = raw.Sanitized();
            return new CharacterAppearanceNet
            {
                IsInitialized = 1,
                BodyType = d.BodyType,
                SkinToneIndex = d.SkinToneIndex,
                EyeStyle = d.EyeStyle,
                HairStyle = d.HairStyle,
                ShirtStyle = d.ShirtStyle,
                PantsStyle = d.PantsStyle,
                BootsStyle = d.BootsStyle,
                HatStyle = d.HatStyle,
                AccessoryStyle = d.AccessoryStyle,
                EyeColor565 = CharacterAppearanceData.PackRgb565(d.EyeColor),
                HairColor565 = CharacterAppearanceData.PackRgb565(d.HairColor),
                ShirtColor565 = CharacterAppearanceData.PackRgb565(d.ShirtColor),
                PantsColor565 = CharacterAppearanceData.PackRgb565(d.PantsColor),
                BootsColor565 = CharacterAppearanceData.PackRgb565(d.BootsColor),
                HatColor565 = CharacterAppearanceData.PackRgb565(d.HatColor),
                AccessoryColor565 = CharacterAppearanceData.PackRgb565(d.AccessoryColor)
            };
        }

        public CharacterAppearanceData ToData()
        {
            if (IsInitialized == 0)
            {
                return CharacterAppearanceData.CreateDefaultTraveler();
            }

            return new CharacterAppearanceData
            {
                BodyType = BodyType,
                SkinToneIndex = SkinToneIndex,
                EyeStyle = EyeStyle,
                HairStyle = HairStyle,
                ShirtStyle = ShirtStyle,
                PantsStyle = PantsStyle,
                BootsStyle = BootsStyle,
                HatStyle = HatStyle,
                AccessoryStyle = AccessoryStyle,
                EyeColor = CharacterAppearanceData.UnpackRgb565(EyeColor565),
                HairColor = CharacterAppearanceData.UnpackRgb565(HairColor565),
                ShirtColor = CharacterAppearanceData.UnpackRgb565(ShirtColor565),
                PantsColor = CharacterAppearanceData.UnpackRgb565(PantsColor565),
                BootsColor = CharacterAppearanceData.UnpackRgb565(BootsColor565),
                HatColor = CharacterAppearanceData.UnpackRgb565(HatColor565),
                AccessoryColor = CharacterAppearanceData.UnpackRgb565(AccessoryColor565)
            }.Sanitized();
        }

        public ulong ComputeStableHash()
        {
            return ToData().ComputeStableHash();
        }
    }
}
