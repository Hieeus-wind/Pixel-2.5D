using System;
using System.Text;
using UnityEngine;

namespace Aetherlands.Networking
{
    /// <summary>
    /// Manages the local player's display name with PlayerPrefs persistence,
    /// strict sanitization (max 16 chars, no control or rich-text characters),
    /// and deterministic per-instance defaults so Unity Multiplayer Play Mode clones
    /// do not collide on the same name or PlayerPrefs slot.
    /// </summary>
    public static class CoastalPlayerProfile
    {
        public const int MaxNameLength = 16;
        public const string DefaultNamePrefix = "Traveler";
        private const string PlayerPrefsKeyPrefix = "Aetherlands.Coastal.DisplayName.";

        private static string _cachedDisplayName;
        private static bool _loaded;

        public static event Action<string> OnLocalDisplayNameChanged;

        public static string LocalDisplayName
        {
            get
            {
                EnsureLoaded();
                return _cachedDisplayName;
            }
        }

        public static string SetLocalDisplayName(string rawName)
        {
            string instancePath = Application.dataPath;
            string fallback = ComputeDefaultDisplayName(instancePath);
            string sanitized = SanitizeDisplayName(rawName, fallback);

            bool changed = !_loaded || !string.Equals(_cachedDisplayName, sanitized, StringComparison.Ordinal);
            _cachedDisplayName = sanitized;
            _loaded = true;

            string prefsKey = ComputePrefsKey(instancePath);
            if (!string.Equals(PlayerPrefs.GetString(prefsKey, string.Empty), sanitized, StringComparison.Ordinal))
            {
                PlayerPrefs.SetString(prefsKey, sanitized);
                PlayerPrefs.Save();
            }

            if (changed)
            {
                OnLocalDisplayNameChanged?.Invoke(_cachedDisplayName);
            }

            return _cachedDisplayName;
        }

        public static string SanitizeDisplayName(string rawName, string fallback = null)
        {
            string cleaned = CleanCharacters(rawName);
            if (cleaned.Length > 0)
            {
                return cleaned;
            }

            string cleanedFallback = CleanCharacters(fallback);
            return cleanedFallback.Length > 0 ? cleanedFallback : DefaultNamePrefix;
        }

        /// <summary>
        /// Produces a deterministic default name (e.g. "Traveler-A4F2") derived from the
        /// normalized instance data path so main Editor and MPPM clones get distinct names.
        /// </summary>
        public static string ComputeDefaultDisplayName(string instancePath)
        {
            if (string.IsNullOrWhiteSpace(instancePath))
            {
                return DefaultNamePrefix;
            }

            string tag = ComputeInstanceTag(instancePath);
            return $"{DefaultNamePrefix}-{tag}";
        }

        /// <summary>
        /// Produces a per-clone PlayerPrefs key derived from the normalized instance path.
        /// </summary>
        public static string ComputePrefsKey(string instancePath)
        {
            return PlayerPrefsKeyPrefix + ComputeInstanceTag(instancePath);
        }

        public static string ComputeInstanceTag(string instancePath)
        {
            uint hash = ComputeStableHash32(instancePath);
            return (hash & 0xFFFFu).ToString("X4");
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
            {
                return;
            }

            string instancePath = Application.dataPath;
            string fallback = ComputeDefaultDisplayName(instancePath);
            string prefsKey = ComputePrefsKey(instancePath);
            string saved = PlayerPrefs.GetString(prefsKey, string.Empty);

            _cachedDisplayName = SanitizeDisplayName(saved, fallback);
            _loaded = true;
        }

        private static string CleanCharacters(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(Math.Min(input.Length, MaxNameLength));
            bool previousWasSpace = false;

            for (int i = 0; i < input.Length && sb.Length < MaxNameLength; i++)
            {
                char c = input[i];

                // Reject control characters and rich-text delimiters.
                if (char.IsControl(c) || c == '<' || c == '>')
                {
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    if (sb.Length == 0 || previousWasSpace)
                    {
                        continue;
                    }

                    sb.Append(' ');
                    previousWasSpace = true;
                    continue;
                }

                sb.Append(c);
                previousWasSpace = false;
            }

            while (sb.Length > 0 && sb[sb.Length - 1] == ' ')
            {
                sb.Length--;
            }

            return sb.ToString();
        }

        private static uint ComputeStableHash32(string value)
        {
            const uint fnvOffset = 2166136261u;
            const uint fnvPrime = 16777619u;

            if (string.IsNullOrWhiteSpace(value))
            {
                return fnvOffset;
            }

            uint hash = fnvOffset;
            string trimmed = value.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (c == '\\')
                {
                    c = '/';
                }
                else
                {
                    c = char.ToLowerInvariant(c);
                }

                hash ^= (byte)(c & 0xFF);
                hash *= fnvPrime;
                hash ^= (byte)((c >> 8) & 0xFF);
                hash *= fnvPrime;
            }

            return hash;
        }
    }
}
