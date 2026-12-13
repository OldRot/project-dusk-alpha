Shader "DuskNext/TerrainLit"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1,1,1,1)
        _BaseMap("Base Map", 2D) = "white" {}
        _DetailStrength("Detail Strength", Range(0,1)) = 0.22
        _AmbientBoost("Ambient Boost", Range(0,2)) = 0.85
        _ShadowStrength("Shadow Strength", Range(0,1)) = 0.82
        _Smoothness("Smoothness", Range(0,1)) = 0.28
        _RimStrength("Atmospheric Rim", Range(0,1)) = 0.24
        _Wetness("Surface Wetness", Range(0,1)) = 0.0
        _DetailScale("World Detail Scale", Range(0.02,1)) = 0.14
        _HeightContrast("Height Contrast", Range(0,2)) = 0.85
        _PuddleStrength("Puddle Contrast", Range(0,1)) = 0.72
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                float _DetailStrength;
                float _AmbientBoost;
                float _ShadowStrength;
                float _Smoothness;
                float _RimStrength;
                float _Wetness;
                float _DetailScale;
                float _HeightContrast;
                float _PuddleStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1;
                half4 color:COLOR; float4 shadowCoord:TEXCOORD2; half fogFactor:TEXCOORD3; float2 uv:TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = normal.normalWS;
                output.color = input.color;
                output.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                output.shadowCoord = TransformWorldToShadowCoord(position.positionWS);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float SmoothNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float SmoothFbm(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                v += SmoothNoise(p) * a; p = p * 2.07 + float2(17.3, 9.1); a *= 0.5;
                v += SmoothNoise(p) * a; p = p * 2.03 + float2(5.7, 23.4); a *= 0.5;
                v += SmoothNoise(p) * a;
                return v;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 geomNormal = normalize(input.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));

                // Smooth organic micro-surface shading without blocky pixelation.
                float2 worldUV = input.positionWS.xz * _DetailScale;
                float n0 = SmoothFbm(worldUV);
                float nx = SmoothFbm(worldUV + float2(0.18, 0.0));
                float nz = SmoothFbm(worldUV + float2(0.0, 0.18));
                float3 microPerturb = float3((n0 - nx) * 0.45, 0.0, (n0 - nz) * 0.45);
                half3 normal = normalize(geomNormal + half3(microPerturb * _DetailStrength));

                half3 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half textureLuma = dot(textureColor, half3(.299h, .587h, .114h));
                half macroShade = lerp(1.0h, 0.86h + (half)n0 * 0.26h, (half)_DetailStrength);

                // Height shaping keeps low valleys readable while highlands receive
                // a restrained, deterministic value shift instead of a hard band.
                float heightBand = saturate((input.positionWS.y + 12.0) / 52.0);
                half heightShade = lerp(1.0h - _HeightContrast * 0.08h,
                    1.0h + _HeightContrast * 0.10h, (half)heightBand);
                half3 albedo = saturate(input.color.rgb) * _BaseColor.rgb * macroShade *
                    heightShade * lerp(1.0h, 0.78h + textureLuma * 0.36h, 0.25h);

                // Wetness breaks into puddles instead of applying a uniform gloss.
                // The patch field is deterministic and derived only from world space.
                float puddleField = SmoothFbm(input.positionWS.xz * 0.055 + float2(11.7, -3.4));
                float puddleMask = smoothstep(0.48, 0.78, puddleField) * (half)_PuddleStrength;
                half wetMask = saturate((half)_Wetness * lerp(0.38h, 1.0h, puddleMask));
                albedo *= lerp(1.0h, 0.62h, wetMask);
                half surfaceSmoothness = lerp((half)_Smoothness, 0.88h, wetMask);

                // Slope-aware ambient occlusion and crevice depth
                half slope = 1.0h - saturate(geomNormal.y);
                half creviceAO = lerp(1.0h, 0.76h, slope * 0.65h) * lerp(0.88h, 1.06h, (half)n0);

                Light mainLight = GetMainLight(input.shadowCoord);
                half ndotl = saturate(dot(normal, mainLight.direction));
                half shadow = lerp(1.0h, mainLight.shadowAttenuation, (half)_ShadowStrength);

                // Smooth wrap lighting + specular highlights + grazing Fresnel rim
                half wrapNdotL = saturate((dot(normal, mainLight.direction) + 0.15h) / 1.15h);
                half3 halfVec = normalize(mainLight.direction + half3(viewDir));
                half specPower = lerp(16.0h, 96.0h, surfaceSmoothness);
                half spec = pow(saturate(dot(normal, halfVec)), specPower) * surfaceSmoothness * 0.42h * shadow;
                half fresnel = pow(1.0h - saturate(dot(normal, half3(viewDir))), 4.0h) *
                    ((half)_RimStrength + wetMask * 0.12h);

                half3 ambient = max(SampleSH(normal), half3(0.32h, 0.36h, 0.40h)) * creviceAO;
                half3 direct = mainLight.color * ((ndotl * 0.85h + wrapNdotL * 0.15h) * shadow + spec);
                half3 rimGlow = (mainLight.color * 0.45h + ambient * 0.55h) * fresnel * (0.35h + 0.65h * shadow);
                half3 lighting = ambient * (half)_AmbientBoost + direct + rimGlow;

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint meshRenderingLayers = GetMeshRenderingLayer();
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light extra = GetAdditionalLight(lightIndex, input.positionWS);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(extra.layerMask, meshRenderingLayers))
                        #endif
                        {
                            half extraNdotL = saturate(dot(normal, extra.direction));
                            lighting += extra.color * (extra.distanceAttenuation * extra.shadowAttenuation * extraNdotL);
                        }
                    LIGHT_LOOP_END
                #endif

                half3 finalColor = albedo * lighting;
                return half4(MixFog(finalColor, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                float _DetailStrength;
                float _AmbientBoost;
                float _ShadowStrength;
                float _Smoothness;
                float _RimStrength;
                float _Wetness;
                float _DetailScale;
                float _HeightContrast;
                float _PuddleStrength;
            CBUFFER_END
            float3 _LightDirection;
            struct ShadowAttributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct ShadowVaryings { float4 positionCS:SV_POSITION; };
            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                float _DetailStrength;
                float _AmbientBoost;
                float _ShadowStrength;
                float _Smoothness;
                float _RimStrength;
                float _Wetness;
                float _DetailScale;
                float _HeightContrast;
                float _PuddleStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; };
            Varyings DepthVert(Attributes input) { Varyings o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
