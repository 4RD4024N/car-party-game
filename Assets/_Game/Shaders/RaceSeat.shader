// a grandstand's rows of seats (TrackGen's CurvedStandBuilder): the mesh is a plain strip along the row, single seats are cut out
// of it here, rounded, with a grip in the back, in two colours scattered through each other as stadiums do. Far off the gaps
// become a shade. UV0: metres along the row, 0..1 up the part; UV1.x: 0 the pan, 1 the back; UV1.y: the row
Shader "CarParty/Race Seat"
{
    Properties
    {
        _BaseColor ("Seats", Color) = (0.05, 0.42, 0.62, 1)
        _Second ("Some of them", Color) = (0.9, 0.9, 0.88, 1)
        _Mix ("Share of the second colour", Range(0, 1)) = 0.3
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Second;
            float _Mix, _Smoothness;
        CBUFFER_END

        #define RACE_HARD
        #include "RaceShared.hlsl"

        #define SEAT_PITCH 0.58

        // metres from the seat's middle, its number; clips what is not seat. Returns how much of the row reads as gap from afar
        float SeatCut(RaceVaryings input, out float2 at, out float number)
        {
            float x = (input.uv.x - 0.31) / SEAT_PITCH;
            number = floor(x);
            at = float2((frac(x) - 0.5) * SEAT_PITCH, input.uv.y);
            float fp = RaceFootprint(input.positionWS);
            float keep = RaceKeep(fp, 0.16);
            float high = at.y * 0.48;
            // the back: round shoulders; the pan: round front corners
            float2 q = abs(float2(at.x, input.uv.z > 0.5 ? high - 0.2 : 0.24 - high)) - float2(0.235, 0.27) + 0.11;
            float outside = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - 0.11;
            if (input.uv.z > 0.5 ? high < 0.2 : high > 0.2) outside = abs(at.x) - 0.235;
            clip(keep > 0.0 ? -outside + (1.0 - keep) * 0.12 : 1.0);
            return 1.0 - keep;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(RaceVaryings input, bool front : SV_IsFrontFace) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float2 at;
                float number;
                float blur = SeatCut(input, at, number);
                float row = round(input.uv.w);
                float key = MapHash21(float2(number, row * 7.0) + 2.3);
                // the second colour gathers in drifts instead of an even salt and pepper
                float drift = MapNoise(float2(number * 0.07, row * 0.22) + 5.0);
                float second = step(key, saturate((drift - 0.5) * 1.6 + _Mix));
                second = lerp(second, saturate((drift - 0.5) * 1.6 + _Mix), blur);
                half3 albedo = lerp(_BaseColor.rgb, _Second.rgb, second) * lerp(0.93, 1.05, frac(key * 9.7));
                float back = step(0.5, input.uv.z);
                float grip = back * RaceBox(abs(at.x), -1.0, 0.065, 0.01) * RaceBox(at.y, 0.74, 0.84, 0.03) * (1.0 - blur);
                float occlusion = lerp(lerp(0.62, 1.0, saturate(at.y * 2.2)), 1.0, 1.0 - back) * lerp(1.0, 0.86, blur);
                albedo *= 1.0 - 0.8 * grip;
                float3 n = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                // each seat is a shell: its middle lies deeper than its sides
                float3 along = normalize(cross(float3(0, 1, 0), n) + float3(1e-5, 0, 0));
                n = normalize(n - along * at.x * 1.9 * (1.0 - blur));
                return half4(RaceLit(input.positionWS, input.positionCS, input.pivotFog.w, n, albedo, 0, (half)_Smoothness, (half)occlusion), 1);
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
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE

            half Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float2 at;
                float number;
                SeatCut(input, at, number);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 Frag(RaceVaryings input, bool front : SV_IsFrontFace) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float2 at;
                float number;
                SeatCut(input, at, number);
                float3 n = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
