// cracks in the floor of the Volcano Caldera tron map (the TronCalderaCracks model, flat strips on the floor): embers that
// smoulder, with a slow pulse of heat that leaves the middle and runs out along them. Kept dim: a crack must never read as a
// trail or as the deadly edge; only the last metres before the edge warm up. See-through, unlit, drawn before the trails.
// The palette gives each crack its tone (wide ones orange, thin ones red).
Shader "CarParty/Tron Caldera Cracks"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Palette (the cracks' tones)", 2D) = "white" {}
        [HDR] _Color ("Tint (alpha: opacity)", Color) = (1, 1, 1, 0.9)
        _Glow ("Glow at its hottest", Float) = 0.45
        _Ember ("Glow between pulses (of the hottest)", Range(0, 1)) = 0.5
        _PulseLength ("Pulse to pulse (m)", Float) = 36
        _PulseSpeed ("Pulse speed (m / s)", Float) = 4
        _PulseBend ("Pulse front bent (pulses)", Float) = 1.5
        _Center ("Middle of the floor (world)", Vector) = (0, 0, 0, 0)
        _EdgeRadius ("Edge radius now (m; the map sets it)", Float) = 1000
        _EdgeHeat ("Warmer at the edge", Range(0, 1)) = 0.35
        _EdgeReach ("Edge warmth reaches in (m)", Float) = 8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Center;
                float _Glow, _Ember, _PulseLength, _PulseSpeed, _PulseBend, _EdgeRadius, _EdgeHeat, _EdgeReach;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            #include "TronCalderaShared.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 planFog : TEXCOORD1;     // xy: metres from the middle on the floor, z: fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = input.uv;
                o.planFog = float3(positionWS.xz - _Center.xz, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 plan = input.planFog.xy;
                float r = length(plan);
                half3 tone = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _Color.rgb;

                // the pulse: rings of heat leaving the middle, their front bent by a wide noise so no ring shows
                float between = max(_PulseLength, 1.0);
                float bend = CalderaNoise(plan * 0.03125 + 9.1);
                float phase = r / between + bend * _PulseBend - frac(t * _PulseSpeed / between);
                float wave = 0.5 + 0.5 * cos(phase * 6.2831853);
                half pulse = wave * wave;
                pulse *= pulse;

                // embers: never quite still
                half ember = 0.75 + 0.5 * CalderaNoise(plan * 0.5 + float2(CalderaLoop(t * 0.3), 3.3));
                half heat = _Ember * ember + (1.0 - _Ember) * pulse;
                half atEdge = saturate(1.0 - (_EdgeRadius - r) / max(_EdgeReach, 0.1));
                heat += _EdgeHeat * atEdge * atEdge;

                half3 color = tone * (_Glow * heat);
                color = lerp(color, MixFog(color, input.planFog.z), 0.6);
                return half4(color, _Color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
