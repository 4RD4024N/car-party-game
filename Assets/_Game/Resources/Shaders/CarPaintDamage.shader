// A car's paint that takes damage (docs/IMPACT_PLAN.md section 6.2): URP Lit's look (base colour or map, metallic,
// smoothness, emission) with a damage mask per vertex in UV3 - x: scratches, y: soot/grime - written by CarDamage from
// the replayed hits alone (every machine the same). The mask is broken up by object-space noise so a low-poly body
// does not show blotches: a little gives fine light scratches and a smear of what was hit (_ScratchColor), more takes
// the paint off to grey primer, the most to bare, rougher metal. Soot darkens and dulls (a smoking bonnet, a smashed
// lamp). With no mask (zeros) it is the paint as it was.
Shader "CarParty/Car Paint Damage"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
        _BaseMap("Albedo", 2D) = "white" {}
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = 0.5
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _EmissionMap("Emission map", 2D) = "white" {}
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
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _EmissionColor, _ScratchColor, _CrackCenter;
            float _Metallic, _Smoothness, _ScratchScale, _Cutoff, _Cull, _Crack, _CrackScale;
        CBUFFER_END
        // The hits that marked the paint (Cars.PaintMarks), in the body's unscaled space: per pixel, so a mark sits
        // where the car was hit however coarse the mesh. (Arrays: this shader is not SRP-batched.)
        #define HIT_MAX 24
        float4 _HitSpot[HIT_MAX];   // xyz spot, w radius
        float4 _HitAxis[HIT_MAX];   // xyz half line of a scrape, w strength
        float4 _HitIn[HIT_MAX];     // xyz push direction
        float _HitCount;
        float4x4 _BodyWorldToLocal;

        float HitMask(float3 p)
        {
            float total = 0.0;
            for (int i = 0; i < HIT_MAX; i++)
            {
                if (i >= _HitCount) break;
                float3 q = p - _HitSpot[i].xyz;
                float3 into = _HitIn[i].xyz;
                q -= into * (dot(q, into) * 0.65);
                float3 axis = _HitAxis[i].xyz;
                float len2 = dot(axis, axis);
                float along = len2 > 1e-8 ? clamp(dot(q, axis) / len2, -1.0, 1.0) : 0.0;
                float3 d = q - axis * along;
                float r = max(_HitSpot[i].w, 1e-3);
                total += _HitAxis[i].w * saturate(1.0 - dot(d, d) / (r * r));
            }
            return saturate(total);
        }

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
        void Damage(float2 mask, float3 positionOS, inout half3 albedo, inout half metallic, inout half smoothness)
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
            // Soot: dark and dull, in patches.
            float s = saturate(soot * 1.3 + (broad - 0.5) * 0.4);
            albedo *= lerp(1.0, 0.12, s);
            smoothness *= lerp(1.0, 0.25, s);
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
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;
                half metallic = _Metallic;
                half smoothness = _Smoothness;
                float3 bodyPos = mul(_BodyWorldToLocal, float4(v.positionWS, 1.0)).xyz;
                float2 mask = float2(saturate(v.damage.x + HitMask(bodyPos)), v.damage.y);
                Damage(mask, bodyPos, albedo, metallic, smoothness);
                if (_Crack > 0.001)
                {
                    float crack = Cracks(v.positionOS) * _Crack;
                    albedo = lerp(albedo, half3(0.72, 0.75, 0.78), crack * 0.6);
                    smoothness = lerp(smoothness, 0.3, crack * 0.8);
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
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
