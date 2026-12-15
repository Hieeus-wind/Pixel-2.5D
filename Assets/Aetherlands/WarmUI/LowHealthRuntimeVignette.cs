using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.LowHealth
{
    public class LowHealthRuntimeVignette : MonoBehaviour
    {
        [Header("Target & Threshold")]
        [SerializeField] private Image targetImage;
        [SerializeField] [Range(0.01f, 1f)] private float thresholdPercent = 0.4f;

        [Header("Red Edge Appearance")]
        [SerializeField] private Color redTint = new Color(1f, 0.15f, 0.15f, 1f);
        [SerializeField] [Range(0.05f, 1f)] private float maxEdgeAlpha = 0.55f;
        [SerializeField] [Range(0.1f, 0.9f)] private float innerClearRadius = 0.45f;
        [SerializeField] [Range(0.05f, 0.9f)] private float edgeSoftness = 0.45f;

        [Header("Optional Pulse")]
        [SerializeField] private bool pulse = true;
        [SerializeField] private float pulseSpeed = 2.2f;
        [SerializeField] [Range(0f, 0.25f)] private float pulseAmount = 0.1f;

        [Header("Quick Test")]
        [SerializeField] private bool testMode;
        [SerializeField] [Range(0f, 1f)] private float testHpPercent = 1f;

        private Texture2D _generatedTex;
        private Sprite _generatedSprite;
        private bool _isLowHp;
        private float _timer;

        private void Awake()
        {
            if (targetImage == null)
            {
                targetImage = GetComponent<Image>();
            }

            if (targetImage != null)
            {
                targetImage.raycastTarget = false;
                BuildVignetteSprite();
                targetImage.sprite = _generatedSprite;
            }

            SetActiveState(false);
        }

        private void Update()
        {
            if (testMode)
            {
                SetHealthPercent(testHpPercent);
            }

            if (!_isLowHp || targetImage == null)
            {
                return;
            }

            float alphaMultiplier = 1f;
            if (pulse)
            {
                _timer += Time.unscaledDeltaTime * pulseSpeed * Mathf.PI * 2f;
                alphaMultiplier = Mathf.Clamp01(1f + Mathf.Sin(_timer) * pulseAmount);
            }

            Color c = redTint;
            c.a = maxEdgeAlpha * alphaMultiplier;
            targetImage.color = c;
        }

        private void OnDestroy()
        {
            if (_generatedSprite != null)
            {
                Destroy(_generatedSprite);
            }

            if (_generatedTex != null)
            {
                Destroy(_generatedTex);
            }
        }

        public void SetHealth(float currentHp, float maxHp)
        {
            float percent = (maxHp > 0f) ? (currentHp / maxHp) : 0f;
            SetHealthPercent(percent);
        }

        public void SetHealthPercent(float normalizedHealth)
        {
            bool shouldShow = normalizedHealth > 0f && normalizedHealth < thresholdPercent;
            if (shouldShow == _isLowHp)
            {
                return;
            }

            _isLowHp = shouldShow;
            _timer = 0f;
            SetActiveState(_isLowHp);
        }

        private void SetActiveState(bool active)
        {
            if (targetImage == null)
            {
                return;
            }

            if (!active)
            {
                Color c = redTint;
                c.a = 0f;
                targetImage.color = c;
                targetImage.gameObject.SetActive(false);
                return;
            }

            targetImage.gameObject.SetActive(true);
            Color startColor = redTint;
            startColor.a = maxEdgeAlpha;
            targetImage.color = startColor;
        }

        private void BuildVignetteSprite()
        {
            const int size = 128;
            _generatedTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            float maxDist = Mathf.Sqrt(half * half + half * half);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) / (maxDist / half);

                    float t = Mathf.InverseLerp(innerClearRadius, innerClearRadius + Mathf.Max(0.01f, edgeSoftness), dist);
                    float alpha = Mathf.SmoothStep(0f, 1f, t);

                    _generatedTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            _generatedTex.Apply();
            _generatedSprite = Sprite.Create(
                _generatedTex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f)
            );
        }
    }
}