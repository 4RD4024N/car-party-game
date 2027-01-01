// the hard, shiny things of a dyno hall: painted and bare steel, knurled drums, chequer plate, glazed tiles, rubber, lamps. One colour
// each, drawn in the object's place in the world from three sides, its wear on the edges people and tyres touch left to the gloss
Shader "CarParty/Hall Gloss"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0.5, 0.5, 0.5, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Gloss", Range(0, 1)) = 0.6
        [Enum(Plain, 0, Brushed, 1, Knurled, 2, Tiles, 3, Chequer plate, 4, Perforated, 5, Lit room behind glass, 6)] _Pattern ("Pattern", Float) = 0
        _Size ("Its size (m)", Float) = 0.2
        _Grime ("Grime and handling", Range(0, 1)) = 0.3
        _Foot ("Dirt by the floor", Range(0, 1)) = 0.3
        [HDR] _EmissionColor ("Light of its own", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SafeReflection.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _EmissionColor;
            float _Metallic, _Smoothness, _Pattern, _Size, _Grime, _Foot;
        CBUFFER_END

        #include "HallShared.hlsl"
        #include "MapSets.hlsl"
        float _HallFoot;            // the hall floor's height (DynoHall)
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HallVert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            // what a lit window shows: a room behind each _Size of glass, shelves on its back wall, a lamp under its ceiling
            half3 Room(float3 p, float3 n, float fp)
            {
                const float high = 3.7, deep = 2.6;
                float3 v = -GetWorldSpaceNormalizeViewDir(p), along = abs(n.x) > abs(n.z) ? float3(0, 0, 1) : float3(1, 0, 0);
                float u = dot(p, along), y = p.y - _HallFoot, cell = floor(u / _Size), d = max(-dot(v, n), 0.05);
                u -= cell * _Size;
                float h = dot(v, along);
                h = abs(h) < 1e-4 ? 1e-4 : h;
                float up = abs(v.y) < 1e-4 ? 1e-4 : v.y;
                float tx = ((h > 0.0 ? _Size : 0.0) - u) / h, ty = ((up > 0.0 ? high : 0.0) - y) / up, tz = deep / d, t = min(tx, min(ty, tz));
                float2 at = float2(u + h * t, y + up * t);
                half3 c = 0.36;
                if (t == tz)
                {
                    c = half3(0.52, 0.5, 0.47);
                    float2 shelf = float2(at.x / 0.24, at.y / 0.52), id = floor(shelf);
                    float2 rnd = MapHash22(id + cell * 17.0), f = frac(shelf);
                    float in_ = step(0.3, at.x) * step(at.x, _Size - 0.3) * step(at.y, 2.6);
                    half3 thing = lerp(half3(0.75, 0.3, 0.16), half3(0.2, 0.42, 0.6), rnd.x) * (0.35 + rnd.y);
                    half3 row = f.y < 0.08 ? half3(0.14, 0.13, 0.12) : f.y < 0.35 + 0.5 * rnd.x && abs(f.x - 0.5) < 0.42 && rnd.y > 0.2 ? thing : half3(0.2, 0.19, 0.18);
                    c = lerp(c, lerp(half3(0.27, 0.25, 0.23), row, RaceKeep(fp, 0.2)), in_);
                }
                else if (t == ty) c = up > 0.0 ? (abs(at.x - _Size * 0.5) < 0.55 && abs(d * t - 1.2) < 0.2 ? 3.2 : 0.5) : half3(0.2, 0.17, 0.15);
                return c * lerp(0.55, 1.15, saturate(at.y / high));
            }

            half4 Frag(HallVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = input.positionWS, n = normalize(input.normalWS), an = abs(n);
                float fp = RaceFootprint(p);
                // the plane this face mostly lies in
                float2 w = an.y > max(an.x, an.z) ? p.xz : an.x > an.z ? p.zy : p.xy;
                float3 tu = an.x > max(an.y, an.z) ? float3(0, 0, 1) : float3(1, 0, 0), tv = an.y > max(an.x, an.z) ? float3(0, 0, 1) : float3(0, 1, 0);
                half3 albedo = _BaseColor.rgb;
                float gloss = _Smoothness, cavity = 1.0;
                float2 lean = 0;
                float smear = MapFbm(w * 1.7 + 3.0), fine = MapFbm(w * 7.0 + 8.0);
                gloss *= 1.0 - _Grime * 0.5 * smoothstep(0.4, 0.75, smear);
                albedo *= 1.0 - _Grime * 0.35 * smoothstep(0.5, 0.85, smear * 0.6 + fine * 0.4);

                half3 glow = _EmissionColor.rgb;
                [branch] if (_Pattern > 5.5)
                {
                    glow *= Room(p, n, fp);
                }
                else if (_Pattern > 4.5)
                {
                    float2 f = (frac(w / _Size) - 0.5) * _Size;
                    float hole = 1.0 - smoothstep(_Size * 0.26, _Size * 0.30 + fp, length(f));
                    float keep = RaceKeep(fp, _Size * 0.6);
                    albedo *= 1.0 - lerp(0.22, hole * 0.85, keep);
                    gloss *= 1.0 - hole * keep;
                }
                else if (_Pattern > 3.5)
                {
                    // raised lozenges, each pair turned against the next
                    float2 c = floor(w / _Size), f = frac(w / _Size) - 0.5;
                    float turn = fmod(abs(c.x + c.y), 2.0) < 0.5 ? 1.0 : -1.0;
                    float2 r = float2(f.x + f.y * turn, f.y - f.x * turn) * 0.7071;
                    float d = length(r * float2(1.0, 4.2));
                    float keep = RaceKeep(fp, _Size * 0.4);
                    float bump = (1.0 - smoothstep(0.26, 0.42, d)) * keep;
                    float2 slope = r * float2(1.0, 17.6) / max(d, 0.05) * smoothstep(0.24, 0.32, d) * (1.0 - smoothstep(0.36, 0.44, d)) * keep;
                    lean = float2(slope.x - slope.y * turn, slope.x * turn + slope.y) * 0.16;
                    albedo *= lerp(0.8, 1.15, lerp(0.35, bump, keep));
                    gloss = saturate(gloss + 0.16 * bump);
                }
                else if (_Pattern > 2.5)
                {
                    float2 c = floor(w / _Size), f = abs(frac(w / _Size) - 0.5) * _Size;
                    float in_ = _Size * 0.5 - max(f.x, f.y);
                    float keep = RaceKeep(fp, 0.02);
                    float joint = (1.0 - smoothstep(0.003, 0.006, in_)) * keep;
                    float2 tone = MapHash22(c);
                    albedo *= 0.94 + 0.12 * tone.x;
                    albedo = lerp(albedo, half3(0.24, 0.23, 0.21), joint);
                    gloss *= 1.0 - 0.8 * joint;
                    lean = (tone - 0.5) * 0.016;
                }
                else if (_Pattern > 1.5)
                {
                    float2 k = abs(frac(float2(w.x + w.y, w.x - w.y) / _Size) - 0.5);
                    float keep = RaceKeep(fp, _Size * 0.5);
                    float ridge = smoothstep(0.05, 0.4, min(k.x, k.y));
                    albedo *= lerp(0.8, 0.45 + 0.75 * ridge, keep);
                    gloss *= lerp(0.8, 0.7 + 0.4 * ridge, keep);
                }
                else if (_Pattern > 0.5)
                {
                    float grain = MapNoise(float2(w.x * 2.0, w.y * 160.0)) * 0.6 + MapNoise(float2(w.x * 5.0 + 3.0, w.y * 430.0)) * 0.4;
                    grain = lerp(0.5, grain, RaceKeep(fp, 0.008));
                    albedo *= 0.86 + 0.28 * grain;
                    gloss *= 0.85 + 0.3 * grain;
                }
                // what the floor throws up at whatever stands on it
                float foot = (1.0 - smoothstep(0.0, 0.28 + 0.25 * smear, p.y - _HallFoot)) * (1.0 - an.y) * _Foot;
                albedo *= 1.0 - 0.5 * foot;
                gloss *= 1.0 - 0.5 * foot;
                n = normalize(n + tu * lean.x + tv * lean.y);
                return half4(HallLit(input, n, albedo, _Metallic, saturate(gloss), lerp(1.0, 0.7, foot), glow), 1);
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex HallVert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 Normals(HallVaryings input) : SV_Target
            {
                half gloss = 0;
                #if defined(_WRITE_SMOOTHNESS)
                    gloss = _Smoothness;
                #endif
                return HallNormals(normalize(input.normalWS), gloss);
            }
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
