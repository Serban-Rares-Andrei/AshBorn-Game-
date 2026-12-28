Shader "SoloLeveling/StylizedWaterURP"
{
    Properties
    {
        _BaseMap("Water Ripple Albedo", 2D) = "white" {}
        _BumpMap("Water Normal Map", 2D) = "bump" {}
        _BumpScale("Wave Normal Strength", Float) = 1.35
        _ShallowColor("Shallow Turquoise Color", Color) = (0.12, 0.56, 0.59, 0.56)
        _DeepColor("Deep Sapphire Color", Color) = (0.03, 0.24, 0.40, 0.85)
        _HorizonColor("Fresnel Sky Reflection", Color) = (0.56, 0.76, 0.92, 1.0)
        _FoamColor("Shoreline Foam Color", Color) = (0.80, 0.88, 0.92, 0.68)
        _CausticColor("Sunlit Caustic Tint", Color) = (0.42, 0.94, 0.92, 1.0)
        _RiverFlowSpeed("River Downstream Speed", Float) = 0.34
        _CausticIntensity("Underwater Caustic Strength", Float) = 0.38
        _WaveSpeed("Wave Scroll Speed", Vector) = (0.042, 0.028, -0.030, 0.038)
        _SpecPower("Sun Glint Sharpness", Float) = 210.0
        _SpecIntensity("Sun Glint Intensity", Float) = 2.35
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
                half4 color : COLOR; // R = baked shoreline foam, G = baked depth, B = water type (1.0 = river, 0.25 = lake, 0 = calm puddle), A = radial puddle alpha
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                half4 vcol : COLOR;
                float fogFactor : TEXCOORD4;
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
                half4 _CausticColor;
                float _RiverFlowSpeed;
                float _CausticIntensity;
                float4 _WaveSpeed;
                float _SpecPower;
                float _SpecIntensity;
            CBUFFER_END

            // Smooth downstream tangent vector along the entire curved river channel (Zone 1 -> Village -> East):
            // Zone 1 Western Gorge (+242, -53 -> +142, -36) -> Dragon Skeleton Bridge (+42, -58) ->
            // North Blacksmith Bend (+15, -63.5) -> NE Stone Arch Bridge (-29.5, -35.5) ->
            // East valley outflow (-142, +2).
            float2 ComputeRiverDownstreamDir(float2 posXZ)
            {
                float2 weightedDir = float2(0.0, 0.0);

                #define ACCUM_RIVER_SEG(ax, az, bx, bz) \
                { \
                    float2 segA = float2(ax, az); \
                    float2 segV = float2((bx) - (ax), (bz) - (az)); \
                    float tSeg = saturate(dot(posXZ - segA, segV) / max(dot(segV, segV), 1e-4)); \
                    float distSeg = length(posXZ - (segA + segV * tSeg)); \
                    float wSeg = exp(-distSeg * 0.135); \
                    weightedDir += normalize(segV) * wSeg; \
                }

                ACCUM_RIVER_SEG( 404.0, -182.0,  378.0, -140.0)
                ACCUM_RIVER_SEG( 378.0, -140.0,  348.0, -104.0)
                ACCUM_RIVER_SEG( 348.0, -104.0,  314.0,  -77.0)
                ACCUM_RIVER_SEG( 314.0,  -77.0,  276.0,  -60.5)
                ACCUM_RIVER_SEG( 276.0,  -60.5,  242.0,  -53.0)
                ACCUM_RIVER_SEG( 242.0,  -53.0,  202.0,  -45.5)
                ACCUM_RIVER_SEG( 202.0,  -45.5,  168.0,  -39.5)
                ACCUM_RIVER_SEG( 168.0,  -39.5,  142.0,  -36.0)
                ACCUM_RIVER_SEG( 142.0,  -36.0,  102.0,  -40.5)
                ACCUM_RIVER_SEG( 102.0,  -40.5,   72.0,  -46.5)
                ACCUM_RIVER_SEG(  72.0,  -46.5,   42.0,  -58.0)
                ACCUM_RIVER_SEG(  42.0,  -58.0,   15.0,  -63.5)
                ACCUM_RIVER_SEG(  15.0,  -63.5,  -10.0,  -55.0)
                ACCUM_RIVER_SEG( -10.0,  -55.0,  -29.5,  -35.5)
                ACCUM_RIVER_SEG( -29.5,  -35.5,  -56.0,  -22.0)
                ACCUM_RIVER_SEG( -56.0,  -22.0,  -96.0,  -10.0)
                ACCUM_RIVER_SEG( -96.0,  -10.0, -142.0,    2.0)
                ACCUM_RIVER_SEG(-142.0,    2.0, -176.0,   12.5)
                ACCUM_RIVER_SEG(-176.0,   12.5, -214.0,   32.0)
                ACCUM_RIVER_SEG(-214.0,   32.0, -248.0,   63.0)
                ACCUM_RIVER_SEG(-248.0,   63.0, -274.0,  102.0)
                ACCUM_RIVER_SEG(-274.0,  102.0, -292.0,  146.0)

                #undef ACCUM_RIVER_SEG

                float lenSq = dot(weightedDir, weightedDir);
                return lenSq > 1e-6 ? (weightedDir * rsqrt(lenSq)) : float2(-0.95, 0.31);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 posWS0 = TransformObjectToWorld(posOS);

                // Uncolored meshes (e.g. Blacksmith Quench Barrel water) default to (1,1,1,1) -> treat as calm water (openWater = 0)
                bool isDefaultWhite = (IN.color.r > 0.99 && IN.color.g > 0.99 && IN.color.b > 0.99);
                half4 vcol = isDefaultWhite ? half4(0.0, 0.65, 0.0, 0.92) : IN.color;
                float openWater = saturate(vcol.b * 30.0);
                float isRiver = smoothstep(0.45, 0.85, vcol.b);

                // Real-time wave bobbing on open lake/river water; phase moves downstream (-X) on the river!
                float waveAmp = saturate(vcol.g) * openWater * lerp(0.032, 0.052, isRiver);
                float riverWave = sin(_Time.y * 2.25 + posWS0.x * 0.68 - posWS0.z * 0.24)
                                + 0.55 * cos(_Time.y * 2.85 + posWS0.x * 0.92 + posWS0.z * 0.31);
                float lakeWave  = sin(_Time.y * 1.55 - posWS0.x * 0.48 + posWS0.z * 0.52)
                                + 0.50 * cos(_Time.y * 1.95 + posWS0.x * 0.42 - posWS0.z * 0.60);
                posWS0.y += lerp(lakeWave, riverWave, isRiver) * waveAmp;

                OUT.positionWS = posWS0;
                OUT.positionHCS = TransformWorldToHClip(posWS0);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                float3 nWS = normInputs.normalWS;
                if (nWS.y < 0.0) nWS = -nWS;
                OUT.normalWS = nWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.vcol = vcol;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            void SampleFlowAdvectedLayer(
                float2 baseUV,
                float2 flowVel,
                float timeSec,
                float cycleFreq,
                float nrmScale,
                out half3 outNormalTS,
                out half3 outAlbedo)
            {
                float period = 1.0 / max(cycleFreq, 0.05);
                float ft = timeSec * cycleFreq;
                float ph0 = frac(ft);
                float ph1 = frac(ft + 0.5);
                float blend = smoothstep(0.0, 1.0, abs(1.0 - 2.0 * ph0));

                // Subtracting vel * phase * period shifts wave features strictly downstream along +flowVel!
                float2 uv0 = baseUV - flowVel * (ph0 * period);
                float2 uv1 = baseUV + float2(0.37, 0.61) - flowVel * (ph1 * period);

                half3 n0 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv0), nrmScale);
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1), nrmScale);
                outNormalTS = normalize(lerp(n0, n1, blend));

                half3 c0 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0).rgb;
                half3 c1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv1).rgb;
                outAlbedo = lerp(c0, c1, blend);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float isOpenWater = saturate(IN.vcol.b * 30.0); // 1 on lake & river, 0 on road puddles & quench barrel
                float isRiver = smoothstep(0.45, 0.85, IN.vcol.b); // 1 on river, 0 on SW lake & puddles

                float depthFactor = saturate(IN.vcol.g);
                float bakedShoreFoam = saturate(IN.vcol.r) * isOpenWater;
                float contactAlphaFade = 1.0;

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                if (isOpenWater > 0.5 && rawSceneDepth > 0.00001 && rawSceneDepth < 0.99999)
                {
                    float sceneEye = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                    float surfEye = LinearEyeDepth(IN.positionHCS.z, _ZBufferParams);
                    float waterColDepth = max(0.0, sceneEye - surfEye);
                    float realColNorm = saturate(waterColDepth / 2.5);
                    // Shallow objects (submerged rocks, swimming fish 0.15-0.45m under surface) transmit clearly through the thin water column above them!
                    float deepBlend = smoothstep(0.16, 0.85, waterColDepth);
                    depthFactor = lerp(realColNorm, max(depthFactor * 0.58, realColNorm), deepBlend);
                    // Soft 4.5cm optical feather right where water meets shore/pilings
                    contactAlphaFade = saturate(waterColDepth / 0.045);
                }

                // Seamless world-space UV coordinates (eliminates UV flip/seam at X=140 between Village & Zone 1!)
                float2 worldUV = IN.positionWS.xz * 0.105;
                float2 riverDir = ComputeRiverDownstreamDir(IN.positionWS.xz);
                float2 riverAcross = float2(-riverDir.y, riverDir.x);

                // Faster current in deeper mid-channel, gentler drag along shallow mossy banks
                float channelProfile = lerp(0.68, 1.18, depthFactor);
                float flowSpd = max(_RiverFlowSpeed, 0.05) * channelProfile;
                float2 riverVel1 = riverDir * flowSpd;
                // Secondary layer travels downstream with subtle organic cross-eddy swirl
                float swirl = sin(t * 0.85 + dot(IN.positionWS.xz, riverDir) * 0.22) * 0.045 * flowSpd;
                float2 riverVel2 = riverDir * (flowSpd * 1.24) + riverAcross * swirl;

                // Tranquil multi-directional lapping breeze on SW Lake; tiny shimmer on puddles
                float2 lakeVel1 = float2(0.034, 0.022);
                float2 lakeVel2 = float2(-0.024, 0.031);
                float2 puddleVel1 = _WaveSpeed.xy * 0.24;
                float2 puddleVel2 = _WaveSpeed.zw * 0.24;

                float2 vel1 = lerp(puddleVel1, lerp(lakeVel1, riverVel1, isRiver), isOpenWater);
                float2 vel2 = lerp(puddleVel2, lerp(lakeVel2, riverVel2, isRiver), isOpenWater);

                float nrmScale = _BumpScale * lerp(0.35, lerp(0.92, 1.12, isRiver), isOpenWater);
                half3 n1, n2, alb1, alb2;
                SampleFlowAdvectedLayer(worldUV, vel1, t, lerp(0.22, 0.30, isRiver), nrmScale, n1, alb1);
                SampleFlowAdvectedLayer(worldUV * 1.62 + float2(0.21, 0.47), vel2, t + 1.13, lerp(0.26, 0.38, isRiver), nrmScale * 0.82, n2, alb2);

                half3 normalTS = normalize(half3(n1.xy + n2.xy, n1.z * n2.z));

                // Analytic world-space tangent basis aligned to worldUV = positionWS.xz (never NaN even on meshes without tangents!)
                float3 N0 = normalize(IN.normalWS);
                if (N0.y < 0.0) N0 = -N0;
                float3 T_ws = normalize(float3(1.0, 0.0, 0.0) - N0 * N0.x);
                float3 B_ws = normalize(float3(0.0, 0.0, 1.0) - N0 * N0.z);
                float3 N = normalize(normalTS.x * T_ws + normalTS.y * B_ws + normalTS.z * N0);

                // Main directional light & shadow early so caustics respond naturally to sunlight
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = dot(mainLight.direction, mainLight.direction) > 1e-5 ? normalize(mainLight.direction) : float3(0, 1, 0);
                float NdotL = saturate(dot(N, L) * 0.62 + 0.38);
                float shadow = lerp(0.60, 1.0, mainLight.shadowAttenuation);

                // Rich crystal turquoise-to-sapphire water color with dual-layer shimmering underwater caustics
                half3 texBlend = (alb1 * 0.58 + alb2 * 0.42);
                half3 baseWater = lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0.0, 1.0, depthFactor));
                baseWater = lerp(baseWater, baseWater * (0.72 + 0.68 * texBlend), 0.46);

                // Intersecting bright filaments from the two advected layers produce dancing underwater caustics!
                float caustMask1 = saturate((max(alb1.g, alb1.b) - 0.56) * 3.1);
                float caustMask2 = saturate((max(alb2.g, alb2.b) - 0.56) * 3.1);
                float causticPattern = pow(saturate(caustMask1 * caustMask2 * 1.85 + (caustMask1 + caustMask2) * 0.22), 1.35);
                float shallowWindow = (1.0 - smoothstep(0.18, 0.92, depthFactor)) * smoothstep(0.01, 0.12, depthFactor);
                baseWater += _CausticColor.rgb * (causticPattern * _CausticIntensity * shallowWindow * isOpenWater * mainLight.shadowAttenuation);

                // Silky downstream current ribbons in mid-stream river water
                if (isRiver > 0.05)
                {
                    float streamCoord = dot(IN.positionWS.xz, riverAcross);
                    float alongHint = dot(IN.positionWS.xz, riverDir);
                    float ribbon = sin(streamCoord * 2.6 + normalTS.x * 2.8) * cos(streamCoord * 4.3 - normalTS.y * 2.4);
                    float pulseDownstream = 0.5 + 0.5 * sin(alongHint * 0.45 - t * 3.4 + streamCoord * 1.5);
                    float currentSheen = saturate(ribbon * 0.5 + 0.5) * pulseDownstream * smoothstep(0.15, 0.65, depthFactor);
                    baseWater += _CausticColor.rgb * (currentSheen * 0.075 * isRiver * shadow);
                }

                // For rainwater puddles on mud roads: darker, mirror-like sky reflection tint
                half3 puddleBase = half3(0.07, 0.11, 0.14);
                baseWater = lerp(puddleBase, baseWater, isOpenWater);

                float3 rawV = GetWorldSpaceViewDir(IN.positionWS);
                float3 V = dot(rawV, rawV) > 1e-5 ? normalize(rawV) : float3(0, 0, 1);
                float fresnel = pow(max(1.0 - saturate(dot(N, V)), 1e-4), 3.1);
                half3 waterCol = lerp(baseWater, _HorizonColor.rgb, saturate(fresnel * lerp(0.82, 0.64, isOpenWater)));

                // Natural lacy water-wash along shores & bridge piers, drifting downstream on the river
                float flowPhase = t * lerp(1.6, 3.1, isRiver);
                float nA = sin(dot(IN.positionWS.xz, riverDir) * 2.2 - flowPhase + IN.positionWS.z * 0.9);
                float nB = cos(dot(IN.positionWS.xz, riverAcross) * 3.5 - flowPhase * 0.7);
                float nC = sin(dot(IN.positionWS.xz, riverDir) * 1.4 - flowPhase * 0.5 + dot(IN.positionWS.xz, riverAcross) * 0.8);
                float organicBreakup = saturate(0.48 + 0.34 * nA * nB + 0.22 * nC);
                float shoreRipples = 0.5 + 0.5 * sin(bakedShoreFoam * 13.0 - t * 2.5 + nA * 1.6);
                float softFoam = smoothstep(0.40, 0.86, bakedShoreFoam * (0.54 + 0.56 * organicBreakup) + shoreRipples * 0.15 * bakedShoreFoam);
                softFoam *= 0.40 * organicBreakup * contactAlphaFade;

                float3 rawH = L + V;
                float3 H = dot(rawH, rawH) > 1e-5 ? normalize(rawH) : N;
                float spec = pow(max(saturate(dot(N, H)), 1e-4), max(_SpecPower, 1.0)) * _SpecIntensity * mainLight.shadowAttenuation * (1.0 - softFoam);

                half3 ambientSH = SampleSH(N);
                half3 litWater = waterCol * (mainLight.color * NdotL * shadow + ambientSH * 0.90) + mainLight.color * spec;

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
                half3 litFoam = min(half3(0.80, 0.85, 0.88), _FoamColor.rgb * (mainLight.color * 0.56 * shadow + ambientSH * 0.52));
                half3 finalRGB = lerp(litWater, litFoam, softFoam);

                float openAlpha = saturate(lerp(_ShallowColor.a, _DeepColor.a, depthFactor) + fresnel * 0.18 + softFoam * 0.22) * contactAlphaFade;
                float puddleAlpha = saturate(IN.vcol.a * (0.52 + fresnel * 0.45));
                half finalAlpha = (half)lerp(puddleAlpha, openAlpha, isOpenWater);

                finalRGB = MixFog(finalRGB, IN.fogFactor);
                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}
