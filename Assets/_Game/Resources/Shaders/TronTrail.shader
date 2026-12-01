// A Tron trail's wall of light (TronMode): a band with some thickness - two sides, a top and closed ends - so it reads
// from behind as well as from the side. UV x: metres along the trail (from its first point, ever growing); UV y: up a
// side (0 at the floor, 1 at the top), across the top. UV1 x: 0 a side or an end, 1 the top. Vertex alpha: how much of
// that piece is left (it fades as it sinks away).
// - The sides: a see-through liquid of light in the player's colour - synthwave scanlines drifting up, soft moving
//   ridges inside, a bright line along the floor and a bright meniscus under the top.
// - The top: a neon strip with a hot line down its middle; the whole top edge rides slow waves (vertex shader).
// - The forming front: right behind the car (_HeadPos, w = 1 once it has laid a trail) the liquid wells up out of the
//   floor over _FormLength metres, its surface sloshing, with glowing capillaries crawling up from the floor and a
//   digital rain over them, settling into the plain wall behind (the top joins in once it is full height).
// Drawn in two passes: depth first (only where it is really visible), then colour on the nearest surface only - so the
// band's far side and inner faces never show through its near side.
Shader "CarParty/Tron Trail"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0, 1, 1, 1)
        _Intensity("Glow", Float) = 2.2
        _FlowSpeed("Flow speed", Float) = 9
        _FormLength("Forming length (m)", Float) = 4.5
        _HeadPos("Head (world; w: 1 while it lays a trail)", Vector) = (0, 0, 0, 0)
        _WaveHeight("Wave on the top (m)", Float) = 0.14
        _WaveSpeed("Wave speed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color, _HeadPos;
            float _Intensity, _FlowSpeed, _FormLength, _WaveHeight, _WaveSpeed;
        CBUFFER_END

        struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 face : TEXCOORD1; float4 color : COLOR; };
        struct V
        {
            float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR;
            float3 positionWS : TEXCOORD1; float fog : TEXCOORD2; float face : TEXCOORD3;
        };

        // The top's waves: a few sines running along the trail (by its metres, so they carry on across pieces), -1..1.
        float Wave(float u, float t)
        {
            return sin(u * 0.9 - t * 2.4) * 0.45 + sin(u * 2.1 + t * 1.6) * 0.25 + sin(u * 0.37 - t * 1.1) * 0.3;
        }

        V Vert(A v)
        {
            V o;
            // The top of the band (the sides' upper edge, the top face) rides the waves - less on a piece that is
            // sinking away (its vertex alpha).
            float topness = v.face.x > 0.5 ? 1.0 : v.uv.y;
            float3 positionOS = v.positionOS.xyz;
            positionOS.y += topness * Wave(v.uv.x, _Time.y * _WaveSpeed) * _WaveHeight * v.color.a;
            VertexPositionInputs p = GetVertexPositionInputs(positionOS);
            o.positionCS = p.positionCS;
            o.positionWS = p.positionWS;
            o.uv = v.uv;
            o.face = v.face.x;
            o.color = v.color;
            o.fog = ComputeFogFactor(p.positionCS.z);
            return o;
        }

        float Hash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                        lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
        }

        // Smooth noise with two octaves (no per-frame hashing: everything moves continuously).
        float Fbm(float2 p)
        {
            return Noise(p) * 0.65 + Noise(p * 2.03 + 17.1) * 0.35;
        }

        // Capillaries: thin branching lines where a smooth noise crosses its middle (ridged noise), sharpened.
        float Veins(float2 p)
        {
            float a = 1.0 - abs(Noise(p) * 2.0 - 1.0);
            float b = 1.0 - abs(Noise(p * 2.1 + 31.7) * 2.0 - 1.0);
            return pow(saturate(a), 14.0) + pow(saturate(b), 18.0) * 0.6;
        }

        // How visible this point of the band is (alpha) and how hot (toward white).
        void Shade(V i, out float alpha, out float heat)
        {
            float u = i.uv.x, t = _Time.y;
            bool top = i.face > 0.5;
            float h = top ? 1.0 : saturate(i.uv.y);

            // The forming front behind the car: the liquid wells up out of the floor and settles into a wall.
            float form = 1.0;
            if (_HeadPos.w > 0.5) form = saturate(distance(i.positionWS.xz, _HeadPos.xz) / max(_FormLength, 0.01));
            float swell = 1.0 - (1.0 - form) * (1.0 - form);
            float young = 1.0 - form;

            if (top)
            {
                // The top: a neon strip, a hot line down its middle; it joins in where the wall is full height.
                float across = abs(i.uv.y - 0.5) * 2.0;
                float line_ = 1.0 - smoothstep(0.0, 0.45, across);
                float edge = smoothstep(0.75, 1.0, across);
                float full = smoothstep(0.93, 1.0, swell);
                alpha = saturate(0.5 + line_ * 0.5 + edge * 0.3) * full * i.color.a;
                heat = saturate(line_ * 0.8 + edge * 0.3);
                return;
            }

            // Synthwave sides: horizontal scanlines drifting up, and a faint liquid drift inside (no bands across).
            float scan = 0.5 + 0.5 * sin(h * 46.0 - t * 5.0);
            float2 q = float2(u * 0.35 - t * _FlowSpeed * 0.06, h * 1.4);
            float2 warp = float2(Fbm(q + float2(0.0, t * 0.35)), Fbm(q + float2(5.2, -t * 0.3)));
            float ridge = pow(1.0 - saturate(abs(Fbm(q * 1.7 + warp * 1.6) - Fbm(q * 1.3 - warp * 1.2 + 9.7)) * 3.0), 3.0);

            // The surface: level with the top along the wall, sloshing while fresh.
            float slosh = (sin(u * 3.2 - t * 9.0) * 0.6 + (Fbm(float2(u * 1.8 - t * 4.0, t * 1.3)) - 0.5) * 1.4) * young;
            float surface = swell * 1.02 + slosh * 0.12 * saturate(swell * 3.0);

            float depth = surface - h;
            float inside = saturate(depth / 0.035);
            float meniscus = inside * (1.0 - saturate(depth / 0.12));
            float baseLine = 1.0 - smoothstep(0.0, 0.09, h);

            // The fresh part's structure: glowing capillaries crawling up out of the floor, and over them a digital
            // rain - columns of cells lighting up and dying down as a drop runs down them.
            float growth = saturate(young * 1.6);
            float2 vp = float2(u * 1.6, h * 2.2 - t * 0.6);
            vp += float2(Fbm(vp * 0.7 + t * 0.2), Fbm(vp * 0.7 - t * 0.25 + 4.3)) * 0.9;
            float veins = saturate(Veins(vp)) * growth;
            veins *= 1.0 - smoothstep(0.35 + form * 0.9, 0.55 + form * 0.9, h); // the newest reach only partway up

            float2 cell = floor(float2(u * 9.0, h * 14.0));
            float column = Hash(float2(cell.x, 3.7));
            float drop = frac(column * 7.0 - t * (0.8 + column * 1.4) + cell.y / 14.0);
            float glyph = step(0.45, Hash(cell + floor(t * 10.0 + column * 20.0)));
            float2 inCell = frac(float2(u * 9.0, h * 14.0));
            float cellShape = step(0.15, inCell.x) * step(inCell.x, 0.85) * step(0.12, inCell.y) * step(inCell.y, 0.88);
            float matrixRain = pow(drop, 5.0) * glyph * cellShape * growth * (1.0 - smoothstep(0.0, 1.0, form * 1.4));

            float fill = lerp(0.4, 0.22, h);
            alpha = fill * (0.75 + 0.25 * scan) + ridge * 0.16 + meniscus * 0.85 + baseLine * 0.8;
            alpha = alpha * inside + veins * 1.1 + matrixRain * 0.75 * step(h, surface + 0.05);
            alpha = saturate(alpha + meniscus * young * 0.4) * i.color.a;
            heat = saturate(meniscus * 0.55 + baseLine * 0.35 + ridge * 0.2 + veins * 0.9 + matrixRain * 0.6 + young * 0.25);
        }
        ENDHLSL

        // 1. Depth: the nearest visible surface of the band (URP draws this pass before UniversalForward).
        Pass
        {
            Name "TrailDepth"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            half4 DepthFrag(V i) : SV_Target
            {
                float alpha, heat;
                Shade(i, alpha, heat);
                clip(alpha - 0.12);
                return 0;
            }
            ENDHLSL
        }

        // 2. Colour, on that surface only (and on the faint parts no depth was written for).
        Pass
        {
            Name "TrailColour"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(V i) : SV_Target
            {
                float alpha, heat;
                Shade(i, alpha, heat);
                half3 col = _Color.rgb * _Intensity;
                col = lerp(col, half3(1, 1, 1) * _Intensity * 1.3, heat * 0.6);
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
