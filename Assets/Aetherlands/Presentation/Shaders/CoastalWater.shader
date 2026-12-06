Shader "Aetherlands/Tidal Glass"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // Global Day/Night & Dynamic Weather shader uniforms.
            half _AetherNightFactor;
            half4 _AetherAmbientTint;
            half _AetherRainIntensity;

            struct V
            {
                float4 p : SV_POSITION;
                float3 w : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            V vert(float4 p : POSITION)
            {
                V o;
                o.w = TransformObjectToWorld(p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.fogFactor = ComputeFogFactor(o.p.z);
                return o;
            }

            float h(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(h(i), h(i + float2(1.0, 0.0)), f.x),
                    lerp(h(i + float2(0.0, 1.0)), h(i + 1.0), f.x),
                    f.y);
            }

            half4 frag(V i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.p);
                float d = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                d = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, d);
                #endif

                float3 bottom = ComputeWorldSpacePosition(uv, d, UNITY_MATRIX_I_VP);
                float depth = max(0.0, i.w.y - bottom.y);

                // Quantized pixel-art world grid for crisp HD-2D water feel
                float2 p = floor(i.w.xz * 32.0) / 32.0;
                float t = _Time.y * 0.34;

                float cloud = noise(p * 0.36 + float2(t * 0.08, -t * 0.05))
                            + 0.42 * noise(p * 1.15 - float2(t * 0.14, t * 0.10));
                float swell = noise(p * float2(1.25, 3.8) + float2(t * 0.22, t * 1.05));
                float ridge = abs(swell - 0.54);

                // Global Day/Night blend factors (safely default to vibrant daytime when unset in EditMode).
                float nightFactor = saturate((float)_AetherNightFactor);
                float twilightMask = saturate(4.0 * nightFactor * (1.0 - nightFactor));
                float hasAmbientTint = step(0.01, dot(_AetherAmbientTint.rgb, half3(1.0, 1.0, 1.0)));
                float3 ambientTint = lerp(float3(1.0, 1.0, 1.0), (float3)_AetherAmbientTint.rgb, hasAmbientTint);

                // 3-stop coastal gradient blended smoothly across Day -> Sunset -> Night:
                // Daytime: vibrant shallow turquoise -> cerulean -> deep ocean blue.
                float3 dayShallow    = float3(0.25, 0.80, 0.74);
                float3 dayMid        = float3(0.09, 0.50, 0.64);
                float3 dayDeep       = float3(0.035, 0.19, 0.36);

                // Sunset / Dawn twilight reflection.
                float3 sunsetShallow = float3(0.38, 0.60, 0.62);
                float3 sunsetMid     = float3(0.20, 0.35, 0.54);
                float3 sunsetDeep    = float3(0.08, 0.14, 0.30);

                // Nighttime: deep moonlit sapphire -> midnight indigo.
                float3 nightShallow  = float3(0.07, 0.24, 0.42);
                float3 nightMid      = float3(0.035, 0.12, 0.28);
                float3 nightDeep     = float3(0.015, 0.055, 0.16);

                float3 shallowColor = lerp(lerp(dayShallow, nightShallow, nightFactor), sunsetShallow, twilightMask * 0.65);
                float3 midColor     = lerp(lerp(dayMid,     nightMid,     nightFactor), sunsetMid,     twilightMask * 0.65);
                float3 deepColor    = lerp(lerp(dayDeep,    nightDeep,    nightFactor), sunsetDeep,    twilightMask * 0.55);

                float depthBlend = saturate(depth * 0.28 + cloud * 0.14);
                float3 c = lerp(shallowColor, midColor, smoothstep(0.0, 0.48, depthBlend));
                c = lerp(c, deepColor, smoothstep(0.42, 1.0, depthBlend));

                // Harmonize gently with global ambient tint during twilight & night without darkening daytime.
                float3 waterAmbientMod = lerp(float3(1.0, 1.0, 1.0), saturate(ambientTint * 1.15 + 0.15), nightFactor * 0.25);
                c *= waterAmbientMod;

                // Subtle stepped pixel-art caustic shimmer bands (softer under moonlight)
                float caustic = floor(cloud * 6.5) * 0.011 * lerp(1.0, 0.55, nightFactor);
                c += caustic * (1.0 - smoothstep(0.2, 1.8, depth));

                // Crisper animated shoreline foam bands (primary shore hug + secondary lacy wash)
                float tideWave = sin(t * 2.4 + cloud * 7.5);
                float shoreEdge = 0.11 + 0.055 * tideWave;
                float primaryFoam = (1.0 - smoothstep(0.012, 0.055, abs(depth - shoreEdge)))
                                  * smoothstep(0.22, 0.58, swell + 0.18);
                float immediateShore = (1.0 - smoothstep(0.0, 0.075, depth)) * 0.85;

                float outerBandDist = 0.30 + 0.09 * sin(t * 1.85 + cloud * 6.0 + 1.4);
                float secondaryFoam = (1.0 - smoothstep(0.010, 0.042, abs(depth - outerBandDist)))
                                    * smoothstep(0.42, 0.74, swell) * 0.65;

                float foamMask = saturate(max(immediateShore, max(primaryFoam, secondaryFoam)));

                // Subtle animated sunlit water sparkles (crisp step pixel glints on wave crests)
                float crestMask = 1.0 - smoothstep(0.008, 0.022, ridge);
                float2 glintCell = floor(i.w.xz * 26.0);
                float glintHash = h(glintCell + floor(t * 2.2) * 0.17);
                float glintWave = noise(p * 1.9 + float2(t * 0.30, -t * 0.24));
                float pixelGlint = step(0.84, glintHash) * step(0.58, glintWave) * crestMask;
                float softSparkle = crestMask * smoothstep(0.66, 0.86, glintWave) * 0.45;
                float sparkleMask = saturate(max(pixelGlint, softSparkle));

                // Blend foam & crest sparkles across Day (sunlit warm-white) -> Sunset (golden) -> Night (silver-cyan moonlight).
                float3 dayFoam    = float3(0.87, 0.97, 0.92);
                float3 sunsetFoam = float3(0.94, 0.84, 0.78);
                float3 nightFoam  = float3(0.48, 0.64, 0.76);
                float3 foamColor  = lerp(lerp(dayFoam, nightFoam, nightFactor), sunsetFoam, twilightMask * 0.55);

                float3 dayGlint    = float3(0.99, 0.99, 0.88);
                float3 sunsetGlint = float3(1.00, 0.82, 0.56);
                float3 nightGlint  = float3(0.76, 0.92, 1.00);
                float3 glintColor  = lerp(lerp(dayGlint, nightGlint, nightFactor), sunsetGlint, twilightMask * 0.65);

                float foamStrength   = lerp(0.86, 0.68, nightFactor);
                float sparkleStrength = lerp(0.85, 0.78, nightFactor);
                c = lerp(c, foamColor, foamMask * foamStrength);
                c = lerp(c, glintColor, sparkleMask * sparkleStrength);

                // Subtle quantized expanding pixel raindrop ripple rings during Rain / AetherStorm
                // (Clear weather with _AetherRainIntensity <= 0.01h remains 100% identical).
                float rainRippleMask = 0.0;
                if (_AetherRainIntensity > 0.01h)
                {
                    float rainStrength = saturate((float)_AetherRainIntensity);
                    float2 rGrid = p * 2.15;
                    float2 rCell = floor(rGrid);
                    float2 rLocal = frac(rGrid) - 0.5;
                    float rSeed = h(rCell);
                    float rCycle = _Time.y * (1.15 + rSeed * 0.55) + rSeed * 6.2831;
                    float rTime = frac(rCycle);
                    float2 rOffset = (float2(h(rCell + 13.7), h(rCell + 29.3)) - 0.5) * 0.36;
                    float rDist = length(rLocal - rOffset);
                    float rRadius = rTime * 0.42;
                    float rRing = 1.0 - smoothstep(0.018, 0.052, abs(rDist - rRadius));
                    float rFade = (1.0 - rTime) * smoothstep(0.0, 0.10, rTime);
                    float rActive = step(1.0 - rainStrength * 0.72, h(rCell + floor(rCycle) * 0.37));
                    rainRippleMask = saturate(rRing * rFade * rActive * rainStrength);

                    float3 rippleColor = lerp(foamColor, float3(0.84, 0.96, 1.00), 0.55);
                    c = lerp(c, rippleColor, rainRippleMask * 0.52);
                }

                #ifndef UNITY_COLORSPACE_GAMMA
                c = SRGBToLinear(c);
                #endif

                c = MixFog(c, i.fogFactor);

                float alpha = saturate(0.62 + depth * 0.19 + foamMask * 0.24 + sparkleMask * 0.18 + rainRippleMask * 0.12);
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
