// everything of wax and honey in the Hive (NumberFloorMode.NumberHive), models from ArtSource/Maps/_build/NumberHiveModels.py
// second UV x says what it is: 0 wax, 0.5 wax cap, 1 honey; y the light reaching it (honey: how thick it is)
// honey is seen through: light loses blue, then green, along its way in it, so thin is gold and deep is dark amber
// _Floor 1: a floor cell, the eye looks down through its honey at the comb's walls and bottom; _Flow: honey runs down (m/s); _Pool 1: it lies and turns slowly
Shader "CarParty/Hive Comb"
{
    Properties
    {
        _Wax ("Wax", Color) = (0.82, 0.58, 0.35, 1)
        _WaxDeep ("Wax, deep in a cell", Color) = (0.2, 0.075, 0.02, 1)
        _WaxCap ("Wax caps", Color) = (0.92, 0.76, 0.55, 1)
        _WaxGloss ("Wax smoothness", Range(0, 1)) = 0.38
        _WaxGlow ("Light through the wax", Range(0, 1)) = 0.16
        _Ribs ("Streaks down it (propolis)", Range(0, 1)) = 0
        _Clear ("Honey, a drop", Color) = (1, 0.86, 0.5, 1)
        _Absorb ("Honey takes (per m)", Vector) = (0.12, 0.68, 2.9, 0)
        _Deep ("Honey, thickest (m)", Float) = 1.3
        _Through ("Honey, light through it", Range(0, 2)) = 0.85
        _Gloss ("Honey smoothness", Range(0, 1)) = 0.88
        _Flow ("Honey runs (m/s)", Float) = 0
        _Pool ("Honey lies level", Range(0, 1)) = 0
        _Floor ("Floor cell", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Wax, _WaxDeep, _WaxCap, _Clear;
            float4 _Absorb;
            float _WaxGloss, _WaxGlow, _Ribs, _Deep, _Through, _Gloss, _Flow, _Pool, _Floor;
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

            float HexReach(float2 p)
            {
                p = abs(p);
                return max(p.x, p.x * 0.5 + p.y * 0.8660254);
            }

            // folds of the honey's skin
            float Folds(float2 q)
            {
                if (_Pool > 0.5)
                {
                    float2 bend = float2(MapNoise(q * 0.035 + _Time.y * 0.02), MapNoise(q * 0.035 + 7.7 - _Time.y * 0.017)) * 3.0;
                    return MapNoise(q * float2(0.05, 0.11) + bend);
                }
                return MapNoise(float2(q.x * 0.9, (q.y + _Time.y * _Flow) * 0.28));
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float honey = step(0.75, input.uv2.x), cap = step(0.25, input.uv2.x) * (1.0 - honey);
                float open = saturate(input.uv2.y);

                float3 tu, tv;
                SpleefTangents(n, tu, tv);
                float2 face = abs(n.y) > 0.75 ? p.xz : float2(dot(p, tu), p.y);
                float far = saturate(1.0 - length(fwidth(face)) * 1.5);
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));

                // wax: soft tone, light in its thin edges, darkness gathering in the cells
                float tone = MapFbm(face * 0.13);
                half3 wax = lerp(_Wax.rgb, _WaxCap.rgb, cap) * lerp(0.84, 1.12, tone);
                float ribs = MapNoise(float2(atan2(p.x - input.pivotWS.x, p.z - input.pivotWS.z) * 30.0, p.y * 0.05)) * 0.7 + MapNoise(float2(atan2(p.x - input.pivotWS.x, p.z - input.pivotWS.z) * 95.0, p.y * 0.12)) * 0.3;
                wax *= lerp(1.0, 0.55 + 0.9 * ribs, _Ribs);
                wax = lerp(_WaxDeep.rgb, wax, smoothstep(0.0, 1.0, open));
                const float e = 0.12;
                float2 c = face * lerp(0.9, 1.8, cap);
                float3 waxN = SpleefBend(n, tu, tv, MapNoise(c), MapNoise(c + float2(e, 0.0)), MapNoise(c + float2(0.0, e)), e, 0.09 * far);

                // honey
                float3 su = abs(n.y) > 0.75 ? float3(1, 0, 0) : tu, sv = abs(n.y) > 0.75 ? float3(0, 0, 1) : float3(0, 1, 0);
                const float w = 0.4;
                float h = Folds(face);
                float3 honeyN = SpleefBend(n, su, sv, h, Folds(face + float2(w, 0.0)), Folds(face + float2(0.0, w)), w, (_Pool > 0.5 ? 0.9 : 0.28) * (1.0 - _Floor));
                float nv = saturate(dot(honeyN, v));
                float way = _Deep * open * (0.18 + 0.82 * nv) * lerp(1.0, 0.45 + 1.1 * h, _Pool);
                half3 behind = _Clear.rgb;
                if (_Floor > 0.5 && honey > 0.5)
                {
                    float2 at = p.xz - input.pivotWS.xz;
                    float3 down = refract(-v, n, 0.69);
                    float run = 1.5 / max(-down.y, 0.2);
                    float2 low = at + down.xz * run;
                    float here = HexReach(at), there = HexReach(low), wall = 2.2;
                    float t = there > wall ? saturate((wall - here) / max(there - here, 1e-3)) : 1.0;
                    way = max(run * t, 0.12);
                    // the walls lit from above, the bottom three leaning faces
                    float side = 0.95 - 0.45 * t;
                    float2 to = normalize(low + 1e-4);
                    float leaf = 0.62 + 0.16 * step(0.0, to.x) + 0.14 * step(0.35, to.y);
                    behind = _WaxCap.rgb * (t < 0.999 ? side : leaf);
                    // a few bubbles caught in it
                    float2 b = (at + down.xz * 0.35) * 1.15, id = floor(b);
                    float2 rnd = MapHash22(id + floor(input.pivotWS.xz));
                    float2 off = frac(b) - 0.5 - (rnd - 0.5) * 0.6;
                    float r = 0.05 + 0.09 * rnd.y, d = length(off), aa = max(fwidth(d), 1e-3);
                    float bubble = step(rnd.x, 0.16) * smoothstep(r + aa, r - aa, d) * smoothstep(r * 0.45, r, d) * far;
                    way *= 1.0 - 0.45 * bubble;
                }
                half3 amber = behind * exp(-_Absorb.rgb * way);

                n = honey > 0.5 ? honeyN : waxN;
                half3 albedo = lerp(wax, amber * 0.45, honey);
                half3 around = SampleSH(n) + sun.color * (0.16 + 0.3 * sun.shadowAttenuation);
                half3 emission = lerp(wax * around * _WaxGlow * open, amber * around * _Through, honey);
                // a clean glint where the light comes off it
                float glint = smoothstep(0.955, 0.985, saturate(dot(n, normalize(sun.direction + v)))) * sun.shadowAttenuation;
                emission += honey * glint * half3(1.0, 0.9, 0.68) * lerp(0.75, 0.35, max(_Pool, _Floor));
                half smoothness = lerp(_WaxGloss * open, _Gloss, honey);
                half3 colour = SpleefLit(input, n, v, albedo, 0.0, smoothness, lerp(lerp(0.25, 1.0, open), 1.0, honey), emission);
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

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
