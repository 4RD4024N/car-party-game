// A column of light standing on the ground to say "here" from across the map (the lobby's tyre bay: a tall cylinder).
// Adds light. Strong at its foot and thinning to nothing at the top, no outline (it fades where the cylinder turns
// edge-on, and is drawn from inside too), with soft bands of light climbing it. _Color's alpha is its strength: the game
// pulses it.
Shader "CarParty/Fx Light Column"
{
    Properties
    {
        [HDR] _Color ("Color (a: strength)", Color) = (0.3, 1, 0.5, 0.25)
        _BaseColor ("Unused (set with Color)", Color) = (1, 1, 1, 1)
        _Bands ("Climbing bands", Float) = 5
        _Rise ("Band speed", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _BaseColor;
                float _Bands, _Rise;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 localFog : TEXCOORD0;    // xyz: place in the cylinder, w: fog
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.localFog = float4(input.positionOS.xyz, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = p.positionWS;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // the cylinder stands from y -1 to 1
                float up = saturate(i.localFog.y * 0.5 + 0.5);
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                // the caps (facing up or down) are not drawn; the wall fades where it turns edge-on
                half wall = 1.0 - smoothstep(0.5, 0.9, abs(n.y));
                half facing = abs(dot(n, view));
                half body = facing * facing * wall;

                half height = pow(1.0 - up, 1.6);
                half foot = exp(-up * 14.0);
                half band = pow(0.5 + 0.5 * sin((up * _Bands - _Time.y * _Rise * _Bands) * 6.2832), 6.0) * (1.0 - up);

                half alpha = saturate(_Color.a * body * (height * 2.0 + foot * 2.4 + band * 1.2));
                half3 rgb = _Color.rgb * (1.0 + band * 0.8 + foot * 0.6);
                return half4(rgb * saturate(ComputeFogIntensity(i.localFog.w)), alpha);
            }
            ENDHLSL
        }
    }
}
