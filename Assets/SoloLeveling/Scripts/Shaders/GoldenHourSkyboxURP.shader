Shader "SoloLeveling/GoldenHourSkyboxURP"
{
    Properties
    {
        _TopSkyColor("Zenith Sky Color", Color) = (0.36, 0.50, 0.68, 1)
        _HorizonColor("Golden Horizon Color", Color) = (0.94, 0.80, 0.60, 1)
        _GroundColor("Warm Sand Bounce Color", Color) = (0.52, 0.42, 0.31, 1)
        _SunColor("Sun Disc Color", Color) = (1.0, 0.90, 0.70, 1)
        _SunSize("Sun Glow Power", Float) = 180.0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 viewDirWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TopSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float _SunSize;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.viewDirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDirWS);
                float y = dir.y;

                half3 sky;
                if (y >= 0.0)
                {
                    float t = pow(saturate(y), 0.52);
                    sky = lerp(_HorizonColor.rgb, _TopSkyColor.rgb, t);
                }
                else
                {
                    float t = pow(saturate(-y), 0.45);
                    sky = lerp(_HorizonColor.rgb * 0.88, _GroundColor.rgb, t);
                }

                Light mainLight = GetMainLight();
                float3 sunDir = dot(mainLight.direction, mainLight.direction) > 1e-5 ? normalize(mainLight.direction) : float3(0, 1, 0);
                float sunDot = max(saturate(dot(dir, sunDir)), 1e-4);
                float sunHalo = pow(sunDot, 10.0) * 0.24;
                float sunCore = pow(sunDot, max(_SunSize, 1.0)) * 1.15;
                sky += _SunColor.rgb * (sunHalo + sunCore);

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
