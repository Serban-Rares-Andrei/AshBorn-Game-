Shader "SoloLeveling/HeraldicClothWindURP"
{
    Properties
    {
        _BaseMap("Fabric Albedo", 2D) = "white" {}
        _BaseColor("Base Tint", Color) = (1, 1, 1, 1)
        _BumpMap("Fabric Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Float) = 1.15
        _MetallicGlossMap("Metallic(R) Smoothness(A)", 2D) = "black" {}
        _WindSpeed("Wind Frequency", Float) = 3.2
        _WindAmp("Primary Wave Amplitude", Float) = 0.055
        _FlutterAmp("Secondary Flutter", Float) = 0.022
        _MotionLean("Velocity Billow", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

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
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                float _WindSpeed;
                float _WindAmp;
                float _FlutterAmp;
                float _MotionLean;
            CBUFFER_END

            float3 DisplaceClothOS(float3 posOS, float2 uv)
            {
                // uv.y = 1 at top pinned shoulder/rod, 0 at bottom fringed hem
                float pin = saturate(1.0 - uv.y);
                float weight = pin * pin;
                float phase = _Time.y * _WindSpeed + posOS.x * 3.1;
                float waveZ = sin(phase - posOS.y * 4.6) * (_WindAmp + _MotionLean * 0.08) * weight;
                float waveX = cos(phase * 0.85 - posOS.y * 3.4) * _FlutterAmp * weight;
                posOS.z -= _MotionLean * 0.22 * weight;
                posOS.z += waveZ;
                posOS.x += waveX;
                return posOS;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 displaced = DisplaceClothOS(IN.positionOS.xyz, IN.uv);

                // Finite-difference perturbed normal for realistic cloth fold shading
                float3 dRight = DisplaceClothOS(IN.positionOS.xyz + float3(0.03, 0, 0), IN.uv + float2(0.05, 0)) - displaced;
                float3 dDown  = DisplaceClothOS(IN.positionOS.xyz + float3(0, -0.04, 0), IN.uv - float2(0, 0.04)) - displaced;
                float3 pertNormOS = normalize(cross(dDown, dRight));
                if (dot(pertNormOS, IN.normalOS) < 0.0) pertNormOS = -pertNormOS;

                VertexPositionInputs posInputs = GetVertexPositionInputs(displaced);
                VertexNormalInputs normInputs = GetVertexNormalInputs(pertNormOS, IN.tangentOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                half4 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(albedoSample.a - 0.35); // Crisp fringed tassel cutouts at bottom hem!
                half3 albedo = albedoSample.rgb * _BaseColor.rgb;

                half4 ms = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half metallic = ms.r;
                half smoothness = ms.a;

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv * 2.5), _BumpScale);
                float3 N = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = cross(N, T) * IN.tangentWS.w;
                N = normalize(normalTS.x * T + normalTS.y * B + normalTS.z * N);

                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                float NdotL = saturate(dot(N, L)) * mainLight.shadowAttenuation;
                // Subtle cloth subsurface wrap on non-metallic wool, crisp specular glint on metallic gold embroidery!
                float clothWrap = saturate((dot(N, L) + 0.25) / 1.25) * (0.35 + 0.65 * mainLight.shadowAttenuation);
                half3 diffuseCol = albedo * (1.0 - metallic * 0.85);
                half3 specTint = lerp(half3(0.04, 0.04, 0.04), albedo, metallic);

                float3 H = normalize(L + V);
                float specPow = exp2(10.0 * smoothness + 1.0);
                float spec = pow(saturate(dot(N, H)), specPow) * (smoothness * 1.4) * NdotL;

                half3 color = (diffuseCol * lerp(clothWrap, NdotL, metallic) + specTint * spec) * mainLight.color;

                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    float addDiff = saturate(dot(N, addL.direction)) * addL.distanceAttenuation;
                    color += diffuseCol * addL.color * addDiff;
                }
                #endif

                half3 ambient = SampleSH(N) * albedo;
                // Subtle environment sheen on gold embroidery
                color += ambient * lerp(0.95, 1.35, metallic);
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                float _WindSpeed;
                float _WindAmp;
                float _FlutterAmp;
                float _MotionLean;
            CBUFFER_END

            float3 _LightDirection;

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT;
                float pin = saturate(1.0 - IN.uv.y);
                float weight = pin * pin;
                float phase = _Time.y * _WindSpeed + IN.positionOS.x * 3.1;
                float3 posOS = IN.positionOS.xyz;
                posOS.z += sin(phase - posOS.y * 4.6) * (_WindAmp + _MotionLean * 0.08) * weight - _MotionLean * 0.22 * weight;
                posOS.x += cos(phase * 0.85 - posOS.y * 3.4) * _FlutterAmp * weight;

                float3 posWS = TransformObjectToWorld(posOS);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionHCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 fragShadow(Varyings IN) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                clip(a - 0.35);
                return 0;
            }
            ENDHLSL
        }
    }
}
