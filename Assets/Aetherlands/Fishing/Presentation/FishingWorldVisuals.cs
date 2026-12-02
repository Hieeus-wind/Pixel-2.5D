using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Fishing
{
    /// <summary>
    /// Renders world-space procedural fishing props: bobber, parabolic fishing line,
    /// animated water ripples, and the '!' bite cue.
    /// Can be driven by the local FishingController or by remote multiplayer state.
    /// </summary>
    public sealed class FishingWorldVisuals : MonoBehaviour
    {
        const int LineSegments = 16;

        static readonly Quaternion BillboardTilt = Quaternion.Euler(37f, -9f, 0f);
        static readonly Quaternion FlatWaterRotation = Quaternion.Euler(90f, 0f, 0f);

        readonly List<Object> ownedResources = new List<Object>(16);
        readonly Vector3[] linePoints = new Vector3[LineSegments];

        SpriteRenderer bobberRenderer;
        SpriteRenderer rippleRenderer;
        SpriteRenderer cueRenderer;
        LineRenderer lineRenderer;
        Sprite[] rippleFrames;
        Material lineMaterial;
        bool initialized;

        public void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader == null)
            {
                spriteShader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            Material sharedSpriteMat = spriteShader != null ? new Material(spriteShader) : null;
            if (sharedSpriteMat != null)
            {
                ownedResources.Add(sharedSpriteMat);
            }

            // Bobber.
            var bobberGo = new GameObject("FishingBobber");
            bobberGo.transform.SetParent(transform, false);
            bobberGo.transform.rotation = BillboardTilt;
            bobberRenderer = bobberGo.AddComponent<SpriteRenderer>();
            bobberRenderer.sprite = FishingPixelArt.CreateBobberSprite(ownedResources);
            bobberRenderer.sortingOrder = 5;
            if (sharedSpriteMat != null) bobberRenderer.sharedMaterial = sharedSpriteMat;

            // Animated water ripple flat on the water surface.
            rippleFrames = FishingPixelArt.CreateRippleSprites(ownedResources);
            var rippleGo = new GameObject("WaterRipple");
            rippleGo.transform.SetParent(transform, false);
            rippleGo.transform.rotation = FlatWaterRotation;
            rippleRenderer = rippleGo.AddComponent<SpriteRenderer>();
            rippleRenderer.sprite = rippleFrames[0];
            rippleRenderer.sortingOrder = 3;
            if (sharedSpriteMat != null) rippleRenderer.sharedMaterial = sharedSpriteMat;

            // Bite exclamation cue.
            var cueGo = new GameObject("BiteCue");
            cueGo.transform.SetParent(transform, false);
            cueGo.transform.rotation = BillboardTilt;
            cueRenderer = cueGo.AddComponent<SpriteRenderer>();
            cueRenderer.sprite = FishingPixelArt.CreateExclamationSprite(ownedResources);
            cueRenderer.sortingOrder = 10;
            if (sharedSpriteMat != null) cueRenderer.sharedMaterial = sharedSpriteMat;

            // Parabolic fishing line.
            var lineGo = new GameObject("FishingLine");
            lineGo.transform.SetParent(transform, false);
            lineRenderer = lineGo.AddComponent<LineRenderer>();
            lineRenderer.positionCount = LineSegments;
            lineRenderer.useWorldSpace = true;
            lineRenderer.startWidth = 0.028f;
            lineRenderer.endWidth = 0.020f;
            lineRenderer.numCapVertices = 2;
            lineRenderer.sortingOrder = 4;
            lineRenderer.startColor = new Color32(238, 224, 188, 235);
            lineRenderer.endColor = new Color32(204, 224, 219, 210);

            if (spriteShader != null)
            {
                lineMaterial = new Material(spriteShader);
                ownedResources.Add(lineMaterial);
                lineRenderer.sharedMaterial = lineMaterial;
            }

            HideAll();
        }

        public void HideAll()
        {
            if (!initialized) return;
            bobberRenderer.enabled = false;
            rippleRenderer.enabled = false;
            cueRenderer.enabled = false;
            lineRenderer.enabled = false;
        }

        /// <summary>
        /// Updates all world-space visuals without per-frame allocations.
        /// </summary>
        public void UpdateVisuals(
            FishingState state,
            Vector3 rodTipWorld,
            Vector3 bobberWorld,
            Vector3 cueAnchorWorld,
            float waterSurfaceY,
            bool biteCueActive,
            float time,
            float tension = 0f)
        {
            EnsureInitialized();

            bool showLineAndBobber = state == FishingState.Casting ||
                                     state == FishingState.WaitingForBite ||
                                     state == FishingState.HookedMinigame;

            bobberRenderer.enabled = showLineAndBobber;
            lineRenderer.enabled = showLineAndBobber;

            if (showLineAndBobber)
            {
                float clampedTension = Mathf.Clamp01(tension);
                float bobOffset = 0f;
                float bobJitterX = 0f;
                float bobJitterZ = 0f;

                if (state == FishingState.WaitingForBite)
                {
                    bobOffset = biteCueActive
                        ? -0.14f + Mathf.Sin(time * 28f) * 0.05f
                        : Mathf.Sin(time * 3.4f) * 0.045f;
                }
                else if (state == FishingState.HookedMinigame)
                {
                    float struggle = 0.45f + 0.55f * clampedTension;
                    bobOffset = -0.04f + Mathf.Sin(time * 18f) * (0.055f * struggle);
                    bobJitterX = Mathf.Sin(time * 14.5f) * (0.045f * struggle);
                    bobJitterZ = Mathf.Cos(time * 11.8f) * (0.045f * struggle);
                }

                Vector3 displayBobber = new Vector3(
                    bobberWorld.x + bobJitterX,
                    bobberWorld.y + bobOffset,
                    bobberWorld.z + bobJitterZ);
                bobberRenderer.transform.position = displayBobber;

                // Relaxed parabolic sag during WaitingForBite; taut vibrating line during HookedMinigame.
                float sag;
                if (state == FishingState.WaitingForBite)
                {
                    sag = biteCueActive ? 0.22f : 0.58f;
                }
                else if (state == FishingState.HookedMinigame)
                {
                    sag = Mathf.Lerp(0.06f, 0.015f, clampedTension);
                }
                else
                {
                    sag = 0.28f;
                }

                Vector3 sideAxis = Vector3.right;
                if (state == FishingState.HookedMinigame)
                {
                    Vector3 delta = displayBobber - rodTipWorld;
                    float horizLenSqr = delta.x * delta.x + delta.z * delta.z;
                    if (horizLenSqr > 0.0001f)
                    {
                        float invLen = 1f / Mathf.Sqrt(horizLenSqr);
                        sideAxis = new Vector3(-delta.z * invLen, 0f, delta.x * invLen);
                    }
                }

                float vibAmp = state == FishingState.HookedMinigame
                    ? Mathf.Lerp(0.014f, 0.032f, clampedTension)
                    : 0f;

                for (int i = 0; i < LineSegments; i++)
                {
                    float t = i / (float)(LineSegments - 1);
                    Vector3 pt = Vector3.Lerp(rodTipWorld, displayBobber, t);
                    float arch = 4f * t * (1f - t);
                    pt.y -= arch * sag;

                    if (vibAmp > 0f && i > 0 && i < LineSegments - 1)
                    {
                        float vibY = Mathf.Sin(time * 46f + t * 9.5f) * vibAmp * arch;
                        float vibSide = Mathf.Cos(time * 58f + t * 13f) * (vibAmp * 0.6f) * arch;
                        pt.x += sideAxis.x * vibSide;
                        pt.y += vibY;
                        pt.z += sideAxis.z * vibSide;
                    }

                    linePoints[i] = pt;
                }

                lineRenderer.SetPositions(linePoints);
            }

            bool showRipple = state == FishingState.WaitingForBite || state == FishingState.HookedMinigame;
            rippleRenderer.enabled = showRipple;
            if (showRipple)
            {
                float rippleRate = (biteCueActive || state == FishingState.HookedMinigame) ? 7.5f : 2.6f;
                int frame = Mathf.FloorToInt(time * rippleRate) % rippleFrames.Length;
                rippleRenderer.sprite = rippleFrames[frame];
                rippleRenderer.transform.position = new Vector3(bobberWorld.x, waterSurfaceY + 0.03f, bobberWorld.z);
                float scale = (biteCueActive || state == FishingState.HookedMinigame) ? 1.35f : 1.0f;
                rippleRenderer.transform.localScale = new Vector3(scale, scale, 1f);
            }

            cueRenderer.enabled = biteCueActive;
            if (biteCueActive)
            {
                float bounce = Mathf.Abs(Mathf.Sin(time * 11f)) * 0.18f;
                cueRenderer.transform.position = cueAnchorWorld + new Vector3(0f, bounce, 0f);
            }
        }

        /// <summary>
        /// Convenience entry point for multiplayer proxy travelers to render remote fishing visuals.
        /// </summary>
        public void ApplyRemoteState(
            byte rawState,
            Vector3 rodTipWorld,
            Vector3 bobberWorld,
            float waterSurfaceY = -2.0f,
            float tension = 0f)
        {
            FishingState state = (FishingState)rawState;
            UpdateVisuals(
                state,
                rodTipWorld,
                bobberWorld,
                rodTipWorld + Vector3.up * 0.65f,
                waterSurfaceY,
                false,
                Time.time,
                tension);
        }

        void OnDestroy()
        {
            for (int i = 0; i < ownedResources.Count; i++)
            {
                if (ownedResources[i] != null)
                {
                    Destroy(ownedResources[i]);
                }
            }

            ownedResources.Clear();
        }
    }
}
