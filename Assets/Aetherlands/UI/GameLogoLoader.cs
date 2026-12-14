using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Cached loader for Aetherlands UI artwork stored under Resources:
    /// - Resources/AetherlandsLogo (game logo)
    /// - Resources/AetherlandsTransitionBg (scenic 640x360 twilight transition panorama)
    /// - Resources/AetherlandsSpinner (64x64 glowing Aether rune spinner, with procedural fallback)
    /// Falls back to creating a runtime Sprite from Texture2D if not yet imported as Sprite.
    /// </summary>
    public static class GameLogoLoader
    {
        const string LogoResourcePath = "AetherlandsLogo";
        const string TransitionBgResourcePath = "AetherlandsTransitionBg";
        const string SpinnerResourcePath = "AetherlandsSpinner";

        static Sprite cachedLogoSprite;
        static bool attemptedLogoLoad;

        static Sprite cachedTransitionBgSprite;
        static bool attemptedTransitionBgLoad;

        static Sprite cachedSpinnerSprite;
        static bool attemptedSpinnerLoad;

        public static Sprite LoadLogoSprite()
        {
            if (cachedLogoSprite != null)
            {
                return cachedLogoSprite;
            }

            if (attemptedLogoLoad)
            {
                return null;
            }

            attemptedLogoLoad = true;
            cachedLogoSprite = LoadResourceSpriteOrTexture(LogoResourcePath, "AetherlandsLogo_Runtime");
            return cachedLogoSprite;
        }

        public static Sprite LoadTransitionBackgroundSprite()
        {
            if (cachedTransitionBgSprite != null)
            {
                return cachedTransitionBgSprite;
            }

            if (attemptedTransitionBgLoad)
            {
                return null;
            }

            attemptedTransitionBgLoad = true;
            cachedTransitionBgSprite = LoadResourceSpriteOrTexture(TransitionBgResourcePath, "AetherlandsTransitionBg_Runtime");
            return cachedTransitionBgSprite;
        }

        public static Sprite LoadSpinnerSprite()
        {
            if (cachedSpinnerSprite != null)
            {
                return cachedSpinnerSprite;
            }

            if (attemptedSpinnerLoad)
            {
                return null;
            }

            attemptedSpinnerLoad = true;
            cachedSpinnerSprite = LoadResourceSpriteOrTexture(SpinnerResourcePath, "AetherlandsSpinner_Runtime");
            if (cachedSpinnerSprite == null)
            {
                cachedSpinnerSprite = CreateProceduralFallbackSpinner();
            }

            return cachedSpinnerSprite;
        }

        static Sprite LoadResourceSpriteOrTexture(string resourcePath, string runtimeName)
        {
            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite != null)
            {
                return sprite;
            }

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                Sprite created = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                created.name = runtimeName;
                return created;
            }

            return null;
        }

        /// <summary>
        /// Clean 64x64 procedural tapered glowing cyan comet-ring fallback used if
        /// AetherlandsSpinner.png has not yet been baked into Resources.
        /// </summary>
        static Sprite CreateProceduralFallbackSpinner()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "AetherlandsSpinner_FallbackTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            const float ringRadius = 22.5f;
            const float ringHalfWidth = 3.2f;
            const float arcRadians = Mathf.PI * 1.5f; // 270 degrees

            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float radialDelta = Mathf.Abs(dist - ringRadius);
                    if (radialDelta > ringHalfWidth + 3.5f)
                    {
                        pixels[rowOffset + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Angle from top clockwise [0..2*PI)
                    float angle = Mathf.Atan2(dx, dy);
                    if (angle < 0f) angle += Mathf.PI * 2f;

                    if (angle > arcRadians)
                    {
                        pixels[rowOffset + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float progress = 1f - (angle / arcRadians); // 1 at head (angle=0), 0 at tail
                    float taperedWidth = Mathf.Lerp(1.1f, ringHalfWidth, progress);
                    float core = Mathf.Clamp01(1f - Mathf.Max(0f, radialDelta - (taperedWidth - 1.2f)) / 1.8f);
                    float halo = Mathf.Clamp01(1f - radialDelta / (taperedWidth + 3.2f)) * 0.42f;
                    float alpha = Mathf.Clamp01((core + halo) * Mathf.Pow(progress, 0.85f));

                    // Luminous cyan -> bright ice-white at leading head
                    float r = Mathf.Lerp(0.24f, 0.90f, progress * core);
                    float g = Mathf.Lerp(0.84f, 0.99f, progress * core);
                    float b = Mathf.Lerp(0.94f, 1.00f, progress * core);

                    pixels[rowOffset + x] = new Color32(
                        (byte)Mathf.RoundToInt(r * 255f),
                        (byte)Mathf.RoundToInt(g * 255f),
                        (byte)Mathf.RoundToInt(b * 255f),
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f);
            sprite.name = "AetherlandsSpinner_FallbackSprite";
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
