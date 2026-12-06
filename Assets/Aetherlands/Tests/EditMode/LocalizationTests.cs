using System.Collections.Generic;
using Aetherlands.Coast;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Coast.EditTests
{
    public sealed class LocalizationTests
    {
        [SetUp]
        public void SetUp()
        {
            GameLocalization.SetLanguage(GameLanguage.English);
        }

        [TearDown]
        public void TearDown()
        {
            GameLocalization.SetLanguage(GameLanguage.English);
            PlayerPrefs.DeleteKey(GameLocalization.PrefKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void SetLanguage_And_ToggleLanguage_UpdateStateBadgePrefsAndFireEvent()
        {
            Assert.AreEqual(GameLanguage.English, GameLocalization.CurrentLanguage);
            Assert.IsFalse(GameLocalization.IsVietnamese);
            Assert.AreEqual("EN", GameLocalization.LanguageBadge);

            var received = new List<GameLanguage>();
            void Handler(GameLanguage lang) => received.Add(lang);
            GameLocalization.OnLanguageChanged += Handler;

            try
            {
                // Setting same language should not fire event
                GameLocalization.SetLanguage(GameLanguage.English);
                Assert.AreEqual(0, received.Count);

                // Switch to Vietnamese
                GameLocalization.SetLanguage(GameLanguage.Vietnamese);
                Assert.AreEqual(GameLanguage.Vietnamese, GameLocalization.CurrentLanguage);
                Assert.IsTrue(GameLocalization.IsVietnamese);
                Assert.AreEqual("VI", GameLocalization.LanguageBadge);
                Assert.AreEqual((int)GameLanguage.Vietnamese, PlayerPrefs.GetInt(GameLocalization.PrefKey, -1));
                Assert.AreEqual(1, received.Count);
                Assert.AreEqual(GameLanguage.Vietnamese, received[0]);

                // Toggle back to English
                GameLocalization.ToggleLanguage();
                Assert.AreEqual(GameLanguage.English, GameLocalization.CurrentLanguage);
                Assert.IsFalse(GameLocalization.IsVietnamese);
                Assert.AreEqual("EN", GameLocalization.LanguageBadge);
                Assert.AreEqual((int)GameLanguage.English, PlayerPrefs.GetInt(GameLocalization.PrefKey, -1));
                Assert.AreEqual(2, received.Count);
                Assert.AreEqual(GameLanguage.English, received[1]);

                // Toggle to Vietnamese again
                GameLocalization.ToggleLanguage();
                Assert.AreEqual(GameLanguage.Vietnamese, GameLocalization.CurrentLanguage);
                Assert.AreEqual(3, received.Count);
            }
            finally
            {
                GameLocalization.OnLanguageChanged -= Handler;
            }
        }

        [Test]
        public void T_And_TF_ReturnExpectedStringsAndHandleFormatFallback()
        {
            GameLocalization.SetLanguage(GameLanguage.English);
            Assert.AreEqual("Sign In", GameLocalization.T("Sign In", "Đăng Nhập"));
            Assert.AreEqual("Gold: 50 G", GameLocalization.TF("Gold: {0} G", "Vàng: {0} G", 50));

            GameLocalization.SetLanguage(GameLanguage.Vietnamese);
            Assert.AreEqual("Đăng Nhập", GameLocalization.T("Sign In", "Đăng Nhập"));
            Assert.AreEqual("Vàng: 50 G", GameLocalization.TF("Gold: {0} G", "Vàng: {0} G", 50));

            // Safe fallback when format string is malformed
            Assert.AreEqual("Bad {0} {5}", GameLocalization.TF("Bad {0}", "Bad {0} {5}", 1));
        }

        [Test]
        public void GetItemName_CoversAll25ItemsInVietnameseAndFallsBackInEnglish()
        {
            var expectedItems = new (string id, string en, string vi)[]
            {
                ("fishing_rod", "Fishing Rod", "Cần Câu Cá"),
                ("coastal_bait", "Coastal Bait", "Mồi Câu Bờ Biển"),
                ("sea_shell", "Sea Shell", "Vỏ Sò Biển"),
                ("tidal_pearl", "Tidal Pearl", "Ngọc Trai Thủy Triều"),
                ("coastal_potion", "Coastal Potion", "Bình Máu Bờ Biển"),
                ("lantern_charm", "Lantern Charm", "Bùa Đèn Lồng"),
                ("anchovy", "Anchovy", "Cá Cơm"),
                ("sardine", "Sardine", "Cá Mòi"),
                ("coastal_bream", "Coastal Bream", "Cá Tráp Biển"),
                ("coral_snapper", "Coral Snapper", "Cá Hồng San Hô"),
                ("lantern_bass", "Lantern Bass", "Cá Vược Đèn Lồng"),
                ("aether_tuna", "Aether Tuna", "Cá Ngừ Aether"),
                ("iron_shortsword", "Iron Shortsword", "Kiếm Ngắn Sắt"),
                ("flint_shiv", "Flint Shiv", "Dao Găm Đá Lửa"),
                ("oak_shortbow", "Oak Shortbow", "Cung Ngắn Gỗ Sồi"),
                ("apprentice_staff", "Apprentice Staff", "Gậy Tập Sự"),
                ("mana_elixir", "Mana Elixir", "Bình Hồi Mana"),
                ("ancient_oak_wood", "Ancient Oak Wood", "Gỗ Sồi Cổ Thụ"),
                ("forest_herb", "Forest Herb", "Thảo Dược Rừng"),
                ("blue_crystal", "Blue Crystal", "Pha Lê Xanh"),
                ("crystal_blade", "Crystal Blade", "Kiếm Pha Lê"),
                ("oak_buckler", "Oak Buckler", "Khiên Gỗ Sồi"),
                ("reef_mail", "Reef Mail", "Giáp San Hô"),
                ("tidecaller_ring", "Tidecaller Ring", "Nhẫn Gọi Sóng"),
                ("herbal_tonic", "Herbal Tonic", "Thuốc Thảo Dược")
            };

            Assert.AreEqual(25, expectedItems.Length);

            GameLocalization.SetLanguage(GameLanguage.English);
            foreach (var item in expectedItems)
            {
                Assert.AreEqual(item.en, GameLocalization.GetItemName(item.id, item.en), $"EN mismatch for {item.id}");
            }

            GameLocalization.SetLanguage(GameLanguage.Vietnamese);
            foreach (var item in expectedItems)
            {
                Assert.AreEqual(item.vi, GameLocalization.GetItemName(item.id, item.en), $"VI mismatch for {item.id}");
            }

            Assert.AreEqual("Mystery Relic", GameLocalization.GetItemName("unknown_item_id", "Mystery Relic"));
        }

        [Test]
        public void GetZoneName_CoversAll4ZonesAndFallback()
        {
            var expectedZones = new (string id, string en, string vi)[]
            {
                ("coastal_crossing", "Coastal Crossing", "Cầu Cảng Bờ Biển"),
                ("coastal_village", "Coastal Village", "Làng Ven Biển"),
                ("whispering_forest", "Whispering Forest", "Rừng Thì Thầm"),
                ("sunken_reef_arena", "Sunken Reef Arena", "Đấu Trường Đá Ngầm")
            };

            GameLocalization.SetLanguage(GameLanguage.English);
            foreach (var zone in expectedZones)
            {
                Assert.AreEqual(zone.en, GameLocalization.GetZoneName(zone.id, zone.en));
            }

            GameLocalization.SetLanguage(GameLanguage.Vietnamese);
            foreach (var zone in expectedZones)
            {
                Assert.AreEqual(zone.vi, GameLocalization.GetZoneName(zone.id, zone.en));
            }

            Assert.AreEqual("Unknown Isle", GameLocalization.GetZoneName("mystery_isle", "Unknown Isle"));
        }

        [Test]
        public void GetSecurityQuestion_ReturnsAll5QuestionsInBothLanguages()
        {
            GameLocalization.SetLanguage(GameLanguage.English);
            for (int i = 0; i < 5; i++)
            {
                string q = GameLocalization.GetSecurityQuestion(i);
                Assert.IsFalse(string.IsNullOrWhiteSpace(q), $"EN security question {i} should not be empty.");
            }
            Assert.AreEqual(string.Empty, GameLocalization.GetSecurityQuestion(-1));
            Assert.AreEqual(string.Empty, GameLocalization.GetSecurityQuestion(5));

            GameLocalization.SetLanguage(GameLanguage.Vietnamese);
            for (int i = 0; i < 5; i++)
            {
                string qVi = GameLocalization.GetSecurityQuestion(i);
                Assert.IsFalse(string.IsNullOrWhiteSpace(qVi), $"VI security question {i} should not be empty.");
            }
            Assert.AreEqual(string.Empty, GameLocalization.GetSecurityQuestion(-1));
            Assert.AreEqual(string.Empty, GameLocalization.GetSecurityQuestion(5));
        }
    }
}
