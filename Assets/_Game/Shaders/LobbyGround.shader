// the lobby's paved yards: sealed concrete and asphalt kept clean, a soft sheen on them, poured slabs with crisp joints and
// broad calm tones. UV0 is the yard in metres from its corner. Tyres have left their marks where people drive: round up to
// two rings (the drift park) and down a lane (the pits)
Shader "CarParty/Lobby Ground"
{
    Properties
    {
        [MainColor] _Color ("Ground", Color) = (0.36, 0.38, 0.41, 1)
        _ColorAlt ("Broad patches", Color) = (0.42, 0.44, 0.46, 1)
        _Smoothness ("Sheen", Range(0, 1)) = 0.55
        _Grain ("Grain", Range(0, 1)) = 0.35

        [Header(Slabs)]
        _Slab ("Slab (m; 0: poured in one)", Float) = 6
        _JointWidth ("Joint (m)", Range(0.01, 0.2)) = 0.045
        _Joint ("Joint depth", Range(0, 1)) = 0.55
        _SlabTone ("Tone from slab to slab", Range(0, 0.3)) = 0.06

        [Header(Tyre marks)]
        _Rubber ("Marks", Range(0, 1)) = 0.6
        _RingA ("Ring (middle, radius, half width)", Vector) = (0, 0, 0, 0)
        _RingB ("Ring (middle, radius, half width)", Vector) = (0, 0, 0, 0)
        _Lane ("Lane along x (from, to, middle, half width)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _ColorAlt;
            float4 _RingA, _RingB, _Lane;
            float _Smoothness, _Grain, _Slab, _JointWidth, _Joint, _SlabTone, _Rubber;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #define RACE_HARD
        #include "RaceShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            // pairs of tyre lines wandering inside a band: `across` metres from its middle, `along` metres down it
            float Tracks(float across, float along, float half_, float seed, float footprint)
            {
                float marks = 0.0;
                [unroll] for (int i = 0; i < 5; i++)
                {
                    float own = seed + i * 17.3;
                    float at = (MapHash21(float2(own, 1.7)) * 1.5 - 0.75) * half_ + (MapNoise(float2(along * 0.045, own)) - 0.5) * half_ * 0.9;
                    float off = abs(abs(across - at) - 0.78);       // a car's two wheels
                    float there = smoothstep(0.3, 0.5, MapNoise(float2(along * 0.06 + own, own * 0.7)));
                    marks = max(marks, (1.0 - smoothstep(0.08, 0.15 + footprint, off)) * there * (0.55 + 0.45 * MapHash21(float2(own, 9.1))));
                }
                return marks;
            }

            float Ring(float2 p, float4 ring, float seed, float footprint)
            {
                if (ring.w <= 0.0) return 0.0;
                float2 d = p - ring.xy;
                float r = length(d);
                if (abs(r - ring.z) > ring.w + 1.5) return 0.0;
                // the angle's seam is hidden by closing the noise over a whole turn
                float a = atan2(d.y, d.x) / 6.2831853 + 0.5;
                float turn = a * ring.z * 6.2831853, whole = ring.z * 6.2831853;
                float first = Tracks(r - ring.z, turn, ring.w, seed, footprint), again = Tracks(r - ring.z, turn - whole, ring.w, seed, footprint);
                return lerp(first, again, smoothstep(0.85, 1.0, a));
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float2 uv = input.uv.xy;
                float footprint = RaceFootprint(p);
                float3 n = normalize(input.normalWS);

                float broad = MapFbm(uv / 17.0 + 4.0);
                half3 albedo = lerp(_Color.rgb, _ColorAlt.rgb, smoothstep(0.32, 0.68, broad));
                float sheen = _Smoothness * lerp(0.78, 1.0, smoothstep(0.3, 0.6, MapFbm(uv / 6.0 + 31.0)));

                if (_Slab > 0.1)
                {
                    float2 cell = uv / _Slab;
                    albedo *= 1.0 + (MapHash21(floor(cell)) - 0.5) * 2.0 * _SlabTone;
                    float2 off = abs(frac(cell + 0.5) - 0.5) * _Slab;
                    float w = max(_JointWidth * 0.5, footprint * 0.5);
                    float groove = saturate((w - min(off.x, off.y)) / max(footprint, 0.01) + 0.5) * saturate(_JointWidth / (w * 2.0));
                    // the sawn edge catches a little light beside the groove
                    float lip = saturate(1.0 - abs(min(off.x, off.y) - _JointWidth * 1.6) / (_JointWidth * 1.1)) * RaceKeep(footprint, _JointWidth * 3.0);
                    albedo *= 1.0 - groove * _Joint + lip * 0.1 * _Joint;
                    sheen *= 1.0 - groove * 0.6;
                }
                float fine = RaceKeep(footprint, 0.06);
                if (fine > 0.0) albedo *= 1.0 + (MapNoise(uv * 38.0) * 0.6 + MapNoise(uv * 90.0) * 0.4 - 0.5) * 0.34 * _Grain * fine;

                float rubber = max(Ring(uv, _RingA, 3.0, footprint), Ring(uv, _RingB, 61.0, footprint));
                if (_Lane.w > 0.0 && abs(uv.y - _Lane.z) < _Lane.w + 1.5)
                    rubber = max(rubber, Tracks(uv.y - _Lane.z, uv.x, _Lane.w, 23.0, footprint) * smoothstep(_Lane.x, _Lane.x + 14.0, uv.x) * (1.0 - smoothstep(_Lane.y - 14.0, _Lane.y, uv.x)));
                rubber *= _Rubber;
                albedo = lerp(albedo, half3(0.045, 0.048, 0.055), rubber * 0.8);
                sheen = lerp(sheen, 0.5, rubber * 0.5);

                return half4(RaceLit(p, input.positionCS, input.pivotFog.w, n, albedo, 0, (half)sheen, 1), 1);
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
