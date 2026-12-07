// car paint with damage (docs/IMPACT_PLAN.md 6.2): URP Lit look plus a per-vertex damage mask in UV3 (x scratches, y soot)
// written by CarDamage from replayed hits, so every machine matches. no mask means untouched paint
// marks are drawn in car space (_DirtFrame, from CarDirt: world to car, y up from the tyre bottoms, lean removed)
// also paint finish (CarVisuals.PaintFinish): flakes, pearl shift, and road grime (_Dirt from CarDirt)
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
        // clear coat lacquer, worn off by damage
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

        // cracked glass: cell edges in object space, 1 on a crack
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
            float reach = max(_CrackCenter.w, 0.05);
            float d = distance(positionOS, _CrackCenter.xyz) / reach;
            float spread = 1.0 - smoothstep(0.55, 1.0, d + (Noise3(p * 1.7) - 0.5) * 0.35);
            float3 dir = positionOS - _CrackCenter.xyz;
            float ray = 1.0 - smoothstep(0.0, 0.025, abs(frac(atan2(dir.y + dir.z * 0.5, dir.x) * 1.1459 + Noise3(p * 0.8) * 0.3) - 0.5) * (0.4 + d));
            return saturate(max(edge, ray * 0.7) * spread);
        }

        float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }

        // car space in metres (x right, y up from the tyre bottoms, z forward) from _DirtFrame, so marks sit alike on every part
        // a material nobody gave the frame (cracked glass) falls back to object space
        void CarSpace(float3 positionWS, float3 positionOS, float3 normalWS, out float3 p, out float3 n)
        {
            if (_DirtFrame._m33 > 0.5)
            {
                p = mul(_DirtFrame, float4(positionWS, 1.0)).xyz;
                n = normalize(mul((float3x3)_DirtFrame, normalWS));
            }
            else
            {
                p = positionOS;
                n = normalize(mul((float3x3)unity_WorldToObject, normalWS));
            }
        }

        // drawn lines: uv.x runs along them (m), density rows per metre across. each row has its own width and is on in stretches
        // amount 0 none, 1 nearly every row. px is metres per pixel: rows under a pixel turn into their average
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

        void ScrapePlane(float2 uv, float w, float k, float px, inout float hair, inout float gouge, inout float streak)
        {
            if (w < 0.02) return;
            hair += w * Lines(uv, 150.0, saturate(k * 1.7), px, 1.0);
            gouge += w * Lines(uv, 36.0, saturate((k - 0.12) * 1.5), px, 2.0);
            streak += w * Noise3(float3(uv.x * 1.4, uv.y * 42.0, 9.1));
        }

        // scrapes run level along a side, across a nose or tail, lengthwise on roof and bonnet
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

        // crash marks from the mask, lightest to worst: dulled lacquer, hairlines, the other thing's paint rubbed on, gouges to the primer,
        // paint flaked off in chips, bare brushed metal. soot on top. height (m, inout) feeds the bump: gouges and chips are cut in
        void Damage(float2 mask, float3 p, float3 n, float px, inout half3 albedo, inout half metallic, inout half smoothness, inout half coat,
            inout float fineHeight, inout float height)
        {
            float scratch = saturate(mask.x);
            float soot = saturate(mask.y);
            if (scratch + soot <= 0.001) return;
            float broad = Noise3(p * 2.2 + 4.1);
            float mid = Noise3(p * 9.0 + 7.3);
            float fine = Noise3(p * 40.0 + 1.9);

            if (scratch > 0.001)
            {
                // the vertex mask is smooth: noise gives it a ragged edge, none where the mask is zero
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
                // the lip of the paint left standing round a chip throws a thin shadow
                albedo *= 1.0 - chip * (1.0 - chip) * 1.6;

                metallic = lerp(lerp(metallic, 0.0, primer), 0.95, metal);
                smoothness = lerp(smoothness, 0.3, scuff * 0.7);
                smoothness = lerp(lerp(smoothness, 0.16, primer), 0.58, metal);
                coat *= (1.0 - scuff * 0.85) * (1.0 - hair) * (1.0 - primer);

                fineHeight -= hair * 0.00025;
                height -= cut * 0.0012 + chip * 0.0007 + bare * 0.0004;
                // a panel hit that hard is no longer flat between the vertices
                height += (mid - 0.5) * 0.004 * smoothstep(0.45, 0.95, k);
            }

            if (soot > 0.001)
            {
                float s = saturate(soot * 1.5 * (0.55 + 0.9 * broad)) * smoothstep(0.0, 0.06, soot);
                // heat browns the paint round the black
                float fringe = s * (1.0 - s) * 4.0;
                albedo = lerp(albedo, albedo * half3(0.72, 0.56, 0.4), fringe * 0.6);
                albedo = lerp(albedo, half3(0.026, 0.024, 0.022) * (0.7 + 0.6 * fine), smoothstep(0.25, 0.85, s) * 0.96);
                metallic = lerp(metallic, 0.0, s);
                smoothness = lerp(smoothness, 0.07, s);
                coat *= 1.0 - saturate(s * 1.5);
            }
        }

        // flakes: ~2.4 mm cells, faded out below a pixel; pearl: hue shift at grazing angles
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
                // hue turn in YIQ, about 50 degrees at the edge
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

        // one drop per cell at most, kept clear of the cell walls so no neighbour is needed. chance 0..1 of a cell holding one
        float Drops(float3 q, float chance)
        {
            float3 cell = floor(q);
            float3 h = Hash33(cell);
            if (h.x > chance) return 0.0;
            float r = 0.10 + 0.16 * h.y;
            float d = distance(q, cell + 0.26 + 0.48 * Hash33(cell + 5.3));
            return 1.0 - smoothstep(r * 0.55, r, d);
        }

        // road grime in car space, from _Dirt: a dust film first (thicker on up and back facing panels, combed backwards by the wind),
        // then spray thrown up from the wheels as drops, then mud caked on from the sills up, wet and dark in the middle and dry at its edge
        void Grime(float3 p, float3 n, inout half3 albedo, inout half metallic, inout half smoothness, inout half coat, inout float height)
        {
            if (_Dirt <= 0.001) return;
            float broad = Noise3(p * 1.6 + 11.7);
            float mid = Noise3(p * 7.0 + 2.3);
            float fine = Noise3(p * 38.0 + 6.1);
            float wind = Noise3(float3(p.x * 9.0, p.y * 14.0, p.z * 0.9) + 5.1);
            float rear = smoothstep(0.6, -1.8, p.z);

            float film = pow(abs(_Dirt), 0.7) * (0.20 + 0.30 * saturate(n.y) + 0.22 * saturate(-n.z) + 0.12 * rear)
                * (0.4 + 0.6 * wind) * (0.6 + 0.4 * broad);

            float top = lerp(0.04, 0.55, _Dirt) + (broad - 0.5) * 0.25 + rear * 0.15 * _Dirt;
            float cake = smoothstep(0.0, 0.12, top - p.y + (mid - 0.5) * 0.14) * smoothstep(0.02, 0.2, _Dirt);

            // thins out with height above the mud; drops are stretched back and down
            float over = saturate(1.0 - (p.y - top) / 0.65);
            float chance = _Dirt * over * over * (0.55 + 0.45 * rear);
            float3 q = p * float3(1.0, 0.7, 0.55);
            float spray = max(Drops(q * 34.0, chance), Drops(q * 80.0 + 3.7, chance * 1.3)) * (1.0 - cake);

            float m = saturate(max(cake, max(film, spray * 0.9)));
            float wet = cake * smoothstep(0.35, 0.7, mid) * smoothstep(0.03, 0.15, top - p.y);
            half3 dry = lerp(_DirtColor.rgb, dot(_DirtColor.rgb, half3(0.299, 0.587, 0.114)).xxx, 0.25) * 1.25 + 0.04;
            half3 mud = lerp(dry, _DirtColor.rgb * 0.55, wet) * (0.85 + 0.3 * fine);
            albedo = lerp(albedo, mud, m * 0.95);
            metallic = lerp(metallic, 0.0, m);
            smoothness = lerp(smoothness, lerp(0.07, 0.42, wet), m);
            coat *= 1.0 - saturate(m * 1.8);
            height += cake * (0.0015 + 0.004 * mid + 0.001 * fine) + spray * 0.0012;
        }

        // normal bent by a height field (m) from its screen derivatives: no tangents needed
        float3 Bump(float3 n, float3 positionWS, float height)
        {
            float3 dpx = ddx(positionWS), dpy = ddy(positionWS);
            float3 r1 = cross(dpy, n), r2 = cross(n, dpx);
            float det = dot(dpx, r1);
            if (abs(det) < 1e-12) return n;
            float3 grad = sign(det) * (ddx(height) * r1 + ddy(height) * r2);
            return normalize(abs(det) * n - grad);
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
                float3 carP, carN;
                CarSpace(v.positionWS, v.positionOS, n, carP, carN);
                float px = length(fwidth(carP));
                float fineHeight = 0.0, height = 0.0;
                Damage(v.damage, carP, carN, px, albedo, metallic, smoothness, coat, fineHeight, height);
                Grime(carP, carN, albedo, metallic, smoothness, coat, height);
                // relief fades before it is smaller than a pixel: hairlines first
                n = Bump(n, v.positionWS, fineHeight * saturate(1.3 - px * 300.0) + height * saturate(1.3 - px * 40.0));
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
