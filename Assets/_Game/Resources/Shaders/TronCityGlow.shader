// what shines in Neon City (TronMode.Map.NeonCity.cs): the skyline's windows, signs, neon tubes, beacons and traffic, and the
// obstacles' lights, kill line and the deadly ground inside it. Unlit palette colour, each face alive in its own way, far ones
// sinking into the haze. The model says what a face is (ArtSource/Maps/_build/TronCity.py):
// UV1 = the face's own 0..1 (u along it, v up a wall or outward on the ground), UV2 = its size in metres,
// UV3 = (kind + half a random number, another random number); kind: 0 plain, 1 window, 2 lit floor, 3 sign, 4 tube, 5 beacon,
// 6 traffic, 7 kill line, 8 deadly ground. A model without them shines plainly.
Shader "CarParty/Tron City Glow"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        _Glow ("Brightness", Float) = 1.1
        _Dark ("Windows dark at a time", Range(0, 1)) = 0.14
        _Switch ("Seconds between a window's changes", Float) = 9
        _Failing ("Windows with a failing lamp", Range(0, 0.3)) = 0.03
        _SignPulse ("Sign pulse and sweep", Range(0, 1)) = 0.5
        _SignSpeed ("Sign sweep speed", Float) = 0.12
        _Scan ("Sign scanlines", Range(0, 1)) = 0.35
        [HDR] _KillColor ("Kill line", Color) = (1.2, 0.26, 1, 1)
        _KillPulse ("Kill line pulse", Range(0, 1)) = 0.5
        _KillSpeed ("Kill line pulse speed", Float) = 3
        _HazeColor ("Haze", Color) = (0.09, 0.05, 0.155, 1)
        _HazeFrom ("Haze from (m)", Float) = 110
        _HazeTo ("Haze full by (m)", Float) = 460
        _Haze ("Haze at its thickest", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _KillColor, _HazeColor;
            float _Glow, _Dark, _Switch, _Failing, _SignPulse, _SignSpeed, _Scan, _KillPulse, _KillSpeed, _HazeFrom, _HazeTo, _Haze;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "Assets/_Game/Shaders/MapShared.hlsl"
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
                float2 uv : TEXCOORD0;
                float2 own : TEXCOORD1;
                float2 size : TEXCOORD2;
                float2 tag : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvOwn : TEXCOORD0;       // xy palette, zw the face's own 0..1
                float4 sizeFog : TEXCOORD1;     // xy the face's size (m), z fog, w kind
                float4 around : TEXCOORD2;      // xyz from the model's origin (world, m), w metres from the eye
                float2 chance : TEXCOORD3;      // the face's two random numbers
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uvOwn = float4(TRANSFORM_TEX(input.uv, _BaseMap), input.own);
                o.sizeFog = float4(input.size, ComputeFogFactor(o.positionCS.z), floor(input.tag.x));
                o.around = float4(positionWS - TransformObjectToWorld(float3(0.0, 0.0, 0.0)), distance(positionWS, _WorldSpaceCameraPos));
                o.chance = float2(input.tag.y, frac(input.tag.x) * 2.0);
                return o;
            }

            // a pane or a lit floor (strip 1), split into the windows it stands for; each goes on and off by its own clock
            float Windows(float2 own, float2 size, float2 rnd, float px, float t, float strip)
            {
                float count = max(1.0, round(lerp((size.x + 1.4) / 3.6, size.x / 2.6, strip)));
                float x = own.x * count;
                float pane = floor(x), fx = frac(x);
                float2 key = float2(rnd.x * 255.0 + pane * 13.0, rnd.y * 255.0 + pane * 7.0);
                float a = MapHash21(key), b = MapHash21(key.yx + 3.7);

                float s = t / max(_Switch, 0.1) + a * 31.0;
                float slot = floor(s);
                float isOn = step(_Dark, MapHash21(float2(a * 97.0 + slot, b * 61.0)));
                float wasOn = step(_Dark, MapHash21(float2(a * 97.0 + slot - 1.0, b * 61.0)));
                float shine = lerp(wasOn, isOn, smoothstep(0.0, 0.03, frac(s)));

                // a failing lamp here and there
                float tick = floor(t * 13.0);
                tick -= 251.0 * floor(tick / 251.0);
                shine *= lerp(1.0, 0.25 + 0.75 * step(0.35, MapHash21(float2(tick, a * 53.0))), step(b, _Failing));

                // near to: the frame between neighbours, a blind drawn part of the way down
                float fine = saturate(1.0 - px * 5.0);
                float frame = smoothstep(0.0, 0.04, fx) * (1.0 - smoothstep(0.96, 1.0, fx));
                frame = lerp(1.0, frame, fine * step(1.5, count));
                float blind = saturate((b - 0.55) * 1.6);
                float shade = lerp(1.0, 0.45, step(1.0 - blind, own.y) * step(0.001, blind) * fine);
                return lerp(0.04, (0.75 + 0.5 * a) * shade, shine) * frame;
            }

            // a sign: a lit box with a brighter rim, scanlines across it and light sweeping slowly over it
            float SignFace(float2 own, float2 m, float2 size, float2 rnd, float px, float t)
            {
                float2 side = min(m, size - m);
                float rimWidth = clamp(min(size.x, size.y) * 0.08, 0.12, 0.9);
                float rim = (1.0 - smoothstep(rimWidth * 0.6, rimWidth, min(side.x, side.y))) * saturate(1.5 - px / rimWidth);
                // a line every 0.7 m; their average where they are too fine to see
                float scan = lerp(0.5, smoothstep(0.2, 0.6, 0.5 + 0.5 * sin(m.y * 8.976)), saturate(1.0 - px * 4.0));
                float along = lerp(own.x, own.y, step(0.5, rnd.x));
                float sweep = 0.5 + 0.5 * sin(6.2832 * (along * 0.75 - t * _SignSpeed * (0.6 + rnd.y) + rnd.y * 7.0));
                sweep *= sweep * sweep;
                float breathe = 0.5 + 0.5 * sin(t * (0.5 + rnd.y) + rnd.x * 40.0);
                float inner = (0.62 + _SignPulse * (0.5 * sweep + 0.25 * breathe - 0.2)) * (1.0 - _Scan * (1.0 - scan));
                return lerp(inner, 1.45, rim);
            }

            // a neon tube up a corner or along a roof: brightest down its middle, a slow pulse running along it
            float Tube(float2 own, float2 m, float2 size, float2 rnd, float t)
            {
                float wide = step(size.y, size.x);
                float along = lerp(m.y, m.x, wide), across = lerp(own.x, own.y, wide);
                float pulse = 0.5 + 0.5 * sin(along * 0.12 - t * 1.3 + rnd.x * 6.2832);
                float core = 1.0 - abs(across * 2.0 - 1.0);
                return (0.7 + 0.5 * pulse * pulse) * (0.7 + 0.6 * smoothstep(0.0, 1.0, core));
            }

            // a stream of lights in a street far below: gaps running along it, tail lights the other way
            float Traffic(half3 base, float2 m, float2 size, float2 rnd, float t)
            {
                float along = lerp(m.y, m.x, step(size.y, size.x));
                float way = base.r > base.g * 2.0 ? -1.0 : 1.0;
                float cars = frac(along / 9.0 - t * 1.4 * way + rnd.y);
                return 0.35 + 0.9 * smoothstep(0.5, 0.6, cars) * (1.0 - smoothstep(0.85, 1.0, cars));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvOwn.xy).rgb;
                float kind = round(i.sizeFog.w);
                float2 own = i.uvOwn.zw;
                float2 size = max(i.sizeFog.xy, 0.01);
                float2 m = own * size;
                // metres a pixel covers: fine detail goes where it would only shimmer
                float px = max(fwidth(m.x), fwidth(m.y));
                float2 rnd = i.chance;
                float t = _Time.y;
                float beat = 0.5 + 0.5 * sin(t * _KillSpeed);

                half3 colour = base * _Glow;
                if (kind < 0.5)
                {
                    // plain
                }
                else if (kind < 2.5)
                {
                    colour *= Windows(own, size, rnd, px, t, kind - 1.0);
                }
                else if (kind < 3.5)
                {
                    colour *= SignFace(own, m, size, rnd, px, t);
                }
                else if (kind < 4.5)
                {
                    colour *= Tube(own, m, size, rnd, t);
                }
                else if (kind < 5.5)
                {
                    // a red lamp on a mast, blinking
                    colour *= 0.3 + 2.0 * smoothstep(0.55, 0.9, sin(t * 2.2 + rnd.x * 6.2832));
                }
                else if (kind < 6.5)
                {
                    colour *= Traffic(base, m, size, rnd, t);
                }
                else if (kind < 7.5)
                {
                    // the kill line beats, and a brighter stretch runs round the obstacle
                    float chase = 0.5 + 0.5 * sin(atan2(i.around.z, i.around.x) * 2.0 - t * _KillSpeed * 0.7);
                    chase *= chase;
                    chase *= chase;
                    colour = _KillColor.rgb * (0.75 + _KillPulse * (0.5 * beat + 0.7 * chase));
                }
                else
                {
                    // the deadly ground inside the line: dark by the wall, hazard stripes, waves running out to the line
                    float stripes = frac((i.around.x + i.around.z) * 1.4 - t * 0.3);
                    stripes = smoothstep(0.45, 0.5, stripes) * (1.0 - smoothstep(0.95, 1.0, stripes));
                    stripes = lerp(0.5, stripes, saturate(1.0 - px * 4.0));
                    float wave = 0.5 + 0.5 * sin(own.y * 7.0 - t * _KillSpeed * 1.5);
                    float ground = own.y * own.y * 0.32 + stripes * (0.08 + 0.1 * own.y) + wave * own.y * 0.2 * _KillPulse;
                    colour = _KillColor.rgb * (ground * (0.8 + 0.4 * _KillPulse * beat));
                }

                // far towers and the streets below sink into the haze
                float haze = _Haze * max(smoothstep(_HazeFrom, _HazeTo, i.around.w), saturate(-i.around.y / 150.0));
                colour = lerp(colour, _HazeColor.rgb, haze);
                colour = MixFog(colour, i.sizeFog.z);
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
