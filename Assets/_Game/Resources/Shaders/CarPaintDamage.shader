// A car's paint that takes damage (docs/IMPACT_PLAN.md section 6.2): URP Lit's look (base colour or map, metallic,
// smoothness, emission) with a damage mask per vertex in UV3 - x: scratches, y: soot/grime - written by CarDamage from
// the replayed hits alone (every machine the same). The mask is broken up by object-space noise so a low-poly body
// does not show blotches: a little gives fine light scratches and a smear of what was hit (_ScratchColor), more takes
// the paint off to grey primer, the most to bare, rougher metal. Soot darkens and dulls (a smoking bonnet, a smashed
// lamp). With no mask (zeros) it is the paint as it was.
// On top, the paint's finish (CarVisuals.PaintFinish): metallic flakes that glint (_Flake) and a pearl's colour shift
// toward the edges (_Pearl); and road grime (_Dirt, from CarDirt) climbing from the sills and bumpers with a film of
// dust over the rest. _DirtFrame takes a world point to car space with y up from the bottom of the body, the body's lean taken out, so the
// grime stays stuck to the paint.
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
        // Car paint: a lacquer layer over the colour (URP's clear coat), the sharp sky and light reflection that makes
        // it read as painted metal rather than plastic. Damage wears it off.
        #define _CLEARCOAT 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _EmissionColor, _ScratchColor, _CrackCenter, _DirtColor;
            float4x4 _DirtFrame;
            float _Metallic, _Smoothness, _ClearCoat, _ClearCoatSmoothness, _ScratchScale, _Cutoff, _Cull, _Crack, _CrackScale;
            float _Flake, _Pearl, _Dirt;
        CBUFFER_END

        float Hash3(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        // Smooth value noise, 0..1.
        float Noise3(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(Hash3(i + float3(0,0,0)), Hash3(i + float3(1,0,0)), f.x),
                             lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x),
                             lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        float3 Hash33(float3 p)
        {
            p = float3(dot(p, float3(127.1, 311.7, 74.7)), dot(p, float3(269.5, 183.3, 246.1)), dot(p, float3(113.5, 271.9, 124.6)));
            return frac(sin(p) * 43758.5453);
        }

        // Cracked glass: the edges of a cellular pattern (where the two nearest cells meet) in object space - no UVs
        // needed - drawn as light, rough lines. 1 on a crack, 0 between.
        float Cracks(float3 positionOS)
        {
            float3 p = positionOS * _CrackScale;
            float3 cell = floor(p);
            float f1 = 8.0, f2 = 8.0;
            for (int z = -1; z <= 1; z++)
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float3 c = cell + float3(x, y, z);
                float d = distance(p, c + Hash33(c));
                if (d < f1) { f2 = f1; f1 = d; }
                else if (d < f2) f2 = d;
            }
            float edge = 1.0 - smoothstep(0.008, 0.03, f2 - f1);
            // Spreading from where it was hit: dense there, thinning out to nothing at the radius (ragged).
            float reach = max(_CrackCenter.w, 0.05);
            float d = distance(positionOS, _CrackCenter.xyz) / reach;
            float spread = 1.0 - smoothstep(0.55, 1.0, d + (Noise3(p * 1.7) - 0.5) * 0.35);
            // A few long rays out of the middle.
            float3 dir = positionOS - _CrackCenter.xyz;
            float ray = 1.0 - smoothstep(0.0, 0.025, abs(frac(atan2(dir.y + dir.z * 0.5, dir.x) * 1.1459 + Noise3(p * 0.8) * 0.3) - 0.5) * (0.4 + d));
            return saturate(max(edge, ray * 0.7) * spread);
        }

        // The paint, damaged by the mask at an object-space point: albedo, metallic, smoothness changed in place.
        void Damage(float2 mask, float3 positionOS, inout half3 albedo, inout half metallic, inout half smoothness, inout half coat)
        {
            float scratch = saturate(mask.x);
            float soot = saturate(mask.y);
            if (scratch + soot <= 0.001) return;
            float3 p = positionOS * _ScratchScale;
            float broad = Noise3(p * 0.6);
            float fine = Noise3(p * 4.0 + 7.3);
            // The mask broken up: ragged edges, patches rather than smooth blobs.
            float k = saturate(scratch + (broad - 0.5) * 0.5);
            // Fine scratches: thin streaks along the body (stretched noise on the long axis), lighter than the paint.
            float streak = Noise3(float3(p.x * 0.35, p.y * 6.0, p.z * 6.0) + 3.1);
            float lines = smoothstep(0.62, 0.8, streak) * smoothstep(0.05, 0.3, k);
            half grey = dot(albedo, half3(0.299, 0.587, 0.114));
            albedo = lerp(albedo, lerp(albedo, grey.xxx, 0.6) * 1.35 + 0.12, lines * 0.65);
            // A smear of what was hit (a cone's orange, another car's paint), in the middle band.
            float smear = smoothstep(0.12, 0.4, k) * (1.0 - smoothstep(0.55, 0.75, k)) * smoothstep(0.35, 0.6, fine) * _ScratchColor.a;
            albedo = lerp(albedo, _ScratchColor.rgb, smear * 0.75);
            // Paint off: grey primer, then bare metal at the heart of it.
            float primer = smoothstep(0.62, 0.74, k + (fine - 0.5) * 0.2);
            float bare = smoothstep(0.84, 0.96, k + (fine - 0.5) * 0.25);
            albedo = lerp(albedo, half3(0.52, 0.53, 0.52), primer);
            albedo = lerp(albedo, half3(0.62, 0.63, 0.65) * (0.85 + 0.3 * fine), bare);
            metallic = lerp(metallic, 0.0, primer);
            metallic = lerp(metallic, 0.9, bare);
            smoothness = lerp(smoothness, smoothness * 0.45, lines * 0.5);
            smoothness = lerp(smoothness, 0.22, primer);
            smoothness = lerp(smoothness, 0.5, bare);
            // The lacquer goes first: dulled by the scratches, gone where the paint is off.
            coat *= (1.0 - lines * 0.6) * (1.0 - max(primer, bare));
            // Soot: dark and dull, in patches.
            float s = saturate(soot * 1.3 + (broad - 0.5) * 0.4);
            albedo *= lerp(1.0, 0.12, s);
            smoothness *= lerp(1.0, 0.25, s);
            coat *= lerp(1.0, 0.1, s);
        }

        // The finish. Flakes: tiny cells (about 2.4 mm) each tilting the normal its own way, so a few catch the light
        // at any angle - faded out where a cell is smaller than a pixel (no shimmer at a distance). Pearl: the colour
        // turns toward a lighter, hue-shifted tone at grazing angles and keeps a soft sheen face-on.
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
            if (_Pearl > 0.001)
            {
                float f = 1.0 - saturate(dot(n, view));
                // A hue turn in YIQ space: about 50 degrees at the edge.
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

        // Road grime: thick from the bottom of the body up to a line that climbs with the amount (sills and bumpers
        // first, then up the doors), broken up into patches and splashes; a thin film of dust everywhere, heavier on
        // what faces up.
        void Grime(float3 positionWS, float3 positionOS, float3 n, inout half3 albedo, inout half metallic, inout half smoothness, inout half coat)
        {
            if (_Dirt <= 0.001) return;
            float h = mul(_DirtFrame, float4(positionWS, 1.0)).y;
            float3 p = positionOS * 3.0;
            float broad = Noise3(p * 0.9 + 11.7);
            float fine = Noise3(p * 6.0 + 2.3);
            float splash = Noise3(float3(p.x * 5.0, p.y * 1.2, p.z * 5.0) + 5.1);     // upright streaks
            float reach = lerp(0.10, 1.00, _Dirt) + (broad - 0.5) * 0.18 + (splash - 0.5) * 0.12;
            float thick = smoothstep(0.0, 0.22, reach - h) * smoothstep(0.25, 0.55, broad * 0.6 + fine * 0.4 + _Dirt * 0.35);
            float up = normalize(mul((float3x3)_DirtFrame, n)).y;                   // faces up on the body, not the world
            float film = _Dirt * (0.18 + 0.22 * saturate(up)) * (0.55 + 0.45 * broad);
            float m = saturate(max(thick, film));
            half3 mud = _DirtColor.rgb * (0.75 + 0.5 * fine);
            albedo = lerp(albedo, mud, m * 0.92);
            metallic = lerp(metallic, 0.0, m);
            smoothness = lerp(smoothness, 0.12, m);
            coat *= 1.0 - saturate(m * 1.3);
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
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
                float2 uv : TEXCOORD2; float fog : TEXCOORD3; float3 positionOS : TEXCOORD5; float2 damage : TEXCOORD6;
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
                o.damage = v.damage;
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
                Damage(v.damage, v.positionOS, albedo, metallic, smoothness, coat);
                Grime(v.positionWS, v.positionOS, n, albedo, metallic, smoothness, coat);
                if (_Crack > 0.001)
                {
                    float crack = Cracks(v.positionOS) * _Crack;
                    albedo = lerp(albedo, half3(0.72, 0.75, 0.78), crack * 0.6);
                    smoothness = lerp(smoothness, 0.3, crack * 0.8);
                    coat *= 1.0 - crack;
                }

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
                surface.occlusion = 1;
                surface.clearCoatMask = coat;
                surface.clearCoatSmoothness = _ClearCoatSmoothness;
                surface.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, v.uv).rgb * _EmissionColor.rgb;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, v.fog);
                return half4(color.rgb, 1);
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
            struct DA { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct DV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            DV DNVert(DA v) { DV o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 DNFrag(DV v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    FallBack "Universal Render Pipeline/Lit"
}
