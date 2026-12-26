// the towers of the traffic hunt's Neon Tokyo, models from ArtSource/Maps/_build/TrafficTokyoTowers.py: windows, tiles and neon are drawn here, not modelled
// UV0.x what a face is ((kind + 0.5) / 8: 0 curtain wall, 1 tiled wall, 2 neon line, 3 flats, 4 shop front, 5 roof, 6 metal), UV0.y the part's own number
// UV1 metres along the wall and up; a tower's own stretch is taken out, so a storey is a storey on every one
Shader "CarParty/Tokyo Tower"
{
    Properties
    {
        _Lit ("Lit windows", Range(0, 1)) = 0.2
        _Glow ("Windows, strength", Float) = 0.8
        _Neon ("Neon lines, strength", Float) = 1.3
        [MainColor] _BaseColor ("Walls", Color) = (0.36, 0.37, 0.42, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Lit, _Glow, _Neon;
        CBUFFER_END

        #include "SpleefShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SpleefVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS), v = GetWorldSpaceNormalizeViewDir(p);
                float made = floor(input.uvFog.x * 8.0);
                float4x4 m = GetObjectToWorldMatrix();
                float2 size = float2(0.5 * (length(m._m00_m10_m20) + length(m._m02_m12_m22)), length(m._m01_m11_m21));
                float2 f = input.uv2 * size;
                float px = max(max(length(ddx(f)), length(ddy(f))), 1e-4);
                // from the matrix, not the interpolated pivot: its last bits shimmer from pixel to pixel
                float2 who = MapHash22(floor(float2(m._m03, m._m23) * 0.5) + 0.5);
                float seed = frac(who.x + round(input.uvFog.y * 100.0) * 0.037);
                // each tower its own stone: slate, sand, brick red, sea grey
                half3 stone = _BaseColor.rgb * (who.y < 0.3 ? half3(0.8, 0.86, 1.0) : who.y < 0.55 ? half3(1.35, 1.12, 0.92) : who.y < 0.78 ? half3(1.2, 0.74, 0.7) : half3(0.8, 1.05, 1.05));
                half3 neon = seed < 0.34 ? half3(0.1, 0.75, 1.0) : seed < 0.64 ? half3(1.0, 0.16, 0.6) : seed < 0.84 ? half3(1.0, 0.5, 0.12) : half3(0.45, 0.25, 1.0);
                half3 colour = stone, glow = 0.0;
                float smoothness = 0.2;
                float3 r = reflect(-v, n);
                float fresnel = 0.06 + 0.94 * pow(1.0 - saturate(dot(n, v)), 4.0);
                // what a dark pane shows: night sky above, the streets' light below
                half3 night = lerp(half3(0.13, 0.07, 0.15), half3(0.02, 0.035, 0.09), smoothstep(-0.25, 0.4, r.y));

                if (made < 0.5 || (made > 2.5 && made < 3.5))
                {
                    bool flats = made > 2.5;
                    float2 bay = flats ? float2(2.6, 3.03) : float2(1.55 + 0.9 * step(0.5, who.x), 3.6);
                    float2 q = f / bay, id = floor(q), at = frac(q), aa = px / bay;
                    float clear_ = 1.0 - smoothstep(0.25, 0.7, max(aa.x, aa.y));
                    float2 lo = flats ? float2(0.12, 0.1) : float2(0.035, 0.26), hi = flats ? float2(0.88, 0.78) : float2(0.965, 0.97);
                    float2 in_ = smoothstep(lo - aa, lo + aa, at) * (1.0 - smoothstep(hi - aa, hi + aa, at));
                    float pane = lerp((hi.x - lo.x) * (hi.y - lo.y), in_.x * in_.y, clear_);
                    float a = MapHash21(id + who * 91.0), b = MapHash21(id * 1.7 + who.yx * 57.0 + 3.0), storey = MapHash21(float2(id.y, seed * 41.0));
                    // offices stay on by the storey, flats one by one
                    float share = flats ? _Lit * 1.5 : _Lit * (storey > 0.78 ? 3.4 : 0.45);
                    float on = step(a, share);
                    half3 lamp = flats ? lerp(half3(1.0, 0.62, 0.3), half3(1.0, 0.84, 0.62), b) : storey > 0.5 ? half3(1.0, 0.85, 0.66) : half3(0.66, 0.83, 1.0);
                    // the lit ceiling at the top of the pane, a blind part of the way down
                    float2 inside = saturate((at - lo) / (hi - lo));
                    float room = lerp(0.35, 1.0, smoothstep(0.0, 1.0, inside.y)) * lerp(1.0, 0.55, step(1.0 - b * 0.6, inside.y) * step(0.45, a / max(share, 1e-3)));
                    half3 lit = lamp * _Glow * lerp(share * 0.6, on * room * lerp(0.55, 1.0, b), clear_);
                    half3 frame = flats ? stone : stone * 0.4;
                    frame *= flats ? lerp(0.9, 1.08, MapFbm(f * 0.4)) : lerp(0.92, 1.06, storey);
                    colour = lerp(frame, half3(0.012, 0.018, 0.03), pane);
                    glow = pane * (lit + night * (0.45 + fresnel) * lerp(0.8, 1.2, a * clear_ + 0.5 * (1.0 - clear_)));
                    smoothness = lerp(0.2, 0.75, pane);
                }
                else if (made < 1.5)
                {
                    float2 t = float2(0.9, 0.45), q = f / t, e = (0.5 - abs(frac(q) - 0.5)) * t;
                    float show = 1.0 - smoothstep(0.08, 0.3, px);
                    colour *= lerp(1.0, lerp(0.88, 1.1, MapHash21(floor(q))), show) * lerp(1.0, 0.65, (1.0 - smoothstep(0.012, 0.02 + px, min(e.x, e.y))) * show);
                }
                else if (made < 2.5)
                {
                    colour = 0.02;
                    glow = neon * _Neon;
                }
                else if (made < 4.5)
                {
                    // shops: a lit room behind glass, shelves in it, a dark board over it with one line of light
                    float2 q = float2(f.x / 3.2, f.y / (4.0 * size.y));
                    float at = frac(q.x), a = MapHash21(float2(floor(q.x), who.x * 77.0)), aa = px / 3.2;
                    float open = step(a, 0.55), glass = smoothstep(0.04 - aa, 0.04 + aa, at) * (1.0 - smoothstep(0.96 - aa, 0.96 + aa, at)) * step(0.1, q.y) * step(q.y, 0.74);
                    float shelf = 1.0 - 0.45 * step(0.62, frac(q.y * 6.0)) * step(q.y, 0.5) * step(0.12, abs(at - 0.5));
                    half3 warm = lerp(half3(1.0, 0.72, 0.42), half3(0.85, 0.92, 1.0), step(0.75, frac(a * 7.0)));
                    colour = lerp(stone * 0.45, half3(0.02, 0.02, 0.03), glass);
                    glow = glass * (open * warm * shelf * lerp(0.45, 0.85, q.y) * _Glow + night * (0.4 + fresnel));
                    float line_ = 1.0 - smoothstep(0.012, 0.02 + px / 4.0, abs(q.y - 0.8));
                    glow += neon * line_ * _Neon * 0.6 * step(0.3, frac(a * 13.0));
                    smoothness = lerp(0.2, 0.7, glass);
                }
                else if (made < 5.5)
                {
                    float2 e = (0.5 - abs(frac(f / 3.0) - 0.5)) * 3.0;
                    colour = half3(0.12, 0.125, 0.14) * lerp(0.85, 1.15, MapFbm(f * 0.35)) * lerp(1.0, 0.7, (1.0 - smoothstep(0.03, 0.05 + px, min(e.x, e.y))) * (1.0 - smoothstep(0.2, 0.8, px)));
                }
                else
                {
                    colour = half3(0.16, 0.17, 0.2) * lerp(0.9, 1.1, MapFbm(f * 0.6));
                    smoothness = 0.45;
                }
                return half4(SpleefLit(input, n, v, colour, 0.0, smoothness, 1.0, glow), 1);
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

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
