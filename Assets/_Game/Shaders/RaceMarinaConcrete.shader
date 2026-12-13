// Marina Gecesi's concrete (the barrier walls, the pit wall, the stands): cast concrete mottled in tone with pinholes, salt
// and rain streaks running down the faces, and on the walls (_Joints on) precast sections with dark joints, grime at the foot
// and black tyre rubs at wheel height. The walls' UV0 is metres along the run and up the face; everything else is laid by
// the world, so it holds on static-batched and placed models alike.
Shader "CarParty/Race Marina Concrete"
{
    Properties
    {
        [MainColor] _BaseColor ("Concrete", Color) = (0.86, 0.85, 0.82, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.18
        _Mottle ("Mottling", Range(0, 1)) = 0.5
        _Stains ("Salt and rain streaks", Range(0, 1)) = 0.5
        [Toggle] _Joints ("Precast wall sections (UV0 in metres)", Float) = 0
        _SectionLength ("Section (m)", Float) = 4
        _Grime ("Grime at the foot", Range(0, 1)) = 0.5
        _Scuffs ("Tyre rubs", Range(0, 1)) = 0.5
        _RubberColor ("Rubber", Color) = (0.1, 0.1, 0.105, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _RubberColor;
            float _Smoothness, _Mottle, _Stains, _Joints, _SectionLength, _Grime, _Scuffs;
        CBUFFER_END

        #include "RaceMarinaShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarinaVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(MarinaVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 flat = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float fp = MarinaFootprint(p);

                // world-laid noise on the face's own plane
                float3 w = pow(abs(flat), 4.0);
                w /= w.x + w.y + w.z;
                float mottle = MapFbm(p.zy * 0.35) * w.x + MapFbm(p.xz * 0.35) * w.y + MapFbm(p.xy * 0.35) * w.z;
                float keepFine = MarinaKeep(fp, 0.12);
                float fine = lerp(0.5, MapNoise(p.zy * 7.0) * w.x + MapNoise(p.xz * 7.0) * w.y + MapNoise(p.xy * 7.0) * w.z, keepFine);
                float2 cellPlane = w.x > max(w.y, w.z) ? p.zy : (w.y > w.z ? p.xz : p.xy);
                float pin = lerp(0.04, step(0.96, MapHash21(floor(cellPlane * 60.0))), MarinaKeep(fp, 0.02));
                float3 albedo = _BaseColor.rgb * (1.0 + (mottle - 0.5) * 0.35 * _Mottle) * (0.94 + 0.12 * fine) * (1.0 - 0.45 * pin);
                float smoothness = _Smoothness;
                float occlusion = 1.0;

                // streaks running down the upright faces, along a coordinate laid along the face
                float upright = saturate(1.0 - abs(flat.y) * 1.5);
                float3 along3 = normalize(cross(float3(0, 1, 0), flat + float3(1e-4, 0, 0)));
                float h = dot(p, along3);
                float streak = MapNoise(float2(h * 2.2, p.y * 0.22)) * MapNoise(float2(h * 0.6, 3.1));
                streak = lerp(0.2, streak, MarinaKeep(fp, 0.35));
                albedo *= 1.0 - _Stains * 0.4 * smoothstep(0.2, 0.55, streak) * upright;
                albedo = lerp(albedo, albedo * float3(1.04, 1.03, 1.0) + 0.03, _Stains * smoothstep(0.62, 0.8, mottle) * 0.5); // salt bloom

                // precast sections: each its own tone, dark joints, grime at the foot and tyre rubs at wheel height
                [branch] if (_Joints > 0.5)
                {
                    float along = input.uv.x, up = input.uv.y;
                    float L = max(_SectionLength, 0.5);
                    albedo *= 1.0 + (MapHash21(float2(floor(along / L), 2.9)) - 0.5) * 0.12;
                    float joint = MarinaLine((0.5 - abs(frac(along / L) - 0.5)) * L, 0.012, fp) * upright;
                    albedo *= 1.0 - 0.6 * joint;
                    occlusion -= 0.4 * joint;
                    float foot = (1.0 - smoothstep(0.0, 0.45, up)) * upright;
                    albedo *= 1.0 - _Grime * 0.45 * foot * (0.7 + 0.6 * mottle);
                    occlusion -= 0.2 * foot;
                    float rub = smoothstep(0.6, 0.8, MapNoise(float2(along * 0.22, 1.7)));
                    rub *= smoothstep(0.08, 0.16, up) * (1.0 - smoothstep(0.38, 0.6, up));
                    rub *= lerp(0.5, MapNoise(float2(along * 2.5, up * 14.0)), MarinaKeep(fp, 0.1)) * 1.5 * _Scuffs * upright;
                    albedo = lerp(albedo, _RubberColor.rgb, saturate(rub) * 0.85);
                    smoothness = lerp(smoothness, 0.35, saturate(rub));
                }

                float3 tu, tv;
                MarinaTangents(flat, tu, tv);
                float g0 = MapNoise(cellPlane * 18.0), gx = MapNoise(cellPlane * 18.0 + float2(0.05, 0.0)), gy = MapNoise(cellPlane * 18.0 + float2(0.0, 0.05));
                float3 n = MarinaTilt(flat, tu, tv, float2(gx - g0, gy - g0) * 1.2 * MarinaKeep(fp, 0.06));

                half3 colour = MarinaLit(input, n, v, (half3)albedo, 0, (half)saturate(smoothness), (half)saturate(occlusion), (half3)0);
                return half4(colour, 1);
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
    }
    FallBack Off
}
