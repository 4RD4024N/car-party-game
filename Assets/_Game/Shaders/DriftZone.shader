// the drift mode's double-points zones (Fx.DriftZoneMark): paint on the road along the outside of a bend. Everything is drawn
// from UV0 in metres (across from the inner edge, along the way the cars go), so it bends with the road: a solid outer line,
// a dashed inner one, arrows running ahead and "2X" lettered as on a road. z 1 is the low band of light on the outer edge
Shader "CarParty/Drift Zone"
{
    Properties
    {
        [MainColor] _Paint ("Paint", Color) = (1, 0.66, 0.08, 1)
        _Letter ("Lettering", Color) = (1, 0.98, 0.92, 1)
        [HDR] _Hot ("Slid over", Color) = (1, 0.6, 0.03, 1)
        _Glow ("Own light, calm", Range(0, 1)) = 0.3
        _Light ("Band of light", Range(0, 2)) = 1
    }

    SubShader
    {
        // under the tyre marks and smoke, which are drawn with the transparents
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Paint, _Letter, _Hot;
                float4 _Size;   // depth, length, side (1: outside is on the right)
                float4 _State;  // how far the arrows have run (m), heat, flash
                float4 _Lit;    // slid from, to (m), how lit
                float _Glow, _Light;
            CBUFFER_END

            #define RACE_HARD
            #include "RaceShared.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionFog : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionFog.xyz = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionFog.xyz);
                o.positionFog.w = ComputeFogFactor(o.positionCS.z);
                o.uv = input.uv;
                return o;
            }

            float Segment(float2 p, float2 a, float2 b)
            {
                float2 d = b - a;
                return length(p - a - d * saturate(dot(p - a, d) / dot(d, d)));
            }

            // "2X" 3 high about its middle: distance to the strokes' middle line
            float TwoX(float2 p)
            {
                float2 two = p - float2(-1.05, 0);
                // the 2: a bow over the top, a slant down to the foot, the foot
                float2 bow = two - float2(0, 0.72);
                float a = atan2(bow.y, bow.x);
                float d = a > -0.6 || a < -3.1 ? abs(length(bow) - 0.7) : min(length(bow - 0.7 * float2(cos(-0.6), sin(-0.6))), length(bow + float2(0.7, 0)));
                d = min(d, Segment(two, 0.7 * float2(cos(-0.6), sin(-0.6)) + float2(0, 0.72), float2(-0.72, -1.4)));
                d = min(d, Segment(two, float2(-0.72, -1.4), float2(0.74, -1.4)));
                float2 cross2 = p - float2(1.05, 0);
                cross2.x = abs(cross2.x);
                return min(d, Segment(cross2, float2(0, 0), float2(0.72, 1.4 * sign(cross2.y + 1e-5))));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float depth = _Size.x, len = _Size.y;
                float x = input.uv.x, y = input.uv.y;
                float heat = _State.y, flash = _State.z;
                float slid = saturate((y - _Lit.x) / 0.8 + 1.0) * saturate((_Lit.y - y) / 0.8 + 1.0) * _Lit.z;
                float hot = saturate(max(slid, heat * 0.35) + flash);
                half3 tint = lerp(_Paint.rgb, _Hot.rgb, hot);

                if (input.uv.z > 0.5)
                {
                    // light standing on the outer edge: strongest at its foot, in at the ends
                    float up = 1.0 - input.uv.w;
                    float ends = saturate(y / 4.0) * saturate((len - y) / 4.0);
                    // a solid foot: the amber line that shows the bend from far off, in daylight too
                    float foot = RaceBox(input.uv.w, -1.0, 0.2, fwidth(input.uv.w)) * ends;
                    half3 light = tint * (up * up * 0.6 * ends + foot * 0.55) * _Light * (0.8 + 1.2 * hot);
                    return half4(MixFogColor(light, half3(0, 0, 0), input.positionFog.w), foot * 0.8);
                }

                float wx = max(fwidth(x), 1e-4), wy = max(fwidth(y), 1e-4);
                float out01 = x / depth;

                // lines: solid outside, dashed inside, one where the zone begins and ends
                float outer = RaceBox(x, depth - 0.42, depth + 1.0, wx);
                float dash = lerp(0.6, RaceStripe(y / 2.4, wy / 2.4) , RaceKeep(wy, 1.2));
                float inner = RaceBox(x, 0.0, 0.24, wx) * dash;
                float gates = saturate(RaceBox(y, 0.0, 0.42, wy) + RaceBox(y, len - 0.42, len, wy));
                float lines1 = saturate(outer + inner + gates);

                // lettering, stretched along the road as it is read from low behind
                float middle = depth * 0.5 - 0.05;
                float right = (x - middle) * _Size.z;
                float scale = depth / 5.4;
                float first = 5.2, second = len * 0.5 + 3.2;
                float at = len > 27.0 && y > first + 5.0 ? second : first;
                float2 letter = float2(right / scale, (y - at) / (1.75 * scale));
                float ink = TwoX(letter);
                float wi = max(fwidth(right / scale), fwidth(y) / (1.75 * scale));
                float text = saturate((0.27 - ink) / max(wi, 1e-4) + 0.5);
                float room = saturate((abs(y - at) - 3.1 * scale) / 0.6);

                // arrows, their points the way the cars go
                const float Period = 3.2, Slant = 0.62;
                float c = abs(x - middle);
                float run = (y + c * Slant - _State.x) / Period;
                float arrow = lerp(0.5, RaceStripe(run, (wy + wx * Slant) / Period), RaceKeep(wy, Period * 0.5));
                arrow *= RaceBox(c, -1.0, depth * 0.5 - 0.95, wx) * room * RaceBox(y, 1.1, len - 1.1, wy);

                // a wash over the road, deeper towards the barrier: where the points are
                float wash = lerp(0.08, 0.26, out01 * out01) + 0.3 * hot;
                float worn = 0.86 + 0.14 * MapNoise(input.positionFog.xz * 2.3);
                float paint = max(wash, max(lines1 * 0.95, arrow * (0.62 + 0.2 * out01 + 0.18 * hot))) * worn;

                // where it was slid over the arrows turn white hot on gold
                half3 albedo = lerp(tint, _Letter.rgb, max(text, arrow * hot * 0.55));
                float alpha = saturate(max(paint, text * 0.96));
                half3 colour = RaceLit(input.positionFog.xyz, input.positionCS, input.positionFog.w, normalize(input.normalWS), albedo, 0, 0.35, 1) * alpha;
                colour += MixFogColor(albedo * alpha * (_Glow + hot * 0.45), half3(0, 0, 0), input.positionFog.w);
                return half4(colour, alpha * (1.0 - 0.25 * hot));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
