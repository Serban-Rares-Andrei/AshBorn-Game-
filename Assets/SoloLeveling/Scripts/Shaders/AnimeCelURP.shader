Shader "SoloLeveling/AnimeCelURP"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (0.9, 0.92, 0.98, 1)
        _ShadowColor("Shadow Tint", Color) = (0.48, 0.52, 0.66, 1)
        _RimColor("Rim Color", Color) = (0.35, 0.8, 1, 1)
        _RimPower("Rim Power", Range(0.5, 8.0)) = 3.5
        _ShadowStep("Shadow Threshold", Range(-0.5, 0.8)) = 0.08
        _ShadowSmooth("Shadow Smoothness", Range(0.005, 0.3)) = 0.05
        _SpecStrength("Specular Highlight", Range(0.0, 1.0)) = 0.18
        _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _OutlineColor("Outline Color", Color) = (0.08, 0.09, 0.14, 1)
        _OutlineWidth("Outline Width", Range(0.0, 0.06)) = 0.014
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 250

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowColor;
                half4 _RimColor;
                half _RimPower;
                half _ShadowStep;
                half _ShadowSmooth;
                half _SpecStrength;
                half4 _EmissionColor;
                half4 _OutlineColor;
                half _OutlineWidth;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = texCol.rgb * _BaseColor.rgb;

                float3 N = normalize(IN.normalWS);
                float3 rawV = GetWorldSpaceViewDir(IN.positionWS);
                float3 V = dot(rawV, rawV) > 1e-5 ? normalize(rawV) : float3(0, 0, 1);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = dot(mainLight.direction, mainLight.direction) > 1e-5 ? normalize(mainLight.direction) : float3(0, 1, 0);

                float NdotL = dot(N, L);
                float shadowed = NdotL * (0.25 + 0.75 * mainLight.shadowAttenuation);
                float cel = smoothstep(_ShadowStep - _ShadowSmooth, _ShadowStep + _ShadowSmooth, shadowed);

                half3 litColor = lerp(_ShadowColor.rgb * albedo, albedo, cel) * mainLight.color;

                // Stylized crisp anime specular band
                float3 rawH = L + V;
                float3 H = dot(rawH, rawH) > 1e-5 ? normalize(rawH) : N;
                float spec = smoothstep(0.92, 0.96, saturate(dot(N, H))) * cel * _SpecStrength;
                half3 specCol = mainLight.color * spec;

                // Additional point lights (lanterns, gates, skills)
                half3 addLightCol = half3(0, 0, 0);
                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    float addDiff = smoothstep(0.0, 0.25, saturate(dot(N, addL.direction))) * addL.distanceAttenuation;
                    addLightCol += albedo * addL.color * addDiff * 0.75;
                }
                #endif

                float rim = pow(max(1.0 - saturate(dot(N, V)), 1e-4), _RimPower) * saturate(0.35 + 0.65 * cel);
                half3 rimCol = _RimColor.rgb * rim * 0.38;

                half3 ambient = SampleSH(N) * albedo * 0.42;
                half3 finalCol = litColor + specCol + addLightCol + rimCol + ambient + _EmissionColor.rgb;
                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float fogFactor : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowColor;
                half4 _RimColor;
                half _RimPower;
                half _ShadowStep;
                half _ShadowSmooth;
                half _SpecStrength;
                half4 _EmissionColor;
                half4 _OutlineColor;
                half _OutlineWidth;
            CBUFFER_END

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT;
                float3 normOS = normalize(IN.normalOS);
                float3 extrudedOS = IN.positionOS.xyz + normOS * _OutlineWidth;
                VertexPositionInputs posInputs = GetVertexPositionInputs(extrudedOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                if (_OutlineWidth <= 0.0001) discard;
                half3 col = MixFog(_OutlineColor.rgb, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
