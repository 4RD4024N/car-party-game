// A mark on the ground that says "here" (the chaos drone's aim and the warning under what it dropped), drawn on a flat disc
// (a cylinder: 1 across in its own space). A bright rim, broken into turning dashes when _Dashes is set, a faint floor that
// is heavier towards the rim, rings pulsing inwards, four ticks like a gun sight (_Ticks), and a disc that grows from the
// middle to the rim as _Fill goes 0 -> 1: the warning fills up as the thing falls, and is full when it lands.
// _Path 1: the same warning as a lane (a flat box, _Size its width and length in metres, +Z the way the thing will come
// through): lines down both sides, arrowheads running along it, and it fills from the near end to the far.
Shader "CarParty/Fx Marker"
{
    Properties
    {
        [HDR] _Color ("Color (a: floor cover)", Color) = (1, 0.2, 0.1, 0.4)
        _Fill ("Fill 0..1", Range(0, 1)) = 0
        _Dashes ("Rim dashes (0: solid)", Float) = 0
        _Spin ("Dash turns per second", Float) = 0.1
        _Pulse ("Pulse rings per second (0: none)", Float) = 0.8
        _Ticks ("Sight ticks", Range(0, 1)) = 0
        _Path ("A lane, not a disc", Range(0, 1)) = 0
        _Size ("Lane width, length (m)", Vector) = (4, 20, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Size;
                float _Fill, _Dashes, _Spin, _Pulse, _Ticks, _Path;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 place : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.place = input.positionOS.xz * 2.0;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.place);
                float turn = atan2(i.place.y, i.place.x) / 6.2832 + 0.5;
                // lines keep their sharpness at any size and distance
                float px = max(fwidth(r), 1e-4);

                if (_Path > 0.5)
                {
                    float along01 = i.place.y * 0.5 + 0.5;
                    float2 metres = float2(i.place.x * _Size.x * 0.5, along01 * _Size.y);
                    float alongPx = max(fwidth(along01), 1e-4);
                    float toSide = (1.0 - abs(i.place.x)) * _Size.x * 0.5;
                    float sidePx = max(fwidth(toSide), 1e-4);
                    float sides = 1.0 - smoothstep(0.14 - sidePx, 0.14 + sidePx, toSide);
                    // arrowheads: pointing the way it comes, running that way
                    float gap = max(_Size.x * 0.9, 1.6);
                    float arrow = frac((metres.y + abs(metres.x) * 0.75) / gap - _Time.y * _Spin);
                    float head = smoothstep(0.0, 0.06, arrow) * (1.0 - smoothstep(0.3, 0.36, arrow));
                    float done = (1.0 - smoothstep(_Fill - alongPx, _Fill + alongPx, along01)) * step(0.001, _Fill);
                    float edge = exp(-pow((along01 - _Fill) / max(alongPx * 2.0, 0.004), 2.0)) * step(0.001, _Fill);
                    float marks = saturate(sides + edge);
                    half laneAlpha = saturate(_Color.a * (0.35 + head * 0.7 + done * 0.7) + marks * 0.92);
                    return half4(_Color.rgb * (1.0 + marks * 1.6 + head * 0.4), laneAlpha);
                }

                float rim = smoothstep(0.9 - px, 0.9 + px, r) * (1.0 - smoothstep(0.985 - px, 0.985 + px, r));
                if (_Dashes > 0.5)
                {
                    float dash = frac(turn * _Dashes + _Time.y * _Spin * _Dashes);
                    rim *= smoothstep(0.0, 0.06, dash) * (1.0 - smoothstep(0.6, 0.66, dash));
                }

                // gun-sight ticks reaching in from the rim at the four quarters
                float quarter = abs(frac(turn * 4.0) - 0.5) * 2.0;
                float tick = _Ticks * smoothstep(0.93, 0.96, quarter) * smoothstep(0.62, 0.66, r) * (1.0 - smoothstep(0.88, 0.9, r));

                float inside = 1.0 - smoothstep(0.985 - px, 0.985 + px, r);
                float floor01 = (0.3 + 0.7 * r * r) * inside;
                float wave = _Pulse == 0.0 ? 0.0 : pow(0.5 + 0.5 * sin((r * 2.5 + _Time.y * _Pulse) * 6.2832), 8.0) * r * inside;

                // the filling disc and the line at its edge
                float filled = (1.0 - smoothstep(_Fill - px, _Fill + px, r)) * step(0.001, _Fill);
                float front = exp(-pow((r - _Fill) / max(px * 2.0, 0.012), 2.0)) * step(0.001, _Fill) * inside;

                float lines = saturate(rim + tick + front);
                half alpha = saturate(_Color.a * (floor01 + wave * 0.9 + filled * 0.8) + lines * 0.92);
                half3 rgb = _Color.rgb * (1.0 + lines * 1.6 + wave * 0.5);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
