Shader "CarParty/LobbyGlass"
{
    Properties
    {
        _BaseColor ("Base Tint", Color) = (0.55, 0.78, 0.92, 0.18)
        _FresnelColor ("Fresnel Sky Reflection", Color) = (0.85, 0.95, 1.0, 0.68)
        _FresnelPower ("Fresnel Power", Range(0.5, 6.0)) = 2.4
        _SheenColor ("Diagonal Sheen Color", Color) = (1.0, 1.0, 1.0, 0.24)
        _SheenScale ("Sheen Frequency", Range(0.05, 1.0)) = 0.22
        _SpecColor ("Specular Color", Color) = (1.0, 0.98, 0.92, 1.0)
        _SpecPower ("Specular Sharpness", Range(8.0, 256.0)) = 96.0
        _SpecIntensity ("Specular Intensity", Range(0.0, 2.0)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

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
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _FresnelColor;
                half _FresnelPower;
                half4 _SheenColor;
                half _SheenScale;
                half4 _SpecColor;
                half _SpecPower;
                half _SpecIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float3 N = normalize(IN.normalWS) * (facing >= 0.0h ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                half ndotv = saturate(dot(N, V));
                half fresnel = pow(1.0h - ndotv, _FresnelPower);

                // Subtle vertical sky-to-horizon reflection gradient
                half skyGrad = saturate(IN.positionWS.y * 0.14h + 0.25h);
                half3 reflCol = lerp(_FresnelColor.rgb * 0.85h, _FresnelColor.rgb * 1.12h, skyGrad);

                // Stylized diagonal architectural reflection streaks that glide slightly with view direction
                float diag = (IN.positionWS.x + IN.positionWS.z) * _SheenScale + IN.positionWS.y * (_SheenScale * 1.35) + (V.x - V.z) * 1.1;
                half bandA = smoothstep(0.62h, 0.72h, frac(diag)) * (1.0h - smoothstep(0.76h, 0.84h, frac(diag)));
                half bandB = smoothstep(0.86h, 0.90h, frac(diag)) * (1.0h - smoothstep(0.92h, 0.96h, frac(diag)));
                half sheen = saturate(bandA + bandB * 0.65h) * (0.45h + 0.55h * fresnel);

                // Main directional light specular highlight
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                half spec = pow(saturate(dot(N, H)), _SpecPower) * _SpecIntensity;

                half3 col = lerp(_BaseColor.rgb, reflCol, saturate(fresnel * 0.85h));
                col += _SheenColor.rgb * (sheen * _SheenColor.a);
                col += _SpecColor.rgb * mainLight.color * spec;

                half alpha = saturate(_BaseColor.a + fresnel * _FresnelColor.a + sheen * _SheenColor.a * 0.6h + spec * 0.5h);
                col = MixFog(col, IN.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
