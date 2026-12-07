// curtain-wall glazing of the airport car park's terminal, tower cab and shelters, by day: one flat sheet a facade, cut into panes here.
// Each pane mirrors the sky (zenith to horizon by the mirrored ray's height, soft clouds, the ground below), a little off its neighbours' angle so the wall breaks
// up pane by pane; what is behind shows dimly, darker or with a blind drawn, most at a square look and least at a glancing one. The sun glints once.
// Opaque: nothing is modelled behind it. Built like Map Glow (same includes, same depth passes).
Shader "CarParty/Park Airport Glass"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _ZenithColor ("Mirrored sky, high", Color) = (0.24, 0.47, 0.82, 1)
        _HorizonColor ("Mirrored sky, low", Color) = (0.74, 0.86, 0.96, 1)
        _GroundColor ("Mirrored ground", Color) = (0.34, 0.36, 0.38, 1)
        _BlindColor ("Blinds", Color) = (0.82, 0.8, 0.74, 1)
        _PaneWidth ("Pane width (m)", Float) = 2
        _PaneHeight ("Pane height (m)", Float) = 3.1
        _Frame ("Frame line (part of a pane)", Range(0, 0.2)) = 0.035
        _Wobble ("Panes out of true", Range(0, 0.2)) = 0.045
        _Mirror ("Mirror at a square look", Range(0, 1)) = 0.34
        _Clouds ("Clouds in the mirror", Range(0, 1)) = 0.55
        _Blinds ("Panes with a blind drawn", Range(0, 1)) = 0.22
        _Glint ("Sun glint", Range(0, 8)) = 2.4
        _GlintPower ("Glint sharpness", Range(8, 512)) = 140
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ZenithColor, _HorizonColor, _GroundColor, _BlindColor;
            float _PaneWidth, _PaneHeight, _Frame, _Wobble, _Mirror, _Clouds, _Blinds, _Glint, _GlintPower;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "MapShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 facet = normalize(input.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - p);
                half3 tint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;

                // panes: across the wall and up it, in metres
                float3 side = cross(float3(0, 1, 0), facet);
                side = dot(side, side) > 1e-4 ? normalize(side) : float3(1, 0, 0);
                float2 cell = float2(dot(p, side) / max(_PaneWidth, 0.1), p.y / max(_PaneHeight, 0.1));
                float2 id = floor(cell);
                float2 f = frac(cell);
                float rnd = MapHash21(id);
                float rnd2 = MapHash21(id + 19.7);
                float2 edge = min(f, 1 - f);
                float frame = 1 - smoothstep(_Frame * 0.5, _Frame, min(edge.x, edge.y * _PaneHeight / max(_PaneWidth, 0.1)));

                // behind the pane: dim, each a little its own; a blind drawn part of the way down some
                half3 inside = tint * lerp(0.3, 0.7, rnd);
                float blind = step(1 - _Blinds, rnd2) * step(1 - (0.35 + 0.5 * rnd), f.y);
                inside = lerp(inside, _BlindColor.rgb * 0.8, blind);

                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float lit = saturate(dot(facet, sun.direction)) * sun.shadowAttenuation;
                half3 colour = inside * (sun.color * lit + SampleSH(facet));

                // the mirror: each pane a little out of true
                float3 n = normalize(facet + side * ((rnd - 0.5) * _Wobble) + float3(0, (rnd2 - 0.5) * _Wobble, 0));
                float3 r = reflect(-v, n);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, saturate(r.y * 1.5));
                float cloud = MapFbm(float2(atan2(r.x, r.z) * 2.2, r.y * 5.0) + 3.1);
                sky = lerp(sky, half3(1, 1, 1), smoothstep(0.5, 0.78, cloud) * _Clouds * saturate(r.y * 4 + 0.2));
                sky = lerp(_GroundColor.rgb, sky, smoothstep(-0.1, 0.03, r.y));
                float nv = saturate(dot(n, v));
                float mirror = _Mirror + (1 - _Mirror) * pow(1 - nv, 4);
                colour = lerp(colour, sky, mirror);

                float3 h = normalize(sun.direction + v);
                colour += sun.color * (pow(saturate(dot(n, h)), _GlintPower) * _Glint * sun.shadowAttenuation);
                colour = lerp(colour, tint * 0.22, frame);

                colour = MixFog(colour, input.uvFog.z);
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
