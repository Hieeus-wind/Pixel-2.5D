using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Character.Tests
{
    public sealed class CharacterComposerTests
    {
        [TearDown]
        public void TearDown()
        {
            CharacterSpriteCache.Clear();
        }

        [Test]
        public void DefaultTraveler_GeneratesAll12FramesAndPortrait()
        {
            var def = CharacterAppearanceData.CreateDefaultTraveler();
            using (var set = TravelerSpriteComposer.BuildSpriteSet(def))
            {
                Assert.IsNotNull(set.WalkFrames);
                Assert.AreEqual(12, set.WalkFrames.Length);
                for (int i = 0; i < 12; i++)
                {
                    Assert.IsNotNull(set.WalkFrames[i]);
                    Assert.AreEqual(32f, set.WalkFrames[i].rect.width);
                    Assert.AreEqual(48f, set.WalkFrames[i].rect.height);
                    Assert.AreEqual(32f, set.WalkFrames[i].pixelsPerUnit);
                }
                Assert.IsNotNull(set.Portrait64);
                Assert.AreEqual(64f, set.Portrait64.rect.width);
                Assert.IsNotNull(set.FullBodyPreview);
            }
        }

        [Test]
        public void AllStylePermutations_RenderNonEmptyPixelsWithoutException()
        {
            var baseData = CharacterAppearanceData.CreateDefaultTraveler();
            for (byte hair = 0; hair < CharacterAppearanceData.HairStyleCount; hair++)
            {
                var d = baseData;
                d.HairStyle = hair;
                d.HatStyle = (byte)(hair % CharacterAppearanceData.HatStyleCount);
                d.ShirtStyle = (byte)(hair % CharacterAppearanceData.ShirtStyleCount);
                d.PantsStyle = (byte)(hair % CharacterAppearanceData.PantsStyleCount);
                d.BootsStyle = (byte)(hair % CharacterAppearanceData.BootsStyleCount);
                d.AccessoryStyle = (byte)(hair % CharacterAppearanceData.AccessoryStyleCount);
                d.EyeStyle = (byte)(hair % CharacterAppearanceData.EyeStyleCount);
                d.BodyType = (byte)(hair % CharacterAppearanceData.BodyTypeCount);

                for (int facing = 0; facing < 4; facing++)
                {
                    Color32[] pixels = TravelerSpriteComposer.RenderFramePixels(d, facing, facing % 3);
                    Assert.AreEqual(32 * 48, pixels.Length);
                    int opaqueCount = 0;
                    for (int p = 0; p < pixels.Length; p++)
                    {
                        if (pixels[p].a > 0) opaqueCount++;
                    }
                    Assert.Greater(opaqueCount, 120, $"Hair={hair}, Facing={facing} rendered too few opaque pixels.");
                }
            }
        }

        [Test]
        public void RandomAppearance_IsDeterministicForSameSeed()
        {
            var a = CharacterAppearanceData.CreateRandom(12345);
            var b = CharacterAppearanceData.CreateRandom(12345);
            Assert.AreEqual(a, b);
            Assert.AreEqual(a.ComputeStableHash(), b.ComputeStableHash());
        }

        [Test]
        public void Rgb565RoundTrip_PreservesColorWithinQuantizationTolerance()
        {
            var original = new Color32(52, 139, 137, 255);
            ushort packed = CharacterAppearanceData.PackRgb565(original);
            Color32 unpacked = CharacterAppearanceData.UnpackRgb565(packed);
            Assert.LessOrEqual(Mathf.Abs(original.r - unpacked.r), 8);
            Assert.LessOrEqual(Mathf.Abs(original.g - unpacked.g), 4);
            Assert.LessOrEqual(Mathf.Abs(original.b - unpacked.b), 8);
            Assert.AreEqual(255, unpacked.a);
        }

        [Test]
        public void SpriteCache_ReusesEntriesAndRespectsMaxCapacity()
        {
            var def = CharacterAppearanceData.CreateDefaultTraveler();
            var first = CharacterSpriteCache.GetOrBuild(def);
            var second = CharacterSpriteCache.GetOrBuild(def);
            Assert.AreSame(first, second);
            Assert.AreEqual(1, CharacterSpriteCache.Count);

            for (int i = 0; i < CharacterSpriteCache.MaxEntries + 6; i++)
            {
                CharacterSpriteCache.GetOrBuild(CharacterAppearanceData.CreateRandom(1000 + i));
            }
            Assert.LessOrEqual(CharacterSpriteCache.Count, CharacterSpriteCache.MaxEntries);
        }
    }
}
