// water drops and mud stuck to the glass, one quad each, drawn by Fx.LensSplash over the picture (_BlitTexture: the picture without them)
// _DropA[i]: xy middle (screen heights from the screen's middle, y up), z radius, w seed
// _DropB[i]: xy way the tail points times how long it is (in radii, 1: round), z 0 water 1 mud, w how much is left 1 -> 0
Shader "Hidden/CarParty/Lens Splash"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            Name "LensSplash"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define DROPS 96
            TEXTURE2D_X(_BlitTexture);
            float4 _DropA[DROPS], _DropB[DROPS];
            float4 _Glass; // x aspect
            half4 _MudColor;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 at : TEXCOORD0;                      // from the drop's middle, in radii; y runs to the tail
                float2 from : TEXCOORD1;                    // the same on the screen, in screen heights
                nointerpolation float4 a : TEXCOORD2;
                nointerpolation float4 b : TEXCOORD3;       // x tail length, yz way of the tail, w how much is left
                nointerpolation float4 light : TEXCOORD4;   // rgb the scene's light on the glass here, a: mud
            };

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1.0, 0.0)), f.x),
                    lerp(Hash(cell + float2(0.0, 1.0)), Hash(cell + float2(1.0, 1.0)), f.x), f.y);
            }

            half3 Picture(float2 glass)
            {
                float2 uv = saturate(glass / float2(_Glass.x, 1.0) + 0.5);
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
            }

            half Bright(half3 c) { return dot(c, half3(0.3, 0.59, 0.11)); }

            Varyings Vert(uint vertex : SV_VertexID, uint i : SV_InstanceID)
            {
                static const float2 Corners[6] = { float2(-1, -1), float2(-1, 1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(1, -1) };
                Varyings o;
                float4 a = _DropA[i], b = _DropB[i];
                float tail = max(1.0, length(b.xy));
                float2 up = b.xy / max(length(b.xy), 1e-4);
                float room = b.z > 0.5 ? 1.9 : 1.35;
                float2 c = Corners[vertex];
                o.at = float2(c.x, c.y > 0.0 ? tail : -1.0) * room;
                o.from = (float2(up.y, -up.x) * o.at.x + up * o.at.y) * a.z;
                float2 ndc = (a.xy + o.from) * 2.0 / float2(_Glass.x, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                ndc.y = -ndc.y;
                #endif
                o.positionCS = float4(ndc, UNITY_NEAR_CLIP_VALUE, 1.0);
                o.a = a;
                o.b = float4(tail, up, b.w);
                // what falls on the glass comes from the whole scene ahead, so mud is dark at night and bright by day
                half3 light = 0;
                for (int k = 0; k < 4; k++) light += Picture(a.xy * 0.15 + (Corners[k == 3 ? 5 : k]) * float2(0.45, 0.28));
                o.light = float4(light * 0.25, b.z);
                return o;
            }

            // round at the front, drawn out to a point toward the tail
            float2 Shaped(float2 at, float tail)
            {
                float back = saturate(at.y / tail);
                float narrow = 1.0 - 0.45 * back * saturate(tail - 1.0);
                return float2(at.x / narrow, at.y > 0.0 ? at.y / tail : at.y);
            }

            half4 Water(Varyings i)
            {
                float seed = i.a.w;
                float2 d = Shaped(i.at, i.b.x);
                float turn = atan2(d.y, d.x);
                // no drop is a circle
                float out1 = length(d) * (1.0 + 0.17 * sin(turn * 2.0 + seed) + 0.11 * sin(turn * 3.0 + seed * 2.7) + 0.05 * sin(turn * 7.0 - seed * 1.9));
                float soft = max(fwidth(out1) * 1.2, 0.05);
                half cover = 1.0 - smoothstep(1.0 - soft, 1.0, out1);
                half left = smoothstep(0.0, 0.25, i.b.w);

                // a lens: a wide view of what is behind, upside down
                float bulge = saturate(1.0 - out1 * out1);
                half3 seen = Picture(i.a.xy - i.from * (2.2 + 2.6 * out1 * out1));
                half3 colour = seen * (1.08 - 0.62 * pow(saturate(out1), 5.0));
                // the light over the scene gathers low in the drop and glints high on it
                float2 n = float2(i.from.x, i.from.y) / max(i.a.z, 1e-5);
                half lit = Bright(i.light.rgb);
                half low = smoothstep(0.25, 0.8, -n.y * 0.8 + n.x * 0.3) * bulge;
                half glint = smoothstep(0.3, 0.12, length((n - float2(-0.32, 0.4)) * float2(1.0, 1.35)));
                half second = smoothstep(0.13, 0.04, length(n - float2(0.3, -0.42)));
                colour += i.light.rgb * low * 0.55 + (lit * 1.1 + 0.03) * (glint * 0.8 + second * 0.35);

                // the thin dark line a drop throws on the glass below itself
                float under = length(Shaped(i.at + float2(0.0, 0.14), i.b.x));
                half shade = (1.0 - smoothstep(0.82, 1.2, under)) * 0.28;
                half alpha = max(cover, shade * (1.0 - cover));
                return half4(colour * cover, alpha) * left;
            }

            float Join(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            // how thick the mud lies here (0 none): lumps run together, crumbs thrown round them, a film where it slid
            float Thick(float2 at, float tail, float seed, float left, out float film)
            {
                float2 d = Shaped(at, tail);
                float2 bent = d + (float2(Noise(d * 2.4 + seed), Noise(d * 2.4 + seed + 37.0)) - 0.5) * 0.24
                                + (float2(Noise(d * 6.5 + seed), Noise(d * 6.5 + seed + 11.0)) - 0.5) * 0.07;
                float edge = length(bent) - 0.46;
                for (int k = 0; k < 9; k++)
                {
                    float3 h = float3(Hash(float2(seed, k * 3.1)), Hash(float2(seed + 9.0, k * 5.3)), Hash(float2(seed + 21.0, k * 7.7)));
                    float s, c;
                    sincos(h.x * 6.2832, s, c);
                    if (k < 5) edge = Join(edge, length(bent - float2(c, s) * (0.42 + 0.42 * h.y)) - (0.09 + 0.17 * h.z), 0.2);
                    else edge = min(edge, length(d + (bent - d) * 0.4 - float2(c, s) * (1.0 + 0.55 * h.y)) - (0.025 + 0.1 * h.z * h.z));
                }
                // it dries and lets go in patches, from the rim inward
                float patch = Noise(d * 2.1 + seed * 3.0) * 0.7 + Noise(d * 5.0 + seed) * 0.3;
                float gone = 1.0 - smoothstep(0.0, 0.38, left);
                float body = -edge - gone * (0.12 + 0.75 * patch);
                film = saturate((tail - 1.0) * 0.8) * step(0.0, at.y) * smoothstep(0.75, 0.2, abs(at.x)) * saturate(1.0 - at.y / tail)
                       * smoothstep(0.35, 0.7, Noise(float2(at.x * 7.0, at.y * 0.6) + seed)) * smoothstep(0.0, 0.5, left);
                return body;
            }

            half4 Mud(Varyings i)
            {
                float seed = i.a.w, film, unused;
                float body = Thick(i.at, i.b.x, seed, i.b.w, film);
                float soft = max(fwidth(body), 0.02);
                half cover = smoothstep(0.0, soft * 1.5, body);
                if (cover + film < 0.004) return 0;

                // height from thickness: steep at the edge, lumpy and nearly flat on top
                const float step1 = 0.07;
                float2 up = float2(-i.b.y, i.b.z); // the screen's up and right, in the drop's own axes
                float h0 = 1.0 - exp(-max(body, 0.0) * 8.0);
                float hx = 1.0 - exp(-max(Thick(i.at + float2(step1, 0.0), i.b.x, seed, i.b.w, unused), 0.0) * 8.0);
                float hy = 1.0 - exp(-max(Thick(i.at + float2(0.0, step1), i.b.x, seed, i.b.w, unused), 0.0) * 8.0);
                float2 slope = float2(h0 - hx, h0 - hy) / step1;
                // coarse and lumpy on top
                slope += (float2(Noise(i.at * 7.0 + seed), Noise(i.at * 7.0 + seed + 5.0)) - 0.5) * 0.9 * h0;
                float3 n = normalize(float3(slope * 0.45, 1.0));
                float3 sun = normalize(float3(up.x - 0.35, up.y, 0.9));
                half facing = saturate(dot(n, sun));

                half3 tone = _MudColor.rgb * (0.42 + 0.4 * Noise(i.at * 2.3 + seed * 2.0));
                tone *= 1.0 - 0.3 * smoothstep(0.72, 0.85, Noise(i.at * 19.0 + seed)); // grit
                half3 light = i.light.rgb * 0.75 + Bright(i.light.rgb) * 0.75 + 0.015;
                half3 colour = tone * light * (0.35 + 0.95 * facing);
                // still wet
                half wet = pow(saturate(n.z * sun.z + dot(n.xy, sun.xy)), 60.0) * smoothstep(0.35, 0.9, i.b.w);
                colour += light * wet * 0.22;

                half solid = cover * lerp(0.72, 0.98, saturate(body * 6.0));
                half thin = film * 0.45 * (1.0 - solid);
                return half4(colour * solid + tone * light * 0.8 * thin, solid + thin);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (i.light.a > 0.5) return Mud(i);
                return Water(i);
            }
            ENDHLSL
        }
    }
}
