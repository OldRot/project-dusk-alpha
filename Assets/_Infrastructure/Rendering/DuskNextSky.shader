Shader "DuskNext/SoftSky"
{
    Properties
    {
        _ZenithColor("Zenith", Color) = (0.04,0.05,0.07,1)
        _HorizonColor("Horizon", Color) = (0.18,0.16,0.14,1)
        _GroundColor("Ground", Color) = (0.03,0.03,0.03,1)
        _Atmosphere("Atmosphere", Range(0,2)) = 0.58
        _SunDirection("Sun Direction", Vector) = (-0.48,0.10,-0.87,0)
        _SunColor("Sun Color", Color) = (0.95,0.55,0.25,1)
        _SunIntensity("Sun Intensity", Range(0,2)) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS:POSITION; float3 directionOS:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 direction:TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                float _Atmosphere;
                float4 _SunDirection;
                half4 _SunColor;
                float _SunIntensity;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += float2(dot(p, p + 45.32), dot(p + 19.19, p + 7.13));
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x),
                    f.y);
            }

            float Fbm(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    value += Noise(p) * amplitude;
                    p = p * 2.03 + float2(13.1, 7.7);
                    amplitude *= 0.5;
                }
                return value;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float h = clamp(d.y * 0.5 + 0.5, 0.0, 1.0);
                float skyBlend = smoothstep(0.46, 0.94, h);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, skyBlend);

                float groundBlend = 1.0 - smoothstep(0.38, 0.52, h);
                half3 color = lerp(sky, _GroundColor.rgb, groundBlend);

                // Rayleigh / Mie horizon scatter
                float3 sunDirection = normalize(_SunDirection.xyz);
                float sunAlign = max(0.0, dot(d, sunDirection));
                float horizonGlow = exp(-abs(d.y) * 7.5) * 0.36 * _Atmosphere;
                color += lerp(_HorizonColor.rgb, _SunColor.rgb, pow(sunAlign, 3.0) * 0.55) * horizonGlow;

                // Night stars when sun is below horizon
                float nightMask = smoothstep(0.12, -0.08, sunDirection.y) * smoothstep(0.05, 0.45, d.y);
                if (nightMask > 0.005)
                {
                    float2 starUV = floor(d.xz / max(0.18, abs(d.y) + 0.15) * 140.0);
                    float starVal = Hash21(starUV);
                    float starBright = smoothstep(0.9945, 0.9998, starVal) * nightMask;
                    color += half3(0.85, 0.90, 1.0) * (starBright * 0.9);
                }

                // Smooth drifting layered clouds with sun silver-lining
                float2 windDrift = float2(_Time.y * 0.006, _Time.y * 0.003);
                float2 cloudUV = d.xz / max(0.12, abs(d.y) + 0.22) * 1.65 + windDrift;
                half clouds = Fbm(cloudUV + float2(4.2, 1.7));
                half detailClouds = Fbm(cloudUV * 2.35 - windDrift * 1.6);
                half combinedClouds = clouds * 0.72 + detailClouds * 0.28;
                float cloudMask = smoothstep(0.47, 0.76, combinedClouds) * smoothstep(0.03, 0.32, d.y);

                half3 cloudShadow = lerp(_HorizonColor.rgb * 0.45, _ZenithColor.rgb * 0.35, skyBlend);
                half3 cloudRim = _SunColor.rgb * (0.45 + 0.75 * pow(sunAlign, 6.0)) * _SunIntensity;
                half3 cloudLight = lerp(cloudShadow, _HorizonColor.rgb * 0.85 + cloudRim * 0.45, smoothstep(0.45, 0.80, combinedClouds));
                color = lerp(color, cloudLight, cloudMask * 0.58);

                // Crisp solar disk and soft atmospheric bloom
                float sunDisk = smoothstep(0.99935, 0.99985, sunAlign);
                float sunHalo = pow(sunAlign, 380.0) * 0.75 + pow(sunAlign, 16.0) * 0.14;
                color += _SunColor.rgb * (sunDisk * 1.85 + sunHalo) * _SunIntensity;

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
