using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace Aetherlands.Networking
{
    /// <summary>
    /// Deterministic room naming and portal spawn spread policy for Zone-based Shared Mode rooms.
    /// Each (Channel, ZoneId) pair maps to an independent Photon Fusion 2 Shared Room: "{Channel}__{ZoneId}".
    /// </summary>
    public static class CoastalZoneRoomPolicy
    {
        public const string DefaultChannel = "Harbor-1";
        public const string DefaultZoneId = "coastal_crossing";
        public const string Separator = "__";
        public const int MaxChannelLength = 20;

        public const string PropChannel = "ch";
        public const string PropZone = "zn";
        public const string PropVersion = "ver";

        public static string SanitizeChannelName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return DefaultChannel;
            }

            string trimmed = raw.Trim();
            var chars = new char[Math.Min(trimmed.Length, MaxChannelLength)];
            int len = 0;
            for (int i = 0; i < trimmed.Length && len < chars.Length; i++)
            {
                char c = trimmed[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
                if (ok)
                {
                    chars[len++] = c;
                }
                else if (c == ' ')
                {
                    chars[len++] = '-';
                }
            }

            string result = len > 0 ? new string(chars, 0, len) : DefaultChannel;
            // Avoid accidental double-underscore collisions with separator
            result = result.Replace(Separator, "_");
            return string.IsNullOrWhiteSpace(result) ? DefaultChannel : result;
        }

        public static string SanitizeZoneId(string rawZoneId)
        {
            if (string.IsNullOrWhiteSpace(rawZoneId))
            {
                return DefaultZoneId;
            }

            string clean = rawZoneId.Trim().ToLowerInvariant().Replace(Separator, "_");
            return string.IsNullOrWhiteSpace(clean) ? DefaultZoneId : clean;
        }

        public static string BuildRoomName(string channelName, string zoneId)
        {
            return SanitizeChannelName(channelName) + Separator + SanitizeZoneId(zoneId);
        }

        public static bool TryParseRoomName(string roomName, out string channelName, out string zoneId)
        {
            channelName = DefaultChannel;
            zoneId = DefaultZoneId;

            if (string.IsNullOrWhiteSpace(roomName))
            {
                return false;
            }

            int idx = roomName.IndexOf(Separator, StringComparison.Ordinal);
            if (idx <= 0 || idx + Separator.Length >= roomName.Length)
            {
                channelName = SanitizeChannelName(roomName);
                zoneId = DefaultZoneId;
                return false;
            }

            channelName = roomName.Substring(0, idx);
            zoneId = roomName.Substring(idx + Separator.Length);
            return true;
        }

        public static Dictionary<string, SessionProperty> BuildSessionProperties(string channelName, string zoneId, string appVersion)
        {
            return new Dictionary<string, SessionProperty>
            {
                { PropChannel, SanitizeChannelName(channelName) },
                { PropZone, SanitizeZoneId(zoneId) },
                { PropVersion, string.IsNullOrWhiteSpace(appVersion) ? "1" : appVersion }
            };
        }

        /// <summary>
        /// Computes a clean radial spawn offset around a zone portal so up to 8 players
        /// arriving together do not stack directly on top of each other.
        /// </summary>
        public static Vector3 GetPortalSpawnOffset(int playerIndex, float radius = 0.85f)
        {
            if (playerIndex <= 0)
            {
                return Vector3.zero;
            }

            int ringIndex = (playerIndex - 1) % 7;
            float angleRad = ringIndex * (Mathf.PI * 2f / 7f);
            return new Vector3(Mathf.Cos(angleRad) * radius, 0f, Mathf.Sin(angleRad) * radius);
        }
    }
}
