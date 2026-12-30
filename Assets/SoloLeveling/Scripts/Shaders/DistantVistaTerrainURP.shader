Shader "SoloLeveling/DistantVistaTerrainURP"
{
    Properties
    {
        _VillageGrassMap("Village Temperate Grass", 2D) = "white" {}
        _VillageSoilMap("Village Soil & Scree", 2D) = "white" {}
        _VillageRockMap("Village Mountain Rock", 2D) = "white" {}
        _StormGrassMap("Storm Hills Grass", 2D) = "white" {}
        _StormSoilMap("Storm Mud & Slate", 2D) = "white" {}
        _StormRockMap("Storm Basalt Rock", 2D) = "white" {}
        _BumpMap("Micro Rock/Soil Normal Map", 2D) = "bump" {}
        _TileScale("World UV Tile Scale", Float) = 0.12
        _MacroScale("Macro Variation UV Scale", Float) = 0.018
        _RockTriplanarScale("Mountain Triplanar Rock Scale", Float) = 0.065
        _VillageShadowColor("Village Ambient Shadow Tint", Color) = (0.40, 0.39, 0.36, 1)
        _StormShadowColor("Storm Ambient Shadow Tint", Color) = (0.27, 0.31, 0.40, 1)
        _HighPeakTint("High Alpine Crest Tint", Color) = (0.50, 0.51, 0.54, 1)
        _NorthSnowHazeTint("North Alpine Atmospheric Haze", Color) = (0.68, 0.77, 0.88, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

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
                float4 color : COLOR; // R = Grass/Forest, G = Soil/Shore/Scree, B = Cliff/Peak Rock, A = Storm Biome Blend (0 = Village, 1 = StormHills)
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 splatAndBiome : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            TEXTURE2D(_VillageGrassMap); SAMPLER(sampler_VillageGrassMap);
            TEXTURE2D(_VillageSoilMap);  SAMPLER(sampler_VillageSoilMap);
            TEXTURE2D(_VillageRockMap);  SAMPLER(sampler_VillageRockMap);
            TEXTURE2D(_StormGrassMap);   SAMPLER(sampler_StormGrassMap);
            TEXTURE2D(_StormSoilMap);    SAMPLER(sampler_StormSoilMap);
            TEXTURE2D(_StormRockMap);    SAMPLER(sampler_StormRockMap);
            TEXTURE2D(_BumpMap);         SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float _TileScale;
                float _MacroScale;
                float _RockTriplanarScale;
                half4 _VillageShadowColor;
                half4 _StormShadowColor;
                half4 _HighPeakTint;
                half4 _NorthSnowHazeTint;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.splatAndBiome = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half3 SampleTriplanarRock(TEXTURE2D_PARAM(tex, samp), float3 posWS, float3 triW, float scale)
            {
                float skew = (posWS.x + posWS.z * 0.65) * 0.12;
                float2 uvX = float2(posWS.z * scale, (posWS.y + skew) * scale);
                float2 uvY = posWS.xz * scale;
                float2 uvZ = float2(posWS.x * scale, (posWS.y + skew) * scale);
                return SAMPLE_TEXTURE2D(tex, samp, uvX).rgb * triW.x
                     + SAMPLE_TEXTURE2D(tex, samp, uvY).rgb * triW.y
                     + SAMPLE_TEXTURE2D(tex, samp, uvZ).rgb * triW.z;
            }

            float3 SampleTriplanarBump(TEXTURE2D_PARAM(tex, samp), float3 posWS, float3 triW, float scale)
            {
                float skew = (posWS.x + posWS.z * 0.65) * 0.12;
                float2 uvX = float2(posWS.z * scale, (posWS.y + skew) * scale);
                float2 uvY = posWS.xz * scale;
                float2 uvZ = float2(posWS.x * scale, (posWS.y + skew) * scale);

                half3 nX = UnpackNormal(SAMPLE_TEXTURE2D(tex, samp, uvX));
                half3 nY = UnpackNormal(SAMPLE_TEXTURE2D(tex, samp, uvY));
                half3 nZ = UnpackNormal(SAMPLE_TEXTURE2D(tex, samp, uvZ));
                return float3(0.0, nX.y, nX.x) * triW.x
                     + float3(nY.x, 0.0, nY.y) * triW.y
                     + float3(nZ.x, nZ.y, 0.0) * triW.z;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 rawN = dot(IN.normalWS, IN.normalWS) > 1e-5 ? normalize(IN.normalWS) : float3(0, 1, 0);
                float3 triW = pow(max(abs(rawN), float3(1e-4, 1e-4, 1e-4)), 4.0);
                triW /= max(triW.x + triW.y + triW.z, 1e-4);

                float2 uv = IN.positionWS.xz * _TileScale;
                float2 macroUV = IN.positionWS.xz * _MacroScale;

                // Dual-scale XZ sampling for foothills grass & scree
                half3 vGrass = lerp(
                    SAMPLE_TEXTURE2D(_VillageGrassMap, sampler_VillageGrassMap, uv).rgb,
                    SAMPLE_TEXTURE2D(_VillageGrassMap, sampler_VillageGrassMap, macroUV * 1.7).rgb,
                    0.34);
                half3 vSoil = SAMPLE_TEXTURE2D(_VillageSoilMap, sampler_VillageSoilMap, uv * 1.1).rgb;

                half3 sGrass = lerp(
                    SAMPLE_TEXTURE2D(_StormGrassMap, sampler_StormGrassMap, uv * 1.15).rgb,
                    SAMPLE_TEXTURE2D(_StormGrassMap, sampler_StormGrassMap, macroUV * 1.7).rgb,
                    0.28);
                half3 sSoil = SAMPLE_TEXTURE2D(_StormSoilMap, sampler_StormSoilMap, uv * 1.15).rgb;

                // World-Space Triplanar rock sampling + macro variation so steep mountain walls never stretch
                half3 vRock = lerp(
                    SampleTriplanarRock(TEXTURE2D_ARGS(_VillageRockMap, sampler_VillageRockMap), IN.positionWS, triW, _RockTriplanarScale),
                    SampleTriplanarRock(TEXTURE2D_ARGS(_VillageRockMap, sampler_VillageRockMap), IN.positionWS + float3(23.0, 7.0, 13.0), triW, _RockTriplanarScale * 0.24),
                    0.34);

                half3 sRock = lerp(
                    SampleTriplanarRock(TEXTURE2D_ARGS(_StormRockMap, sampler_StormRockMap), IN.positionWS, triW, _RockTriplanarScale * 1.10),
                    SampleTriplanarRock(TEXTURE2D_ARGS(_StormRockMap, sampler_StormRockMap), IN.positionWS + float3(19.0, 5.0, 29.0), triW, _RockTriplanarScale * 0.26),
                    0.32);

                // Geological rock strata bands on steep mountain walls
                float strataCoord = IN.positionWS.y * 0.42 + (IN.positionWS.x * 0.8 + IN.positionWS.z * 0.55) * 0.11;
                float strataBand = smoothstep(0.24, 0.76, sin(strataCoord * 1.35 + vRock.r * 2.2) * 0.5 + 0.5);
                float steepMask = 1.0 - saturate(rawN.y);
                float strataMod = lerp(0.84, 1.12, strataBand);
                vRock *= lerp(1.0, strataMod, steepMask * 0.75);
                sRock *= lerp(1.0, strataMod, steepMask * 0.80);

                half stormT = saturate(IN.splatAndBiome.a);
                half3 grass = lerp(vGrass, sGrass, stormT);
                half3 soil  = lerp(vSoil,  sSoil,  stormT);
                half3 rock  = lerp(vRock,  sRock,  stormT);

                half3 weights = max(IN.splatAndBiome.rgb, half3(0.0001, 0, 0));
                weights /= max(weights.r + weights.g + weights.b, 0.0001);

                half3 albedo = grass * weights.r + soil * weights.g + rock * weights.b;

                // Subtle alpine ridge brightening on high mountain summits (Y > 44m) for crisp silhouette layering
                float peakFactor = smoothstep(42.0, 88.0, IN.positionWS.y) * weights.b * 0.34;
                albedo = lerp(albedo, lerp(_HighPeakTint.rgb, _HighPeakTint.rgb * 0.72, stormT), peakFactor);

                // Nordic winter biome & snow-dusted crests on distant mountains surrounding Zone 2 (X < -85, Z < -10) + high northern crests
                float frostVistaRegion = smoothstep(-75.0, -185.0, IN.positionWS.x) * smoothstep(5.0, -65.0, IN.positionWS.z);
                albedo = lerp(albedo, lerp(sGrass, sRock, weights.b), frostVistaRegion * 0.68);

                float northSnowBelt = smoothstep(-145.0, -395.0, IN.positionWS.z);
                float ridgeNoise = sin(IN.positionWS.x * 0.045 + IN.positionWS.z * 0.038) * 0.14;
                float snowAltMask = smoothstep(26.0, 52.0, IN.positionWS.y + ridgeNoise * 16.0) * smoothstep(0.32, 0.66, rawN.y);
                float vistaSnow = saturate(frostVistaRegion * max(snowAltMask * 0.92, northSnowBelt * smoothstep(0.38, 0.72, rawN.y) * 0.94));
                // Light frost powder on the tallest northern Storm Hills horizon summits too
                float stormPeakPowder = smoothstep(52.0, 82.0, IN.positionWS.y) * smoothstep(-180.0, -380.0, IN.positionWS.z) * smoothstep(0.42, 0.75, rawN.y) * 0.56;
                vistaSnow = saturate(max(vistaSnow, stormPeakPowder));
                albedo = lerp(albedo, half3(0.79, 0.85, 0.92), vistaSnow);

                // Triplanar bump on steep cliffs blended smoothly with planar bump on foothills
                float3 nPlanar = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * 1.45));
                float3 planarPerturb = float3(nPlanar.x * 0.32, 0.0, nPlanar.y * 0.32);
                float3 triPerturb = SampleTriplanarBump(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), IN.positionWS, triW, _RockTriplanarScale * 1.55) * 0.48;
                float3 bumpPerturb = lerp(planarPerturb, triPerturb, saturate(weights.b * 0.85 + steepMask * 0.65));
                float3 N = normalize(rawN + bumpPerturb * lerp(1.0, 0.40, vistaSnow));

                float3 rawV = GetWorldSpaceViewDir(IN.positionWS);
                float3 V = dot(rawV, rawV) > 1e-5 ? normalize(rawV) : float3(0, 0, 1);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = dot(mainLight.direction, mainLight.direction) > 1e-5 ? normalize(mainLight.direction) : float3(0, 1, 0);

                half3 shadowTint = lerp(_VillageShadowColor.rgb, _StormShadowColor.rgb, stormT);
                float NdotL = saturate(dot(N, L)) * mainLight.shadowAttenuation;
                half3 direct = lerp(shadowTint * albedo * 0.66, albedo, NdotL) * mainLight.color;

                float3 rawH = L + V;
                float3 H = dot(rawH, rawH) > 1e-5 ? normalize(rawH) : N;
                float spec = pow(max(saturate(dot(N, H)), 1e-4), 22.0) * NdotL * (0.06 + 0.08 * weights.b + 0.10 * vistaSnow);
                direct += mainLight.color * spec;

                half3 ambient = SampleSH(N) * albedo * lerp(0.50, 0.58, vistaSnow);
                half3 litCol = direct + ambient;

                // Subtle cool alpine aerial perspective toward the distant northern horizon before scene fog
                float distFromOrigin = length(IN.positionWS.xz - float2(-135.0, -205.0));
                float northAerial = smoothstep(320.0, 740.0, distFromOrigin) * smoothstep(-40.0, -320.0, IN.positionWS.z) * 0.28;
                litCol = lerp(litCol, _NorthSnowHazeTint.rgb, northAerial);

                half3 finalCol = MixFog(litCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
