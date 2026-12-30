// every window of the burning city in one paint (Lava_Window): a room behind the glass, dark, lit or on fire, with curtains, a frame and the red sky and
// the lava under it mirrored in the pane
// from city.py: UV1 metres from the window's middle; vertex red and green: which window, blue: 0 dark, 0.5 lit, 1 on fire
Shader "CarParty/Lava Window"
{
    Properties
    {
        _Warm ("Lamp light", Color) = (1, 0.66, 0.32, 1)
        _Cool ("Office light", Color) = (0.72, 0.88, 1, 1)
        _Lamp ("Lit rooms", Float) = 0.85
        _Frame ("Frames", Color) = (0.1, 0.095, 0.1, 1)
        _Sky ("Sky in the glass", Color) = (0.2, 0.11, 0.17, 1)
        [HDR] _Below ("Lava in the glass", Color) = (0.75, 0.17, 0.03, 1)
        _FogBlend ("Fog over the light", Range(0, 1)) = 0.75
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Warm, _Cool, _Frame, _Sky, _Below;
            float _Lamp, _FogBlend;
        CBUFFER_END

        #define CALDERA_DEPTH_PASSES
        #include "TronCalderaShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 run : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 normalFog : TEXCOORD1;
                float4 window : TEXCOORD2;      // xy: m from its middle, zw: half its size
                half3 which : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalFog = float4(TransformObjectToWorldNormal(input.normalOS), ComputeFogFactor(o.positionCS.z));
                // its corners are its size
                o.window = float4(input.run, max(abs(input.run), 0.01));
                o.which = input.color.rgb;
                return o;
            }

            // fire filling the room, tongues rising past the glass
            half3 Blaze(float2 at, float2 open, half key)
            {
                float climb = CalderaLoop(_Time.y * 2.0), up = at.y / open.y * 0.5 + 0.5;
                half broad = CalderaNoise(float2(at.x * 0.9 + key * 90.0, at.y * 0.5 - climb));
                half small = CalderaNoise(float2(at.x * 2.2 + key * 50.0, at.y * 1.25 - climb * 1.5));
                half heat = saturate(1.15 - up * 0.95 + (broad * 0.65 + small * 0.35 - 0.5) * 1.5);
                half3 c = lerp(half3(0.2, 0.022, 0.006), half3(1.1, 0.24, 0.02), smoothstep(0.1, 0.45, heat));
                return lerp(c, half3(1.75, 0.95, 0.24), smoothstep(0.6, 0.95, heat));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS, n = normalize(input.normalFog.xyz), view = GetWorldSpaceNormalizeViewDir(p);
                float3 along = normalize(cross(n, float3(0, 1, 0)) + float3(1e-4, 0, 0));
                float2 at = input.window.xy, open = input.window.zw;
                float2 span = fwidth(at);
                float pixel = max(span.x, span.y);
                half close = saturate(1.6 - pixel * 5.0);
                half key = frac(input.which.r * 7.31 + input.which.g * 3.17), other = input.which.g;
                half burning = step(0.75, input.which.b), lit = step(0.25, input.which.b) * (1.0 - burning);

                half3 lamp = lerp(_Warm.rgb, _Cool.rgb, step(0.74, key)) * lerp(0.55, 1.1, other) * _Lamp;
                // the fires outside, on a dark room's ceiling
                half flicker = 0.75 + 0.25 * sin(_Time.y * (5.0 + key * 4.0) + key * 40.0) * sin(_Time.y * 2.3 + other * 20.0);
                half3 light = lerp(half3(0.05, 0.022, 0.018) * flicker, lamp, lit);
                half3 seen = light * 0.55;

                [branch] if (burning > 0.5) seen = Blaze(at, open, key);
                else [branch] if (close > 0.0)
                {
                    // the room: x along the wall, y up, z in; the ray ends on one of its five sides
                    float3 ray = float3(-dot(view, along), -view.y, max(dot(view, n), 0.05));
                    ray.xy += step(abs(ray.xy), 1e-4) * 1e-3;
                    float2 low = float2(-open.x - 0.5, -open.y - 0.75), high = float2(open.x + 0.5, open.y + 0.35);
                    const float deep = 4.2;
                    float2 side = (lerp(low, high, step(0.0, ray.xy)) - at) / ray.xy;
                    float back = deep / ray.z, end = min(back, min(side.x, side.y));
                    float3 hit = float3(at, 0) + ray * end;
                    half3 wall = lerp(half3(0.8, 0.72, 0.6), half3(0.55, 0.66, 0.7), step(0.5, other));
                    // sides darker than the back, a floor of boards, a bright ceiling
                    half3 paint = end == side.y ? (ray.y > 0.0 ? half3(0.95, 0.93, 0.88) : half3(0.34, 0.2, 0.12)) : end == side.x ? wall * 0.72 : wall;
                    // a door, or shelves
                    half stands = end == back ? step(abs(hit.x - (key - 0.5) * open.x), 0.5) * step(hit.y, low.y + 2.1) : 0.0;
                    paint = lerp(paint, half3(0.2, 0.13, 0.1), stands);
                    // furniture halfway in
                    float half_ = deep * 0.5 / ray.z;
                    float3 mid = float3(at, 0) + ray * half_;
                    float tall = low.y + 0.5 + 0.8 * CalderaHash(floor(float2(mid.x * 0.9 + 50.0, key * 60.0)));
                    if (half_ < end && mid.y < tall) { paint = half3(0.17, 0.12, 0.13); hit = mid; }
                    float away = length(hit - float3((low.x + high.x) * 0.5, high.y, deep * 0.45));
                    half bulb = 1.0 - smoothstep(0.18, 0.3, away);
                    half3 room = light * (paint * (1.35 / (1.0 + away * away * 0.16)) + bulb * 1.6 * lit);
                    // drawn curtains in some, a blind partway down in others
                    float aside = abs(at.x) / open.x, down = at.y / open.y;
                    half cloth = other < 0.3 ? step(0.52 + key * 0.3, aside) : other > 0.72 ? step(0.75 - key * 1.1, down) : 0.0;
                    half fold = other < 0.3 ? 0.8 + 0.2 * sin(at.x * 26.0) * saturate(1.0 - pixel * 12.0) : 0.85 + 0.15 * step(0.3, frac(at.y * 5.0)) * saturate(1.0 - pixel * 9.0);
                    room = lerp(room, light * lerp(half3(0.75, 0.6, 0.45), half3(0.7, 0.32, 0.24), step(0.5, key)) * 0.62 * fold, cloth);
                    seen = lerp(seen, room, close);
                }

                // the pane: the sky above, the lava's glow below, more of it seen aslant
                half slant = 0.06 + 0.94 * pow(1.0 - saturate(dot(view, n)), 5.0);
                float3 bounce = reflect(-view, n + along * (key - 0.5) * 0.04);
                half3 mirrored = lerp(_Below.rgb, _Sky.rgb, smoothstep(-0.22, 0.18, bounce.y)) + _MainLightColor.rgb * pow(saturate(dot(bounce, _MainLightPosition.xyz)), 260.0) * 2.0;
                half3 colour = seen * (1.0 - slant) + mirrored * slant * (1.0 - 0.7 * burning) + _Sky.rgb * 0.06;

                // frame and one bar, two in a broad window; a window with no size of its own (a lamp's glass) has none
                float bars = open.x > 1.3 ? 3.0 : 2.0;
                float share = (at.x / open.x * 0.5 + 0.5) * bars;
                float2 off = float2(abs(share - round(share)) * 2.0 * open.x / bars, open.y - abs(at.y));
                half frame = (1.0 - smoothstep(0.07, 0.07 + max(pixel, 0.01), min(off.x, off.y))) * step(0.1, open.x) * saturate(1.5 - pixel * 6.0);
                half3 wood = _Frame.rgb * (SampleSH(n) + _MainLightColor.rgb * saturate(dot(n, _MainLightPosition.xyz)) * 0.5);
                colour = lerp(colour, wood, frame);
                colour = lerp(colour, MixFog(colour, input.normalFog.w), _FogBlend);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
