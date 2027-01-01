// what shines flat in the light trails' arenas, drawn on a face whose u is its number (whole part) and the way across it (rest), v the way up:
// signs without a word on them (moving shapes on a screen of lamps), shop windows, a stand full of people (u and v in seats), solar cells
Shader "CarParty/Tron Sign"
{
    Properties
    {
        [KeywordEnum(Sign, Shop, Crowd, Solar)] _Kind ("Kind", Float) = 0
        _Glow ("Brightness", Float) = 1.6
        [HDR] _ColorA ("Colour 1", Color) = (1, 0.12, 0.6, 1)
        [HDR] _ColorB ("Colour 2", Color) = (0.05, 0.75, 1, 1)
        [HDR] _ColorC ("Colour 3", Color) = (1, 0.6, 0.12, 1)
        [HDR] _ColorD ("Colour 4", Color) = (0.45, 0.2, 1, 1)
        _Dots ("Lamps across a screen", Float) = 90
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _ColorA, _ColorB, _ColorC, _ColorD;
            float _Glow, _Dots, _Kind;
        CBUFFER_END
        #define CARPARTY_MAP_DEPTH_PASSES
        #include "Assets/_Game/Shaders/MapShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _KIND_SIGN _KIND_SHOP _KIND_CROWD _KIND_SOLAR
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 place : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.place.xyz = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.place.xyz);
                o.place.w = ComputeFogFactor(o.positionCS.z);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            half3 Pick(float h) { return h < 0.3 ? _ColorA.rgb : h < 0.58 ? _ColorB.rgb : h < 0.82 ? _ColorC.rgb : _ColorD.rgb; }

            half3 Sign(float2 uv, float2 wide)
            {
                float id = floor(uv.x);
                float2 q = float2(uv.x - id, uv.y);
                // the next picture comes up every few seconds, each screen in its own time
                float clock = _Time.y * 0.11 + MapHash21(float2(id, 3.0)) * 7.0;
                float turn = floor(clock), fresh = frac(clock);
                float2 h = MapHash22(float2(id, fmod(turn, 53.0)));
                half3 a = Pick(h.x), b = Pick(frac(h.x + 0.37 + 0.2 * h.y));
                float2 pix = floor(q * _Dots) / _Dots;
                float dotty = saturate(1.0 - wide.y * _Dots * 1.5);
                q = lerp(q, pix, dotty);
                float t = _Time.y;
                float kind = floor(h.y * 6.0);
                half3 c;
                if (kind < 1.0)        // a sun going down in bars
                {
                    float r = length((q - float2(0.5, 0.52)) * float2(1.0, 1.25));
                    float sun = smoothstep(0.33, 0.31, r) * step(0.35 * saturate((0.55 - q.y) * 2.4), frac(q.y * 14.0 + t * 0.4));
                    c = lerp(b * 0.16 * (1.0 - q.y), lerp(a, _ColorC.rgb, q.y), sun);
                }
                else if (kind < 2.0)   // rings running out
                {
                    float r = length(q - 0.5);
                    c = a * pow(saturate(sin(r * 34.0 - t * 2.6) * 0.5 + 0.5), 3.0) * saturate(1.2 - r * 1.6) + b * 0.14;
                }
                else if (kind < 3.0)   // slanting stripes
                {
                    float s = frac((q.x + q.y * 0.7) * 3.0 - t * 0.22);
                    c = lerp(a, b * 0.25, smoothstep(0.48, 0.52, s));
                }
                else if (kind < 4.0)   // bars that dance
                {
                    float col = floor(q.x * 11.0);
                    float high = 0.25 + 0.6 * MapNoise(float2(col * 3.1, t * 1.8));
                    c = step(q.y, high) * step(0.18, frac(q.x * 11.0)) * step(0.25, frac(q.y * 16.0)) * lerp(a, b, q.y) + a * 0.05;
                }
                else if (kind < 5.0)   // hills in the moonlight
                {
                    float ridge = 0.32 + 0.22 * MapNoise(float2(q.x * 3.0 + t * 0.15, 1.0)), back = 0.5 + 0.2 * MapNoise(float2(q.x * 4.0 + t * 0.07, 9.0));
                    float moon = smoothstep(0.13, 0.12, length((q - float2(0.7, 0.78)) * float2(1.0, 1.2)));
                    c = q.y < ridge ? b * 0.9 : q.y < back ? b * 0.35 : a * (0.18 + 0.3 * (1.0 - q.y)) + moon;
                }
                else                   // blocks that change places
                {
                    float2 cell = floor(q * float2(4.0, 6.0));
                    float s = MapHash21(cell + floor(t * 0.7 + MapHash21(cell) * 3.0));
                    c = s < 0.35 ? a : s < 0.55 ? b : s < 0.62 ? half3(1, 1, 1) * 0.8 : a * 0.06;
                }
                float2 lamp = frac(uv * float2(_Dots, _Dots)) - 0.5;
                c *= lerp(1.0, 1.7 * smoothstep(0.5, 0.2, length(lamp)), dotty);
                c *= smoothstep(0.0, 0.03, fresh) * smoothstep(1.0, 0.985, fresh);
                float2 rim = min(frac(uv.x), 1.0 - frac(uv.x)) * float2(1, 0) + min(uv.y, 1.0 - uv.y) * float2(0, 1);
                return c * smoothstep(0.0, 0.03, min(rim.x, rim.y)) * _Glow;
            }

            float ToFrame(float x, float every) { return (0.5 - abs(frac(x * every) - 0.5)) / every; }

            half3 Shop(float2 uv)
            {
                float id = floor(uv.x);
                float2 q = float2(frac(uv.x), uv.y);
                float2 h = MapHash22(float2(id, 11.0));
                half3 light = lerp(half3(1.0, 0.74, 0.46), h.y < 0.5 ? half3(0.75, 0.92, 1.0) : Pick(h.x) + 0.25, step(0.45, h.x));
                // ceiling lamps, shelves with things on them, a counter, the frame of the window
                float back = 0.35 + 0.5 * smoothstep(0.2, 1.0, q.y);
                float lampRow = smoothstep(0.06, 0.02, abs(q.y - 0.92)) * step(0.3, frac(q.x * 7.0));
                float shelf = frac(q.y * 5.0);
                float2 cell = float2(floor(q.x * 24.0), floor(q.y * 5.0));
                float thing = step(shelf, 0.25 + 0.6 * MapHash21(cell + id * 3.0)) * step(0.14, frac(q.x * 24.0)) * step(q.y, 0.8) * step(0.2, q.y) * step(0.35, MapHash21(float2(floor(q.x * 3.0), id)));
                half3 goods = lerp(light, Pick(MapHash21(cell + 5.0 + id)), 0.6) * (0.25 + 0.5 * MapHash21(cell + 9.0));
                half3 c = lerp(light * back * 0.75, goods, thing) + light * lampRow * 1.6;
                c *= 1.0 - 0.75 * step(q.y, 0.2) * step(0.5, frac(q.x * 1.5 + h.y));
                float frame = min(ToFrame(q.x, 4.0), min(q.y, 1.0 - q.y) * 1.2);
                return c * smoothstep(0.008, 0.016, frame) * _Glow * step(0.12, h.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float2 uv = input.uv, wide = fwidth(uv);
                half3 colour;
                #if defined(_KIND_CROWD)
                    // seats in rows; most are taken: a head and shoulders each, some hold up a light, a wave goes round
                    float2 cell = floor(uv), f = frac(uv);
                    float far = saturate(max(wide.x, wide.y) * 1.4 - 0.3);
                    float2 h = MapHash22(cell);
                    float bob = 0.1 * abs(sin(_Time.y * (1.5 + h.x * 2.0) + h.y * 20.0));
                    float body = smoothstep(0.36, 0.3, length((f - float2(0.5, 0.2)) * float2(1.0, 0.85)));
                    float head = smoothstep(0.18, 0.14, length(f - float2(0.5, 0.62 + bob)));
                    half3 shirt = lerp(half3(0.12, 0.13, 0.2), Pick(h.x) * 0.5 + 0.08, step(0.35, h.y));
                    half3 person = lerp(half3(0.02, 0.022, 0.035), shirt, body);
                    person = lerp(person, half3(0.42, 0.28, 0.2), head) * step(0.14, h.x);
                    person = lerp(person, half3(0.1, 0.085, 0.11), far);
                    half3 light = SampleSH(n) + 0.22 + 0.5 * pow(saturate(sin(uv.x * 0.02 - _Time.y * 0.7) * 0.5 + 0.5), 8.0);
                    colour = person * light * 1.6;
                    float2 g = MapHash22(cell + 77.0);
                    float held = step(0.93, g.x) * (0.5 + 0.5 * sin(_Time.y * (1.0 + g.y * 2.0) + g.y * 30.0));
                    colour += lerp(half3(0.8, 0.9, 1.0), Pick(g.y), 0.6) * held * lerp(smoothstep(0.16, 0.05, length(f - float2(0.72, 0.8))), 0.05, far) * _Glow;
                #elif defined(_KIND_SHOP)
                    colour = Shop(uv);
                #elif defined(_KIND_SOLAR)
                    float2 cell = floor(uv), f = abs(frac(uv) - 0.5);
                    float3 view = GetWorldSpaceNormalizeViewDir(input.place.xyz);
                    Light sun = GetMainLight();
                    float gap = smoothstep(0.455, 0.475, max(f.x, f.y)) * saturate(1.3 - wide.x * 4.0);
                    half3 base = lerp(half3(0.018, 0.035, 0.12), half3(0.03, 0.06, 0.2), MapHash21(cell)) * (1.0 - gap) + gap * 0.28;
                    float face = dot(n, sun.direction);
                    // thin cells: the sun behind them shows through, warm
                    half3 half_ = pow(saturate(dot(normalize(sun.direction + view), n)), 60.0) * sun.color * 1.6;
                    colour = base * (SampleSH(n) + sun.color * (saturate(face) + 0.15)) + half_ + saturate(-face) * sun.color * half3(0.16, 0.07, 0.03) * (1.0 - gap);
                    half fresnel = pow(1.0 - saturate(abs(dot(n, view))), 4.0);
                    colour += SampleSH(reflect(-view, n)) * fresnel * 0.6;
                #else
                    colour = Sign(uv, wide);
                #endif
                colour = MixFog(colour, input.place.w);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
