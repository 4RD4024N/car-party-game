// the floor of the Spleef Ancient Temple: long paving stones in rows, here and there a round carved one let into them; everything cut into them comes from two pictures (SpleefTempleMaps.py)
// _Shape: rg slope, b roughness, a light; _Kinds: cut-down ground, gold, jade, pale stone. The small pieces the floor breaks into know nothing of the stones (SpleefShared.hlsl)
// every stone has a tone of its own; moss creeps in from the edge of some; the jade and, faintly, the cut lines wake with _Flare (a trap grinds): never in the orange of a stone about to fall
Shader "CarParty/Spleef Temple Stone"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Shape ("Slope, roughness, light", 2D) = "grey" {}
        [NoScaleOffset] _Kinds ("Cut ground, gold, jade, pale", 2D) = "black" {}
        _Depth ("Depth of the carving", Range(0, 2)) = 1.15
        _StoneA ("Stone", Color) = (0.6, 0.575, 0.52, 1)
        _StoneB ("Stone, the other tone", Color) = (0.5, 0.49, 0.46, 1)
        _Pale ("Pale stone", Color) = (0.77, 0.73, 0.63, 1)
        _Low ("Cut-down ground", Color) = (0.25, 0.235, 0.215, 1)
        _Gold ("Gold", Color) = (0.9, 0.63, 0.2, 1)
        _Jade ("Jade", Color) = (0.12, 0.62, 0.5, 1)
        _Moss ("Moss", Color) = (0.3, 0.42, 0.17, 1)
        _MossShare ("Share of mossy stones", Range(0, 1)) = 0.18
        _Glow ("Jade glow", Range(0, 2)) = 0.3
        _Flare ("Trap flare (set by the map)", Range(0, 1)) = 0
        _FlareGlow ("Glow added at full flare", Range(0, 6)) = 2.4
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _StoneA, _StoneB, _Pale, _Low, _Gold, _Jade, _Moss;
            float _Depth, _MossShare, _Glow, _Flare, _FlareGlow;
        CBUFFER_END

        TEXTURE2D(_Shape); SAMPLER(sampler_Shape);
        TEXTURE2D(_Kinds); SAMPLER(sampler_Kinds);

        #define SPLEEF_FLOOR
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

            static const float Round = 2.55;

            float3 Carve(float3 n, float2 slope) { return normalize(n + float3(slope.x, 0.0, slope.y)); }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                SpleefSettle(input);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                half top = 1.0 - saturate(input.uv2.x);
                // the stone under the point: from its middle, its number, metres to its edge
                float2 on, id;
                float edge;
                SpleefPaving(input.rest.xz, float2(4.5, 3.0), 0.5, on, id, edge);
                float2 disc = input.rest.xz - spleefMiddle;
                float ring = Round - length(disc);
                bool carved = spleefPicture > 0.5 && ring > 0.0;
                if (spleefPicture > 0.5) edge = min(edge, abs(ring));
                if (carved) { on = disc; id = spleefMiddle + 0.5; edge = ring; }
                float own = MapHash21(id + 7.7), other = MapHash21(id + 41.3);
                // two tiles of 7.2 m, a stone fits in one: each lies its own way on it. The slope of the UV is taken from the floor, not across two stones
                float2 way = carved ? 1.0 : float2(own < 0.5 ? -1.0 : 1.0, other < 0.5 ? -1.0 : 1.0);
                float2 uv = (float2(carved ? 1.0 : 0.0, 0.0) + 0.5 + on * way / 7.2) / float2(2.0, 1.0);
                float2 rx = ddx(input.rest.xz), ry = ddy(input.rest.xz);
                float2 gx = rx * way / float2(14.4, 7.2), gy = ry * way / float2(14.4, 7.2);
                half4 shape = SAMPLE_TEXTURE2D_GRAD(_Shape, sampler_Shape, uv, gx, gy);
                half4 kinds = SAMPLE_TEXTURE2D_GRAD(_Kinds, sampler_Kinds, uv, gx, gy) * top;
                half low = kinds.r, gold = kinds.g, jade = kinds.b, pale = kinds.a;
                half stone = saturate(1.0 - low - gold - jade);

                // metres from the stone's own middle: the pattern falls with it
                float3 at = SpleefAt(input);
                at.xz = on;
                float2 plane = top > 0.5 ? at.xz : float2(at.x + at.z, at.y);
                float2 q = plane + float2(own, other) * 37.0;

                half tone = MapNoise(q * 0.5) * 0.65 + MapNoise(q * 1.3 + 5.0) * 0.35;
                half clump = MapNoise(q * 1.9 + 3.0);
                half grain = MapNoise(q * 6.5);

                half3 base = lerp(_StoneA.rgb, _StoneB.rgb, smoothstep(0.25, 0.75, own));
                base *= 0.97 + 0.06 * other;
                half3 colour = lerp(base, _Pale.rgb, pale);
                colour = lerp(colour, _Low.rgb, low);
                colour = lerp(colour, _Gold.rgb, gold);
                colour = lerp(colour, _Jade.rgb, jade);
                colour *= lerp(1.0, lerp(0.94, 1.06, tone), stone + low * 0.6);
                // where wheels take the edge off, the stone is lighter
                half worn = (1.0 - smoothstep(0.05, 0.3, edge + (clump - 0.5) * 0.2)) * top * stone;
                colour *= 1.0 + 0.13 * worn;

                // moss from the joints inwards, on some stones only and thicker to one side; it fills what is cut
                half mossy = step(other, _MossShare);
                float lean = dot(at.xz, float2(cos(own * 6.28), sin(own * 6.28))) / 2.2;
                float creep = edge + (clump - 0.5) * 0.7 + (grain - 0.5) * 0.18;
                half moss = (1.0 - smoothstep(0.02, 0.16, creep - (0.06 + 0.32 * saturate(lean)))) * mossy * top;
                moss = max(moss, low * smoothstep(0.56, 0.7, clump + 0.12 * mossy) * 0.8) * (1.0 - gold) * (1.0 - jade);
                colour = lerp(colour, _Moss.rgb * (0.72 + 0.6 * grain), moss);

                // the joint between two stones
                colour *= 1.0 - 0.7 * (1.0 - smoothstep(0.02, 0.05 + 0.5 * length(rx + ry), edge)) * top * (1.0 - 0.6 * moss);
                half light = lerp(0.35, 1.0, input.uv2.y) * lerp(1.0, lerp(shape.a, 1.0, moss * 0.5), top);
                colour *= lerp(0.55, 1.0, light);

                half smoothness = lerp(0.2, 1.0 - lerp(shape.b, 0.96, moss), top);
                float2 slope = (shape.rg * 2.0 - 256.0 / 255.0);
                slope *= rcp(sqrt(max(1.0 - dot(slope, slope), 0.15))) * _Depth * top * (1.0 - 0.6 * moss);
                slope *= way;
                // the edge of a stone rolls over into the joint
                float2 out_ = carved ? normalize(disc + 1e-4) : abs(on.x) - 2.25 > abs(on.y) - 1.5 ? float2(sign(on.x), 0.0) : float2(0.0, sign(on.y));
                slope += out_ * 0.4 * (1.0 - smoothstep(0.0, 0.11, edge)) * top * saturate(1.5 - length(rx + ry) * 14.0);
                n = Carve(n, slope);

                half pulse = 0.85 + 0.15 * sin(_Time.y * 1.4 + own * 6.28);
                half3 emission = _Jade.rgb * jade * (_Glow + _Flare * _FlareGlow) * pulse + _Jade.rgb * low * _Flare * 0.35 * (1.0 - moss);
                return half4(SpleefLit(input, n, v, colour, 0, smoothness, light, emission), 1);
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
