Shader "SoloLeveling/AnimeTerrainURP"
{
    Properties
    {
        _GrassMap("Grass Texture", 2D) = "white" {}
        _PathMap("Sandstone Path Texture", 2D) = "white" {}
        _RockMap("Cliff Rock Texture", 2D) = "white" {}
        _BumpMap("Micro Normal Map", 2D) = "bump" {}
        _TileScale("UV Tile Scale", Float) = 0.16
        _ShadowColor("Ambient Shadow Tint", Color) = (0.42, 0.40, 0.38, 1)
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
                float4 color : COLOR; // R = Grass, G = Sandstone/Road, B = Cliff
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
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float _TileScale;
                half4 _ShadowColor;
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
                half3 grass = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uv).rgb;
                half3 path  = SAMPLE_TEXTURE2D(_PathMap, sampler_PathMap, uv * 1.15).rgb;
                half3 rock  = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uv * 0.85).rgb;

                half3 weights = max(IN.splat.rgb, half3(0.0001, 0, 0));
                weights /= max(weights.r + weights.g + weights.b, 0.0001);

                half3 albedo = grass * weights.r + path * weights.g + rock * weights.b;

                // Perturb world normal with tangent normal map in XZ plane for grounded stone/soil micro-detail
                half3 nTex = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * 1.8));
                float3 N = normalize(IN.normalWS + float3(nTex.x * 0.35, 0.0, nTex.y * 0.35));
                float3 rawV = GetWorldSpaceViewDir(IN.positionWS);
                float3 V = dot(rawV, rawV) > 1e-5 ? normalize(rawV) : float3(0, 0, 1);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = dot(mainLight.direction, mainLight.direction) > 1e-5 ? normalize(mainLight.direction) : float3(0, 1, 0);

                float NdotL = saturate(dot(N, L)) * mainLight.shadowAttenuation;
                half3 direct = lerp(_ShadowColor.rgb * albedo * 0.65, albedo, NdotL) * mainLight.color;

                // Subtle warm stone sun sheen
                float3 rawH = L + V;
                float3 H = dot(rawH, rawH) > 1e-5 ? normalize(rawH) : N;
                float spec = pow(max(saturate(dot(N, H)), 1e-4), 24.0) * NdotL * (0.08 + 0.14 * weights.g);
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

                half3 ambient = SampleSH(N) * albedo * 0.48;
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
