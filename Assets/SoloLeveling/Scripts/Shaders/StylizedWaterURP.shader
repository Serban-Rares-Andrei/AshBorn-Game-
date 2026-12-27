Shader "SoloLeveling/StylizedWaterURP"
{
    Properties
    {
        _BaseMap("Water Ripple Albedo", 2D) = "white" {}
        _BumpMap("Water Normal Map", 2D) = "bump" {}
        _BumpScale("Wave Normal Strength", Float) = 1.25
        _ShallowColor("Shallow Turquoise Color", Color) = (0.11, 0.46, 0.50, 0.78)
        _DeepColor("Deep Sapphire Color", Color) = (0.04, 0.21, 0.35, 0.93)
        _HorizonColor("Fresnel Sky Reflection", Color) = (0.54, 0.72, 0.88, 1.0)
        _FoamColor("Shoreline Foam Color", Color) = (0.76, 0.84, 0.88, 0.65)
        _WaveSpeed("Wave Scroll Speed", Vector) = (0.042, 0.028, -0.030, 0.038)
        _SpecPower("Sun Glint Sharpness", Float) = 190.0
        _SpecIntensity("Sun Glint Intensity", Float) = 2.1
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR; // R = baked shoreline foam, G = baked depth, B = open-water flag (0 = calm puddle), A = radial puddle alpha
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float4 screenPos : TEXCOORD4;
                half4 vcol : COLOR;
                float fogFactor : TEXCOORD5;
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _BumpScale;
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _HorizonColor;
                half4 _FoamColor;
                float4 _WaveSpeed;
                float _SpecPower;
                float _SpecIntensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 posWS0 = TransformObjectToWorld(posOS);

                // Uncolored meshes (e.g. Blacksmith Quench Barrel water) default to (1,1,1,1) -> treat as calm water (openWater = 0)
                bool isDefaultWhite = (IN.color.r > 0.99 && IN.color.g > 0.99 && IN.color.b > 0.99);
                float openWater = isDefaultWhite ? 0.0 : saturate(IN.color.b * 6.0);

                // Real-time wave bobbing ONLY on open lake/river water (zero bobbing on thin ground puddles so they never clip!)
                float waveAmp = saturate(IN.color.g) * openWater * 0.045;
                float wave = sin(_Time.y * 1.85 + posWS0.x * 0.65 + posWS0.z * 0.52)
                           + 0.5 * cos(_Time.y * 2.40 - posWS0.x * 0.90 + posWS0.z * 0.80);
                posWS0.y += wave * waveAmp;

                OUT.positionWS = posWS0;
                OUT.positionHCS = TransformWorldToHClip(posWS0);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.vcol = isDefaultWhite ? half4(0.0, 0.65, 0.0, 0.92) : IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float isOpenWater = saturate(IN.vcol.b * 6.0); // 1 on lake/river, 0 on road puddles & quench barrel
                float speedMul = lerp(0.25, 1.0, isOpenWater);

                float2 uv1 = IN.uv + (t * speedMul) * _WaveSpeed.xy;
                float2 uv2 = IN.uv * 1.37 + (t * speedMul) * _WaveSpeed.zw;

                // Dual-scrolling cross-rippling normal maps (gentler on calm rainwater puddles)
                float nrmScale = _BumpScale * lerp(0.38, 1.0, isOpenWater);
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1), nrmScale);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv2), nrmScale * 0.85);
                half3 normalTS = normalize(half3(n1.xy + n2.xy, n1.z * n2.z));

                float3 N = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = cross(N, T) * IN.tangentWS.w;
                N = normalize(normalTS.x * T + normalTS.y * B + normalTS.z * N);

                float depthFactor = saturate(IN.vcol.g);
                // Strictly use baked shoreline foam (zero depthFoam override -> NO solid white outline on dock pilings, reeds, rocks, or puddles!)
                float bakedShoreFoam = saturate(IN.vcol.r) * isOpenWater;
                float contactAlphaFade = 1.0;

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                if (isOpenWater > 0.5 && rawSceneDepth > 0.00001 && rawSceneDepth < 0.99999)
                {
                    float sceneEye = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                    float surfEye = LinearEyeDepth(IN.positionHCS.z, _ZBufferParams);
                    float waterColDepth = max(0.0, sceneEye - surfEye);
                    depthFactor = max(depthFactor * 0.65, saturate(waterColDepth / 2.6));
                    // Soft 4cm optical feather right where water meets shore/pilings (eliminates hard polygon seams without white rings!)
                    contactAlphaFade = saturate(waterColDepth / 0.045);
                }

                half3 texTint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv1 * 0.8).rgb;
                half3 baseWater = lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0.0, 1.0, depthFactor));
                baseWater = lerp(baseWater, baseWater * (0.80 + 0.50 * texTint), 0.32);

                // For rainwater puddles on mud roads: darker, mirror-like sky reflection tint
                half3 puddleBase = half3(0.07, 0.11, 0.14);
                baseWater = lerp(puddleBase, baseWater, isOpenWater);

                float3 rawV = GetWorldSpaceViewDir(IN.positionWS);
                float3 V = dot(rawV, rawV) > 1e-5 ? normalize(rawV) : float3(0, 0, 1);
                float fresnel = pow(max(1.0 - saturate(dot(N, V)), 1e-4), 3.2);
                half3 waterCol = lerp(baseWater, _HorizonColor.rgb, saturate(fresnel * lerp(0.82, 0.66, isOpenWater)));

                // Subtle, broken, natural lacy water-wash along sandy/rocky shores ONLY (never a solid white contour line!)
                float nA = sin(IN.positionWS.x * 2.4 + IN.positionWS.z * 2.1 - t * 1.9);
                float nB = cos(IN.positionWS.x * 3.7 - IN.positionWS.z * 2.9 + t * 1.5);
                float nC = sin((IN.positionWS.x - IN.positionWS.z) * 1.3 + t * 1.1);
                float organicBreakup = saturate(0.48 + 0.34 * nA * nB + 0.22 * nC);
                float shoreRipples = 0.5 + 0.5 * sin(bakedShoreFoam * 13.0 - t * 2.4 + nC * 1.8);
                float softFoam = smoothstep(0.44, 0.88, bakedShoreFoam * (0.52 + 0.55 * organicBreakup) + shoreRipples * 0.14 * bakedShoreFoam);
                softFoam *= 0.36 * organicBreakup * contactAlphaFade; // Capped subtle translucent wash (zero neon-white bloom!)

                // Main Golden-Hour Sun lighting & sparkling water glints
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = dot(mainLight.direction, mainLight.direction) > 1e-5 ? normalize(mainLight.direction) : float3(0, 1, 0);
                float NdotL = saturate(dot(N, L) * 0.60 + 0.40);
                float shadow = lerp(0.62, 1.0, mainLight.shadowAttenuation);

                float3 rawH = L + V;
                float3 H = dot(rawH, rawH) > 1e-5 ? normalize(rawH) : N;
                float spec = pow(max(saturate(dot(N, H)), 1e-4), max(_SpecPower, 1.0)) * _SpecIntensity * mainLight.shadowAttenuation * (1.0 - softFoam);

                half3 ambientSH = SampleSH(N);
                half3 litWater = waterCol * (mainLight.color * NdotL * shadow + ambientSH * 0.88) + mainLight.color * spec;

                #ifdef _ADDITIONAL_LIGHTS
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    float3 rawAddH = addL.direction + V;
                    float3 addH = dot(rawAddH, rawAddH) > 1e-5 ? normalize(rawAddH) : N;
                    float addSpec = pow(max(saturate(dot(N, addH)), 1e-4), 64.0) * 0.85;
                    litWater += (waterCol * 0.5 + addSpec) * addL.color * addL.distanceAttenuation;
                }
                #endif

                // Clamp foam lighting well below Bloom threshold (1.0) so shoreline wash always looks natural & soft
                half3 litFoam = min(half3(0.78, 0.82, 0.85), _FoamColor.rgb * (mainLight.color * 0.55 * shadow + ambientSH * 0.50));
                half3 finalRGB = lerp(litWater, litFoam, softFoam);

                float openAlpha = saturate(lerp(_ShallowColor.a, _DeepColor.a, depthFactor) + fresnel * 0.18 + softFoam * 0.20) * contactAlphaFade;
                float puddleAlpha = saturate(IN.vcol.a * (0.52 + fresnel * 0.45));
                half finalAlpha = (half)lerp(puddleAlpha, openAlpha, isOpenWater);

                finalRGB = MixFog(finalRGB, IN.fogFactor);
                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}
