// the displays in the pit garages (GulfNightKit: GV_Screen): the race order, the circuit with the cars going round it,
// the TV pictures and the car's data, drawn from nothing but the time. UV1's whole part says which (SCREEN_* in
// gulf_venue.py), its fraction and UV1.y where on the display a point is; the display's size comes from how fast those
// change across the face, so one material serves every screen. The picture sits a little behind the glass, with the
// bezel's inside seen past its edge; up close the pixels' stripes show, far off it settles to its average colour
Shader "CarParty/Pit Screen"
{
    Properties
    {
        _Brightness ("Brightness", Range(0, 4)) = 1.5
        _Accent ("Team colour", Color) = (1, 0.42, 0.08, 1)
        _Back ("Background", Color) = (0.025, 0.04, 0.085, 1)
        _Recess ("Picture set back behind the glass (m)", Range(0, 0.05)) = 0.014
        _Pitch ("Pixel pitch (m)", Range(0.0005, 0.01)) = 0.0028
        _Mirror ("Reflection head-on", Range(0, 1)) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Accent, _Back;
            float _Brightness, _Recess, _Pitch, _Mirror;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;          // xy: metres, zw: what and where on the display
                float4 pivotFog : TEXCOORD3;    // xyz: the model's origin (one bay's screens differ from the next's), w: fog
            };

            Varyings Vert(RaceAttributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float4(input.uv, input.uv2);
                o.pivotFog = float4(TransformObjectToWorld(float3(0.0, 0.0, 0.0)), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            // ---- drawing helpers; q is the picture 0..1 (y up), px the size of a screen pixel in those units

            static const uint Digits[10] = { 31599u, 11415u, 29671u, 29647u, 23497u, 31183u, 31215u, 29257u, 31727u, 31695u };

            float Box2(float2 q, float2 lo, float2 hi, float px)
            {
                return RaceBox(q.x, lo.x, hi.x, px) * RaceBox(q.y, lo.y, hi.y, px);
            }

            // a 3x5 digit in the box from `at` (its foot on the left), `size` its height
            float Digit(float2 q, float2 at, float size, uint d, float aspect)
            {
                float2 g = float2((q.x - at.x) * aspect, q.y - at.y) / (size / 5.0);
                if (g.x < 0.0 || g.x >= 3.0 || g.y < 0.0 || g.y >= 5.0) return 0.0;
                uint bit = (uint)floor(g.y) * 3u + (2u - (uint)floor(g.x));
                float on = (float)((Digits[d % 10u] >> bit) & 1u);
                // a hair of gap between the cells, so a lit block reads as a pixel font
                float2 f = frac(g);
                return on * step(0.08, f.x) * step(0.08, f.y);
            }

            float Number(float2 q, float2 at, float size, float value, int places, float aspect)
            {
                float v = 0.0;
                float step3 = size * 0.8 / aspect;
                uint n = (uint)max(value, 0.0);
                for (int i = places - 1; i >= 0; i--)
                {
                    v = max(v, Digit(q, at + float2(i * step3, 0.0), size, n % 10u, aspect));
                    n /= 10u;
                }
                return v;
            }

            // a line of made-up text: letter blocks of varying height with spaces, `len` long
            float Words(float2 q, float2 at, float height, float len, float seed, float px, float aspect)
            {
                float2 r = q - at;
                if (r.x < 0.0 || r.x > len || r.y < 0.0 || r.y > height) return 0.0;
                float lw = height * 0.62 / aspect;
                float i = floor(r.x / lw);
                float h = MapHash21(float2(i, seed));
                float space = step(h, 0.16);
                float tall = lerp(0.72, 1.0, step(0.7, MapHash21(float2(i + 7.1, seed))));
                float letter = RaceBox(frac(r.x / lw), 0.08, 0.86, px / aspect / lw) * RaceBox(r.y, 0.0, height * tall, px);
                return letter * (1.0 - space);
            }

            half3 Hue(float h)
            {
                half3 c = saturate(abs(frac(h + float3(0.0, 2.0, 1.0) / 3.0) * 6.0 - 3.0) - 1.0);
                return lerp(half3(1, 1, 1), c, 0.85h);
            }

            // ---- the pictures

            half3 Frame(float2 q, float aspect, float px, float seed, out float header)
            {
                half3 back = _Back.rgb * lerp(1.5, 0.85, q.y) * (1.0 - 0.35 * length((q - 0.5) * float2(1.0, 0.7)));
                header = RaceBox(q.y, 0.9, 1.1, px);
                back = lerp(back, half3(0.05, 0.07, 0.12), header);
                back = lerp(back, _Accent.rgb, header * RaceBox(q.x, 0.0, 0.012, px));
                back += 0.85 * Words(q, float2(0.03, 0.925), 0.045, 0.22, seed + 3.0, px, aspect);
                // a clock in the corner
                float t = _Time.y + seed * 500.0;
                back += 0.85 * Number(q, float2(0.97 - 0.16 / aspect, 0.925), 0.05, floor(t / 60.0) % 60.0 * 100.0 + floor(t) % 60.0, 4, aspect);
                return back;
            }

            half3 Timing(float2 q, float aspect, float px, float seed)
            {
                float header;
                half3 c = Frame(q, aspect, px, seed, header);
                const float rows = 10.0;
                float rh = 0.86 / rows;
                float row = floor((0.88 - q.y) / rh);
                if (row < 0.0 || row >= rows) return c;
                float y0 = 0.88 - (row + 1.0) * rh;
                float2 r = float2(q.x, q.y - y0);
                // every seven seconds a pair changes places
                float stepNo = floor((_Time.y + seed * 97.0) / 7.0);
                float swap = floor(MapHash21(float2(stepNo, seed)) * (rows - 1.0));
                float who = row == swap ? swap + 1.0 : row == swap + 1.0 ? swap : row;
                float mine = floor(MapHash21(float2(seed, 4.1)) * rows);
                half3 band = row % 2.0 < 0.5 ? half3(0.06, 0.08, 0.14) : half3(0.04, 0.055, 0.1);
                band = lerp(band, _Accent.rgb * 0.45, who == mine ? 1.0 : 0.0);
                float inRow = RaceBox(r.y, rh * 0.08, rh * 0.92, px);
                c = lerp(c, band, inRow);
                float digitH = rh * 0.55;
                float base = rh * 0.22;
                c += 0.9 * Number(q, float2(0.025, y0 + base), digitH, row + 1.0, 2, aspect) * inRow;
                c = lerp(c, Hue(MapHash21(float2(who, seed + 1.7))), Box2(r, float2(0.025 + 1.8 * digitH / aspect, base), float2(0.025 + 2.1 * digitH / aspect, base + digitH), px));
                c += 0.8 * Words(q, float2(0.025 + 2.5 * digitH / aspect, y0 + base), digitH, 0.18 + 0.18 * MapHash21(float2(who, seed)), who + seed * 13.0, px, aspect);
                // the gap to the leader, in tenths, and a sector light: green a best, purple the fastest
                float gap = row * (12.0 + 30.0 * MapHash21(float2(who, 9.0))) + floor(MapHash21(float2(stepNo, who)) * 9.0);
                c += 0.75 * Number(q, float2(0.97 - 3.2 * digitH / aspect, y0 + base), digitH, gap, 4, aspect) * inRow;
                float sector = MapHash21(float2(who, stepNo + 3.0));
                half3 light = sector > 0.8 ? half3(0.7, 0.2, 1.0) : sector > 0.45 ? half3(0.15, 1.0, 0.3) : half3(1.0, 0.8, 0.1);
                c = lerp(c, light, Box2(r, float2(0.97 - 4.4 * digitH / aspect, base), float2(0.97 - 3.6 * digitH / aspect, base + digitH), px));
                return c;
            }

            float2 Circuit(float a, float seed)
            {
                float s = sin(2.0 * a + seed * 6.0) * 0.17 + cos(3.0 * a + seed * 11.0) * 0.1 + sin(5.0 * a + seed) * 0.04;
                return float2(cos(a), sin(a)) * (1.0 + s);
            }

            half3 Map(float2 q, float aspect, float px, float seed)
            {
                float header;
                half3 c = Frame(q, aspect, px, seed, header);
                // a faint grid
                float2 g = q * float2(aspect, 1.0) * 10.0;
                float grid = max(RaceBox(frac(g.x), 0.0, 0.04, px * 10.0 * aspect), RaceBox(frac(g.y), 0.0, 0.04, px * 10.0));
                c += 0.03 * grid * (1.0 - header);
                // the circuit in the middle, as wide as the picture lets it be
                float2 mid = float2(0.42, 0.45);
                float2 scale = float2(0.21 / aspect, 0.21) * min(aspect, 1.5);
                float2 p = (q - mid) / scale;
                float best = 1e5, bestA = 0.0;
                const int seg = 40;
                float2 prev = Circuit(0.0, seed);
                [loop] for (int i = 1; i <= seg; i++)
                {
                    float a = 6.2831853 * i / seg;
                    float2 cur = Circuit(a, seed);
                    float2 e = cur - prev, w = p - prev;
                    float h = saturate(dot(w, e) / dot(e, e));
                    float dist = length(w - e * h);
                    if (dist < best) { best = dist; bestA = a - 6.2831853 / seg * (1.0 - h); }
                    prev = cur;
                }
                float unit = px / scale.y;
                float track = RaceBox(best, -0.045, 0.045, unit);
                float sector = floor(bestA / 6.2831853 * 3.0);
                half3 ink = sector < 0.5 ? half3(0.85, 0.9, 1.0) : sector < 1.5 ? half3(1.0, 0.8, 0.15) : half3(0.2, 0.85, 1.0);
                c = lerp(c, ink * 0.9, track);
                // the start line across it
                float2 s0 = Circuit(0.0, seed);
                c = lerp(c, half3(1, 1, 1), Box2(p - s0, float2(-0.11, -0.012), float2(0.11, 0.012), unit));
                // the cars, each at its own pace; ours bigger, ringed, in the team's colour
                float mine = floor(MapHash21(float2(seed, 4.1)) * 6.0);
                [loop] for (int k = 0; k < 6; k++)
                {
                    float pace = 0.32 + 0.05 * MapHash21(float2(k, seed));
                    float a = _Time.y * pace + k * 0.5 + seed * 40.0;
                    float2 at = Circuit(a, seed);
                    float big = k == mine ? 1.4 : 1.0;
                    float dot0 = RaceBox(length(p - at), -1.0, 0.075 * big, unit);
                    half3 col = k == mine ? _Accent.rgb * 1.3 : Hue(MapHash21(float2(k, seed + 1.7)));
                    c = lerp(c, col, dot0);
                    if (k == mine)
                    {
                        float ring = frac(_Time.y * 0.8);
                        c += _Accent.rgb * 0.6 * (1.0 - ring) * RaceBox(abs(length(p - at) - 0.1 - ring * 0.25), -1.0, 0.012, unit);
                    }
                }
                // the lap count beside it
                float lap = 1.0 + floor((_Time.y * 0.33 + seed * 40.0) / 6.2831853) % 30.0;
                c += 0.9 * Number(q, float2(1.0 - 0.27 / aspect - 0.02, 0.72), 0.11, lap, 2, aspect);
                c += 0.5 * Words(q, float2(1.0 - 0.27 / aspect - 0.02, 0.62), 0.05, 0.2 / aspect, seed + 8.0, px, aspect);
                c += 0.35 * Words(q, float2(1.0 - 0.27 / aspect - 0.02, 0.52), 0.04, 0.16 / aspect, seed + 9.0, px, aspect);
                return c;
            }

            // a car from behind, its box from lo to hi
            half3 Car(float2 q, float2 lo, float2 hi, half3 body, half3 c, float px)
            {
                float2 s = hi - lo;
                float2 r = (q - lo) / s;
                float pxr = px / s.y;
                float tyres = max(Box2(r, float2(0.0, 0.0), float2(0.2, 0.42), pxr), Box2(r, float2(0.8, 0.0), float2(1.0, 0.42), pxr));
                float hull = Box2(r, float2(0.12, 0.12), float2(0.88, 0.55), pxr);
                float cockpit = Box2(r, float2(0.36, 0.5), float2(0.64, 0.78), pxr);
                float wing = Box2(r, float2(0.04, 0.8), float2(0.96, 1.0), pxr);
                float light = Box2(r, float2(0.46, 0.18), float2(0.54, 0.26), pxr);
                c = lerp(c, half3(0.03, 0.03, 0.04), tyres);
                c = lerp(c, body, hull);
                c = lerp(c, body * 0.7, cockpit);
                c = lerp(c, half3(0.05, 0.06, 0.08), wing);
                c = lerp(c, half3(1.0, 0.15, 0.1) * 2.0, light * step(0.5, frac(_Time.y * 4.0)));
                return c;
            }

            half3 Tv(float2 q, float aspect, float px, float seed)
            {
                // a new shot every nine seconds: who is followed and from which side
                float shot = floor((_Time.y + seed * 300.0) / 9.0);
                float flip = MapHash21(float2(shot, seed)) > 0.5 ? -1.0 : 1.0;
                float2 v = float2(0.5 + (q.x - 0.5) * flip, q.y);
                float horizon = 0.56;
                half3 sky = lerp(half3(0.55, 0.75, 0.95), half3(0.2, 0.42, 0.8), saturate((q.y - horizon) * 2.4));
                half3 c = sky;
                // hills, grandstand roofs
                float hill = horizon + 0.05 + 0.04 * MapNoise(float2(v.x * 6.0 + shot, seed));
                c = lerp(c, half3(0.25, 0.48, 0.3), RaceBox(q.y, -1.0, hill, px));
                c = lerp(c, half3(0.85, 0.86, 0.88), Box2(v, float2(0.05, horizon), float2(0.42, horizon + 0.035), px));
                c = lerp(c, half3(0.3, 0.45, 0.85), Box2(v, float2(0.07, horizon + 0.035), float2(0.4, horizon + 0.06), px));
                if (q.y < horizon)
                {
                    float depth = 1.0 / max(horizon - q.y, 0.004);
                    float run = depth * 0.35 + _Time.y * 9.0;
                    float half_ = (horizon - q.y) * 1.25;
                    float x = v.x - 0.5 - 0.06 * sin(_Time.y * 0.4 + seed * 9.0) * (horizon - q.y) * 2.0;
                    float edge = abs(x) / max(half_, 1e-4);
                    half3 grass = lerp(half3(0.2, 0.55, 0.22), half3(0.25, 0.62, 0.26), step(0.5, frac(run * 0.25)));
                    c = grass;
                    c = lerp(c, half3(0.3, 0.33, 0.38), RaceBox(edge, -1.0, 1.0, px * 4.0));
                    half3 kerb = step(0.5, frac(run)) > 0.5 ? half3(0.9, 0.12, 0.1) : half3(0.95, 0.95, 0.95);
                    c = lerp(c, kerb, RaceBox(edge, 1.0, 1.12, px * 4.0));
                    c = lerp(c, half3(0.9, 0.9, 0.9), RaceBox(edge, 0.92, 0.95, px * 4.0));
                }
                // the car we follow and one ahead
                float sway = 0.03 * sin(_Time.y * 0.9 + seed * 3.0);
                half3 body = MapHash21(float2(shot, 2.0)) > 0.4 ? _Accent.rgb : Hue(MapHash21(float2(shot, 5.0)));
                c = Car(v, float2(0.53 + sway * 0.4, horizon - 0.06), float2(0.59 + sway * 0.4, horizon - 0.02), Hue(MapHash21(float2(shot, 6.0))) * 0.8, c, px);
                c = Car(v, float2(0.34 + sway, 0.08), float2(0.66 + sway, 0.3), body, c, px);
                // the broadcaster's dressing: LIVE, the lap, a caption along the bottom
                float live = Box2(q, float2(0.03, 0.88), float2(0.03 + 0.13 / aspect * 1.6, 0.95), px);
                c = lerp(c, half3(0.85, 0.06, 0.06), live);
                c = lerp(c, half3(1, 1, 1), Words(q, float2(0.045, 0.895), 0.04, 0.09 / aspect * 1.6, 17.0, px, aspect) * live);
                float bar = Box2(q, float2(0.05, 0.05), float2(0.7, 0.14), px);
                c = lerp(c, half3(0.04, 0.06, 0.12) * 1.2, bar * 0.92);
                c = lerp(c, _Accent.rgb, Box2(q, float2(0.05, 0.05), float2(0.065, 0.14), px));
                c += 0.85 * Words(q, float2(0.085, 0.078), 0.035, 0.34, shot + seed, px, aspect) * bar;
                c += 0.9 * Number(q, float2(0.97 - 0.12 / aspect, 0.88), 0.065, 1.0 + shot % 40.0, 2, aspect);
                return c;
            }

            float Trace(float x, float lane, float seed)
            {
                float t = x * 7.0 + _Time.y * 0.9;
                if (lane < 0.5) return saturate(0.55 + 0.42 * (MapNoise(float2(t, seed)) * 2.0 - 1.0) + 0.1 * sin(t * 2.3));
                if (lane < 1.5) return smoothstep(0.35, 0.65, MapNoise(float2(t * 0.8, seed + 5.0)));
                return smoothstep(0.7, 0.85, MapNoise(float2(t * 0.8 + 0.4, seed + 5.0)) * -1.0 + 1.0) * 0.9;
            }

            half3 Telemetry(float2 q, float aspect, float px, float seed)
            {
                float header;
                half3 c = Frame(q, aspect, px, seed, header);
                float right = 1.0 - 0.3 / aspect;
                const half3 colours[3] = { half3(0.2, 0.85, 1.0), half3(0.25, 1.0, 0.35), half3(1.0, 0.25, 0.2) };
                [unroll] for (int lane = 0; lane < 3; lane++)
                {
                    float y0 = 0.62 - lane * 0.27, y1 = y0 + 0.24;
                    float inLane = Box2(q, float2(0.03, y0), float2(right - 0.03, y1), px);
                    float2 g = float2((q.x - 0.03) / (right - 0.06) * 12.0, (q.y - y0) / 0.24 * 4.0);
                    float grid = max(RaceBox(frac(g.x), 0.0, 0.05, px * 40.0), RaceBox(frac(g.y), 0.0, 0.05, px * 16.0));
                    c = lerp(c, half3(0.08, 0.11, 0.18), inLane * 0.5);
                    c += 0.05 * grid * inLane;
                    float x = (q.x - 0.03) / (right - 0.06);
                    float y = y0 + 0.02 + 0.2 * Trace(x, lane, seed);
                    float slope = abs(y0 + 0.02 + 0.2 * Trace(x + 0.004, lane, seed) - y) / (0.004 * (right - 0.06));
                    float w = 0.006 * sqrt(1.0 + slope * slope * aspect * aspect);
                    c = lerp(c, colours[lane], RaceBox(q.y - y, -w, w, px) * inLane);
                    c += colours[lane] * 0.12 * step(q.y, y) * inLane;
                }
                // speed and gear, big, on the right
                float speed = 80.0 + 240.0 * Trace(1.0, 0.0, seed);
                c += 0.95 * Number(q, float2(right + 0.02, 0.5), 0.16, speed, 3, aspect);
                c += 0.8 * Number(q, float2(right + 0.07, 0.2), 0.22, 2.0 + floor(speed / 55.0), 1, aspect) * half3(1.0, 0.85, 0.3);
                c += 0.45 * Words(q, float2(right + 0.02, 0.72), 0.045, 0.22 / aspect, seed + 2.0, px, aspect);
                return c;
            }

            half3 Picture(uint kind, float2 q, float aspect, float px, float seed)
            {
                if (kind == 0u) return Timing(q, aspect, px, seed);
                if (kind == 1u) return Map(q, aspect, px, seed);
                if (kind == 2u) return Tv(q, aspect, px, seed);
                half3 data = Telemetry(q, aspect, px, seed);
                return data;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float footprint = RaceFootprint(p);

                // what and where; a screen modelled before UV1 carried that shows the car's data on a 1.6 x 0.9 m tile
                float2 st;
                uint kind;
                if (input.uv.z < -0.5)
                {
                    st = frac(input.uv.xy / float2(1.6, 0.9));
                    kind = 3u;
                }
                else
                {
                    st = float2(frac(input.uv.z), input.uv.w);
                    kind = (uint)floor(input.uv.z) % 4u;
                }

                // how big the display is: metres per unit across and up, from how both change over the face
                float2 dxs = ddx(st), dys = ddy(st);
                float3 dxp = ddx(p), dyp = ddy(p);
                float det = dxs.x * dys.y - dxs.y * dys.x;
                float3 alongU = float3(1, 0, 0), alongV = float3(0, 1, 0);
                float width = 1.6, height = 0.9;
                if (abs(det) > 1e-12)
                {
                    float3 du = (dxp * dys.y - dyp * dxs.y) / det;
                    float3 dv = (dyp * dxs.x - dxp * dys.x) / det;
                    width = max(length(du), 0.05);
                    height = max(length(dv), 0.05);
                    alongU = du / width;
                    alongV = dv / height;
                }
                width = round(width * 50.0) / 50.0;
                height = round(height * 50.0) / 50.0;
                float aspect = width / height;

                // which screen this is: the bay's place and the display's middle (rounded: the same over the face)
                float3 middle = p - (st.x - 0.5) * alongU * width - (st.y - 0.5) * alongV * height;
                float3 key = floor(middle * 2.0 + 0.5) + floor(input.pivotFog.xyz * 0.25);
                float seed = MapHash21(key.xz * 0.37 + key.y * 1.13 + kind * 3.1);

                // the picture lies a little behind the glass: seen at a slant it slides, and the bezel's inside shows
                float3 look = normalize(p - _WorldSpaceCameraPos);
                float into = max(-dot(look, n), 0.06);
                float2 slide = float2(dot(look, alongU), dot(look, alongV)) / into * _Recess;
                float2 metres = st * float2(width, height) + slide;
                float2 q = metres / float2(width, height);
                float px = footprint / height;
                float onPicture = RaceBox(q.x, 0.0, 1.0, px / aspect) * RaceBox(q.y, 0.0, 1.0, px);

                half3 picture = Picture(kind, saturate(q), aspect, px, seed);
                // far off the picture's detail is finer than a pixel: settle to its average so it does not crawl
                float detail = RaceKeep(footprint, height * 0.05);
                half3 average = _Back.rgb * 2.2 + _Accent.rgb * 0.05 + 0.06;
                picture = lerp(average, picture, detail);
                // up close, the pixels: three coloured stripes and a dark line between rows
                float near = RaceKeep(footprint, _Pitch * 1.5);
                if (near > 0.0)
                {
                    float2 cell = metres / _Pitch;
                    float sub = frac(cell.x) * 3.0;
                    half3 mask = half3(sub < 1.0, sub >= 1.0 && sub < 2.0, sub >= 2.0) * 2.4;
                    mask *= 0.55 + 0.45 * step(0.12, frac(cell.y));
                    picture *= lerp(half3(1, 1, 1), mask, near * 0.65);
                }
                // dimmer at a slant, as panels are; a faint line rolls down the picture
                half3 glow = picture * _Brightness * lerp(0.55, 1.0, into);
                glow *= 0.96 + 0.04 * step(0.985, frac(q.y * 0.5 - _Time.y * 0.12));
                // the bezel's inside where the picture has slid away
                half3 bezel = half3(0.02, 0.022, 0.028) + glow * 0.04;
                half3 colour = lerp(bezel, glow, onPicture);

                // the glass: what is round it in the probe, stronger at a slant, with a few smudges
                float3 r = reflect(look, n);
                half3 world = GlossyEnvironmentReflection(half3(r), p, 0.12h, 1.0h, GetNormalizedScreenSpaceUV(input.positionCS));
                float smudge = 0.75 + 0.5 * MapFbm(st * float2(aspect, 1.0) * 6.0 + seed * 17.0);
                float fresnel = (_Mirror + (1.0 - _Mirror) * pow(1.0 - into, 5.0)) * smudge;
                colour = lerp(colour, world, saturate(fresnel) * 0.6) + world * 0.02;
                return half4(MixFog(colour, input.pivotFog.w), 1);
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
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
