using System;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Resolves and caches a crisp, game-appropriate RPG UI font from installed OS fonts,
    /// with safe fallback to Unity's built-in LegacyRuntime / Arial font.
    /// </summary>
    public static class CoastalUiFontProvider
    {
        static readonly string[] GameFontPriority =
        {
            "Segoe UI",
            "Bahnschrift",
            "Tahoma",
            "Arial",
            "Verdana",
            "Trebuchet MS"
        };

        static readonly string[] MonoFontPriority =
        {
            "Consolas",
            "Cascadia Mono",
            "Segoe UI",
            "Tahoma",
            "Courier New"
        };

        static Font cachedGameFont;
        static Font cachedMonoFont;

        public static Font GetGameFont()
        {
            if (cachedGameFont != null)
            {
                return cachedGameFont;
            }

            cachedGameFont = ResolveFromOsPriority(GameFontPriority, 16);
            if (cachedGameFont == null)
            {
                cachedGameFont = ResolveBuiltinFallback();
            }

            return cachedGameFont;
        }

        public static Font GetMonoFont()
        {
            if (cachedMonoFont != null)
            {
                return cachedMonoFont;
            }

            cachedMonoFont = ResolveFromOsPriority(MonoFontPriority, 16);
            if (cachedMonoFont == null)
            {
                cachedMonoFont = GetGameFont();
            }

            return cachedMonoFont;
        }

        static Font ResolveFromOsPriority(string[] priorityNames, int defaultSize)
        {
            string[] installed = Font.GetOSInstalledFontNames();
            if (installed != null && installed.Length > 0)
            {
                for (int p = 0; p < priorityNames.Length; p++)
                {
                    string target = priorityNames[p];
                    for (int i = 0; i < installed.Length; i++)
                    {
                        if (string.Equals(installed[i], target, StringComparison.OrdinalIgnoreCase))
                        {
                            Font created = Font.CreateDynamicFontFromOSFont(installed[i], defaultSize);
                            if (created != null)
                            {
                                return created;
                            }
                        }
                    }
                }
            }

            return null;
        }

        static Font ResolveBuiltinFallback()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return font;
        }
    }
}
