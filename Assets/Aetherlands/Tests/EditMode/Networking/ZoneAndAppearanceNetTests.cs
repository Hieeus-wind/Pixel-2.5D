using Aetherlands.Character;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Networking.Tests
{
    public sealed class ZoneAndAppearanceNetTests
    {
        [Test]
        public void ZoneRoomPolicy_BuildsAndParsesChannelAndZoneCleanly()
        {
            string room = CoastalZoneRoomPolicy.BuildRoomName("  Harbor 1!! ", "Coastal_Village");
            Assert.AreEqual("Harbor-1__coastal_village", room);

            Assert.IsTrue(CoastalZoneRoomPolicy.TryParseRoomName(room, out string ch, out string zone));
            Assert.AreEqual("Harbor-1", ch);
            Assert.AreEqual("coastal_village", zone);
        }

        [TestCase("Harbor_", "Harbor")]
        [TestCase("_Harbor", "Harbor")]
        [TestCase("Harbor___1", "Harbor_1")]
        [TestCase("Harbor____1", "Harbor_1")]
        [TestCase("___", CoastalZoneRoomPolicy.DefaultChannel)]
        [TestCase("Harbor _", "Harbor-")]
        public void ZoneRoomPolicy_SanitizedChannelNeverContainsSeparator(string raw, string expected)
        {
            string channel = CoastalZoneRoomPolicy.SanitizeChannelName(raw);
            Assert.AreEqual(expected, channel);
            StringAssert.DoesNotContain(CoastalZoneRoomPolicy.Separator, channel);
            Assert.IsFalse(channel.StartsWith("_") || channel.EndsWith("_"));
        }

        [TestCase("Harbor_")]
        [TestCase("Harbor___1")]
        [TestCase("_x_")]
        public void ZoneRoomPolicy_RoomNameRoundTripsForEdgeCaseChannels(string raw)
        {
            string room = CoastalZoneRoomPolicy.BuildRoomName(raw, "coastal_village");

            Assert.IsTrue(CoastalZoneRoomPolicy.TryParseRoomName(room, out string ch, out string zone));
            Assert.AreEqual(CoastalZoneRoomPolicy.SanitizeChannelName(raw), ch);
            Assert.AreEqual("coastal_village", zone);
        }

        [Test]
        public void LobbyAndZoneRooms_UseTheSamePhotonAppVersion()
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(CoastalZoneRoomPolicy.PhotonAppVersion));
            Assert.AreEqual(CoastalZoneRoomPolicy.PhotonAppVersion, CoastalLobbyBrowser.SharedAppVersion);
        }

        [Test]
        public void ZoneRoomPolicy_PortalSpawnOffsetsSeparateAll8Players()
        {
            var p0 = CoastalZoneRoomPolicy.GetPortalSpawnOffset(0);
            Assert.AreEqual(Vector3.zero, p0);

            for (int i = 1; i < 8; i++)
            {
                var pi = CoastalZoneRoomPolicy.GetPortalSpawnOffset(i);
                Assert.Greater(pi.magnitude, 0.5f);
                for (int j = i + 1; j < 8; j++)
                {
                    var pj = CoastalZoneRoomPolicy.GetPortalSpawnOffset(j);
                    Assert.Greater(Vector3.Distance(pi, pj), 0.5f);
                }
            }
        }

        [Test]
        public void CharacterAppearanceNet_RoundTripsStyleAndColors()
        {
            var src = CharacterAppearanceData.CreateRandom(999);
            var net = CharacterAppearanceNet.FromData(src);
            var dst = net.ToData();

            Assert.AreEqual(1, net.IsInitialized);
            Assert.AreEqual(src.BodyType, dst.BodyType);
            Assert.AreEqual(src.SkinToneIndex, dst.SkinToneIndex);
            Assert.AreEqual(src.HairStyle, dst.HairStyle);
            Assert.AreEqual(src.ShirtStyle, dst.ShirtStyle);
            Assert.AreEqual(src.HatStyle, dst.HatStyle);
            Assert.AreEqual(src.AccessoryStyle, dst.AccessoryStyle);
            Assert.LessOrEqual(Mathf.Abs(src.HairColor.r - dst.HairColor.r), 8);
            Assert.LessOrEqual(Mathf.Abs(src.ShirtColor.g - dst.ShirtColor.g), 4);
        }
    }
}
