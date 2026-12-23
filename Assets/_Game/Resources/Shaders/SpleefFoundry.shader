// everything of the Foundry (SpleefMode.Map.Foundry), models from ArtSource/Maps/_build/SpleefFoundryModels.py
// second UV x says what it is: 0 painted steel, 0.2 bare steel, 0.4 brick, 0.6 molten metal, 0.8 lamps, 1 floor plate; y the light reaching it
// _Molten 1: the pit's metal, dark crust plates drifting on it; _Wall 1: the hall's ribbed sheet with a band of dusk-lit windows; _Slab 1: plain concrete
// _Heat (each frame, SpleefKitchenRig): the furnace opens, its metal brightens
Shader "CarParty/Spleef Foundry"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _PlateA ("Plate", Color) = (0.27, 0.29, 0.32, 1)
        _PlateB ("Plate, every other", Color) = (0.21, 0.225, 0.25, 1)
        [HDR] _Hot ("Metal, hottest", Color) = (3.1, 1.02, 0.14, 1)
        [HDR] _Warm ("Metal, cooling", Color) = (1.5, 0.19, 0.015, 1)
        _Crust ("Crust", Color) = (0.045, 0.028, 0.025, 1)
        _Under ("Light from the pit", Color) = (1, 0.36, 0.08, 1)
        _Lit ("Lamps", Float) = 2.6
        _Grid ("Grid (origin x, origin z, plate size)", Vector) = (0, 0, 6.5, 0)
        _Band ("Windows (foot y, height)", Vector) = (0, 1, 0, 0)
        [HDR] _Dusk ("Sky in the windows", Color) = (0.55, 0.75, 1.05, 1)
        _Heat ("Furnace open", Range(0, 1)) = 0
        _Molten ("The pit", Range(0, 1)) = 0
        _Wall ("Hall wall", Range(0, 1)) = 0
        _Slab ("Concrete", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _PlateA, _PlateB, _Hot, _Warm, _Crust, _Under, _Dusk;
            float4 _Grid, _Band;
            float _Lit, _Heat, _Molten, _Wall, _Slab;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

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

            half3 Metal(float hot)
            {
                return lerp(_Warm.rgb * lerp(0.35, 1.0, saturate(hot * 2.0)), _Hot.rgb, saturate(hot * 1.6 - 0.6));
            }

            // crust on moving metal: x how hot it shows, y the crust's height
            float2 Skin(float2 q, float2 run)
            {
                float2 bend = float2(MapNoise(q * 0.07 + _Time.y * 0.025), MapNoise(q * 0.07 + 6.1 - _Time.y * 0.021)) * 6.0;
                float2 c = (q + run * _Time.y) * 0.115 + bend * 0.16;
                float d = MapCrack(c), fine = MapCrack(c * 2.7 + 4.0);
                float bare = smoothstep(0.42, 0.66, MapFbm(q * 0.03 + bend * 0.1 + 2.0));
                float hot = max(smoothstep(0.17, 0.02, d), 0.5 * smoothstep(0.12, 0.01, fine));
                return float2(max(hot, bare * 0.8), saturate(d * 4.0) * (1.0 - bare));
            }

            // tread of a plate (m from its middle): raised lozenges lying across each other
            float Tread(float2 p)
            {
                float2 q = p / 0.42, i = floor(q), f = frac(q) - 0.5;
                f = fmod(abs(i.x + i.y), 2.0) < 0.5 ? float2(f.x + f.y, f.y - f.x) : float2(f.x - f.y, f.x + f.y);
                return smoothstep(1.0, 0.55, length(f * float2(1.55, 5.2)));
            }

            // frame and the eight bolts of a plate
            float2 Frame(float2 p)
            {
                float2 b = abs(p);
                float side = max(b.x, b.y);
                float groove = smoothstep(0.07, 0.0, abs(side - 2.62));
                float2 c = abs(b - float2(2.88, 2.88));
                float bolt = min(length(c), min(length(b - float2(2.88, 0.0)), length(b - float2(0.0, 2.88))));
                return float2(groove, smoothstep(0.15, 0.1, bolt));
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float made = floor(input.uv2.x * 5.0 + 0.5), open = saturate(input.uv2.y);
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                half3 albedo = paint, emission = 0.0;
                float smoothness = 0.35, occlusion = lerp(0.35, 1.0, open);
                float3 tu, tv;
                SpleefTangents(n, tu, tv);
                float2 face = abs(n.y) > 0.75 ? p.xz : float2(dot(p, tu), p.y);
                float aa = max(length(fwidth(face)), 1e-3), near_ = saturate(1.5 - aa * 9.0);
                // the pit lights what faces down and what stands low
                float from = saturate(0.5 - 0.5 * n.y);

                if (_Molten > 0.5)
                {
                    float2 s = Skin(p.xz, float2(0.0, -0.5));
                    float sx = Skin(p.xz + float2(0.4, 0.0), float2(0.0, -0.5)).y, sz = Skin(p.xz + float2(0.0, 0.4), float2(0.0, -0.5)).y;
                    n = SpleefBend(n, float3(1, 0, 0), float3(0, 0, 1), s.y, sx, sz, 0.4, 0.25);
                    float beat = 0.92 + 0.08 * sin(_Time.y * 0.8 + p.x * 0.05);
                    albedo = _Crust.rgb;
                    emission = Metal(s.x) * smoothstep(0.02, 0.35, s.x) * beat + _Warm.rgb * 0.05;
                    smoothness = 0.25;
                }
                else if (_Wall > 0.5)
                {
                    float x = dot(p, tu);
                    float rib = sin(x * 5.2);
                    float up = (p.y - _Band.x) / max(_Band.y, 0.1);
                    float window = step(0.0, up) * step(up, 1.0) * step(abs(n.y), 0.5);
                    float2 pane = float2(x / 2.6, up * 4.0), f = abs(frac(pane) - 0.5);
                    float bar = max(smoothstep(0.45 - aa * 0.4, 0.45, f.x), smoothstep(0.455 - aa * 0.4, 0.46, f.y));
                    bar = max(bar, smoothstep(0.476, 0.48, abs(frac(x / 13.0) - 0.5)));
                    float dirt = MapFbm(float2(x * 0.09, p.y * 0.025)), lit = lerp(0.6, 1.0, MapHash21(floor(pane))) * lerp(0.75, 1.1, dirt);
                    n = normalize(n + tu * rib * 0.3 * near_ * (1.0 - window));
                    albedo = _BaseColor.rgb * lerp(0.8, 1.15, dirt);
                    // soot climbs from the floor, sheets overlap every nine metres
                    albedo *= lerp(1.0, 0.8, smoothstep(0.12 + aa, 0.0, abs(frac(p.y / 9.0) - 0.5) * 9.0));
                    albedo = lerp(albedo, _BaseColor.rgb * 0.5, window * bar);
                    emission = _Dusk.rgb * window * (1.0 - bar) * lit;
                    albedo *= 1.0 - window * (1.0 - bar);
                    smoothness = 0.2;
                }
                else if (_Slab > 0.5)
                {
                    float2 j = abs(frac(face / 7.5) - 0.5) * 7.5;
                    float joint = smoothstep(0.07 + aa, 0.03, 3.75 - max(j.x, j.y));
                    albedo = _BaseColor.rgb * lerp(0.82, 1.14, MapFbm(face * 0.21)) * lerp(1.0, 0.55, joint * saturate(near_ + 0.4));
                    smoothness = 0.15;
                }
                else if (made > 4.5)
                {
                    float3 lp = SpleefLocal(input);
                    float2 slot = floor((input.pivotWS.xz - _Grid.xy) / max(_Grid.z, 0.01));
                    float top = smoothstep(0.8, 0.97, n.y), odd = frac((slot.x + slot.y) * 0.5) * 2.0;
                    float2 q = lp.xz, seed = MapHash22(slot + 0.7) * 43.0;
                    float2 fr = Frame(q);
                    float inside = step(max(abs(q.x), abs(q.y)), 2.5);
                    const float e = 0.025;
                    float h0 = Tread(q) * inside, hx = Tread(q + float2(e, 0)) * inside, hz = Tread(q + float2(0, e)) * inside;
                    float2 bx = Frame(q + float2(e, 0)), bz = Frame(q + float2(0, e));
                    float3 ax = normalize(GetObjectToWorldMatrix()._m00_m10_m20), az = normalize(GetObjectToWorldMatrix()._m02_m12_m22);
                    n = SpleefBend(n, ax, az, h0 + (fr.y - fr.x) * 1.4, hx + (bx.y - bx.x) * 1.4, hz + (bz.y - bz.x) * 1.4, e, 0.022 * top * near_);
                    float wear = MapFbm(q * 0.42 + seed);
                    albedo = lerp(_PlateA.rgb, _PlateB.rgb, odd) * lerp(0.86, 1.16, wear);
                    albedo *= 1.0 + 0.55 * h0 * top * near_;
                    albedo = lerp(albedo, albedo * 0.4, fr.x * top);
                    albedo = lerp(albedo, _PlateA.rgb * 1.7, fr.y * top * near_);
                    // heat has coloured the plate's own edge
                    float rim = smoothstep(0.3, 0.0, 3.2 - max(abs(q.x), abs(q.y)));
                    albedo = lerp(albedo, half3(0.3, 0.17, 0.1), rim * 0.35);
                    smoothness = lerp(0.42, 0.55, wear);
                    float low = saturate(0.5 - lp.y);
                    emission = _Under.rgb * (1.0 - top) * low * low * 0.9;
                }
                else if (made > 3.5) emission = paint * _Lit;
                else if (made > 2.5)
                {
                    float2 run = abs(n.y) > 0.75 ? float2(0.0, 2.2) : 0.0;
                    float s = Skin(face * 2.2 + input.pivotWS.xz, run).x;
                    albedo = _Crust.rgb;
                    emission = Metal(saturate(0.55 + 0.45 * s) * lerp(0.6, 1.0, open)) * lerp(0.75, 1.5, _Heat) * lerp(0.55, 1.0, open);
                }
                else if (made > 1.5)
                {
                    float2 q = face / float2(1.1, 0.5);
                    q.x += 0.5 * fmod(abs(floor(q.y)), 2.0);
                    float2 f = abs(frac(q) - 0.5);
                    float joint = max(smoothstep(0.455, 0.475, f.x), smoothstep(0.42, 0.455, f.y)) * near_;
                    albedo *= lerp(0.82, 1.16, MapHash21(floor(q))) * lerp(1.0, 0.5, joint) * lerp(0.5, 1.0, open);
                    smoothness = 0.12;
                }
                else if (made > 0.5)
                {
                    float up = reflect(-v, n).y;
                    albedo *= lerp(0.55, 1.15, smoothstep(-0.1, 0.35, up)) * lerp(0.92, 1.08, MapNoise(face * float2(0.4, 6.0)));
                    smoothness = 0.55;
                    emission = _Under.rgb * smoothstep(0.0, -0.6, up) * 0.12;
                }
                else
                {
                    // paint: soft tone, soot under ledges
                    albedo *= lerp(0.86, 1.1, MapFbm(face * 0.35));
                    smoothness = 0.38;
                }
                if (_Molten < 0.5) emission += albedo * _Under.rgb * (from * from * 0.8 + 0.05);
                half3 colour = SpleefLit(input, n, v, albedo, 0.0, smoothness, occlusion, emission);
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
