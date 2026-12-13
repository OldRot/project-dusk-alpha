Shader "Hidden/Dusk/Volumetric Sun Shafts"
{
    Properties
    {
        _DuskSunColor ("Sun Color", Color) = (1.0, 0.78, 0.48, 1.0)
        _DuskSunShaftsIntensity ("Intensity", Range(0, 2)) = 0.55
        _DuskSunShaftsThreshold ("Threshold", Range(0.1, 2)) = 0.75
        _DuskSunShaftsDensity ("Density", Range(0.1, 1.5)) = 0.58
        _DuskSunShaftsDecay ("Decay", Range(0.8, 1)) = 0.965
        _DuskSunGlow ("Sun Glow", Range(0, 4)) = 0.8
        _DuskSunShaftsExposure ("Exposure", Range(0.25, 3)) = 1.15
        _DuskSunShaftsWeight ("Sample Weight", Range(0.5, 2)) = 1.0
        _DuskSunShaftsChromatic ("Chromatic Split", Range(0, 0.03)) = 0.008
        _DuskSunShaftsVignette ("Vignette", Range(0, 1)) = 0.18
        _DuskSunShaftsGrain ("Grain", Range(0, 0.08)) = 0.012
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One Zero

        Pass
        {
            Name "DuskVolumetricSunShafts"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_local _ _DUSK_SUN_SHAFTS_LOW _DUSK_SUN_SHAFTS_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _DuskSunScreenPosition;
            float4 _DuskSunDirection;
            float4 _DuskSunColor;
            float _DuskSunShaftsIntensity;
            float _DuskSunShaftsThreshold;
            float _DuskSunShaftsDensity;
            float _DuskSunShaftsDecay;
            float _DuskSunGlow;
            float _DuskSunShaftsExposure;
            float _DuskSunShaftsWeight;
            float _DuskSunShaftsChromatic;
            float _DuskSunShaftsVignette;
            float _DuskSunShaftsGrain;

            float DuskLuminance(float3 color)
            {
                return dot(color, float3(0.2126, 0.7152, 0.0722));
            }

            float Hash21(float2 value)
            {
                value = frac(value * float2(123.34, 345.45));
                value += dot(value, value + 34.345);
                return frac(value.x * value.y);
            }

            float SampleOcclusionMask(float2 position, float previousDepth)
            {
                float depth = LinearEyeDepth(SampleSceneDepth(position), _ZBufferParams);
                // Reject abrupt silhouette transitions while retaining smooth depth.
                // This produces clean god-ray edges around trees and buildings.
                float depthDelta = abs(depth - previousDepth);
                float depthScale = max(0.5, previousDepth * 0.035);
                return 1.0 - smoothstep(depthScale, depthScale * 4.0, depthDelta);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float3 sceneColor = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                float rawDepth = SampleSceneDepth(uv);
                float centerDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                #if UNITY_REVERSED_Z
                    float skyMask = 1.0 - step(0.000001, rawDepth);
                #else
                    float skyMask = step(0.999999, rawDepth);
                #endif

                #if defined(_DUSK_SUN_SHAFTS_LOW)
                    const int SAMPLE_COUNT = 12;
                #elif defined(_DUSK_SUN_SHAFTS_HIGH)
                    const int SAMPLE_COUNT = 40;
                #else
                    const int SAMPLE_COUNT = 24;
                #endif

                float2 radial = uv - _DuskSunScreenPosition.xy;
                float sunDistance = length(radial);
                float2 delta = radial * (_DuskSunShaftsDensity / SAMPLE_COUNT);
                float2 samplePosition = uv;
                float illuminationDecay = 1.0;
                float previousDepth = centerDepth;
                float3 shafts = 0.0;
                float weightSum = 0.0;

                [loop]
                for (int sampleIndex = 0; sampleIndex < SAMPLE_COUNT; sampleIndex++)
                {
                    samplePosition -= delta;
                    float2 clampedPosition = saturate(samplePosition);
                    float3 sampleColor = SAMPLE_TEXTURE2D_X_LOD(
                        _BlitTexture, sampler_LinearClamp, clampedPosition, 0).rgb;
                    float sampleDepth = LinearEyeDepth(SampleSceneDepth(clampedPosition), _ZBufferParams);

                    float silhouetteMask = SampleOcclusionMask(clampedPosition, previousDepth);
                    previousDepth = sampleDepth;

                    // Surface geometry in front of the light source must not leak
                    // the distant sky through it; foreground pixels remain intact.
                    float foregroundMask = 1.0 - smoothstep(
                        centerDepth + 0.1,
                        centerDepth + 2.0,
                        sampleDepth);
                    float luminance = DuskLuminance(sampleColor);
                    float lightMask = smoothstep(
                        _DuskSunShaftsThreshold,
                        _DuskSunShaftsThreshold + 0.32,
                        luminance);
                    float radialWeight = illuminationDecay * _DuskSunShaftsWeight;
                    shafts += sampleColor * lightMask * silhouetteMask * foregroundMask * radialWeight;
                    weightSum += radialWeight;
                    illuminationDecay *= _DuskSunShaftsDecay;
                }

                shafts /= max(0.0001, weightSum);
                shafts *= _DuskSunColor.rgb * _DuskSunShaftsIntensity * _DuskSunShaftsExposure;

                // Slight spectral separation gives the shafts a photographic,
                // lens-like falloff without turning them into a rainbow effect.
                float3 result = sceneColor + shafts;
                if (_DuskSunShaftsChromatic > 0.0001)
                {
                    float3 warm = shafts * float3(1.08, 0.98, 0.88);
                    float3 cool = shafts * float3(0.92, 0.99, 1.08);
                    result += (warm - cool) * _DuskSunShaftsChromatic;
                }

                float glow = exp(-sunDistance * 16.0) * _DuskSunGlow * skyMask;
                result += _DuskSunColor.rgb * glow * saturate(1.0 - sunDistance * 2.2);

                float2 vignetteUv = uv * (1.0 - uv.yx);
                float vignette = pow(saturate(16.0 * vignetteUv.x * vignetteUv.y), 0.22);
                result *= lerp(1.0, vignette, _DuskSunShaftsVignette);

                float grain = Hash21(uv * 1531.0 + frac(_Time.y) * 71.0) - 0.5;
                result += grain * _DuskSunShaftsGrain;

                return half4(max(result, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
