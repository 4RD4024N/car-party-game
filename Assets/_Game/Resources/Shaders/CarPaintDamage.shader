// car paint with damage (docs/IMPACT_PLAN.md 6.2); UV3 mask: x scratches, y soot
// mask written by CarDamage from replayed hits, same on every machine; none = untouched
// marks in car space (_DirtFrame from CarDirt: y up from tyre bottoms, lean removed)
// also paint finish (CarVisuals.PaintFinish) and road grime (_Dirt)
Shader "CarParty/Car Paint Damage"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
        _BaseMap("Albedo", 2D) = "white" {}
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = 0.5
        _ClearCoat("Clear coat (the lacquer's shine over the paint)", Range(0,1)) = 1
        _ClearCoatSmoothness("Clear coat smoothness", Range(0,1)) = 0.93
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _EmissionMap("Emission map", 2D) = "white" {}
        _Flake("Metallic flakes", Range(0,1)) = 0
        _Pearl("Pearl colour shift", Range(0,1)) = 0
        _PearlColor("Pearl second colour (a: 1 use it, 0 hue shift)", Color) = (1,1,1,0)
        _Dirt("Dirt", Range(0,1)) = 0
        _DirtColor("Dirt colour", Color) = (0.34,0.28,0.21,1)
        _ScratchColor("Smear of what was hit (alpha: how much)", Color) = (0.8,0.8,0.8,0)
        _ScratchScale("Scratch detail (per metre, object space)", Float) = 9
        _Crack("Cracked (glass)", Range(0,1)) = 0
        _CrackScale("Crack cells (per metre, object space)", Float) = 3.5
        _CrackCenter("Where the cracks start (object space; w: radius in metres)", Vector) = (0,0,0,0.9)
        [HideInInspector] _Cutoff("Alpha cutoff", Float) = 0.5
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #define _CLEARCOAT 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Game/Shaders/SafeReflection.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _EmissionColor, _ScratchColor, _CrackCenter, _DirtColor, _PearlColor;
            float4x4 _DirtFrame;
            float _Metallic, _Smoothness, _ClearCoat, _ClearCoatSmoothness, _ScratchScale, _Cutoff, _Cull, _Crack, _CrackScale;
            float _Flake, _Pearl, _Dirt;
        CBUFFER_END
        // globals from Fx.MapLook (0 when it has not run)
        float _CarRim;
        float4 _MapRimColour;
        #include "CarSurface.hlsl"
        #include "CarMirror.hlsl"

        // uv.x runs along the line (m), density rows per metre across; px is metres per pixel
        float Lines(float2 uv, float density, float amount, float px, float seed)
        {
            float row = uv.y * density + (Noise3(float3(uv.x * 1.3, uv.y * density * 0.05, seed)) - 0.5) * 1.8;
            float id = floor(row);
            float h = Hash1(id + seed * 13.0);
            float along = Noise3(float3(uv.x * lerp(0.9, 3.2, h), h * 57.0, seed + 3.3));
            float on = smoothstep(1.0 - amount, 1.08 - amount, along * 0.65 + h * 0.35) * step(0.001, amount);
            float width = lerp(0.05, 0.24, Hash1(id + 17.3 + seed));
            float aa = px * density;
            float drawn = 1.0 - smoothstep(width, width + max(aa, 0.03), abs(frac(row) - 0.5));
            return on * lerp(drawn, width * 2.0, saturate(aa - 0.4));
        }

        // Lines once its rows are under a pixel: what share of the surface they cover on average
        float LinesMean(float amount)
        {
            return 0.29 * smoothstep(0.21, 0.87, amount) * step(0.001, amount);
        }

        // rows thinner than a pixel (aa past 1.4 is already flat in Lines) fade to their average and are not computed
        float LinesFar(float2 uv, float density, float amount, float px, float seed)
        {
            float fade = saturate(2.4 - px * density);
            float mean = LinesMean(amount);
            if (fade <= 0.0) return mean;
            return lerp(mean, Lines(uv, density, amount, px, seed), fade);
        }

        void ScrapePlane(float2 uv, float w, float k, float px, inout float hair, inout float gouge, inout float streak)
        {
            if (w < 0.02) return;
            hair += w * LinesFar(uv, 150.0, saturate(k * 1.7), px, 1.0);
            gouge += w * LinesFar(uv, 36.0, saturate((k - 0.12) * 1.5), px, 2.0);
            streak += w * Noise3(float3(uv.x * 1.4, uv.y * 42.0, 9.1));
        }

        void Scrapes(float3 p, float3 n, float k, float px, out float hair, out float gouge, out float streak)
        {
            float3 w = abs(n);
            w *= w; w *= w;
            w /= w.x + w.y + w.z + 1e-4;
            hair = 0.0; gouge = 0.0; streak = 0.0;
            ScrapePlane(float2(p.z, p.y + p.z * 0.07), w.x, k, px, hair, gouge, streak);
            ScrapePlane(float2(p.x, p.y - p.x * 0.05), w.z, k, px, hair, gouge, streak);
            ScrapePlane(float2(p.z, p.x + p.z * 0.04), w.y, k, px, hair, gouge, streak);
        }

        // crash marks lightest to worst, soot on top; height (m, inout) feeds the bump
        // paint (inout) drops to 0 where something covers the paint: grime, chips, bare metal, soot
        void Grime(float3 p, float3 n, float px, inout half3 albedo, inout half metallic, inout half smoothness, inout half coat, inout float height,
            inout half paint)
        {
            if (_Dirt <= 0.001) return;
            GrimeLayers g = Grimed(p, n, _Dirt, px);
            paint *= (half)(1.0 - g.cover);
            albedo = lerp(albedo, GrimeColour(g, _DirtColor.rgb), g.cover * 0.95);
            metallic = lerp(metallic, 0.0, g.cover);
            smoothness = lerp(smoothness, lerp(0.07, 0.42, g.wet), g.cover);
            coat *= 1.0 - saturate(g.cover * 1.8);
            height += g.height;
        }

        void Damage(float2 mask, float3 p, float3 n, float px, inout half3 albedo, inout half metallic, inout half smoothness, inout half coat,
            inout float fineHeight, inout float height, inout half paint)
        {
            float scratch = saturate(mask.x);
            float soot = saturate(mask.y);
            if (scratch + soot <= 0.001) return;
            float broad = Noise3(p * 2.2 + 4.1);
            float mid = Noise3(p * 9.0 + 7.3);
            // 25 mm grain: its average once it is under a pixel
            float fineFade = saturate(3.0 - px * 80.0);
            float fine = 0.5;
            if (fineFade > 0.0) fine = lerp(0.5, Noise3(p * 40.0 + 1.9), fineFade);

            if (scratch > 0.001)
            {
                float k = saturate(scratch * (0.7 + 0.7 * broad) + (mid - 0.5) * 0.3 * smoothstep(0.0, 0.12, scratch));
                float hair, gouge, streak;
                Scrapes(p, n, k, px, hair, gouge, streak);

                half grey = dot(albedo, half3(0.299, 0.587, 0.114));
                float scuff = smoothstep(0.04, 0.35, k) * (0.55 + 0.45 * streak);
                albedo = lerp(albedo, lerp(albedo, grey.xxx, 0.4) * 0.92 + 0.07, scuff * 0.5);
                albedo = lerp(albedo, albedo * 0.45 + 0.5, hair * 0.6);

                float flake = k + (mid - 0.5) * 0.36 + (fine - 0.5) * 0.14;
                float chip = smoothstep(0.60, 0.65, flake);
                float bare = smoothstep(0.80, 0.85, flake);
                float cut = saturate(gouge * smoothstep(0.2, 0.5, k));
                float core = saturate(gouge * smoothstep(0.5, 0.8, k));

                float smear = smoothstep(0.15, 0.4, k) * smoothstep(0.45, 0.7, streak) * (1.0 - chip) * _ScratchColor.a;
                albedo = lerp(albedo, _ScratchColor.rgb, smear * 0.8);

                float primer = max(chip, cut);
                float metal = max(bare, core);
                half3 steel = half3(0.56, 0.57, 0.60) * (0.75 + 0.5 * streak) * (0.9 + 0.2 * fine);
                albedo = lerp(albedo, half3(0.50, 0.50, 0.48) * (0.9 + 0.2 * fine), primer);
                albedo = lerp(albedo, steel, metal);
                albedo *= 1.0 - chip * (1.0 - chip) * 1.6;

                metallic = lerp(lerp(metallic, 0.0, primer), 0.95, metal);
                smoothness = lerp(smoothness, 0.3, scuff * 0.7);
                smoothness = lerp(lerp(smoothness, 0.16, primer), 0.58, metal);
                coat *= (1.0 - scuff * 0.85) * (1.0 - hair) * (1.0 - primer);
                paint *= (half)((1.0 - scuff * 0.6) * (1.0 - primer) * (1.0 - metal));

                fineHeight -= hair * 0.00025;
                height -= cut * 0.0012 + chip * 0.0007 + bare * 0.0004;
                height += (mid - 0.5) * 0.004 * smoothstep(0.45, 0.95, k);
            }

            if (soot > 0.001)
            {
                float s = saturate(soot * 1.5 * (0.55 + 0.9 * broad)) * smoothstep(0.0, 0.06, soot);
                float fringe = s * (1.0 - s) * 4.0;
                albedo = lerp(albedo, albedo * half3(0.72, 0.56, 0.4), fringe * 0.6);
                albedo = lerp(albedo, half3(0.026, 0.024, 0.022) * (0.7 + 0.6 * fine), smoothstep(0.25, 0.85, s) * 0.96);
                metallic = lerp(metallic, 0.0, s);
                smoothness = lerp(smoothness, 0.07, s);
                coat *= 1.0 - saturate(s * 1.5);
                paint *= (half)(1.0 - saturate(s * 1.5));
            }
        }

        // flakes: ~2.4 mm cells, faded below a pixel
        void Finish(float3 positionOS, float3 view, inout float3 n, inout half3 albedo)
        {
            if (_Flake > 0.001)
            {
                float3 q = positionOS * 420.0;
                float fade = saturate(1.6 - length(fwidth(q)));
                if (fade > 0.0)
                {
                    float3 cell = floor(q);
                    float3 h = Hash33(cell) - 0.5;
                    n = normalize(n + h * (0.55 * _Flake * fade));
                    albedo *= 1.0 + (Hash3(cell + 3.7) - 0.5) * 0.22 * _Flake * fade;
                }
            }
            if (_Pearl > 0.001 && _PearlColor.a > 0.5)
            {
                float f = 1.0 - saturate(dot(n, view));
                float w = smoothstep(0.12, 0.8, f) * 0.9;
                float g = (f - 0.42) * 5.5;
                half3 flipped = lerp(albedo, _PearlColor.rgb, w) + (albedo + _PearlColor.rgb) * (0.09 * exp(-g * g));
                albedo = lerp(albedo, saturate(flipped), _Pearl);
                albedo = lerp(albedo, albedo * 0.75 + 0.25, pow(1.0 - f, 4.0) * 0.22 * _Pearl);
            }
            else if (_Pearl > 0.001)
            {
                float f = 1.0 - saturate(dot(n, view));
                // YIQ hue turn, about 50 degrees at the edge
                float3 yiq = float3(dot(albedo, float3(0.299, 0.587, 0.114)), dot(albedo, float3(0.596, -0.274, -0.322)),
                                    dot(albedo, float3(0.211, -0.523, 0.312)));
                float a = 0.87 * smoothstep(0.25, 0.95, f) * _Pearl;
                float c = cos(a), s = sin(a);
                yiq = float3(yiq.x * (1.0 + 0.25 * a), yiq.y * c - yiq.z * s, yiq.y * s + yiq.z * c);
                half3 turned = half3(dot(yiq, float3(1.0, 0.956, 0.621)), dot(yiq, float3(1.0, -0.272, -0.647)), dot(yiq, float3(1.0, -1.106, 1.703)));
                albedo = lerp(albedo, saturate(turned), _Pearl);
                albedo = lerp(albedo, albedo * 0.75 + 0.25, pow(1.0 - f, 4.0) * 0.22 * _Pearl);
            }
        }

        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            struct A
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1; float2 damage : TEXCOORD3;
            };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; float fog : TEXCOORD3; float3 positionOS : TEXCOORD5; float2 damage : TEXCOORD6; float gap : TEXCOORD10;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
            };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.gap = v.uv.x > 9.5 ? v.uv.x - 10.0 : 0.0;
                // a mesh without marks of its own hands its first texture place on here: a lip's would read as bare primer
                o.damage = v.damage.x > 9.5 ? 0.0 : v.damage;
                o.fog = ComputeFogFactor(p.positionCS.z);
                OUTPUT_LIGHTMAP_UV(v.lightmapUV, unity_LightmapST, o.lightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }
            half4 Frag(V v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(v.positionWS);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;
                half metallic = _Metallic;
                half smoothness = _Smoothness;
                half coat = _ClearCoat;
                Finish(v.positionOS, view, n, albedo);
                float3 carP, carN;
                CarSpace(_DirtFrame, v.positionWS, v.positionOS, n, carP, carN);
                float px = length(fwidth(carP));
                float fineHeight = 0.0, height = 0.0;
                half paint = 1.0h;
                Damage(v.damage, carP, carN, px, albedo, metallic, smoothness, coat, fineHeight, height, paint);
                Grime(carP, carN, px, albedo, metallic, smoothness, coat, height, paint);
                // relief fades under a pixel, hairlines first
                n = Bump(n, v.positionWS, fineHeight * saturate(1.3 - px * 300.0) + height * saturate(1.3 - px * 40.0));
                if (_Crack > 0.001)
                {
                    float crack = Cracks(v.positionOS, _CrackScale, _CrackCenter) * _Crack;
                    albedo = lerp(albedo, half3(0.72, 0.75, 0.78), crack * 0.6);
                    smoothness = lerp(smoothness, 0.3, crack * 0.8);
                    coat *= 1.0 - crack;
                    paint *= (half)(1.0 - crack);
                }

                // the colour coat deepens as it turns away, the lacquer over it lightens
                half away = 1.0h - (half)saturate(dot(n, view));
                albedo *= lerp(1.0h, lerp(0.88h, 0.68h, away * away), paint * coat);

                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.fogCoord = v.fog;
                inputData.bakedGI = SAMPLE_GI(v.lightmapUV, v.vertexSH, n);
                inputData.vertexLighting = VertexLighting(v.positionWS, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(v.lightmapUV);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = metallic;
                surface.smoothness = smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = ContactShade(_DirtFrame, carP, carN);
                surface.clearCoatMask = coat;
                surface.clearCoatSmoothness = _ClearCoatSmoothness;
                surface.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, v.uv).rgb * _EmissionColor.rgb;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = Finite(color.rgb);
                // rim from the sky behind the car (Fx.MapLook): lifts the body off the road, strongest on its sides
                // tinted halfway to the paint's own hue (brightness kept, grey and black stay neutral); bare, sooted or grimed spots get the plain rim, dimmer
                half rim = pow(1.0 - saturate(dot(n, view)), 4.0) * _CarRim;
                half3 hue = (half3)saturate(_BaseColor.rgb * 1.6);
                hue = (hue + 0.03h) / (max(hue.r, max(hue.g, hue.b)) + 0.03h);
                half3 rimColour = _MapRimColour.rgb * lerp(half3(1, 1, 1), hue, 0.5h * paint) * (0.6h + 0.4h * paint);
                color.rgb += rim * rimColour * (0.5 + 0.5 * saturate(n.y + 0.6));
                // seen flat along a panel the sky's sheen lies over the paint (a red bonnet went pink, a yellow roof white): it keeps
                // its brightness and shape and takes the paint's hue; the sun's own glint stays white, so do white and grey paint
                half veil = (half)smoothstep(0.35, 0.9, 1.0 - saturate(dot(n, view))) * paint * (1.0h - 0.6h * (half)_Pearl);
                veil *= 1.0h - (half)smoothstep(1.0, 2.2, Luminance(color.rgb));
                color.rgb *= lerp(half3(1, 1, 1), hue, 0.35h * veil);
                half mirror = lerp(0.07h, 0.48h, away * away * away) * coat * paint;
                color.rgb = color.rgb * (1.0h - 0.5h * mirror)
                    + Surroundings(reflect(-view, n), carP) * lerp(half3(1, 1, 1), hue, 0.6h) * (mirror * surface.occlusion);
                // the line between two panels (CarGapLips: 0 at the panel's edge, 1 in the middle of the gap). Under a pixel it pales instead of
                // breaking up into dots
                half drawn = (half)saturate(1.6 * v.gap / max(0.5, fwidth(v.gap)));
                color.rgb *= 1.0h - 0.93h * drawn;
                color.rgb = MixFog(color.rgb, v.fog);
                return half4(Finite(color.rgb), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            struct DA { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct DV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            DV DNVert(DA v) { DV o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            #if defined(_WRITE_SMOOTHNESS)
                #define NORMALS_SMOOTHNESS (_Smoothness)
            #else
                #define NORMALS_SMOOTHNESS 0
            #endif
            half4 DNFrag(DV v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), NORMALS_SMOOTHNESS);
                #else
                    return half4(n, NORMALS_SMOOTHNESS);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack "Universal Render Pipeline/Lit"
}
