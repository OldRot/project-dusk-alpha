Shader "DuskNext/FoliageWind"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1,1,1,1)
        _BaseMap("Base Map", 2D) = "white" {}
        _WindStrength("Wind Strength", Range(0,2)) = .24
        _WindSpeed("Wind Speed", Range(0,5)) = 1.35
        _SubsurfaceStrength("Subsurface Scattering", Range(0,2)) = 0.65
        _Wetness("Surface Wetness", Range(0,1)) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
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
                float _WindStrength;
                float _WindSpeed;
                float _SubsurfaceStrength;
                float _Wetness;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                half4 color:COLOR;
                float4 shadowCoord:TEXCOORD2;
                half fogFactor:TEXCOORD3;
                half crownAO:TEXCOORD4;
                float2 uv:TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                float heightMask = saturate(input.positionOS.y * 0.45 + 0.35);
                float phase = dot(position.positionWS.xz, float2(.17, .11));
                float gust = sin(_Time.y * _WindSpeed + phase) * .55 + sin(_Time.y * _WindSpeed * .43 + phase * .37) * .45;
                float3 displaced = position.positionWS;
                displaced.xz += normalize(float2(1.0, 0.35)) * gust * (_WindStrength * heightMask);
                displaced.y -= abs(gust) * (_WindStrength * heightMask * .14);

                output.positionCS = TransformWorldToHClip(displaced);
                output.positionWS = displaced;
                output.normalWS = GetVertexNormalInputs(input.normalOS).normalWS;
                output.color = input.color;
                output.shadowCoord = TransformWorldToShadowCoord(displaced);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.crownAO = lerp(0.92h, 1.22h, (half)heightMask);
                output.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 viewDir = normalize(half3(GetWorldSpaceViewDir(input.positionWS)));
                Light mainLight = GetMainLight(input.shadowCoord);

                half ndotl = saturate(dot(normal, mainLight.direction) * 0.7h + 0.3h);
                half shadow = lerp(0.35h, 1.0h, mainLight.shadowAttenuation);

                // Subsurface scattering / sun-through-leaf translucency
                half backLight = pow(saturate(dot(-viewDir, mainLight.direction)), 3.5h);
                half3 sss = mainLight.color * (backLight * (half)_SubsurfaceStrength * (0.45h + 0.55h * shadow));

                // Soft rim sheen on outer foliage silhouettes
                half rim = pow(1.0h - saturate(abs(dot(normal, viewDir))), 3.0h) * 0.25h;

                half3 ambient = max(SampleSH(normal), half3(.58h, .62h, .52h)) * input.crownAO;
                // The approved tree/pine meshes carry no vertex color stream (Unity then
                // feeds COLOR as black), while procedural grass does. Treat an all-black
                // vertex color as "unset" so tree crowns keep the material base color.
                half vertexSum = input.color.r + input.color.g + input.color.b;
                half3 vertexTint = vertexSum > 0.003h ? input.color.rgb : half3(1.0h, 1.0h, 1.0h);
                half3 sampledMap = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                // Realism foliage textures are dark leaf photos; multiplying them
                // fully by the base color crushes crowns to black in shadow.
                // Blend toward white so texture only adds variation.
                half3 mapColor = lerp(half3(1.0h, 1.0h, 1.0h), sampledMap, 0.35h);
                half3 albedo = vertexTint * _BaseColor.rgb * mapColor *
                    lerp(1.0h, 0.74h, (half)_Wetness);
                half wetSheen = (half)_Wetness * pow(1.0h - saturate(dot(normal, viewDir)), 3.0h) * 0.18h;
                half3 lighting = ambient + mainLight.color * (ndotl * shadow * .95h) + sss +
                    (mainLight.color + ambient) * (rim + wetSheen);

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
                            lighting += extra.color * extra.distanceAttenuation * saturate(dot(normal, extra.direction));
                        }
                    LIGHT_LOOP_END
                #endif
                return half4(MixFog(albedo * lighting, input.fogFactor), 1.0h);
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
                float _WindStrength;
                float _WindSpeed;
                float _SubsurfaceStrength;
                float _Wetness;
            CBUFFER_END
            float3 _LightDirection;
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; };
            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float heightMask = saturate(input.positionOS.y * 0.45 + 0.35);
                float phase = dot(positionWS.xz, float2(.17, .11));
                float gust = sin(_Time.y * _WindSpeed + phase) * .55 +
                    sin(_Time.y * _WindSpeed * .43 + phase * .37) * .45;
                float3 displaced = positionWS;
                displaced.xz += normalize(float2(1.0, 0.35)) * gust * (_WindStrength * heightMask);
                displaced.y -= abs(gust) * (_WindStrength * heightMask * .14);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(displaced,
                    TransformObjectToWorldNormal(input.normalOS), _LightDirection));
                return o;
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
                float _WindStrength;
                float _WindSpeed;
                float _SubsurfaceStrength;
                float _Wetness;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; };
            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float heightMask = saturate(input.positionOS.y * 0.45 + 0.35);
                float phase = dot(positionWS.xz, float2(.17, .11));
                float gust = sin(_Time.y * _WindSpeed + phase) * .55 +
                    sin(_Time.y * _WindSpeed * .43 + phase * .37) * .45;
                float3 displaced = positionWS;
                displaced.xz += normalize(float2(1.0, 0.35)) * gust * (_WindStrength * heightMask);
                displaced.y -= abs(gust) * (_WindStrength * heightMask * .14);
                o.positionCS = TransformWorldToHClip(displaced);
                return o;
            }
            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
