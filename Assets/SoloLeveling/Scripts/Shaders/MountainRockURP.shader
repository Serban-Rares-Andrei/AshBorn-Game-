Shader "SoloLeveling/MountainRockURP"
{
    Properties
    {
        _RockMap("Rock Granite/Basalt Albedo", 2D) = "white" {}
        _RockNormalMap("Rock Normal Map", 2D) = "bump" {}
        _RockMaskMap("Rock Mask (R=AO, G=Crevice, A=Smoothness)", 2D) = "white" {}

        _MossMap("Cold Moss & Scree Albedo", 2D) = "white" {}
        _MossNormalMap("Cold Moss Normal Map", 2D) = "bump" {}
        _MossMaskMap("Cold Moss Mask (R=AO, A=Smoothness)", 2D) = "white" {}

        _SnowMap("Packed Snow Albedo", 2D) = "white" {}
        _SnowNormalMap("Packed Snow Normal Map", 2D) = "bump" {}
        _SnowMaskMap("Packed Snow Mask (R=Sparkle, A=Smoothness)", 2D) = "white" {}

        _RockTint("Rock Base Tint", Color) = (0.86, 0.89, 0.94, 1)
        _CreviceTint("Crevice Shadow Tint", Color) = (0.12, 0.14, 0.19, 1)
        _MossTint("Moss / Cold Scree Tint", Color) = (0.80, 0.88, 0.82, 1)
        _SnowTint("Snow Tint", Color) = (0.95, 0.98, 1.00, 1)
        _ShadowColor("Rock Ambient Shadow Tint", Color) = (0.28, 0.34, 0.45, 1)
        _SnowShadowColor("Snow Ambient Shadow Tint", Color) = (0.48, 0.60, 0.78, 1)

        _RockScale("Triplanar Rock Scale", Float) = 0.085
        _MacroScale("Macro Strata Scale", Float) = 0.019
        _MossScale("Moss & Gravel Scale", Float) = 0.15
        _SnowScale("Snow Scale", Float) = 0.13
        _TriplanarSharpness("Triplanar Blend Sharpness", Range(1.0, 8.0)) = 4.2
        _NormalStrength("Rock Normal Strength", Range(0.0, 2.0)) = 1.15
        _StrataContrast("Geological Strata Strength", Range(0.0, 1.0)) = 0.45
        _StrataTilt("Geological Strata Tilt", Float) = 0.14

        _MossStrength("Base Moss/Scree Strength", Range(0.0, 1.0)) = 0.85
        _MossMaxWorldY("Moss Max Altitude (World Y)", Float) = 24.0
        _MossSlopeMin("Moss Min Upward Normal", Range(0.0, 1.0)) = 0.44

        _SnowStrength("Snow Coverage Strength", Range(0.0, 1.5)) = 0.95
        _SnowHeightMin("Snow Start Altitude (World Y)", Float) = 20.0
        _SnowHeightMax("Snow Full Altitude (World Y)", Float) = 40.0
        _SnowSlopeMin("Snow Min Upward Normal", Range(0.0, 1.0)) = 0.42
        _Zone2FrostBoost("Zone 2 North Frost Boost", Range(0.0, 1.0)) = 1.0
        _UnderbellyMode("Floating Underbelly Mode", Range(0.0, 1.0)) = 0.0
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
                float4 color : COLOR; // R = AO [0..1], G = Curvature (0=crevice, 0.5=flat, 1=ridge), B = Base talus skirt, A = Local snow override
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 vertexData : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            TEXTURE2D(_RockMap);       SAMPLER(sampler_RockMap);
            TEXTURE2D(_RockNormalMap); SAMPLER(sampler_RockNormalMap);
            TEXTURE2D(_RockMaskMap);   SAMPLER(sampler_RockMaskMap);

            TEXTURE2D(_MossMap);       SAMPLER(sampler_MossMap);
            TEXTURE2D(_MossNormalMap); SAMPLER(sampler_MossNormalMap);
            TEXTURE2D(_MossMaskMap);   SAMPLER(sampler_MossMaskMap);

            TEXTURE2D(_SnowMap);       SAMPLER(sampler_SnowMap);
            TEXTURE2D(_SnowNormalMap); SAMPLER(sampler_SnowNormalMap);
            TEXTURE2D(_SnowMaskMap);   SAMPLER(sampler_SnowMaskMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _RockTint;
                half4 _CreviceTint;
                half4 _MossTint;
                half4 _SnowTint;
                half4 _ShadowColor;
                half4 _SnowShadowColor;

                float _RockScale;
                float _MacroScale;
                float _MossScale;
                float _SnowScale;
                float _TriplanarSharpness;
                float _NormalStrength;
                float _StrataContrast;
                float _StrataTilt;

                float _MossStrength;
                float _MossMaxWorldY;
                float _MossSlopeMin;

                float _SnowStrength;
                float _SnowHeightMin;
                float _SnowHeightMax;
                float _SnowSlopeMin;
                float _Zone2FrostBoost;
                float _UnderbellyMode;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.vertexData = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            float3 ComputeTriplanarWeights(float3 worldNormal, float sharpness)
            {
                float3 w = pow(max(abs(worldNormal), float3(1e-4, 1e-4, 1e-4)), sharpness);
                return w / max(w.x + w.y + w.z, 1e-4);
            }

            half4 SampleTriplanarColor(TEXTURE2D_PARAM(tex, samp), float3 posWS, float3 triW, float scale, float strataTilt)
            {
                float strataSkew = (posWS.x + posWS.z * 0.68) * strataTilt;
                float2 uvX = float2(posWS.z * scale, (posWS.y + strataSkew) * scale);
                float2 uvY = posWS.xz * scale;
                float2 uvZ = float2(posWS.x * scale, (posWS.y + strataSkew) * scale);

                half4 cx = SAMPLE_TEXTURE2D(tex, samp, uvX);
                half4 cy = SAMPLE_TEXTURE2D(tex, samp, uvY);
                half4 cz = SAMPLE_TEXTURE2D(tex, samp, uvZ);
                return cx * triW.x + cy * triW.y + cz * triW.z;
            }

            float3 SampleTriplanarNormalPerturb(TEXTURE2D_PARAM(normTex, samp), float3 posWS, float3 triW, float scale, float strataTilt)
            {
                float strataSkew = (posWS.x + posWS.z * 0.68) * strataTilt;
                float2 uvX = float2(posWS.z * scale, (posWS.y + strataSkew) * scale);
                float2 uvY = posWS.xz * scale;
                float2 uvZ = float2(posWS.x * scale, (posWS.y + strataSkew) * scale);

                half3 nX = UnpackNormal(SAMPLE_TEXTURE2D(normTex, samp, uvX));
                half3 nY = UnpackNormal(SAMPLE_TEXTURE2D(normTex, samp, uvY));
                half3 nZ = UnpackNormal(SAMPLE_TEXTURE2D(normTex, samp, uvZ));

                float3 pX = float3(0.0, nX.y, nX.x);
                float3 pY = float3(nY.x, 0.0, nY.y);
                float3 pZ = float3(nZ.x, nZ.y, 0.0);
                return pX * triW.x + pY * triW.y + pZ * triW.z;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 rawN = dot(IN.normalWS, IN.normalWS) > 1e-5 ? normalize(IN.normalWS) : float3(0, 1, 0);
                float3 triW = ComputeTriplanarWeights(rawN, _TriplanarSharpness);

                // 1. Triplanar Rock Sampling (Detail + Macro scale for zero repetition on large cliffs)
                half3 rockDetail = SampleTriplanarColor(TEXTURE2D_ARGS(_RockMap, sampler_RockMap), IN.positionWS, triW, _RockScale, _StrataTilt).rgb;
                half3 rockMacro  = SampleTriplanarColor(TEXTURE2D_ARGS(_RockMap, sampler_RockMap), IN.positionWS + float3(17.3, 4.1, 11.7), triW, _MacroScale, _StrataTilt * 0.7).rgb;
                half4 rockMask   = SampleTriplanarColor(TEXTURE2D_ARGS(_RockMaskMap, sampler_RockMaskMap), IN.positionWS, triW, _RockScale, _StrataTilt);
                float3 rockPerturb = SampleTriplanarNormalPerturb(TEXTURE2D_ARGS(_RockNormalMap, sampler_RockNormalMap), IN.positionWS, triW, _RockScale, _StrataTilt) * _NormalStrength;

                // Geological bedding / horizontal-diagonal strata bands across cliff walls
                float strataCoord = IN.positionWS.y * 0.58 + (IN.positionWS.x * 0.85 + IN.positionWS.z * 0.55) * _StrataTilt;
                float strataWave = sin(strataCoord * 1.25 + rockMacro.r * 2.6) * 0.5 + 0.5;
                float strataShelf = smoothstep(0.20, 0.80, strataWave);
                float cliffWallMask = 1.0 - saturate(abs(rawN.y));
                half3 rockAlbedo = lerp(rockDetail, rockMacro, 0.36) * _RockTint.rgb;
                rockAlbedo *= lerp(1.0 - _StrataContrast * 0.16, 1.0 + _StrataContrast * 0.14, strataShelf * (0.40 + 0.60 * cliffWallMask));

                // Vertex AO (r) & Curvature (g: 0 = deep gully/crevice, 0.5 = flat, 1 = exposed ridge)
                float vAO = saturate(IN.vertexData.r);
                float vCurv = saturate(IN.vertexData.g);
                float vTalus = saturate(IN.vertexData.b);
                float vSnowBoost = saturate(IN.vertexData.a);

                float creviceFactor = saturate((1.0 - vAO) * 0.55 + saturate(0.50 - vCurv) * 0.90 + (1.0 - rockMask.g) * 0.30);
                rockAlbedo = lerp(rockAlbedo, lerp(rockAlbedo * 0.62, _CreviceTint.rgb, 0.42), saturate(creviceFactor * 0.56));

                // Crisp ridge highlights along sharp fractured crests
                float ridgeRim = smoothstep(0.54, 0.92, vCurv);
                rockAlbedo *= (1.0 + ridgeRim * 0.22);

                // 2. Moss & Cold Scree Layer at Mountain Base & Damp Shelves
                half3 mossAlbedo = SampleTriplanarColor(TEXTURE2D_ARGS(_MossMap, sampler_MossMap), IN.positionWS, triW, _MossScale, 0.0).rgb * _MossTint.rgb;
                half4 mossMaskTex = SampleTriplanarColor(TEXTURE2D_ARGS(_MossMaskMap, sampler_MossMaskMap), IN.positionWS, triW, _MossScale, 0.0);
                float3 mossPerturb = SampleTriplanarNormalPerturb(TEXTURE2D_ARGS(_MossNormalMap, sampler_MossNormalMap), IN.positionWS, triW, _MossScale, 0.0) * 0.85;

                float organicBreak = saturate(rockMacro.g * 0.85 + 0.15 * sin(IN.positionWS.x * 0.13 - IN.positionWS.z * 0.11));
                float mossSlope = smoothstep(_MossSlopeMin - 0.18, _MossSlopeMin + 0.20, rawN.y + rockPerturb.y * 0.20);
                float mossAlt = 1.0 - smoothstep(_MossMaxWorldY - 7.5, _MossMaxWorldY + 3.5, IN.positionWS.y);
                mossAlt = saturate(max(mossAlt, vTalus * 0.78));
                float mossCrevicePocket = saturate(mossSlope * 0.85 + saturate(0.52 - vCurv) * 0.45);
                float mossWeight = saturate(mossAlt * mossCrevicePocket * smoothstep(0.24, 0.76, organicBreak + vTalus * 0.35) * _MossStrength) * (1.0 - _UnderbellyMode);

                // 3. Snow Layer on High Ridges, Gentle Terraces & Zone 2 Frostlands
                half3 snowAlbedo = SampleTriplanarColor(TEXTURE2D_ARGS(_SnowMap, sampler_SnowMap), IN.positionWS, triW, _SnowScale, 0.0).rgb * _SnowTint.rgb;
                half4 snowMaskTex = SampleTriplanarColor(TEXTURE2D_ARGS(_SnowMaskMap, sampler_SnowMaskMap), IN.positionWS, triW, _SnowScale, 0.0);
                float3 snowPerturb = SampleTriplanarNormalPerturb(TEXTURE2D_ARGS(_SnowNormalMap, sampler_SnowNormalMap), IN.positionWS, triW, _SnowScale, 0.0) * 0.52;

                float zone2NorthProg = smoothstep(-130.0, -365.0, IN.positionWS.z) * smoothstep(22.0, -35.0, IN.positionWS.x) * _Zone2FrostBoost;
                float snowAlt = smoothstep(_SnowHeightMin, _SnowHeightMax, IN.positionWS.y);
                float effectiveSnowAlt = saturate(max(snowAlt, max(zone2NorthProg * 0.88, vSnowBoost * 0.85)));

                // Steep faces (rawN.y small) shed snow so geological rock walls always read dramatically!
                float perturbedUp = rawN.y + rockPerturb.y * 0.16;
                float snowSlope = smoothstep(_SnowSlopeMin - 0.14, _SnowSlopeMin + 0.24, perturbedUp);
                float gullyDrift = saturate(0.50 - vCurv) * 0.18;
                float snowBreak = smoothstep(0.22, 0.78, organicBreak + effectiveSnowAlt * 0.42 + gullyDrift);
                float underbellyGuard = lerp(1.0, smoothstep(0.32, 0.65, rawN.y), _UnderbellyMode);
                float snowWeight = saturate(effectiveSnowAlt * snowSlope * snowBreak * _SnowStrength * underbellyGuard);

                // 4. Composite Rock -> Moss/Scree -> Snow
                half3 baseAlbedo = lerp(rockAlbedo, mossAlbedo, mossWeight);
                half3 finalAlbedo = lerp(baseAlbedo, snowAlbedo, snowWeight);

                // Ambient Occlusion applied cleanly (keeps dark crevices legible, never crushes to pure black)
                float surfaceAO = lerp(lerp(0.64, 1.0, rockMask.r * (0.55 + 0.45 * vAO)), lerp(0.84, 1.0, vAO), snowWeight);
                surfaceAO = lerp(surfaceAO, lerp(0.68, 1.0, mossMaskTex.r * (0.60 + 0.40 * vAO)), mossWeight * (1.0 - snowWeight));
                finalAlbedo *= saturate(surfaceAO);

                float3 totalPerturb = lerp(lerp(rockPerturb, mossPerturb, mossWeight), snowPerturb, snowWeight);
                float3 N = normalize(rawN + totalPerturb);

                float3 rawV = GetWorldSpaceViewDir(IN.positionWS);
                float3 V = dot(rawV, rawV) > 1e-5 ? normalize(rawV) : float3(0, 0, 1);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = dot(mainLight.direction, mainLight.direction) > 1e-5 ? normalize(mainLight.direction) : float3(0, 1, 0);

                float NdotL = saturate(dot(N, L)) * mainLight.shadowAttenuation;
                half3 shadowTint = lerp(_ShadowColor.rgb, _SnowShadowColor.rgb, snowWeight);
                half3 direct = lerp(shadowTint * finalAlbedo * 0.78, finalAlbedo, NdotL) * mainLight.color;

                // Subtle rock sheen & crystalline snow sparkle
                float3 rawH = L + V;
                float3 H = dot(rawH, rawH) > 1e-5 ? normalize(rawH) : N;
                float smoothness = lerp(lerp(rockMask.a, mossMaskTex.a, mossWeight), snowMaskTex.a, snowWeight);
                float specPow = lerp(18.0, 52.0, snowWeight);
                float specAmt = lerp(0.06 + smoothness * 0.10, 0.18 + snowMaskTex.r * 0.24, snowWeight);
                float spec = pow(max(saturate(dot(N, H)), 1e-4), specPow) * NdotL * specAmt;
                direct += mainLight.color * spec;

                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    float addDiff = saturate(dot(N, addL.direction)) * addL.distanceAttenuation;
                    direct += finalAlbedo * addL.color * addDiff;
                }
                #endif

                half3 ambient = SampleSH(N) * finalAlbedo * lerp(0.62, 0.72, snowWeight);
                // Sky/ground bounce fill light so shaded cliff faces & floating underbelly facets show clear relief
                half3 groundBounce = lerp(_ShadowColor.rgb, half3(0.55, 0.65, 0.78), _UnderbellyMode) * finalAlbedo * (0.16 + 0.28 * _UnderbellyMode) * saturate(0.55 - N.y * 0.35);
                half3 finalCol = MixFog(direct + ambient + groundBounce, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
