// the kill zone round every part of the Tron arena Circuit Board (CircuitMap): a lip on the floor out to where a nose dies and a
// low fence of light round the part's foot. Adds light, drawn after the floor and before the trails.
// The lip: a steady hard line on its outer edge (the death line itself), behind it light that ripples in toward the part and beats.
// The fence: brightest at the floor, fading up, with dashes marching round.
// UV x: round the part in dashes (whole dashes all the way round, so the march has no seam), y: 0 the lip's outer edge, 1 the
// part's foot, 2 the fence's top; z: the part's own phase (0..1), so the parts never beat in step. _Color is set by the map.
Shader "CarParty/Tron Circuit Skirt"
{
    Properties
    {
        _Color ("Colour", Color) = (0.2, 0.9, 1, 1)
        _Glow ("Glow", Float) = 1
        _Beat ("Beat (rad/s)", Float) = 2.6
        _BeatDepth ("Beat depth", Range(0, 1)) = 0.45
        _Draw ("Ripples in (per s)", Float) = 0.7
        _March ("Dash march (dashes / s)", Float) = 0.8
        _EdgeLine ("Death line width (of the lip)", Range(0.02, 0.5)) = 0.14
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Glow, _Beat, _BeatDepth, _Draw, _March, _EdgeLine;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvFog : TEXCOORD0;       // xyz: round, across, phase; w: fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uvFog = float4(input.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float round_ = i.uvFog.x, across = i.uvFog.y, phase = i.uvFog.z;
                float t = _Time.y;
                float beat = 1.0 - _BeatDepth * (0.5 + 0.5 * sin(t * _Beat + phase * 6.2832));
                float glow;
                if (across < 1.0)
                {
                    float edge = 1.0 - smoothstep(_EdgeLine * 0.6, _EdgeLine, across);
                    float ripple = frac(across * 1.5 - t * _Draw + phase);
                    ripple = smoothstep(0.55, 1.0, ripple);
                    float fill = (0.1 + 0.3 * across * across + 0.35 * ripple) * beat;
                    glow = max(edge, fill);
                }
                else
                {
                    float up = saturate(across - 1.0);
                    float dash = frac(round_ - t * _March + phase);
                    dash = smoothstep(0.0, 0.08, dash) * (1.0 - smoothstep(0.5, 0.58, dash));
                    float rise = (1.0 - up) * (1.0 - up);
                    glow = rise * (0.4 + 0.45 * dash) * beat + (1.0 - smoothstep(0.0, 0.2, up)) * 0.35;
                }
                half3 rgb = _Color.rgb * (_Glow * glow * saturate(ComputeFogIntensity(i.uvFog.w)));
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
