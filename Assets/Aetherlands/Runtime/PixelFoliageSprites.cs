using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Rng = System.Random;

namespace Aetherlands.Coast
{
    /// <summary>
    /// Procedural HD-2D pixel-art foliage and environment prop archetypes.
    /// </summary>
    public enum PixelFoliageKind
    {
        VillageBroadleafTree = 0,
        ForestAncientTree = 1,
        WildflowerCluster = 2,
        ForestFern = 3,
        ToadstoolCluster = 4,
        ReefCoralPink = 5,
        ReefCoralCyan = 6,
        GlowingCrystalSpire = 7,
        CropPumpkin = 8,
        CropCabbage = 9,
        FlowerbedBouquet = 10,
        GardenBush = 11
    }

    /// <summary>
    /// Upright 2.5D pixel-art foliage/environment prop with true depth sorting
    /// (<c>Aetherlands/TravelerSprite</c>), ground contact shadow, EditMode + PlayMode
    /// rendering (<see cref="ExecuteAlways"/>), and zero-GC wind sway.
    /// </summary>
    [ExecuteAlways]
    public sealed class PixelFoliageProp : MonoBehaviour
    {
        const string SpriteChildName = "FoliageSprite";
        const string ShadowChildName = "ContactShadow";

        public PixelFoliageKind kind = PixelFoliageKind.VillageBroadleafTree;
        public int variantSeed = 0;
        public float worldScale = 1f;
        public bool enableWindSway = true;

        SpriteRenderer cachedSpriteRenderer;
        Transform cachedSpriteTransform;
        SpriteRenderer cachedShadowRenderer;
        Transform cachedShadowTransform;

        PixelFoliageKind appliedKind = (PixelFoliageKind)(-1);
        int appliedVariantSeed = int.MinValue;
        float appliedWorldScale = float.NaN;
        float swayAmplitudeDegrees;
        float swayPhaseOffset;

        void OnEnable()
        {
            RefreshVisuals();
        }

        void Start()
        {
            RefreshVisuals();
        }

        void OnDisable()
        {
            if (cachedSpriteRenderer != null)
            {
                cachedSpriteRenderer.enabled = false;
            }

            if (cachedShadowRenderer != null)
            {
                cachedShadowRenderer.enabled = false;
            }
        }

        void Update()
        {
            if (!Application.isPlaying)
            {
                if (cachedSpriteRenderer == null
                    || appliedKind != kind
                    || appliedVariantSeed != variantSeed
                    || !Mathf.Approximately(appliedWorldScale, worldScale))
                {
                    RefreshVisuals();
                }
                return;
            }

            if (!enableWindSway || cachedSpriteTransform == null || swayAmplitudeDegrees <= 0.001f)
            {
                return;
            }

            float sway = Mathf.Sin(Time.time * 1.4f + swayPhaseOffset);
            cachedSpriteTransform.localRotation = Quaternion.Euler(
                0f,
                TravelerView.CameraYawDegrees,
                sway * swayAmplitudeDegrees);
        }

        /// <summary>
        /// Ensures child sprite and contact shadow objects exist and applies upright 2.5D
        /// billboard alignment and cached procedural pixel art.
        /// </summary>
        public void RefreshVisuals()
        {
            EnsureSpriteChild();
            EnsureShadowChild();

            float safeScale = Mathf.Max(0.1f, worldScale);
            Sprite sprite = PixelFoliageArtCache.GetSprite(kind, variantSeed);
            Material foliageMat = PixelFoliageArtCache.GetSharedFoliageMaterial();

            if (cachedSpriteRenderer != null)
            {
                cachedSpriteRenderer.enabled = true;
                cachedSpriteRenderer.sprite = sprite;
                if (foliageMat != null && cachedSpriteRenderer.sharedMaterial != foliageMat)
                {
                    cachedSpriteRenderer.sharedMaterial = foliageMat;
                }
                cachedSpriteRenderer.color = Color.white;
                cachedSpriteRenderer.shadowCastingMode = ShadowCastingMode.Off;
                cachedSpriteRenderer.receiveShadows = false;
            }

            if (cachedSpriteTransform != null)
            {
                cachedSpriteTransform.localPosition = Vector3.zero;
                cachedSpriteTransform.localRotation = Quaternion.Euler(0f, TravelerView.CameraYawDegrees, 0f);
                cachedSpriteTransform.localScale = new Vector3(
                    safeScale,
                    safeScale * TravelerView.UprightPitchScaleCompensation,
                    safeScale);
            }

            ApplyShadowSizing(safeScale);

            appliedKind = kind;
            appliedVariantSeed = variantSeed;
            appliedWorldScale = worldScale;
            swayAmplitudeDegrees = GetSwayAmplitudeDegrees(kind);
            swayPhaseOffset = variantSeed * 1.37f;
        }

        void EnsureSpriteChild()
        {
            if (cachedSpriteTransform == null)
            {
                cachedSpriteTransform = transform.Find(SpriteChildName);
            }

            if (cachedSpriteTransform == null)
            {
                var go = new GameObject(SpriteChildName);
                go.hideFlags = HideFlags.DontSave;
                cachedSpriteTransform = go.transform;
                cachedSpriteTransform.SetParent(transform, false);
                cachedSpriteRenderer = go.AddComponent<SpriteRenderer>();
            }
            else if (cachedSpriteRenderer == null)
            {
                cachedSpriteRenderer = cachedSpriteTransform.GetComponent<SpriteRenderer>();
                if (cachedSpriteRenderer == null)
                {
                    cachedSpriteRenderer = cachedSpriteTransform.gameObject.AddComponent<SpriteRenderer>();
                }
            }
        }

        void EnsureShadowChild()
        {
            if (cachedShadowTransform == null)
            {
                cachedShadowTransform = transform.Find(ShadowChildName);
            }

            if (cachedShadowTransform == null)
            {
                var go = new GameObject(ShadowChildName);
                go.hideFlags = HideFlags.DontSave;
                cachedShadowTransform = go.transform;
                cachedShadowTransform.SetParent(transform, false);
                cachedShadowRenderer = go.AddComponent<SpriteRenderer>();
            }
            else if (cachedShadowRenderer == null)
            {
                cachedShadowRenderer = cachedShadowTransform.GetComponent<SpriteRenderer>();
                if (cachedShadowRenderer == null)
                {
                    cachedShadowRenderer = cachedShadowTransform.gameObject.AddComponent<SpriteRenderer>();
                }
            }

            if (cachedShadowRenderer != null)
            {
                cachedShadowRenderer.sprite = PixelFoliageArtCache.GetShadowSprite();
                Material shadowMat = PixelFoliageArtCache.GetSharedShadowMaterial();
                if (shadowMat != null && cachedShadowRenderer.sharedMaterial != shadowMat)
                {
                    cachedShadowRenderer.sharedMaterial = shadowMat;
                }
                cachedShadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
                cachedShadowRenderer.receiveShadows = false;
            }
        }

        void ApplyShadowSizing(float safeScale)
        {
            if (cachedShadowRenderer == null || cachedShadowTransform == null)
            {
                return;
            }

            Vector2 footprint = GetShadowFootprint(kind);
            float alpha = GetShadowAlpha(kind);
            bool showShadow = footprint.x > 0.01f && alpha > 0.01f;

            cachedShadowRenderer.enabled = showShadow;
            if (!showShadow)
            {
                return;
            }

            cachedShadowTransform.localPosition = new Vector3(0f, 0.018f, 0f);
            cachedShadowTransform.localRotation = Quaternion.Euler(90f, TravelerView.CameraYawDegrees, 0f);
            cachedShadowTransform.localScale = new Vector3(footprint.x * safeScale, footprint.y * safeScale, 1f);
            cachedShadowRenderer.color = new Color(1f, 1f, 1f, alpha);
        }

        static float GetSwayAmplitudeDegrees(PixelFoliageKind propKind)
        {
            switch (propKind)
            {
                case PixelFoliageKind.VillageBroadleafTree: return 1.45f;
                case PixelFoliageKind.ForestAncientTree: return 1.25f;
                case PixelFoliageKind.WildflowerCluster: return 3.10f;
                case PixelFoliageKind.ForestFern: return 2.85f;
                case PixelFoliageKind.ToadstoolCluster: return 0.90f;
                case PixelFoliageKind.ReefCoralPink: return 2.15f;
                case PixelFoliageKind.ReefCoralCyan: return 2.35f;
                case PixelFoliageKind.GlowingCrystalSpire: return 0.35f;
                case PixelFoliageKind.CropPumpkin: return 0.85f;
                case PixelFoliageKind.CropCabbage: return 1.10f;
                case PixelFoliageKind.FlowerbedBouquet: return 2.45f;
                case PixelFoliageKind.GardenBush: return 1.35f;
                default: return 1.5f;
            }
        }

        static Vector2 GetShadowFootprint(PixelFoliageKind propKind)
        {
            switch (propKind)
            {
                case PixelFoliageKind.VillageBroadleafTree: return new Vector2(1.85f, 1.15f);
                case PixelFoliageKind.ForestAncientTree: return new Vector2(2.10f, 1.28f);
                case PixelFoliageKind.ReefCoralPink: return new Vector2(1.05f, 0.68f);
                case PixelFoliageKind.ReefCoralCyan: return new Vector2(1.05f, 0.68f);
                case PixelFoliageKind.GlowingCrystalSpire: return new Vector2(0.95f, 0.62f);
                case PixelFoliageKind.ForestFern: return new Vector2(0.76f, 0.48f);
                case PixelFoliageKind.ToadstoolCluster: return new Vector2(0.62f, 0.40f);
                case PixelFoliageKind.WildflowerCluster: return new Vector2(0.64f, 0.40f);
                case PixelFoliageKind.CropPumpkin: return new Vector2(0.68f, 0.42f);
                case PixelFoliageKind.CropCabbage: return new Vector2(0.64f, 0.40f);
                case PixelFoliageKind.FlowerbedBouquet: return new Vector2(0.62f, 0.38f);
                case PixelFoliageKind.GardenBush: return new Vector2(1.12f, 0.68f);
                default: return new Vector2(0.8f, 0.5f);
            }
        }

        static float GetShadowAlpha(PixelFoliageKind propKind)
        {
            switch (propKind)
            {
                case PixelFoliageKind.VillageBroadleafTree: return 0.52f;
                case PixelFoliageKind.ForestAncientTree: return 0.56f;
                case PixelFoliageKind.ReefCoralPink: return 0.44f;
                case PixelFoliageKind.ReefCoralCyan: return 0.44f;
                case PixelFoliageKind.GlowingCrystalSpire: return 0.38f;
                case PixelFoliageKind.GardenBush: return 0.42f;
                case PixelFoliageKind.CropPumpkin: return 0.34f;
                case PixelFoliageKind.CropCabbage: return 0.32f;
                case PixelFoliageKind.FlowerbedBouquet: return 0.28f;
                default: return 0.28f;
            }
        }
    }

    /// <summary>
    /// Deterministic, 100% code-generated <see cref="FilterMode.Point"/> pixel-art sprite
    /// cache for all <see cref="PixelFoliageKind"/> props with bottom-center pivots
    /// (<c>(0.5, 0.0)</c>), 24 PPU, `#343448` dark ink outlines, and 4-tone HD-2D shading.
    /// </summary>
    public static class PixelFoliageArtCache
    {
        public const float DefaultPixelsPerUnit = 24f;
        const int VariantCount = 3;

        static readonly Color32 InkOutline = Hex("343448");
        static readonly Dictionary<int, Sprite> SpriteCache = new Dictionary<int, Sprite>(48);
        static readonly List<Texture2D> OwnedTextures = new List<Texture2D>(48);

        static Material sharedFoliageMaterial;
        static Material sharedShadowMaterial;
        static Sprite cachedShadowSprite;
        static Texture2D cachedShadowTexture;

        public static float GetPixelsPerUnit(PixelFoliageKind kind)
        {
            switch (kind)
            {
                case PixelFoliageKind.CropPumpkin: return 32f / 0.72f;
                case PixelFoliageKind.CropCabbage: return 32f / 0.68f;
                case PixelFoliageKind.FlowerbedBouquet: return 32f / 0.66f;
                case PixelFoliageKind.GardenBush: return 32f / 1.05f;
                default: return DefaultPixelsPerUnit;
            }
        }

        public static Sprite GetSprite(PixelFoliageKind kind, int variantSeed = 0)
        {
            int variant = ((variantSeed % VariantCount) + VariantCount) % VariantCount;
            int key = ((int)kind << 4) | variant;

            if (SpriteCache.TryGetValue(key, out Sprite existing) && existing != null)
            {
                return existing;
            }

            Canvas canvas = BuildCanvas(kind, variant);
            Sprite sprite = CreatePointSprite(canvas, $"Foliage_{kind}_v{variant}", GetPixelsPerUnit(kind));
            SpriteCache[key] = sprite;
            return sprite;
        }

        public static Material GetSharedFoliageMaterial()
        {
            if (sharedFoliageMaterial != null)
            {
                return sharedFoliageMaterial;
            }

            Shader shader = Shader.Find(TravelerView.TravelerShaderName);
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            if (shader == null)
            {
                return null;
            }

            sharedFoliageMaterial = new Material(shader)
            {
                name = "Aetherlands_PixelFoliage_Shared",
                hideFlags = HideFlags.DontSave
            };
            return sharedFoliageMaterial;
        }

        public static Material GetSharedShadowMaterial()
        {
            if (sharedShadowMaterial != null)
            {
                return sharedShadowMaterial;
            }

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return null;
            }

            sharedShadowMaterial = new Material(shader)
            {
                name = "Aetherlands_PixelFoliageShadow_Shared",
                hideFlags = HideFlags.DontSave
            };
            return sharedShadowMaterial;
        }

        public static Sprite GetShadowSprite()
        {
            if (cachedShadowSprite != null)
            {
                return cachedShadowSprite;
            }

            const int w = 32;
            const int h = 20;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Aetherlands_ContactShadow_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[w * h];
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float rx = w * 0.46f;
            float ry = h * 0.46f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= 1f)
                    {
                        pixels[x + y * w] = new Color32(18, 22, 38, 0);
                    }
                    else
                    {
                        float falloff = 1f - d2;
                        float a = Mathf.Clamp01(falloff * falloff * 1.15f);
                        pixels[x + y * w] = new Color32(18, 22, 38, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            cachedShadowTexture = tex;

            cachedShadowSprite = Sprite.Create(
                tex,
                new Rect(0, 0, w, h),
                new Vector2(0.5f, 0.5f),
                w,
                0,
                SpriteMeshType.FullRect);
            cachedShadowSprite.name = "Aetherlands_ContactShadow_Sprite";
            cachedShadowSprite.hideFlags = HideFlags.DontSave;
            return cachedShadowSprite;
        }

        public static void ClearCache()
        {
            foreach (var kv in SpriteCache)
            {
                DestroySafe(kv.Value);
            }
            SpriteCache.Clear();

            for (int i = 0; i < OwnedTextures.Count; i++)
            {
                DestroySafe(OwnedTextures[i]);
            }
            OwnedTextures.Clear();

            DestroySafe(cachedShadowSprite);
            cachedShadowSprite = null;
            DestroySafe(cachedShadowTexture);
            cachedShadowTexture = null;
            DestroySafe(sharedFoliageMaterial);
            sharedFoliageMaterial = null;
            DestroySafe(sharedShadowMaterial);
            sharedShadowMaterial = null;
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        static Sprite CreatePointSprite(Canvas canvas, string assetName, float ppu)
        {
            var tex = new Texture2D(canvas.Width, canvas.Height, TextureFormat.RGBA32, false)
            {
                name = assetName + "_Tex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            tex.SetPixels32(canvas.Pixels);
            tex.Apply(false, false);
            OwnedTextures.Add(tex);

            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, canvas.Width, canvas.Height),
                new Vector2(0.5f, 0.0f),
                ppu,
                0,
                SpriteMeshType.FullRect);
            sprite.name = assetName;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        static Canvas BuildCanvas(PixelFoliageKind kind, int variant)
        {
            switch (kind)
            {
                case PixelFoliageKind.VillageBroadleafTree: return DrawVillageBroadleafTree(variant);
                case PixelFoliageKind.ForestAncientTree: return DrawForestAncientTree(variant);
                case PixelFoliageKind.WildflowerCluster: return DrawWildflowerCluster(variant);
                case PixelFoliageKind.ForestFern: return DrawForestFern(variant);
                case PixelFoliageKind.ToadstoolCluster: return DrawToadstoolCluster(variant);
                case PixelFoliageKind.ReefCoralPink: return DrawReefCoralPink(variant);
                case PixelFoliageKind.ReefCoralCyan: return DrawReefCoralCyan(variant);
                case PixelFoliageKind.GlowingCrystalSpire: return DrawGlowingCrystalSpire(variant);
                case PixelFoliageKind.CropPumpkin: return DrawCropPumpkin(variant);
                case PixelFoliageKind.CropCabbage: return DrawCropCabbage(variant);
                case PixelFoliageKind.FlowerbedBouquet: return DrawFlowerbedBouquet(variant);
                case PixelFoliageKind.GardenBush: return DrawGardenBush(variant);
                default: return DrawVillageBroadleafTree(variant);
            }
        }

        // =========================================================================
        // 1. VillageBroadleafTree (64x72): lush multi-cluster sunlit broadleaf canopy
        // =========================================================================
        static Canvas DrawVillageBroadleafTree(int variant)
        {
            var c = new Canvas(64, 72);
            var rng = new Rng(104729 + variant * 7919);

            Color32 barkDark = Hex("4a2f22");
            Color32 barkMid = Hex("6e4730");
            Color32 barkWarm = Hex("906040");
            Color32 barkLight = Hex("b37e56");

            Color32 leafDeep = Hex("245232");
            Color32 leafDark = Hex("3b7838");
            Color32 leafMid = Hex("5fa842");
            Color32 leafBright = Hex("8cd04e");
            Color32 leafSun = Hex("c4eb68");

            int cx = 32 + (variant == 1 ? 1 : (variant == 2 ? -1 : 0));

            // Sturdy trunk with root flare (y = 2..30)
            for (int y = 2; y <= 30; y++)
            {
                float t = (y - 2f) / 28f;
                int halfW = Mathf.RoundToInt(Mathf.Lerp(7.5f, 3.8f, Mathf.Pow(t, 0.55f)));
                if (y < 6) halfW += (6 - y) / 2;
                int swayX = Mathf.RoundToInt(Mathf.Sin(t * 2.6f + variant) * 1.1f);
                int left = cx + swayX - halfW;
                int right = cx + swayX + halfW;

                for (int x = left; x <= right; x++)
                {
                    float nx = (x - left) / (float)Mathf.Max(1, right - left);
                    Color32 col;
                    if (nx < 0.24f) col = barkLight;
                    else if (nx < 0.56f) col = barkWarm;
                    else if (nx < 0.82f) col = barkMid;
                    else col = barkDark;

                    // Vertical bark grain grooves
                    if (((x + (y / 4)) % 3 == 0) && nx > 0.18f && nx < 0.85f)
                    {
                        col = nx < 0.5f ? barkMid : barkDark;
                    }
                    c.Dot(x, y, col);
                }
            }

            // Root flare claws
            c.ThickLine(cx - 5, 6, cx - 10, 2, 1, barkWarm);
            c.ThickLine(cx + 5, 6, cx + 10, 2, 1, barkDark);
            c.ThickLine(cx, 5, cx + (variant == 1 ? 2 : -1), 2, 1, barkMid);

            // Y-forking limbs tucked under canopy
            c.ThickLine(cx - 2, 24, cx - 10, 34, 2, barkMid);
            c.ThickLine(cx + 2, 24, cx + 10, 33, 2, barkDark);
            c.ThickLine(cx - 2, 25, cx - 9, 34, 1, barkWarm);

            // Moss & clover tufts around roots
            c.FillEllipse(cx - 7, 3, 3, 2, leafDark);
            c.Dot(cx - 8, 4, leafBright);
            c.FillEllipse(cx + 7, 3, 3, 2, leafDeep);
            c.Dot(cx + 6, 4, leafMid);

            // Canopy back-shadow silhouette clusters
            int topY = variant == 2 ? 56 : 54;
            int spread = variant == 1 ? 16 : 14;
            c.StampLeafCluster(cx - spread, 41, 11, 10, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, -0.3f);
            c.StampLeafCluster(cx + spread, 40, 11, 10, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, -0.4f);
            c.StampLeafCluster(cx, 38, 16, 11, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, -0.5f);

            // Mid & upper lush overlapping sunlit clusters
            c.StampLeafCluster(cx - 10, 49, 12, 11, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, 0.25f);
            c.StampLeafCluster(cx + 10, 48, 12, 10, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, 0.05f);
            c.StampLeafCluster(cx - 1, topY, 14, 12, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, 0.45f);
            c.StampLeafCluster(cx - 3, 44, 11, 9, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, 0.20f);

            // Variant 1 adds delicate warm village blossoms/apples in the crown
            if (variant == 1)
            {
                Color32 fruitHi = Hex("ff9e8a");
                Color32 fruitMid = Hex("e0584a");
                int[,] spots = { { cx - 12, 46 }, { cx + 9, 44 }, { cx - 2, 54 }, { cx + 5, 52 }, { cx - 7, 38 } };
                for (int i = 0; i < spots.GetLength(0); i++)
                {
                    int sx = spots[i, 0], sy = spots[i, 1];
                    c.Dot(sx, sy, fruitMid);
                    c.Dot(sx, sy + 1, fruitHi);
                    c.Dot(sx + 1, sy, fruitMid);
                }
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 2. ForestAncientTree (68x80): tall deep-emerald & golden-tipped + lantern
        // =========================================================================
        static Canvas DrawForestAncientTree(int variant)
        {
            var c = new Canvas(68, 80);
            var rng = new Rng(209311 + variant * 6131);

            Color32 barkDeep = Hex("382520");
            Color32 barkDark = Hex("52382c");
            Color32 barkMid = Hex("704f3c");
            Color32 barkLight = Hex("926b50");
            Color32 mossDark = Hex("2d663c");
            Color32 mossBright = Hex("5da84e");

            Color32 pineDeep = Hex("1a3e32");
            Color32 pineDark = Hex("2b6142");
            Color32 pineMid = Hex("498f4a");
            Color32 pineBright = Hex("82c04c");
            Color32 goldTip = Hex("e8dc6a");

            int cx = 34;

            // Tall gnarled ancient trunk (y = 2..38)
            for (int y = 2; y <= 38; y++)
            {
                float t = (y - 2f) / 36f;
                int halfW = Mathf.RoundToInt(Mathf.Lerp(9.0f, 4.2f, Mathf.Pow(t, 0.52f)));
                int gnarl = Mathf.RoundToInt(Mathf.Sin(t * 3.8f + variant * 1.4f) * 1.6f);
                int left = cx + gnarl - halfW;
                int right = cx + gnarl + halfW;

                for (int x = left; x <= right; x++)
                {
                    float nx = (x - left) / (float)Mathf.Max(1, right - left);
                    Color32 col;
                    if (nx < 0.22f) col = barkLight;
                    else if (nx < 0.52f) col = barkMid;
                    else if (nx < 0.80f) col = barkDark;
                    else col = barkDeep;

                    if (((x + (y / 3)) % 3 == 0) && nx > 0.16f && nx < 0.86f)
                    {
                        col = nx < 0.45f ? barkDark : barkDeep;
                    }
                    c.Dot(x, y, col);
                }

                // Climbing moss patches along left/base of ancient trunk
                if (y < 22 && rng.Next(4) == 0)
                {
                    int mx = left + 1 + rng.Next(Mathf.Max(1, halfW));
                    c.Dot(mx, y, mossDark);
                    c.Dot(mx, y + 1, mossBright);
                }
            }

            // Wide buttress roots
            c.ThickLine(cx - 6, 8, cx - 13, 2, 2, barkMid);
            c.ThickLine(cx + 6, 8, cx + 13, 2, 2, barkDeep);
            c.ThickLine(cx - 1, 7, cx - 3, 2, 1, barkLight);
            c.FillEllipse(cx - 10, 3, 4, 2, mossDark);
            c.Dot(cx - 11, 4, mossBright);
            c.FillEllipse(cx + 9, 3, 4, 2, mossDark);

            // Lower gnarled limb holding a warm hanging lantern!
            int lanternSide = variant == 1 ? -1 : 1;
            int branchStartX = cx + lanternSide * 3;
            int branchEndX = cx + lanternSide * 15;
            c.ThickLine(branchStartX, 28, branchEndX, 31, 1, barkDark);
            c.Line(branchStartX, 29, branchEndX, 32, barkMid);

            // Layered ancient deep-emerald & golden-tipped crown
            c.StampLeafCluster(cx - 16, 44, 12, 10, pineDeep, pineDark, pineMid, pineBright, goldTip, rng, -0.35f);
            c.StampLeafCluster(cx + 16, 43, 12, 10, pineDeep, pineDark, pineMid, pineBright, goldTip, rng, -0.40f);
            c.StampLeafCluster(cx, 41, 17, 11, pineDeep, pineDark, pineMid, pineBright, goldTip, rng, -0.45f);

            c.StampLeafCluster(cx - 12, 54, 13, 11, pineDeep, pineDark, pineMid, pineBright, goldTip, rng, 0.15f);
            c.StampLeafCluster(cx + 12, 53, 13, 11, pineDeep, pineDark, pineMid, pineBright, goldTip, rng, 0.05f);
            c.StampLeafCluster(cx, 62, 15, 13, pineDeep, pineDark, pineMid, pineBright, goldTip, rng, 0.45f);
            c.StampLeafCluster(cx - 2, 50, 12, 9, pineDeep, pineDark, pineMid, pineBright, goldTip, rng, 0.22f);

            c.ApplyOutline(InkOutline);

            // Draw warm hanging lantern AFTER outline so its glow pops cleanly
            int lx = branchEndX - lanternSide * 2;
            int ly = 29;
            Color32 iron = InkOutline;
            Color32 lanternAmber = Hex("e08a2e");
            Color32 lanternGold = Hex("ffd45c");
            Color32 lanternCore = Hex("fffbe0");

            c.Dot(lx, ly, iron);
            c.Dot(lx, ly - 1, iron);
            c.Box(lx - 2, ly - 6, 5, 5, iron);
            c.Box(lx - 1, ly - 5, 3, 3, lanternAmber);
            c.Dot(lx, ly - 4, lanternCore);
            c.Dot(lx, ly - 3, lanternGold);
            c.Dot(lx - 1, ly - 4, lanternGold);
            c.Dot(lx + 1, ly - 4, lanternGold);

            return c;
        }

        // =========================================================================
        // 3. WildflowerCluster (24x20): lush clover tuft with bright blossom pixels
        // =========================================================================
        static Canvas DrawWildflowerCluster(int variant)
        {
            var c = new Canvas(24, 20);
            var rng = new Rng(30311 + variant * 3571);

            Color32 gDeep = Hex("285c32");
            Color32 gMid = Hex("4a943e");
            Color32 gBright = Hex("7cc94c");
            Color32 gSun = Hex("b2e660");

            // Lush clover / grass mound
            c.FillEllipse(12, 5, 8, 4, gDeep);
            c.FillEllipse(11, 6, 7, 3, gMid);
            c.FillEllipse(10, 7, 5, 2, gBright);

            // Arched grass blades
            int[] bladeX = { 5, 8, 11, 14, 17, 19 };
            for (int i = 0; i < bladeX.Length; i++)
            {
                int bx = bladeX[i];
                int lean = (bx < 12 ? -2 : 2) + ((i + variant) % 2 == 0 ? 0 : (bx < 12 ? -1 : 1));
                int topY = 9 + rng.Next(4, 8);
                c.Line(bx, 3, bx + lean, topY, i % 2 == 0 ? gMid : gBright);
                c.Dot(bx + lean, topY, gSun);
            }

            // Tiny yellow, pink, sky-blue, and white blossoms
            Color32[] petalCols =
            {
                Hex("fff07a"),
                Hex("ff94b4"),
                Hex("7cd8ff"),
                Hex("fffcf0")
            };
            Color32 centerGold = Hex("f2a830");

            int flowerCount = 4 + (variant % 2);
            for (int f = 0; f < flowerCount; f++)
            {
                int fx = 6 + f * 3 + (variant == 2 ? 1 : 0);
                int fy = 11 + ((f * 5 + variant * 3) % 5);
                Color32 petal = petalCols[(f + variant) % petalCols.Length];

                c.Line(fx, 5, fx, fy - 1, gMid);
                c.Dot(fx - 1, fy, petal);
                c.Dot(fx + 1, fy, petal);
                c.Dot(fx, fy + 1, petal);
                c.Dot(fx, fy - 1, petal);
                c.Dot(fx, fy, centerGold);
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 4. ForestFern (28x22): arched emerald fern fronds with bright lime tips
        // =========================================================================
        static Canvas DrawForestFern(int variant)
        {
            var c = new Canvas(28, 22);

            Color32 fDeep = Hex("1e4f32");
            Color32 fDark = Hex("31753c");
            Color32 fMid = Hex("54a644");
            Color32 fBright = Hex("88d250");
            Color32 fTip = Hex("baf068");

            // Mossy root crown
            c.FillEllipse(14, 3, 5, 2, fDeep);

            // 6 gracefully arched fronds fanning left, up, and right
            float[] angles = { -1.18f, -0.78f, -0.34f, 0.28f, 0.76f, 1.16f };
            float[] lengths = { 12.5f, 15.0f, 16.5f, 16.0f, 14.5f, 12.0f };

            for (int i = 0; i < angles.Length; i++)
            {
                float ang = angles[i] + (variant - 1) * 0.06f;
                float len = lengths[i] + ((i + variant) % 2 == 0 ? 0.8f : -0.6f);

                for (int s = 1; s <= 16; s++)
                {
                    float t = s / 16f;
                    float droop = t * t * 3.8f;
                    float px = 14f + Mathf.Sin(ang) * len * t;
                    float py = 3f + Mathf.Cos(ang) * len * t - droop;

                    int ix = Mathf.RoundToInt(px);
                    int iy = Mathf.RoundToInt(py);

                    Color32 col = t < 0.28f ? fDark : (t < 0.65f ? fMid : (t < 0.88f ? fBright : fTip));
                    c.Dot(ix, iy, col);

                    // Serrated fern pinnae (side leaflets)
                    if (s >= 3 && s <= 14 && s % 2 == 1)
                    {
                        int leafletReach = t < 0.7f ? 2 : 1;
                        Color32 leafCol = t < 0.55f ? fMid : fBright;
                        c.Dot(ix - leafletReach, iy + 1, leafCol);
                        c.Dot(ix + leafletReach, iy + 1, t < 0.55f ? fDark : fMid);
                        if (leafletReach == 2)
                        {
                            c.Dot(ix - 1, iy + 1, leafCol);
                            c.Dot(ix + 1, iy, fDark);
                        }
                    }
                }
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 5. ToadstoolCluster (22x20): red-capped white-spotted mushrooms + moss base
        // =========================================================================
        static Canvas DrawToadstoolCluster(int variant)
        {
            var c = new Canvas(22, 20);

            Color32 mossDeep = Hex("2a5e34");
            Color32 mossMid = Hex("4f9642");
            Color32 mossBright = Hex("82cc50");

            Color32 stemDark = Hex("b39a76");
            Color32 stemMid = Hex("dfd0b2");
            Color32 stemLight = Hex("f7eedc");

            Color32 capDark = Hex("98222c");
            Color32 capMid = Hex("d4383e");
            Color32 capBright = Hex("f55e50");
            Color32 spotWhite = Hex("fff8ea");

            // Moss base
            c.FillEllipse(11, 3, 7, 2, mossDeep);
            c.FillEllipse(10, 4, 5, 1, mossMid);
            c.Dot(7, 5, mossBright);
            c.Dot(14, 5, mossBright);

            void DrawMushroom(int mx, int baseY, int stemH, int capRx, int capRy)
            {
                // Stalk
                int sw = capRx >= 5 ? 2 : 1;
                for (int y = baseY; y < baseY + stemH; y++)
                {
                    for (int dx = -sw; dx <= sw; dx++)
                    {
                        Color32 sc = dx < 0 ? stemLight : (dx == 0 ? stemMid : stemDark);
                        c.Dot(mx + dx, y, sc);
                    }
                }

                // Domed red cap
                int capCy = baseY + stemH;
                for (int dy = -1; dy <= capRy; dy++)
                {
                    for (int dx = -capRx; dx <= capRx; dx++)
                    {
                        float nx = dx / (float)capRx;
                        float ny = dy / (float)capRy;
                        if (dy < 0)
                        {
                            // Underside gill rim
                            if (Mathf.Abs(dx) <= capRx - 1)
                                c.Dot(mx + dx, capCy + dy, stemDark);
                            continue;
                        }
                        if (nx * nx + ny * ny <= 1f)
                        {
                            Color32 cc = (nx < 0.1f && ny > 0.25f) ? capBright : (nx > 0.38f ? capDark : capMid);
                            c.Dot(mx + dx, capCy + dy, cc);
                        }
                    }
                }

                // Crisp white spots on cap
                c.Dot(mx - capRx / 2, capCy + capRy / 2, spotWhite);
                if (capRx >= 4)
                {
                    c.Dot(mx - capRx / 2 + 1, capCy + capRy / 2, spotWhite);
                    c.Dot(mx + 1, capCy + capRy - 1, spotWhite);
                    c.Dot(mx + capRx - 2, capCy + 1, spotWhite);
                }
                else
                {
                    c.Dot(mx + 1, capCy + 1, spotWhite);
                }
            }

            int mainX = variant == 1 ? 12 : 9;
            int babyX = variant == 1 ? 6 : 15;
            DrawMushroom(mainX, 4, 6, 5, 5);
            DrawMushroom(babyX, 3, 4, 3, 3);
            if (variant == 2)
            {
                DrawMushroom(4, 3, 3, 2, 2);
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 6. ReefCoralPink (32x34): branching coral-pink & warm-orange sea coral
        // =========================================================================
        static Canvas DrawReefCoralPink(int variant)
        {
            var c = new Canvas(32, 34);
            var rng = new Rng(51109 + variant * 4999);

            Color32 rockDark = Hex("3e4e58");
            Color32 rockMid = Hex("5e727e");
            Color32 rockHi = Hex("8298a4");

            Color32 coralDeep = Hex("8c2b48");
            Color32 coralMid = Hex("cf4c66");
            Color32 coralWarm = Hex("f27c72");
            Color32 coralPeach = Hex("ffae84");
            Color32 coralRim = Hex("ffe6c2");

            // Sea-rock base
            c.FillEllipse(16, 4, 8, 3, rockDark);
            c.FillEllipse(15, 5, 6, 2, rockMid);
            c.Dot(13, 6, rockHi);
            c.Dot(14, 6, rockHi);

            void DrawBranch(int x0, int y0, int x1, int y1, int radius)
            {
                int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), 1);
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    int px = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                    int py = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                    int r = t > 0.75f ? Mathf.Max(1, radius - 1) : radius;

                    c.FillCircle(px, py, r, coralMid);
                    if (r >= 2)
                    {
                        c.Dot(px + 1, py - 1, coralDeep);
                        c.Dot(px - 1, py + 1, coralWarm);
                    }
                    if (t > 0.65f)
                    {
                        c.Dot(px, py + 1, coralPeach);
                    }
                }
                c.Dot(x1, y1 + 1, coralRim);
                c.Dot(x1 - 1, y1, coralPeach);
            }

            int shift = (variant - 1) * 2;
            // Central trunk & staghorn forks
            DrawBranch(16, 6, 16 + shift / 2, 16, 3);
            DrawBranch(16 + shift / 2, 15, 11, 27, 2);
            DrawBranch(16 + shift / 2, 16, 21, 28, 2);
            DrawBranch(14, 11, 7, 21, 2);
            DrawBranch(18, 12, 25, 22, 2);

            // Smaller forked sub-tips
            DrawBranch(12, 21, 6, 28, 1);
            DrawBranch(20, 22, 26, 29, 1);
            DrawBranch(16, 19, 16 - shift / 2, 31, 1);

            // Coral polyp speckle highlights
            for (int i = 0; i < 14; i++)
            {
                int sx = rng.Next(7, 26);
                int sy = rng.Next(10, 30);
                if (c.Get(sx, sy).a > 0)
                {
                    c.Dot(sx, sy, i % 3 == 0 ? coralRim : coralPeach);
                }
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 7. ReefCoralCyan (32x36): bioluminescent cyan-violet sea coral & anemones
        // =========================================================================
        static Canvas DrawReefCoralCyan(int variant)
        {
            var c = new Canvas(32, 36);

            Color32 rockDark = Hex("2d384c");
            Color32 rockMid = Hex("475874");

            Color32 bioDeep = Hex("2b2c62");
            Color32 bioViolet = Hex("4f4b9c");
            Color32 bioTeal = Hex("2c96b2");
            Color32 bioCyan = Hex("52e8f0");
            Color32 bioGlow = Hex("d4ffff");

            // Sea-slate base
            c.FillEllipse(16, 4, 8, 3, rockDark);
            c.FillEllipse(15, 5, 6, 2, rockMid);

            // Flowing bioluminescent anemone & coral tendrils
            int[] tipX = { 6, 10, 14, 18, 22, 26 };
            int[] tipY = { 22, 29, 33, 32, 28, 21 };

            for (int i = 0; i < tipX.Length; i++)
            {
                int sx = 12 + i * 2 - 2;
                int ex = tipX[i] + ((variant == 1 && i % 2 == 0) ? 1 : 0);
                int ey = tipY[i] - ((variant == 2 && i == 2) ? 2 : 0);
                float bend = (i < 3 ? -2.4f : 2.4f);

                for (int s = 0; s <= 18; s++)
                {
                    float t = s / 18f;
                    float px = Mathf.Lerp(sx, ex, t) + Mathf.Sin(t * Mathf.PI) * bend;
                    float py = Mathf.Lerp(5f, ey, t);
                    int ix = Mathf.RoundToInt(px);
                    int iy = Mathf.RoundToInt(py);

                    Color32 col = t < 0.25f ? bioDeep : (t < 0.50f ? bioViolet : (t < 0.78f ? bioTeal : bioCyan));
                    int r = t < 0.45f ? 2 : 1;
                    c.FillCircle(ix, iy, r, col);
                    if (t > 0.55f)
                    {
                        c.Dot(ix, iy + 1, bioCyan);
                    }
                }

                // Glowing bulb tip
                c.FillCircle(ex, ey, 2, bioCyan);
                c.Dot(ex, ey, bioGlow);
                c.Dot(ex, ey + 1, bioGlow);
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 8. GlowingCrystalSpire (28x44): faceted luminous cyan-white aether crystal
        // =========================================================================
        static Canvas DrawGlowingCrystalSpire(int variant)
        {
            var c = new Canvas(28, 44);

            Color32 stoneDark = Hex("303a48");
            Color32 stoneMid = Hex("4c5c70");
            Color32 stoneHi = Hex("6d8298");

            Color32 crysDeep = Hex("1e5d80");
            Color32 crysMid = Hex("38b4dc");
            Color32 crysBright = Hex("7cf4ff");
            Color32 crysCore = Hex("e8ffff");
            Color32 crysWhite = Hex("ffffff");

            void DrawFacetedShard(int baseX, int baseY, int tipX, int tipY, int halfW)
            {
                int totalH = Mathf.Max(1, tipY - baseY);
                for (int y = baseY; y <= tipY; y++)
                {
                    float t = (y - baseY) / (float)totalH;
                    float center = Mathf.Lerp(baseX, tipX, t);
                    // Taper cleanly to a sharp crystalline point over top 35%
                    float widthFactor = t < 0.65f ? Mathf.Lerp(0.82f, 1.0f, t / 0.65f) : (1f - (t - 0.65f) / 0.35f);
                    int span = Mathf.Max(0, Mathf.RoundToInt(halfW * widthFactor));

                    int left = Mathf.RoundToInt(center) - span;
                    int right = Mathf.RoundToInt(center) + span;
                    int ridge = Mathf.RoundToInt(center) - (span > 1 ? 1 : 0);

                    for (int x = left; x <= right; x++)
                    {
                        Color32 col;
                        if (x < ridge) col = t > 0.35f ? crysBright : crysMid;
                        else if (x == ridge) col = t > 0.25f ? crysCore : crysBright;
                        else if (x == right) col = crysDeep;
                        else col = t > 0.55f ? crysMid : crysDeep;

                        c.Dot(x, y, col);
                    }
                }

                // Luminous tip glint
                c.Dot(tipX, tipY, crysWhite);
                c.Dot(tipX, tipY - 1, crysCore);
                c.Dot(tipX, tipY - 2, crysBright);
            }

            // Flanking smaller shards behind
            int lean = variant == 1 ? 1 : (variant == 2 ? -1 : 0);
            DrawFacetedShard(9, 5, 5 + lean, 25, 3);
            DrawFacetedShard(19, 5, 23 + lean, 23, 3);

            // Main tall central aether spire
            DrawFacetedShard(14, 4, 14 + lean, 41, 5);

            // Small front accent shard
            DrawFacetedShard(17, 4, 20, 16, 2);

            // Glowing inner core diamond on main spire
            c.Dot(13 + lean, 24, crysWhite);
            c.Dot(14 + lean, 24, crysCore);
            c.Dot(13 + lean, 25, crysCore);
            c.Dot(13 + lean, 23, crysCore);

            // Craggy mineral base
            c.FillEllipse(14, 4, 8, 3, stoneDark);
            c.FillEllipse(13, 5, 6, 2, stoneMid);
            c.Dot(10, 6, stoneHi);
            c.Dot(11, 6, stoneHi);
            c.Dot(16, 6, stoneHi);

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 9. CropPumpkin (32x32): ribbed pumpkin / golden squash / carrot cluster
        // =========================================================================
        static Canvas DrawCropPumpkin(int variant)
        {
            var c = new Canvas(32, 32);

            Color32 soilDeep = Hex("4a2f22");
            Color32 soilMid = Hex("684430");
            Color32 soilHi = Hex("855b40");

            Color32 leafDeep = Hex("245232");
            Color32 leafDark = Hex("3b7838");
            Color32 leafMid = Hex("5fa842");
            Color32 leafBright = Hex("8cd04e");
            Color32 leafSun = Hex("c4eb68");

            if (variant == 0)
            {
                // Variant 0: Plump ribbed orange pumpkin with curled stem, vine & broad leaves
                Color32 pumpDeep = Hex("993616");
                Color32 pumpDark = Hex("c9501c");
                Color32 pumpMid = Hex("ec7624");
                Color32 pumpBright = Hex("ff9e38");
                Color32 pumpHi = Hex("ffd066");
                Color32 stemDark = Hex("3f5c28");
                Color32 stemMid = Hex("638838");
                Color32 stemHi = Hex("8db54c");

                // Tilled soil cushion
                c.FillEllipse(16, 4, 10, 2, soilDeep);
                c.FillEllipse(15, 5, 8, 1, soilMid);

                // Broad flanking squash leaves & trailing vine
                c.FillEllipse(7, 9, 4, 3, leafDark);
                c.FillEllipse(6, 10, 3, 2, leafMid);
                c.Dot(5, 11, leafBright);
                c.Line(8, 8, 5, 11, leafDeep);

                c.FillEllipse(24, 8, 4, 3, leafDeep);
                c.FillEllipse(23, 9, 3, 2, leafDark);
                c.Dot(23, 10, leafMid);

                // Curled trailing vine to the right
                c.Dot(26, 6, leafDark);
                c.Dot(27, 6, leafMid);
                c.Dot(28, 7, leafMid);
                c.Dot(29, 8, leafBright);
                c.Dot(28, 9, leafBright);
                c.Dot(27, 9, leafSun);

                // Plump ribbed pumpkin body (cx=15, cy=13, rx=9, ry=7)
                int cx = 15;
                int cy = 13;
                for (int dy = -7; dy <= 7; dy++)
                {
                    for (int dx = -9; dx <= 9; dx++)
                    {
                        float nx = dx / 9.2f;
                        float ny = dy / 7.2f;
                        // Slight top/bottom dimple for natural pumpkin silhouette
                        float dimple = (Mathf.Abs(dx) <= 2 && dy > 4) ? 0.14f : 0f;
                        if (nx * nx + (ny + dimple) * (ny + dimple) > 1f)
                        {
                            continue;
                        }

                        // Vertical rib creases at dx = -5, -2, +2, +5
                        bool isCrease = (dx == -5 || dx == -2 || dx == 2 || dx == 5) && dy > -6 && dy < 6;
                        Color32 col;
                        if (isCrease)
                        {
                            col = dx > 1 ? pumpDeep : pumpDark;
                        }
                        else if (dy < -4)
                        {
                            col = dx > 2 ? pumpDeep : pumpDark;
                        }
                        else if (dx < -1 && dy > 1)
                        {
                            col = (dx >= -4 && dx <= -3 && dy >= 3 && dy <= 5) ? pumpHi : pumpBright;
                        }
                        else if (dx >= 0 && dx <= 1 && dy >= 2 && dy <= 5)
                        {
                            col = dy >= 4 ? pumpHi : pumpBright;
                        }
                        else if (dx > 4)
                        {
                            col = dy < 0 ? pumpDeep : pumpDark;
                        }
                        else
                        {
                            col = pumpMid;
                        }

                        c.Dot(cx + dx, cy + dy, col);
                    }
                }

                // Curled thick green stem rising from top dimple
                c.Box(14, 19, 3, 3, stemDark);
                c.Dot(14, 20, stemHi);
                c.Dot(15, 20, stemMid);
                c.Dot(15, 21, stemHi);
                c.Dot(15, 22, stemHi);
                c.Dot(16, 22, stemMid);
                c.Dot(16, 23, stemHi);
                c.Dot(17, 23, stemMid);
                c.Dot(17, 24, stemHi);
                c.Dot(18, 24, stemMid);
                c.Dot(19, 23, stemDark);

                // Small foreground sunlit leaf overlapping bottom-left
                c.FillEllipse(9, 6, 3, 2, leafDark);
                c.Dot(8, 7, leafBright);
                c.Dot(9, 7, leafMid);
                c.Dot(7, 6, leafSun);
            }
            else if (variant == 1)
            {
                // Variant 1: Golden-amber harvest squash + small companion gourd in lush leaves
                Color32 sqDeep = Hex("9e5814");
                Color32 sqDark = Hex("cc7c1c");
                Color32 sqMid = Hex("f0a42c");
                Color32 sqBright = Hex("ffc94a");
                Color32 sqHi = Hex("ffeb88");

                Color32 gdDeep = Hex("4b6b38");
                Color32 gdMid = Hex("7ea64c");
                Color32 gdBright = Hex("b8d86c");
                Color32 gdHi = Hex("e4f29e");

                Color32 stemDark = Hex("4c5e2a");
                Color32 stemMid = Hex("708a3a");

                // Soil & broad emerald leaf bed
                c.FillEllipse(16, 4, 11, 2, soilDeep);
                c.FillEllipse(7, 10, 4, 4, leafDark);
                c.FillEllipse(6, 11, 3, 3, leafMid);
                c.Dot(5, 13, leafBright);

                c.FillEllipse(18, 13, 5, 4, leafDeep);
                c.FillEllipse(17, 14, 4, 3, leafDark);
                c.Dot(16, 16, leafMid);

                c.FillEllipse(25, 9, 4, 3, leafDark);
                c.Dot(26, 10, leafBright);

                // Main golden-amber pear-shaped harvest squash (x=12, y=6..23)
                for (int y = 6; y <= 23; y++)
                {
                    float t = (y - 6f) / 17f;
                    // Plump belly on lower half, graceful tapered neck on upper half
                    float halfW = t < 0.52f
                        ? Mathf.Sin((t / 0.52f) * Mathf.PI * 0.78f + 0.35f) * 6.2f
                        : Mathf.Lerp(4.2f, 1.8f, (t - 0.52f) / 0.48f);
                    int span = Mathf.Max(1, Mathf.RoundToInt(halfW));
                    int centerX = 12 + (t > 0.65f ? 1 : 0);

                    for (int dx = -span; dx <= span; dx++)
                    {
                        float nx = dx / Mathf.Max(1f, halfW);
                        bool rib = (dx == -2 || dx == 2) && y >= 8 && y <= 17;
                        Color32 col;
                        if (rib) col = dx > 0 ? sqDeep : sqDark;
                        else if (y <= 7) col = sqDeep;
                        else if (nx < -0.25f) col = (y >= 11 && y <= 16 && nx < -0.45f) ? sqHi : sqBright;
                        else if (nx < 0.35f) col = sqMid;
                        else if (nx < 0.72f) col = sqDark;
                        else col = sqDeep;

                        c.Dot(centerX + dx, y, col);
                    }
                }

                // Squash stem
                c.Dot(13, 24, stemMid);
                c.Dot(14, 24, stemDark);
                c.Dot(14, 25, stemMid);
                c.Dot(15, 26, stemDark);

                // Companion pale-sage striped gourd nestled to the right (cx=22, cy=10)
                for (int dy = -4; dy <= 4; dy++)
                {
                    for (int dx = -5; dx <= 5; dx++)
                    {
                        float nx = dx / 5.2f;
                        float ny = dy / 4.2f;
                        if (nx * nx + ny * ny > 1f) continue;

                        bool stripe = (dx == -2 || dx == 1) && dy > -3 && dy < 3;
                        Color32 col;
                        if (stripe) col = gdDeep;
                        else if (dy < -2) col = gdDeep;
                        else if (nx < -0.15f && dy > 0) col = (dx == -3 && dy == 2) ? gdHi : gdBright;
                        else if (nx > 0.45f) col = gdDeep;
                        else col = gdMid;

                        c.Dot(22 + dx, 10 + dy, col);
                    }
                }
                c.Dot(22, 15, stemMid);
                c.Dot(23, 15, stemDark);

                // Foreground leaf tuck
                c.FillEllipse(16, 6, 3, 2, leafDark);
                c.Dot(15, 7, leafBright);
                c.Dot(16, 7, leafSun);
            }
            else
            {
                // Variant 2: Cluster of bright orange carrots peeking from dark soil with feathery tops
                Color32 carDeep = Hex("a83814");
                Color32 carMid = Hex("e85e1c");
                Color32 carBright = Hex("ff8c30");
                Color32 carHi = Hex("ffc464");

                // Dark tilled soil mound
                c.FillEllipse(16, 5, 11, 3, soilDeep);
                c.FillEllipse(15, 6, 9, 2, soilMid);
                c.Dot(10, 7, soilHi);
                c.Dot(16, 7, soilHi);
                c.Dot(22, 6, soilHi);

                void DrawCarrotAndTop(int cx, int baseY, int topY, int lean)
                {
                    // Feathery green carrot-top plume (drawn behind/above crown)
                    int crownY = topY;
                    for (int f = -1; f <= 1; f++)
                    {
                        int endX = cx + f * 3 + lean;
                        int endY = crownY + (f == 0 ? 11 : 9);
                        for (int s = 0; s <= 10; s++)
                        {
                            float t = s / 10f;
                            int px = Mathf.RoundToInt(Mathf.Lerp(cx, endX, t));
                            int py = Mathf.RoundToInt(Mathf.Lerp(crownY, endY, t));
                            Color32 col = t < 0.30f ? leafDark : (t < 0.65f ? leafMid : (t < 0.88f ? leafBright : leafSun));
                            c.Dot(px, py, col);
                            if (s >= 3 && s <= 8 && s % 2 == 1)
                            {
                                c.Dot(px - 1, py + 1, t < 0.6f ? leafMid : leafBright);
                                c.Dot(px + 1, py, t < 0.6f ? leafDeep : leafDark);
                            }
                        }
                    }

                    // Plump carrot shoulder peeking from soil
                    int height = Mathf.Max(3, topY - baseY);
                    for (int y = baseY; y <= topY; y++)
                    {
                        float t = (y - baseY) / (float)height;
                        int halfW = t > 0.35f ? 2 : 1;
                        for (int dx = -halfW; dx <= halfW; dx++)
                        {
                            Color32 col;
                            if (dx == -halfW) col = t > 0.55f ? carHi : carBright;
                            else if (dx < 0) col = carBright;
                            else if (dx == 0) col = carMid;
                            else col = carDeep;

                            // Crisp horizontal root-ring crease
                            if (y == baseY + height / 2 && dx >= 0)
                            {
                                col = carDeep;
                            }
                            c.Dot(cx + dx, y, col);
                        }
                    }
                }

                DrawCarrotAndTop(8, 6, 12, -1);
                DrawCarrotAndTop(13, 6, 14, -1);
                DrawCarrotAndTop(19, 6, 13, 1);
                DrawCarrotAndTop(24, 6, 11, 1);

                // Front soil clods overlapping carrot bases for grounded depth
                c.FillEllipse(11, 5, 3, 1, soilDeep);
                c.Dot(10, 5, soilMid);
                c.FillEllipse(17, 4, 4, 1, soilDeep);
                c.Dot(16, 5, soilMid);
                c.FillEllipse(22, 5, 3, 1, soilDeep);
                c.Dot(21, 5, soilHi);
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 10. CropCabbage (32x32): ruffled cabbage / purple turnip / dewy lettuce
        // =========================================================================
        static Canvas DrawCropCabbage(int variant)
        {
            var c = new Canvas(32, 32);

            Color32 soilDeep = Hex("4a2f22");
            Color32 soilMid = Hex("684430");

            if (variant == 0)
            {
                // Variant 0: Layered emerald-and-mint ruffled cabbage head with pale-green heart
                Color32 cabDeep = Hex("1d523a");
                Color32 cabDark = Hex("2e784e");
                Color32 cabMid = Hex("4ca864");
                Color32 mintMid = Hex("78cf7c");
                Color32 mintBright = Hex("aae89c");
                Color32 mintHeart = Hex("dcf7c8");

                // Compact soil base
                c.FillEllipse(16, 4, 9, 2, soilDeep);
                c.FillEllipse(15, 5, 7, 1, soilMid);

                // Broad outer ruffled cabbage leaves flaring left, right, and back
                c.FillEllipse(7, 10, 5, 4, cabDeep);
                c.FillEllipse(7, 11, 4, 3, cabDark);
                c.Dot(4, 12, cabMid);
                c.Dot(5, 13, mintMid);

                c.FillEllipse(25, 10, 5, 4, cabDeep);
                c.FillEllipse(24, 11, 4, 3, cabDark);
                c.Dot(26, 12, cabMid);
                c.Dot(27, 11, cabMid);

                c.FillEllipse(11, 18, 5, 4, cabDark);
                c.FillEllipse(10, 19, 4, 3, cabMid);
                c.Dot(9, 21, mintMid);

                c.FillEllipse(21, 18, 5, 4, cabDark);
                c.FillEllipse(21, 19, 4, 3, cabMid);
                c.Dot(22, 20, mintMid);

                // Plump central cabbage head (cx=16, cy=13, rx=8, ry=7)
                for (int dy = -7; dy <= 7; dy++)
                {
                    for (int dx = -8; dx <= 8; dx++)
                    {
                        float nx = dx / 8.2f;
                        float ny = dy / 7.2f;
                        float r2 = nx * nx + ny * ny;
                        if (r2 > 1f) continue;

                        Color32 col;
                        if (dy < -4) col = cabDeep;
                        else if (r2 < 0.22f && dy >= -1) col = mintHeart;
                        else if (r2 < 0.46f && dx <= 2 && dy >= -2) col = mintBright;
                        else if (nx < 0.25f && dy >= -2) col = mintMid;
                        else if (nx > 0.52f || dy < -2) col = cabDark;
                        else col = cabMid;

                        c.Dot(16 + dx, 13 + dy, col);
                    }
                }

                // Crisp overlapping curved leaf-fold creases on cabbage head
                c.Line(10, 13, 13, 17, cabDark);
                c.Line(13, 17, 18, 17, cabMid);
                c.Line(12, 10, 18, 11, cabDark);
                c.Line(18, 11, 21, 15, cabDeep);
                c.Line(14, 14, 17, 15, mintMid);
                c.Dot(14, 16, mintHeart);
                c.Dot(15, 16, mintHeart);
                c.Dot(15, 15, mintHeart);

                // Tiny crisp dewdrop highlight on sunlit upper-left leaf
                c.Dot(9, 20, Hex("e8ffff"));
                c.Dot(10, 20, mintBright);
            }
            else if (variant == 1)
            {
                // Variant 1: Purple-tinted crisp turnip/radish rosette with broad sunlit leaves
                Color32 leafDeep = Hex("245232");
                Color32 leafDark = Hex("3b7838");
                Color32 leafMid = Hex("5fa842");
                Color32 leafBright = Hex("8cd04e");
                Color32 leafSun = Hex("c4eb68");

                Color32 purpDeep = Hex("5c2048");
                Color32 purpMid = Hex("98366c");
                Color32 purpBright = Hex("d45c92");
                Color32 purpHi = Hex("f59ec4");
                Color32 bulbCream = Hex("f4e8d8");
                Color32 bulbShade = Hex("cbbca8");

                // Soil mound
                c.FillEllipse(16, 4, 10, 2, soilDeep);
                c.FillEllipse(15, 5, 8, 1, soilMid);

                // 5 broad sunlit leaves fanning upward in a lush rosette
                void DrawBroadLeaf(int bx, int by, int tx, int ty, int radius)
                {
                    int steps = Mathf.Max(Mathf.Abs(tx - bx), Mathf.Abs(ty - by), 1);
                    for (int i = 0; i <= steps; i++)
                    {
                        float t = i / (float)steps;
                        int px = Mathf.RoundToInt(Mathf.Lerp(bx, tx, t));
                        int py = Mathf.RoundToInt(Mathf.Lerp(by, ty, t));
                        int r = (t > 0.35f && t < 0.85f) ? radius : Mathf.Max(1, radius - 1);
                        c.FillCircle(px, py, r, t < 0.3f ? leafDark : (t < 0.72f ? leafMid : leafBright));
                        if (r >= 2)
                        {
                            c.Dot(px + 1, py - 1, leafDeep);
                            c.Dot(px - 1, py + 1, t > 0.5f ? leafSun : leafBright);
                        }
                    }
                    // Pale sunlit midrib vein
                    c.Line(bx, by + 1, (bx + tx) / 2, (by + ty) / 2, leafSun);
                }

                DrawBroadLeaf(14, 12, 6, 20, 2);
                DrawBroadLeaf(15, 13, 10, 25, 2);
                DrawBroadLeaf(16, 13, 16, 26, 2);
                DrawBroadLeaf(17, 13, 22, 24, 2);
                DrawBroadLeaf(18, 12, 26, 19, 2);

                // Helper for plump purple-topped creamy turnip/radish bulb
                void DrawTurnipBulb(int bx, int by, int rx, int ry)
                {
                    for (int dy = -ry; dy <= ry; dy++)
                    {
                        for (int dx = -rx; dx <= rx; dx++)
                        {
                            float nx = dx / (float)rx;
                            float ny = dy / (float)ry;
                            if (nx * nx + ny * ny > 1f) continue;

                            Color32 col;
                            if (dy < -ry / 4)
                            {
                                col = nx > 0.25f ? bulbShade : bulbCream;
                            }
                            else if (nx < -0.15f && dy > 0)
                            {
                                col = purpBright;
                            }
                            else if (nx > 0.42f)
                            {
                                col = purpDeep;
                            }
                            else
                            {
                                col = purpMid;
                            }
                            c.Dot(bx + dx, by + dy, col);
                        }
                    }
                    c.Dot(bx - rx / 2, by + ry / 2, purpHi);
                }

                // Flanking small radishes + main central purple turnip
                DrawTurnipBulb(8, 8, 3, 3);
                DrawTurnipBulb(24, 8, 3, 3);
                DrawTurnipBulb(16, 9, 6, 5);
            }
            else
            {
                // Variant 2: Dense leafy herb/lettuce head with dewdrop pixel highlights
                Color32 letDeep = Hex("1f5932");
                Color32 letDark = Hex("368540");
                Color32 letMid = Hex("5cb848");
                Color32 letBright = Hex("90de58");
                Color32 letTip = Hex("ccf57a");
                Color32 dewCore = Hex("e8ffff");
                Color32 dewEdge = Hex("8ce8f0");

                // Soil cushion
                c.FillEllipse(16, 4, 9, 2, soilDeep);
                c.FillEllipse(15, 5, 7, 1, soilMid);

                // Back tier of tall ruffled lettuce leaves
                int[,] backLeaves = { { 9, 17, 4, 4 }, { 14, 20, 4, 4 }, { 19, 20, 4, 4 }, { 23, 17, 4, 4 } };
                for (int i = 0; i < backLeaves.GetLength(0); i++)
                {
                    int lx = backLeaves[i, 0], ly = backLeaves[i, 1], rx = backLeaves[i, 2], ry = backLeaves[i, 3];
                    c.FillEllipse(lx, ly, rx, ry, letDark);
                    c.FillEllipse(lx, ly + 1, rx - 1, ry - 1, letMid);
                    c.Dot(lx - 1, ly + ry - 1, letBright);
                    c.Dot(lx + 1, ly + ry - 1, letBright);
                }

                // Mid tier outward-curling frilly lobes
                int[,] midLeaves = { { 7, 11, 4, 3 }, { 12, 13, 5, 4 }, { 16, 14, 5, 4 }, { 20, 13, 5, 4 }, { 25, 11, 4, 3 } };
                for (int i = 0; i < midLeaves.GetLength(0); i++)
                {
                    int lx = midLeaves[i, 0], ly = midLeaves[i, 1], rx = midLeaves[i, 2], ry = midLeaves[i, 3];
                    c.FillEllipse(lx, ly - 1, rx, ry, letDeep);
                    c.FillEllipse(lx, ly, rx, ry - 1, i < 3 ? letMid : letDark);
                    c.FillEllipse(lx - 1, ly + 1, Mathf.Max(2, rx - 2), Mathf.Max(1, ry - 2), letBright);
                    // Scalloped sunlit ruffled edge pixels
                    c.Dot(lx - 2, ly + ry - 1, letTip);
                    c.Dot(lx, ly + ry - 1, letTip);
                }

                // Lower grounding leaf folds
                c.FillEllipse(11, 7, 4, 2, letDark);
                c.FillEllipse(16, 7, 5, 2, letDeep);
                c.FillEllipse(21, 7, 4, 2, letDark);
                c.Dot(10, 8, letMid);
                c.Dot(15, 8, letMid);
                c.Dot(20, 8, letMid);

                // Tender upright sunlit heart shoots
                c.FillEllipse(16, 17, 3, 4, letBright);
                c.Dot(15, 19, letTip);
                c.Dot(16, 20, letTip);
                c.Dot(17, 18, letMid);
                c.Line(15, 14, 15, 18, letMid);

                // Crisp pixel dewdrop highlights
                c.Dot(10, 15, dewCore);
                c.Dot(10, 14, dewEdge);
                c.Dot(14, 21, dewCore);
                c.Dot(20, 16, dewCore);
                c.Dot(20, 15, dewEdge);
                c.Dot(7, 12, dewCore);
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 11. FlowerbedBouquet (32x32): tulips / marigolds & daisies / lavender & blue
        // =========================================================================
        static Canvas DrawFlowerbedBouquet(int variant)
        {
            var c = new Canvas(32, 32);

            if (variant == 0)
            {
                // Variant 0: Vibrant rose-pink & coral tulips with layered emerald stems and buds
                Color32 leafDeep = Hex("225432");
                Color32 leafDark = Hex("367a3b");
                Color32 leafMid = Hex("5aa844");
                Color32 leafBright = Hex("8ad050");

                Color32 roseDeep = Hex("9e244e");
                Color32 roseMid = Hex("e04672");
                Color32 roseBright = Hex("ff7ca0");
                Color32 roseHi = Hex("ffc4d4");

                Color32 corDeep = Hex("b53828");
                Color32 corMid = Hex("f06444");
                Color32 corBright = Hex("ff9a6c");
                Color32 corHi = Hex("ffd8a8");

                // Dense emerald foliage mound & upright sword-like tulip leaves
                c.FillEllipse(16, 6, 10, 4, leafDeep);
                c.FillEllipse(15, 7, 8, 3, leafDark);

                c.ThickLine(10, 5, 5, 16, 1, leafDark);
                c.Line(10, 6, 5, 17, leafMid);
                c.Dot(5, 17, leafBright);

                c.ThickLine(22, 5, 27, 16, 1, leafDeep);
                c.Line(22, 6, 26, 16, leafDark);
                c.Dot(26, 16, leafMid);

                c.Line(12, 6, 9, 18, leafMid);
                c.Line(20, 6, 23, 18, leafMid);
                c.Line(16, 6, 16, 17, leafBright);

                void DrawTulipCup(int bx, int by, Color32 deep, Color32 mid, Color32 bright, Color32 hi)
                {
                    // Stem connecting into foliage
                    c.Line(bx, 7, bx, by - 2, leafMid);
                    c.Dot(bx - 1, by - 3, leafBright);

                    // 5x5 cupped 3-petal tulip silhouette
                    c.Box(bx - 2, by - 1, 5, 3, mid);
                    c.Box(bx - 1, by - 2, 3, 1, deep);
                    c.Dot(bx + 2, by - 1, deep);
                    c.Dot(bx + 2, by, deep);

                    // 3 scalloped petal tips along top
                    c.Dot(bx - 2, by + 2, bright);
                    c.Dot(bx, by + 2, bright);
                    c.Dot(bx + 2, by + 2, mid);
                    c.Dot(bx - 1, by + 1, hi);
                    c.Dot(bx - 2, by + 1, bright);
                    c.Dot(bx, by + 1, hi);
                    c.Dot(bx + 1, by, mid);
                }

                // Staggered bouquet of rose-pink and coral tulips
                DrawTulipCup(13, 24, roseDeep, roseMid, roseBright, roseHi);
                DrawTulipCup(19, 25, corDeep, corMid, corBright, corHi);
                DrawTulipCup(8, 19, corDeep, corMid, corBright, corHi);
                DrawTulipCup(24, 19, roseDeep, roseMid, roseBright, roseHi);
                DrawTulipCup(16, 16, roseDeep, roseMid, roseBright, roseHi);

                // Two unopened side buds
                c.Line(6, 7, 5, 13, leafDark);
                c.Box(4, 13, 2, 3, roseMid);
                c.Dot(4, 15, roseHi);

                c.Line(26, 7, 27, 13, leafDark);
                c.Box(26, 13, 2, 3, corMid);
                c.Dot(26, 15, corHi);

                // Foreground crisp leaf blades
                c.Line(11, 5, 13, 11, leafBright);
                c.Line(20, 5, 18, 11, leafMid);
            }
            else if (variant == 1)
            {
                // Variant 1: Sunny golden-yellow marigolds & white daisies in a lush foliage tuft
                Color32 leafDeep = Hex("225432");
                Color32 leafDark = Hex("387c3c");
                Color32 leafMid = Hex("5ca844");
                Color32 leafBright = Hex("8ed252");

                Color32 marDeep = Hex("b85c10");
                Color32 marMid = Hex("ec9218");
                Color32 marBright = Hex("ffc82e");
                Color32 marHi = Hex("fff078");

                Color32 daiShade = Hex("c4d4e0");
                Color32 daiWhite = Hex("fffcf4");
                Color32 daiCenter = Hex("f2a824");
                Color32 daiCenterHi = Hex("ffe058");

                // Lush foliage tuft & fanning leaf blades
                c.FillEllipse(16, 6, 11, 4, leafDeep);
                c.FillEllipse(15, 7, 9, 3, leafDark);
                c.FillEllipse(14, 8, 7, 2, leafMid);

                int[] bladeX = { 6, 10, 14, 18, 22, 26 };
                for (int i = 0; i < bladeX.Length; i++)
                {
                    int bx = bladeX[i];
                    int dx = bx < 16 ? -2 : 2;
                    c.Line(bx, 6, bx + dx, 14 + (i % 2) * 2, i % 2 == 0 ? leafMid : leafBright);
                }

                void DrawMarigold(int mx, int my)
                {
                    c.Line(mx, 8, mx, my - 3, leafDark);
                    c.FillCircle(mx, my, 3, marMid);
                    c.Dot(mx - 2, my - 2, marDeep);
                    c.Dot(mx + 2, my - 2, marDeep);
                    c.Dot(mx, my - 3, marDeep);
                    c.Dot(mx + 3, my, marDeep);
                    c.Dot(mx - 2, my + 2, marBright);
                    c.Dot(mx - 1, my + 2, marHi);
                    c.Dot(mx, my + 3, marBright);
                    c.Dot(mx + 1, my + 2, marBright);
                    c.Dot(mx - 1, my + 1, marHi);
                    c.Dot(mx, my + 1, marBright);
                    c.Dot(mx - 2, my, marBright);
                    c.Dot(mx + 1, my - 1, marDeep);
                }

                void DrawDaisy(int dx, int dy)
                {
                    c.Line(dx, 7, dx, dy - 2, leafMid);
                    // Crisp white star petals
                    c.Dot(dx - 2, dy, daiWhite);
                    c.Dot(dx - 1, dy, daiWhite);
                    c.Dot(dx + 1, dy, daiWhite);
                    c.Dot(dx + 2, dy, daiShade);
                    c.Dot(dx, dy + 2, daiWhite);
                    c.Dot(dx, dy + 1, daiWhite);
                    c.Dot(dx, dy - 1, daiShade);
                    c.Dot(dx, dy - 2, daiShade);
                    c.Dot(dx - 1, dy + 1, daiWhite);
                    c.Dot(dx + 1, dy + 1, daiWhite);
                    c.Dot(dx - 1, dy - 1, daiShade);
                    c.Dot(dx + 1, dy - 1, daiShade);
                    // Sunny gold button center
                    c.Dot(dx, dy, daiCenter);
                    c.Dot(dx, dy + 1, daiCenterHi);
                }

                // 3 plump golden marigolds
                DrawMarigold(17, 24);
                DrawMarigold(9, 20);
                DrawMarigold(24, 19);

                // 4 crisp white daisies
                DrawDaisy(21, 21);
                DrawDaisy(13, 17);
                DrawDaisy(6, 14);
                DrawDaisy(26, 13);
            }
            else
            {
                // Variant 2: Lavender-violet & sky-blue coastal blossoms with crisp leaf clusters
                Color32 leafDeep = Hex("205038");
                Color32 leafDark = Hex("327548");
                Color32 leafMid = Hex("52a354");
                Color32 leafBright = Hex("82cc64");

                Color32 lavDeep = Hex("4e3282");
                Color32 lavMid = Hex("7e58c2");
                Color32 lavBright = Hex("b08ef0");
                Color32 lavHi = Hex("e0ccff");

                Color32 skyDeep = Hex("2c6ca8");
                Color32 skyMid = Hex("4ca4e8");
                Color32 skyBright = Hex("8ad4ff");
                Color32 skyHi = Hex("e0f8ff");
                Color32 blossomCore = Hex("fff288");

                // Coastal sage-emerald leaf cushion
                c.FillEllipse(16, 6, 11, 4, leafDeep);
                c.FillEllipse(15, 7, 9, 3, leafDark);
                c.FillEllipse(9, 9, 4, 2, leafMid);
                c.FillEllipse(23, 9, 4, 2, leafMid);
                c.Dot(8, 10, leafBright);
                c.Dot(22, 10, leafBright);

                void DrawLavenderSpire(int sx, int baseY, int tipY)
                {
                    c.Line(sx, 7, sx, baseY, leafDark);
                    for (int y = baseY; y <= tipY; y++)
                    {
                        float t = (y - baseY) / (float)Mathf.Max(1, tipY - baseY);
                        int halfW = t > 0.78f ? 0 : (t > 0.45f ? 1 : ((y % 2 == 0) ? 2 : 1));
                        for (int dx = -halfW; dx <= halfW; dx++)
                        {
                            Color32 col;
                            if (t > 0.78f) col = lavHi;
                            else if (dx < 0) col = t > 0.35f ? lavHi : lavBright;
                            else if (dx == 0) col = t > 0.5f ? lavBright : lavMid;
                            else col = lavDeep;

                            c.Dot(sx + dx, y, col);
                        }
                    }
                }

                void DrawSkyBlossom(int bx, int by)
                {
                    c.Line(bx, 7, bx, by - 2, leafMid);
                    c.Dot(bx - 2, by, skyBright);
                    c.Dot(bx - 1, by + 1, skyHi);
                    c.Dot(bx, by + 2, skyBright);
                    c.Dot(bx + 1, by + 1, skyMid);
                    c.Dot(bx + 2, by, skyMid);
                    c.Dot(bx - 1, by - 1, skyMid);
                    c.Dot(bx + 1, by - 1, skyDeep);
                    c.Dot(bx, by - 2, skyDeep);
                    c.Dot(bx - 1, by, skyBright);
                    c.Dot(bx + 1, by, skyMid);
                    c.Dot(bx, by + 1, skyHi);
                    c.Dot(bx, by - 1, skyMid);
                    c.Dot(bx, by, blossomCore);
                }

                // 3 tall lavender-violet spikes
                DrawLavenderSpire(10, 13, 25);
                DrawLavenderSpire(16, 14, 27);
                DrawLavenderSpire(22, 13, 24);

                // 4 bright sky-blue coastal blossoms
                DrawSkyBlossom(13, 18);
                DrawSkyBlossom(20, 17);
                DrawSkyBlossom(7, 14);
                DrawSkyBlossom(25, 14);
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        // =========================================================================
        // 12. GardenBush (36x32): rounded 3-tone emerald shrub matching tree palette
        // =========================================================================
        static Canvas DrawGardenBush(int variant)
        {
            var c = new Canvas(36, 32);
            var rng = new Rng(77101 + variant * 5381);

            Color32 barkDark = Hex("4a2f22");
            Color32 barkMid = Hex("6e4730");

            Color32 leafDeep = Hex("245232");
            Color32 leafDark = Hex("3b7838");
            Color32 leafMid = Hex("5fa842");
            Color32 leafBright = Hex("8cd04e");
            Color32 leafSun = Hex("c4eb68");

            // Subtle woody stem/root base peeking underneath
            c.Box(15, 2, 6, 3, barkDark);
            c.Dot(16, 3, barkMid);
            c.Dot(17, 3, barkMid);

            int shift = variant == 1 ? 1 : (variant == 2 ? -1 : 0);

            // Grounding deep-emerald lower leaf clusters (kept inside x=2..33, y=3..28 for clean outline)
            c.StampLeafCluster(10, 10, 7, 6, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, -0.35f);
            c.StampLeafCluster(26, 10, 7, 6, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, -0.42f);
            c.StampLeafCluster(18, 9, 9, 6, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, -0.40f);

            // Lush overlapping upper-mid & sunlit crown clusters
            c.StampLeafCluster(13 + shift, 17, 8, 7, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, 0.28f);
            c.StampLeafCluster(23 + shift, 16, 8, 6, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, 0.06f);
            c.StampLeafCluster(18, 20 + (variant == 0 ? 1 : 0), 8, 7, leafDeep, leafDark, leafMid, leafBright, leafSun, rng, 0.42f);

            if (variant == 0)
            {
                // Pure lush leafy shrub with crisp dappled sunlit leaf-edge highlights
                int[,] sunTips = { { 11, 22 }, { 15, 25 }, { 19, 25 }, { 13, 18 }, { 22, 21 } };
                for (int i = 0; i < sunTips.GetLength(0); i++)
                {
                    int sx = sunTips[i, 0], sy = sunTips[i, 1];
                    c.Dot(sx, sy, leafSun);
                    c.Dot(sx + 1, sy, leafBright);
                }
            }
            else if (variant == 1)
            {
                // Tiny crimson-red village berry clusters
                Color32 berryDark = Hex("b82834");
                Color32 berryMid = Hex("e8464a");
                Color32 berryHi = Hex("ff9c8a");
                int[,] spots = { { 10, 15 }, { 17, 21 }, { 24, 16 }, { 14, 10 }, { 21, 11 } };
                for (int i = 0; i < spots.GetLength(0); i++)
                {
                    int sx = spots[i, 0], sy = spots[i, 1];
                    c.Dot(sx, sy, berryMid);
                    c.Dot(sx + 1, sy, berryDark);
                    c.Dot(sx, sy + 1, berryHi);
                }
            }
            else
            {
                // Tiny sunny golden-cream blossoms dotted across the shrub
                Color32 blosMid = Hex("ffd84a");
                Color32 blosHi = Hex("fff8cc");
                Color32 blosCore = Hex("e89824");
                int[,] spots = { { 11, 18 }, { 18, 22 }, { 25, 15 }, { 14, 12 }, { 22, 19 } };
                for (int i = 0; i < spots.GetLength(0); i++)
                {
                    int sx = spots[i, 0], sy = spots[i, 1];
                    c.Dot(sx - 1, sy, blosMid);
                    c.Dot(sx + 1, sy, blosMid);
                    c.Dot(sx, sy + 1, blosHi);
                    c.Dot(sx, sy, blosCore);
                }
            }

            c.ApplyOutline(InkOutline);
            return c;
        }

        static Color32 Hex(string rgbHex)
        {
            ColorUtility.TryParseHtmlString("#" + rgbHex, out Color col);
            return col;
        }

        /// <summary>
        /// Lightweight internal pixel-art rasterizer for runtime foliage sprites.
        /// </summary>
        sealed class Canvas
        {
            public readonly int Width;
            public readonly int Height;
            public readonly Color32[] Pixels;

            public Canvas(int w, int h)
            {
                Width = w;
                Height = h;
                Pixels = new Color32[w * h];
            }

            public void Dot(int x, int y, Color32 color)
            {
                if (x >= 0 && x < Width && y >= 0 && y < Height)
                {
                    Pixels[x + y * Width] = color;
                }
            }

            public Color32 Get(int x, int y)
            {
                if (x >= 0 && x < Width && y >= 0 && y < Height)
                {
                    return Pixels[x + y * Width];
                }
                return default;
            }

            public void Box(int x, int y, int w, int h, Color32 color)
            {
                for (int j = y; j < y + h; j++)
                    for (int i = x; i < x + w; i++)
                        Dot(i, j, color);
            }

            public void FillCircle(int cx, int cy, int r, Color32 color)
            {
                int r2 = r * r;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                        if (dx * dx + dy * dy <= r2)
                            Dot(cx + dx, cy + dy, color);
            }

            public void FillEllipse(int cx, int cy, int rx, int ry, Color32 color)
            {
                float invRx = 1f / Mathf.Max(1, rx);
                float invRy = 1f / Mathf.Max(1, ry);
                for (int dy = -ry; dy <= ry; dy++)
                {
                    for (int dx = -rx; dx <= rx; dx++)
                    {
                        float nx = dx * invRx;
                        float ny = dy * invRy;
                        if (nx * nx + ny * ny <= 1f)
                        {
                            Dot(cx + dx, cy + dy, color);
                        }
                    }
                }
            }

            public void Line(int x0, int y0, int x1, int y1, Color32 color)
            {
                int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), 1);
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    Dot(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), color);
                }
            }

            public void ThickLine(int x0, int y0, int x1, int y1, int radius, Color32 color)
            {
                int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), 1);
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    FillCircle(
                        Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)),
                        Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)),
                        radius,
                        color);
                }
            }

            /// <summary>
            /// Stamps an organic, bumpy 16-bit leaf cluster with 4-tone directional shading
            /// and dappled sunlit leaf highlights.
            /// </summary>
            public void StampLeafCluster(
                int cx,
                int cy,
                int rx,
                int ry,
                Color32 deep,
                Color32 dark,
                Color32 mid,
                Color32 bright,
                Color32 sun,
                Rng rng,
                float lightBias)
            {
                float invRx = 1f / Mathf.Max(1, rx);
                float invRy = 1f / Mathf.Max(1, ry);

                for (int dy = -ry - 1; dy <= ry + 1; dy++)
                {
                    for (int dx = -rx - 1; dx <= rx + 1; dx++)
                    {
                        float nx = dx * invRx;
                        float ny = dy * invRy;
                        float dist2 = nx * nx + ny * ny;

                        // Bumpy organic pixel-art leaf silhouette edge
                        int hash = ((cx + dx) * 73856093 ^ (cy + dy) * 19349663) & 31;
                        float edgeAllowance = 0.88f + (hash / 31f) * 0.28f;
                        if (dist2 > edgeAllowance)
                        {
                            continue;
                        }

                        // Directional top-left sunlit shading + dappled leaf texture
                        float shade = (-nx * 0.36f) + (ny * 0.64f) + lightBias;
                        float dither = (((cx + dx) + (cy + dy)) & 1) == 0 ? 0.06f : -0.06f;
                        shade += dither;

                        Color32 col;
                        if (shade > 0.62f && rng.Next(3) != 0) col = sun;
                        else if (shade > 0.24f) col = bright;
                        else if (shade > -0.18f) col = mid;
                        else if (shade > -0.52f) col = dark;
                        else col = deep;

                        Dot(cx + dx, cy + dy, col);
                    }
                }
            }

            /// <summary>
            /// Adds a crisp 1px dark ink outline around all opaque pixels.
            /// </summary>
            public void ApplyOutline(Color32 outlineColor)
            {
                var copy = new Color32[Pixels.Length];
                System.Array.Copy(Pixels, copy, Pixels.Length);

                for (int y = 0; y < Height; y++)
                {
                    for (int x = 0; x < Width; x++)
                    {
                        int idx = x + y * Width;
                        if (copy[idx].a > 0)
                        {
                            continue;
                        }

                        bool hasNeighbor =
                            (x > 0 && copy[idx - 1].a > 0)
                            || (x + 1 < Width && copy[idx + 1].a > 0)
                            || (y > 0 && copy[idx - Width].a > 0)
                            || (y + 1 < Height && copy[idx + Width].a > 0);

                        if (hasNeighbor)
                        {
                            Pixels[idx] = outlineColor;
                        }
                    }
                }
            }
        }
    }
}
