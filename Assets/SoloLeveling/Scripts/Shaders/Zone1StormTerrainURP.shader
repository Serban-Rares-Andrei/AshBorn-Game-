Shader "SoloLeveling/Zone1StormTerrainURP"
{
    Properties
    {
        _GrassMap("Storm Grass Texture", 2D) = "white" {}
        _PathMap("Storm Dirt Path Texture", 2D) = "white" {}
        _RockMap("Storm Basalt Rock Texture", 2D) = "white" {}
        _BumpMap("Micro Normal Map", 2D) = "bump" {}
        _VillageBaseMap("Starter Village Border Albedo", 2D) = "white" {}
        _VillageBumpMap("Starter Village Border Normal", 2D) = "bump" {}
        _VillageMetallicMap("Starter Village Metallic/Smoothness", 2D) = "black" {}
        _TileScale("UV Tile Scale", Float) = 0.14
        _VillageBumpScale("Village Normal Scale", Float) = 1.15
        _ShadowColor("Storm Ambient Shadow Tint", Color) = (0.27, 0.31, 0.40, 1)
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _VOLUMETRIC_FOG
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _EXPOSURE
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ExposureFunctions.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR; // R = Grass, G = Path, B = CliffRock, A = Biome Blend (0 = StarterVillage, 1 = StormHills)
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 splat : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                float3 viewDirWS : TEXCOORD4;
                half3 vertexSH : TEXCOORD5;
            };

            TEXTURE2D(_GrassMap);          SAMPLER(sampler_GrassMap);
            TEXTURE2D(_PathMap);           SAMPLER(sampler_PathMap);
            TEXTURE2D(_RockMap);           SAMPLER(sampler_RockMap);
            TEXTURE2D(_BumpMap);           SAMPLER(sampler_BumpMap);
            TEXTURE2D(_VillageBaseMap);    SAMPLER(sampler_VillageBaseMap);
            TEXTURE2D(_VillageBumpMap);    SAMPLER(sampler_VillageBumpMap);
            TEXTURE2D(_VillageMetallicMap);SAMPLER(sampler_VillageMetallicMap);

            CBUFFER_START(UnityPerMaterial)
                float _TileScale;
                float _VillageBumpScale;
                half4 _ShadowColor;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.splat = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.vertexSH = SampleProbeSHVertex(posInputs.positionWS, normInputs.normalWS, OUT.viewDirWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.positionWS.xz * _TileScale;
                float2 macroUV = IN.positionWS.xz * (_TileScale * 0.16);

                // Dual-scale Storm Hills textures
                half3 stormGrass = lerp(
                    SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uv).rgb,
                    SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, macroUV).rgb,
                    0.30);
                half3 stormPath = SAMPLE_TEXTURE2D(_PathMap, sampler_PathMap, uv * 1.15).rgb;
                half3 stormRock = lerp(
                    SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uv * 0.85).rgb,
                    SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, macroUV * 1.4).rgb,
                    0.34);

                half3 weights = max(IN.splat.rgb, half3(0.0001, 0, 0));
                weights /= max(weights.r + weights.g + weights.b, 0.0001);

                // Exact StarterVillage planar UV mapping at the Z = -140 / X = 140 seam
                float2 rawVillageUV = float2((140.0 - IN.positionWS.x) / 280.0, (140.0 - IN.positionWS.z) / 280.0);
                float outsideAmt = max(
                    saturate((-140.0 - IN.positionWS.z) / 14.0),
                    saturate((IN.positionWS.x - 140.0) / 14.0));
                float uvJitter = (sin(IN.positionWS.x * 0.19 + IN.positionWS.z * 0.17) * 0.5 + 0.5) * 0.010 * outsideAmt;
                float2 villageUV = clamp(rawVillageUV - float2(uvJitter, uvJitter), float2(0.002, 0.002), float2(0.998, 0.998));

                half3 villageAlbedo = SAMPLE_TEXTURE2D(_VillageBaseMap, sampler_VillageBaseMap, villageUV).rgb;
                half4 villageMetGloss = SAMPLE_TEXTURE2D(_VillageMetallicMap, sampler_VillageMetallicMap, villageUV);
                half3 nVillage = UnpackNormalScale(SAMPLE_TEXTURE2D(_VillageBumpMap, sampler_VillageBumpMap, villageUV), _VillageBumpScale);
                half3 nStorm = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * 1.8));

                // Fragment-level organic moss breakup (strictly 0.0 at IN.splat.a == 0)
                float fragBreakup = 0.22 * sin(IN.positionWS.x * 0.21 + IN.positionWS.z * 0.19)
                                  + 0.12 * cos(IN.positionWS.x * 0.43 - IN.positionWS.z * 0.37);
                float maskInner = smoothstep(0.015, 0.22, IN.splat.a) * (1.0 - smoothstep(0.80, 0.99, IN.splat.a));
                float stormT = saturate(IN.splat.a + fragBreakup * maskInner);

                // Harmonize albedo across border: pure StarterVillage at stormT=0 -> Storm Hills splat at stormT=1
                half3 blendedGrass = lerp(villageAlbedo, stormGrass, stormT);
                half3 trailRockMix = stormPath * weights.g + stormRock * weights.b;
                half featureWeight = saturate((weights.g + weights.b) * smoothstep(0.04, 0.35, IN.splat.a));
                half3 albedo = lerp(blendedGrass, trailRockMix / max(weights.g + weights.b, 0.001), featureWeight * 0.88);
                if (stormT > 0.96)
                {
                    albedo = stormGrass * weights.r + stormPath * weights.g + stormRock * weights.b;
                }

                // Exact tangent-to-world frame matching StarterVillage UV (-X = +U, -Z = +V)
                float3 baseN = normalize(IN.normalWS);
                float3 T = normalize(float3(-1.0, 0.0, 0.0) - baseN * (-baseN.x));
                float3 B = normalize(cross(baseN, T));
                half3 normalTS = normalize(lerp(nVillage, nStorm, stormT));
                float3 N = normalize(T * normalTS.x + B * normalTS.y + baseN * normalTS.z);
                float3 V = SafeNormalize(IN.viewDirWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = V;
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionHCS);
                inputData.preExposureMultiplier = GetPreExposureMultiplier();

                GIParams giParams = (GIParams)0;
                giParams.vertexSH = IN.vertexSH;
                giParams.positionWS = IN.positionWS;
                giParams.normalWS = N;
                giParams.viewDirWS = V;
                giParams.positionSS = IN.positionHCS.xy;
                giParams.isSurfaceTypeTransparent = false;
                InitializeBakedGI(giParams, inputData.bakedGI, inputData.shadowMask);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = lerp(villageMetGloss.r, 0.0h, stormT);
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = lerp(villageMetGloss.a, 0.14h + 0.12h * weights.g, stormT);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1.0h;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, IN.positionHCS));
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
