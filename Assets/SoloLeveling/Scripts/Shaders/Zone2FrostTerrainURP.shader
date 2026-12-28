Shader "SoloLeveling/Zone2FrostTerrainURP"
{
    Properties
    {
        _GrassMap("Nordic Cold Grass Texture", 2D) = "white" {}
        _PathMap("Frost Cobble Path Texture", 2D) = "white" {}
        _RockMap("Glacier Granite Rock Texture", 2D) = "white" {}
        _SnowMap("Deep Alpine Snow Texture", 2D) = "white" {}
        _BumpMap("Micro Rock/Snow Normal Map", 2D) = "bump" {}
        _TileScale("UV Tile Scale", Float) = 0.14
        _MacroScale("Macro Variation Scale", Float) = 0.022
        _ShadowColor("Cold Nordic Shadow Tint", Color) = (0.30, 0.37, 0.49, 1)
        _SnowShadowColor("Deep Snow Shadow Tint", Color) = (0.48, 0.59, 0.76, 1)
        _IceTint("Glacial Cliff Ice Tint", Color) = (0.62, 0.80, 0.94, 1)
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
                float4 color : COLOR; // R = Cold Grass, G = Viking Road, B = Cliff Rock, A = Progressive Frost/Snow [0..1]
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 splat : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
            TEXTURE2D(_PathMap);  SAMPLER(sampler_PathMap);
            TEXTURE2D(_RockMap);  SAMPLER(sampler_RockMap);
            TEXTURE2D(_SnowMap);  SAMPLER(sampler_SnowMap);
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float _TileScale;
                float _MacroScale;
                half4 _ShadowColor;
                half4 _SnowShadowColor;
                half4 _IceTint;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.splat = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.positionWS.xz * _TileScale;
                float2 macroUV = IN.positionWS.xz * _MacroScale;

                half3 grass = lerp(
                    SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uv).rgb,
                    SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, macroUV * 1.8).rgb,
                    0.28);
                half3 path  = SAMPLE_TEXTURE2D(_PathMap, sampler_PathMap, uv * 1.15).rgb;
                half3 rock  = lerp(
                    SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uv * 0.85).rgb,
                    SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, macroUV * 1.4).rgb,
                    0.32);
                half3 snow  = lerp(
                    SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, uv * 0.95).rgb,
                    SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, macroUV * 1.6).rgb,
                    0.25);

                half3 weights = max(IN.splat.rgb, half3(0.0001, 0, 0));
                weights /= max(weights.r + weights.g + weights.b, 0.0001);

                half3 baseAlbedo = grass * weights.r + path * weights.g + rock * weights.b;

                // Organic multi-frequency frost & snowdrift breakup so the transition from cold earth -> patchy snow -> deep snow looks natural
                float driftA = sin(IN.positionWS.x * 0.055 + IN.positionWS.z * 0.048) * cos(IN.positionWS.x * 0.039 - IN.positionWS.z * 0.063);
                float driftB = sin(IN.positionWS.x * 0.17 - IN.positionWS.z * 0.15) * 0.5 + 0.5;
                float organicNoise = saturate(0.50 + 0.34 * driftA + 0.24 * (driftB - 0.5));

                float frostProg = saturate(IN.splat.a);
                float upMask = saturate((IN.normalWS.y - 0.44) / 0.40);

                // Stage 1 (frostProg 0.05..0.32): cold Nordic grass/earth with subtle silver-blue hoarfrost pockets
                float hoarfrost = smoothstep(0.08, 0.36, frostProg + (organicNoise - 0.5) * 0.28) * upMask * (1.0 - weights.g * 0.50);
                baseAlbedo = lerp(baseAlbedo, lerp(baseAlbedo, half3(0.66, 0.76, 0.85), 0.46), hoarfrost * 0.58);

                // Stage 2 (frostProg 0.28..0.75): distinct organic snowdrifts growing across mid-valley
                // Stage 3 (frostProg > 0.78): complete deep alpine snow blanket across northern valley & Circular Arena!
                float roadClear = weights.g * (1.0 - smoothstep(0.68, 0.94, frostProg)) * 0.36;
                float snowCoverage = smoothstep(0.24, 0.86, frostProg);
                float snowThreshold = lerp(1.06, -0.14, snowCoverage) + roadClear;
                float snowMask = smoothstep(snowThreshold - 0.16, snowThreshold + 0.14, organicNoise * 0.82 + upMask * 0.26) * saturate(upMask * 1.15);
                snowMask = saturate(max(snowMask, smoothstep(0.82, 0.96, frostProg) * smoothstep(0.36, 0.68, IN.normalWS.y)));

                // Steep mountain cliffs in deep winter become blue-frosted glacial granite & rime ice
                float glacialRockMask = weights.b * smoothstep(0.38, 0.88, frostProg) * (1.0 - snowMask * 0.65);
                baseAlbedo = lerp(baseAlbedo, lerp(rock, _IceTint.rgb, 0.46), glacialRockMask * 0.75);

                half3 albedo = lerp(baseAlbedo, snow, snowMask);

                half3 nTex = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * 1.65));
                float bumpStrength = lerp(0.34, 0.16, snowMask);
                float3 N = normalize(IN.normalWS + float3(nTex.x * bumpStrength, 0.0, nTex.y * bumpStrength));
                float3 rawV = GetWorldSpaceViewDir(IN.positionWS);
                float3 V = dot(rawV, rawV) > 1e-5 ? normalize(rawV) : float3(0, 0, 1);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = dot(mainLight.direction, mainLight.direction) > 1e-5 ? normalize(mainLight.direction) : float3(0, 1, 0);

                float NdotL = saturate(dot(N, L)) * mainLight.shadowAttenuation;
                half3 activeShadowCol = lerp(_ShadowColor.rgb, _SnowShadowColor.rgb, snowMask);
                half3 direct = lerp(activeShadowCol * albedo * 0.72, albedo, NdotL) * mainLight.color;

                // Subtle ice sheen & crystalline snow glint
                float3 rawH = L + V;
                float3 H = dot(rawH, rawH) > 1e-5 ? normalize(rawH) : N;
                float specPow = lerp(24.0, 46.0, max(snowMask, glacialRockMask));
                float spec = pow(max(saturate(dot(N, H)), 1e-4), specPow) * NdotL * (0.07 + 0.16 * snowMask + 0.20 * glacialRockMask);
                direct += mainLight.color * spec;

                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    float addDiff = saturate(dot(N, addL.direction)) * addL.distanceAttenuation;
                    direct += albedo * addL.color * addDiff;
                }
                #endif

                half3 ambient = SampleSH(N) * albedo * lerp(0.50, 0.62, snowMask);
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
