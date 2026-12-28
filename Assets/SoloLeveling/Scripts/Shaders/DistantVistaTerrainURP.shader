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
        _VillageShadowColor("Village Ambient Shadow Tint", Color) = (0.40, 0.39, 0.36, 1)
        _StormShadowColor("Storm Ambient Shadow Tint", Color) = (0.27, 0.31, 0.40, 1)
        _HighPeakTint("High Alpine Crest Tint", Color) = (0.50, 0.51, 0.54, 1)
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
                half4 _VillageShadowColor;
                half4 _StormShadowColor;
                half4 _HighPeakTint;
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

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.positionWS.xz * _TileScale;
                float2 macroUV = IN.positionWS.xz * _MacroScale;

                // Dual-scale sampling eliminates texture tiling repetition on 400m+ mountain slopes
                half3 vGrass = lerp(
                    SAMPLE_TEXTURE2D(_VillageGrassMap, sampler_VillageGrassMap, uv).rgb,
                    SAMPLE_TEXTURE2D(_VillageGrassMap, sampler_VillageGrassMap, macroUV * 1.7).rgb,
                    0.34);
                half3 vSoil = SAMPLE_TEXTURE2D(_VillageSoilMap, sampler_VillageSoilMap, uv * 1.1).rgb;
                half3 vRock = lerp(
                    SAMPLE_TEXTURE2D(_VillageRockMap, sampler_VillageRockMap, uv * 0.78).rgb,
                    SAMPLE_TEXTURE2D(_VillageRockMap, sampler_VillageRockMap, macroUV * 1.35).rgb,
                    0.38);

                half3 sGrass = lerp(
                    SAMPLE_TEXTURE2D(_StormGrassMap, sampler_StormGrassMap, uv * 1.15).rgb,
                    SAMPLE_TEXTURE2D(_StormGrassMap, sampler_StormGrassMap, macroUV * 1.7).rgb,
                    0.28);
                half3 sSoil = SAMPLE_TEXTURE2D(_StormSoilMap, sampler_StormSoilMap, uv * 1.15).rgb;
                half3 sRock = lerp(
                    SAMPLE_TEXTURE2D(_StormRockMap, sampler_StormRockMap, uv * 0.90).rgb,
                    SAMPLE_TEXTURE2D(_StormRockMap, sampler_StormRockMap, macroUV * 1.4).rgb,
                    0.34);

                half stormT = saturate(IN.splatAndBiome.a);
                half3 grass = lerp(vGrass, sGrass, stormT);
                half3 soil  = lerp(vSoil,  sSoil,  stormT);
                half3 rock  = lerp(vRock,  sRock,  stormT);

                half3 weights = max(IN.splatAndBiome.rgb, half3(0.0001, 0, 0));
                weights /= max(weights.r + weights.g + weights.b, 0.0001);

                half3 albedo = grass * weights.r + soil * weights.g + rock * weights.b;

                // Subtle alpine ridge brightening on high mountain summits (Y > 44m) for crisp silhouette layering
                float peakFactor = smoothstep(42.0, 88.0, IN.positionWS.y) * weights.b * 0.36;
                albedo = lerp(albedo, lerp(_HighPeakTint.rgb, _HighPeakTint.rgb * 0.72, stormT), peakFactor);

                // Nordic winter biome & snow mantle on distant horizon mountains surrounding Zone 2 Frostlands (X < -100, Z < -20)
                float frostVistaRegion = smoothstep(-95.0, -185.0, IN.positionWS.x) * smoothstep(-5.0, -65.0, IN.positionWS.z);
                // Cool spruce-tundra tint in lower Zone 2 foothills so X = -560 & Z = -15 borders blend seamlessly
                albedo = lerp(albedo, lerp(sGrass, sRock, weights.b), frostVistaRegion * 0.68);
                float northSnowBelt = smoothstep(-165.0, -395.0, IN.positionWS.z);
                float snowAltMask = smoothstep(28.0, 50.0, IN.positionWS.y) * smoothstep(0.34, 0.68, IN.normalWS.y);
                float vistaSnow = saturate(frostVistaRegion * max(snowAltMask * 0.90, northSnowBelt * smoothstep(0.42, 0.74, IN.normalWS.y) * 0.92));
                albedo = lerp(albedo, half3(0.88, 0.93, 0.98), vistaSnow);

                half3 nTex = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * 1.45));
                float3 N = normalize(IN.normalWS + float3(nTex.x * 0.32, 0.0, nTex.y * 0.32));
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
                float spec = pow(max(saturate(dot(N, H)), 1e-4), 22.0) * NdotL * (0.06 + 0.08 * weights.b);
                direct += mainLight.color * spec;

                half3 ambient = SampleSH(N) * albedo * 0.50;
                half3 finalCol = MixFog(direct + ambient, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
