using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Coast
{
    public enum GameLanguage
    {
        English = 0,
        Vietnamese = 1
    }

    /// <summary>
    /// Lightweight bilingual (English / Vietnamese) localization registry shared across
    /// all Aetherlands assemblies (Runtime, UI, Fishing, Combat, Editor) with PlayerPrefs persistence.
    /// Defaults to English so existing automated tests and developer setups remain 100% compatible.
    /// </summary>
    public static class GameLocalization
    {
        public const string PrefKey = "Aetherlands.Language";

        static bool initialized;
        static GameLanguage currentLanguage = GameLanguage.English;

        static readonly Dictionary<string, string> VietnameseItems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "fishing_rod", "Cần Câu Cá" },
            { "coastal_bait", "Mồi Câu Bờ Biển" },
            { "sea_shell", "Vỏ Sò Biển" },
            { "tidal_pearl", "Ngọc Trai Thủy Triều" },
            { "coastal_potion", "Bình Máu Bờ Biển" },
            { "lantern_charm", "Bùa Đèn Lồng" },
            { "anchovy", "Cá Cơm" },
            { "sardine", "Cá Mòi" },
            { "coastal_bream", "Cá Tráp Biển" },
            { "coral_snapper", "Cá Hồng San Hô" },
            { "lantern_bass", "Cá Vược Đèn Lồng" },
            { "aether_tuna", "Cá Ngừ Aether" },
            { "iron_shortsword", "Kiếm Ngắn Sắt" },
            { "flint_shiv", "Dao Găm Đá Lửa" },
            { "oak_shortbow", "Cung Ngắn Gỗ Sồi" },
            { "apprentice_staff", "Gậy Tập Sự" },
            { "mana_elixir", "Bình Hồi Mana" },
            { "ancient_oak_wood", "Gỗ Sồi Cổ Thụ" },
            { "forest_herb", "Thảo Dược Rừng" },
            { "blue_crystal", "Pha Lê Xanh" },
            { "crystal_blade", "Kiếm Pha Lê" },
            { "oak_buckler", "Khiên Gỗ Sồi" },
            { "reef_mail", "Giáp San Hô" },
            { "tidecaller_ring", "Nhẫn Gọi Sóng" },
            { "herbal_tonic", "Thuốc Thảo Dược" },
            { "aether_lantern", "Đèn Lồng Aether" },
            { "moonshard", "Mảnh Ánh Trăng" },
            { "moonlight_squid", "Mực Ánh Trăng" },
            { "abyssal_angler", "Cá Đèn Lồng Vực Sâu" },
            { "starlight_koi", "Cá Koi Ánh Sao" }
        };

        static readonly Dictionary<string, string> VietnameseZones = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "coastal_crossing", "Cầu Cảng Bờ Biển" },
            { "coastal_village", "Làng Ven Biển" },
            { "whispering_forest", "Rừng Thì Thầm" },
            { "sunken_reef_arena", "Đấu Trường Đá Ngầm" }
        };

        static readonly string[] SecurityQuestionsEn =
        {
            "What is your first pet's name?",
            "What city were you born in?",
            "What is your favorite coastal fish?",
            "What was your childhood nickname?",
            "What is your favorite fantasy weapon?"
        };

        static readonly string[] SecurityQuestionsVi =
        {
            "Tên thú cưng đầu tiên của bạn là gì?",
            "Bạn sinh ra ở thành phố nào?",
            "Loài cá biển yêu thích của bạn là gì?",
            "Biệt danh thời thơ ấu của bạn là gì?",
            "Vũ khí giả tưởng yêu thích của bạn là gì?"
        };

        public static GameLanguage CurrentLanguage
        {
            get
            {
                EnsureLoaded();
                return currentLanguage;
            }
        }

        public static bool IsVietnamese => CurrentLanguage == GameLanguage.Vietnamese;

        public static string LanguageBadge => IsVietnamese ? "VI" : "EN";

        public static event Action<GameLanguage> OnLanguageChanged;

        static void EnsureLoaded()
        {
            if (initialized) return;
            initialized = true;
            int raw = PlayerPrefs.GetInt(PrefKey, (int)GameLanguage.English);
            currentLanguage = raw == (int)GameLanguage.Vietnamese
                ? GameLanguage.Vietnamese
                : GameLanguage.English;
        }

        public static void SetLanguage(GameLanguage language)
        {
            EnsureLoaded();
            GameLanguage normalized = language == GameLanguage.Vietnamese
                ? GameLanguage.Vietnamese
                : GameLanguage.English;

            if (currentLanguage == normalized)
            {
                return;
            }

            currentLanguage = normalized;
            PlayerPrefs.SetInt(PrefKey, (int)currentLanguage);
            PlayerPrefs.Save();
            OnLanguageChanged?.Invoke(currentLanguage);
        }

        public static void ToggleLanguage()
        {
            SetLanguage(IsVietnamese ? GameLanguage.English : GameLanguage.Vietnamese);
        }

        public static string T(string en, string vi)
        {
            return IsVietnamese ? vi : en;
        }

        public static string TF(string enFormat, string viFormat, params object[] args)
        {
            string fmt = IsVietnamese ? viFormat : enFormat;
            if (string.IsNullOrEmpty(fmt)) return string.Empty;
            if (args == null || args.Length == 0) return fmt;
            try
            {
                return string.Format(fmt, args);
            }
            catch (FormatException)
            {
                return fmt;
            }
        }

        public static string GetItemName(string itemId, string englishFallback)
        {
            if (IsVietnamese && !string.IsNullOrWhiteSpace(itemId) && VietnameseItems.TryGetValue(itemId.Trim(), out string viName))
            {
                return viName;
            }
            return englishFallback ?? string.Empty;
        }

        public static string GetZoneName(string zoneId, string englishFallback)
        {
            if (IsVietnamese && !string.IsNullOrWhiteSpace(zoneId) && VietnameseZones.TryGetValue(zoneId.Trim(), out string viName))
            {
                return viName;
            }
            return englishFallback ?? string.Empty;
        }

        public static string GetSecurityQuestion(int index)
        {
            if (index < 0 || index >= SecurityQuestionsEn.Length)
            {
                return string.Empty;
            }
            return IsVietnamese ? SecurityQuestionsVi[index] : SecurityQuestionsEn[index];
        }

        public static string GetWeatherName(WeatherKind weatherKind)
        {
            return GetWeatherName((byte)weatherKind);
        }

        public static string GetWeatherName(byte weatherKind)
        {
            switch (weatherKind)
            {
                case 1:
                    return T("Rain", "Mưa rào");
                case 2:
                    return T("Coastal Fog", "Sương mù biển");
                case 3:
                    return T("Aether Storm", "Bão Aether");
                default:
                    return T("Clear", "Quang đãng");
            }
        }
    }
}
