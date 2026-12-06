Shader "Aetherlands/Coastal Surface"
{
    Properties
    {
        _MainTex ("Pixel surface", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // Global day/night lighting parameters driven by DayNightCycleController
            half _AetherNightFactor;
            half4 _AetherAmbientTint;
            half4 _AetherRimColor;

            struct A
            {
                float4 p : POSITION;
                float3 n : NORMAL;
                float2 uv : TEXCOORD0;
                float4 c : COLOR;
            };

            struct V
            {
                float4 p : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 n : TEXCOORD1;
                float3 w : TEXCOORD2;
                float4 c : COLOR;
                float fogFactor : TEXCOORD3;
            };

            V vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = a.uv;
                o.c = a.c;
                o.fogFactor = ComputeFogFactor(o.p.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half3 normalWS = NormalizeNormalPerPixel(i.n);
                half3 tint = i.c.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    tint = SRGBToLinear(tint);
                #endif

                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * tint;

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(i.p);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.w);
                #endif
                Light mainLight = GetMainLight(shadowCoord);

                half ndotl = saturate(dot(normalWS, mainLight.direction));
                half softRamp = smoothstep(0.05h, 0.55h, ndotl);
                half diffuse = lerp(ndotl, softRamp, 0.45h) * mainLight.shadowAttenuation;

                bool hasDayNight = dot(_AetherAmbientTint.rgb, half3(1.0h, 1.0h, 1.0h)) >= 0.01h;
                half3 ambient = hasDayNight
                    ? _AetherAmbientTint.rgb * lerp(0.76h, 1.12h, saturate(normalWS.y * 0.5h + 0.5h))
                    : half3(0.55h, 0.61h, 0.69h);

                half3 mainContrib = hasDayNight
                    ? mainLight.color * (diffuse * 0.68h)
                    : half3(1.0h, 1.0h, 1.0h) * (ndotl * mainLight.shadowAttenuation * 0.52h);

                half3 lighting = ambient + mainContrib;

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.w;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.p);

                    uint pixelLightCount = GetAdditionalLightsCount();

                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0u; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light addDirLight = GetAdditionalLight(lightIndex, i.w, half4(1.0h, 1.0h, 1.0h, 1.0h));
                        half addNdotL = saturate(dot(normalWS, addDirLight.direction) * 0.60h + 0.40h);
                        half addAtten = addDirLight.distanceAttenuation * addDirLight.shadowAttenuation;
                        lighting += addDirLight.color * (addNdotL * addAtten);
                    }
                    #endif

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, i.w, half4(1.0h, 1.0h, 1.0h, 1.0h));
                        half addNdotL = saturate(dot(normalWS, addLight.direction) * 0.60h + 0.40h);
                        half addAtten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                        lighting += addLight.color * (addNdotL * addAtten);
                    LIGHT_LOOP_END
                #endif

                half3 rim = half3(0.0h, 0.0h, 0.0h);
                if (hasDayNight)
                {
                    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(i.w);
                    half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), 3.0h);
                    half sunFacing = saturate(dot(normalWS, mainLight.direction) * 0.5h + 0.5h);
                    rim = _AetherRimColor.rgb * (_AetherRimColor.a * 0.30h * fresnel * sunFacing);
                }

                half3 finalColor = albedo * lighting + rim;
                finalColor = MixFog(finalColor, i.fogFactor);
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
