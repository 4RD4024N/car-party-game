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
        _Grid ("Floor (middle x, middle z, plate to plate)", Vector) = (0, 0, 6, 0)
        _Fixed ("Plates laid by the floor's own pattern, not by object", Range(0, 1)) = 0
        _Lane ("Concrete: walkway painted this far from the middle (m), 0: none", Float) = 0
        _PitY ("Floor level, world y: walls glow going down from it", Float) = -10000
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
            float _Lit, _Heat, _Molten, _Wall, _Slab, _PitY, _Fixed, _Lane;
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
            #pragma multi_compile_local _ SPLEEF_FLOOR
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

            // square steel plates, a bolt in each corner
            static const float2 PlateSize = float2(4.5, 4.5);
            float Bolts(float2 p) { return smoothstep(0.13, 0.08, length(abs(p) - PlateSize * 0.5 + 0.34)); }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
            #ifdef SPLEEF_FLOOR
                SpleefSettle(input);
            #endif
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float made = floor(input.uv2.x * 5.0 + 0.5), open = saturate(input.uv2.y);
            #ifdef SPLEEF_FLOOR
                made = 5.0;
            #endif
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
                    // sheets four metres wide, each its own tone, screwed along their seams
                    float2 sheet = float2(x / 4.0, p.y / 9.0 + 0.5);
                    float seam = 1.0 - smoothstep(0.03, 0.05 + aa, (0.5 - abs(frac(sheet.x) - 0.5)) * 4.0);
                    n = normalize(n + tu * rib * 0.3 * near_ * (1.0 - window));
                    albedo = _BaseColor.rgb * lerp(0.8, 1.15, dirt) * lerp(0.86, 1.12, MapHash21(floor(sheet))) * lerp(1.0, 0.7, seam * saturate(1.5 - aa));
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
                    if (_Lane > 0.0 && n.y > 0.75)
                    {
                        // a walkway round the pit between two yellow lines, hatched on its inner side; feet and wheels have worn it
                        float2 w = abs(p.xz - _Grid.xy);
                        float d = max(w.y, w.y * 0.5 + w.x * 0.8660254) - _Lane;
                        float paintOn = max(smoothstep(0.14 + aa, 0.14, abs(d)), smoothstep(0.14 + aa, 0.14, abs(d - 3.4)));
                        float hatch = step(-1.5, d) * step(d, -0.3) * smoothstep(-0.1, 0.1, sin((p.x + p.z) * 2.6)) * saturate(near_ + 0.6);
                        float worn = lerp(0.35, 1.0, smoothstep(0.3, 0.55, MapFbm(p.xz * 0.7 + 5.0)));
                        albedo = lerp(albedo, half3(0.86, 0.6, 0.08), max(paintOn, hatch) * worn);
                    }
                    smoothness = 0.15;
                }
                else if (made > 4.5)
                {
                #ifdef SPLEEF_FLOOR
                    float2 w = input.rest.xz;
                    float high = spleefAt.y;
                #else
                    // the plates that stay round the pit run on in the same pattern
                    float2 w = p.xz - _Grid.xy;
                    float high = 0.5;
                #endif
                    float2 q, slot;
                    float side;
                    SpleefPaving(w, PlateSize, 0.5, q, slot, side);
                    float top = smoothstep(0.8, 0.97, n.y), odd = MapHash21(slot + 2.3);
                    float2 seed = MapHash22(slot + 0.7) * 43.0;
                    // the lugs run out towards the plate's edge
                    float inside = smoothstep(0.3, 0.75, side);
                    const float e = 0.025;
                    float bolt = Bolts(q);
                    float h0 = Tread(q) * inside, hx = Tread(q + float2(e, 0)) * inside, hz = Tread(q + float2(0, e)) * inside;
                    n = SpleefBend(n, float3(1, 0, 0), float3(0, 0, 1), h0 + bolt * 1.4, hx + Bolts(q + float2(e, 0)) * 1.4, hz + Bolts(q + float2(0, e)) * 1.4, e, 0.012 * top * near_);
                    float wear = MapFbm(q * 0.42 + seed);
                    albedo = lerp(_PlateA.rgb, _PlateB.rgb, odd) * lerp(0.94, 1.07, wear);
                    albedo *= 1.0 + 0.16 * h0 * top * near_;
                    albedo = lerp(albedo, _PlateA.rgb * 1.7, bolt * top * near_);
                    if (_Fixed > 0.5) albedo *= 0.62 * lerp(1.0, 0.3, smoothstep(0.07, 0.02, side));
                    // heat has coloured the plate's own edge
                    float rim = smoothstep(0.3, 0.0, side);
                    albedo = lerp(albedo, half3(0.3, 0.17, 0.1), rim * 0.35 * (1.0 - _Fixed));
                    smoothness = lerp(0.42, 0.55, wear);
                    float low = saturate(0.5 - high);
                    emission = _Under.rgb * (1.0 - top) * low * low * 0.9;
                #ifdef SPLEEF_FLOOR
                    // the pit shines up between the plates
                    float slit = 1.0 - smoothstep(0.018, 0.035 + aa, side);
                    albedo *= 1.0 - 0.8 * slit * top;
                    emission += _Under.rgb * half3(0.42, 0.62, 0.3) * slit * top * saturate(0.06 / (0.04 + aa * 0.5));
                #endif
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
                float sunk = saturate((_PitY - p.y) / 7.5) * step(-9999.0, _PitY) * (1.0 - abs(n.y));
                emission += _Under.rgb * (albedo + 0.06) * sunk * sunk * 3.0;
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
            #pragma multi_compile_local _ SPLEEF_FLOOR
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
            #pragma multi_compile_local _ SPLEEF_FLOOR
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
            #pragma multi_compile_local _ SPLEEF_FLOOR
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
