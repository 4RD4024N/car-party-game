// rest of a car's body (CarVisuals.DressTrim): chrome, bumpers, grilles, mirrors, any non-paint material
// model's own metal or plastic plus road grime (_Dirt, _DirtColor, _DirtFrame from CarDirt)
// highlights held down: mirror chrome flares white under the party sun
// chrome (CarVisuals.SetSurface): a drawn reflection of sky, horizon and road in the map's own ambient light, not a mirror, so it
// reads as chrome on every map and never flares; _Chrome for a whole material, the texture's alpha for a car with one atlas
// plastics: 1 grained (bumpers, sills, strips), 2 gloss black, 3 rubber; _Kind for a whole material, the alpha again for an atlas
Shader "CarParty/Car Trim"
{
    Properties
    {
        _BaseColor("Color", Color) = (0.5,0.5,0.5,1)
        _BaseMap("Albedo", 2D) = "white" {}
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = 0.4
        _Chrome("Chrome", Range(0,1)) = 0
        _Kind("0 plain, 1 grained plastic, 2 gloss black, 3 rubber", Float) = 0
        _SurfaceMap("1: chrome and kind from the texture's alpha, 2: a column of the joined materials' texture (CarTrimPalette)", Range(0,2)) = 0
        _Dirt("Dirt", Range(0,1)) = 0
        _DirtColor("Dirt colour", Color) = (0.34,0.28,0.21,1)
        [HideInInspector] _Cutoff("Alpha cutoff", Float) = 0.5
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Game/Shaders/SafeReflection.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _DirtColor;
            float4x4 _DirtFrame;
            float _Metallic, _Smoothness, _Cutoff, _Cull, _Dirt, _Chrome, _Kind, _SurfaceMap;
        CBUFFER_END
        // globals from Fx.MapLook (0 when it has not run)
        float _CarRim;
        float4 _MapRimColour;
        #include "CarSurface.hlsl"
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; float fog : TEXCOORD3; float3 positionOS : TEXCOORD4; half3 sh : TEXCOORD5;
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
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.sh = SampleSHVertex(o.normalWS);
                return o;
            }
            // what polished metal shows: a bright band over the horizon, a deeper sky above it, a hard dark line at the horizon, the road under it.
            // The surroundings stand a few metres off, so the picture slides over a flat part too; nearly neutral, a blue sky makes no blue chrome
            half3 ChromeReflection(float3 r, float3 carP)
            {
                r = normalize(r * 1.6 + (carP - float3(0.0, 0.55, 0.0)) * float3(0.35, 1.0, 0.12));
                half3 sky = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * 0.10h, ground = SampleSH(half3(0, -1, 0));
                sky = lerp(Luminance(sky).xxx, sky, 0.30h);
                ground = lerp(Luminance(ground).xxx, ground, 0.45h);
                half y = (half)r.y;
                half3 above = sky * lerp(lerp(2.1h, 0.95h, smoothstep(0.04h, 0.30h, y)), 0.50h, smoothstep(0.30h, 0.90h, y));
                half3 below = (ground * 0.5h + sky * 0.25h) * lerp(0.16h, 1.05h, smoothstep(0.02h, 0.65h, -y));
                half blocks = 1.0h + 0.14h * (half)sin(atan2(r.x, r.z) * 5.0);     // buildings, trees: something uneven round the car
                return lerp(below, above, smoothstep(-0.03h, 0.04h, y)) * blocks;
            }
            half4 Frag(V v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(v.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).rgb * _BaseColor.rgb;
                half chrome = _Chrome, kind = _Kind, ownMetal = _Metallic, ownSmooth = _Smoothness;
                if (_SurfaceMap > 1.5)
                {
                    ownSmooth = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(v.uv.x, 0.125), 0).a;
                    ownMetal = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(v.uv.x, 0.375), 0).a;
                    chrome = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(v.uv.x, 0.625), 0).a;
                    kind = round(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(v.uv.x, 0.875), 0).a * 3.0);
                }
                else if (_SurfaceMap > 0.5)
                {
                    // the sharpest mip: the squares are flat, and the others' alpha is rescaled for the grille mesh's holes. Levels: caratlas.py
                    half code = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, v.uv, 0).a;
                    chrome = code < 0.65h ? 1.0h - code : 0.0h;
                    kind = code < 0.65h || code > 0.95h ? 0.0h : code > 0.85h ? 1.0h : code > 0.75h ? 2.0h : 3.0h;
                }
                half grained = kind > 0.5h && kind < 1.5h, gloss = kind > 1.5h && kind < 2.5h, rubber = kind > 2.5h && kind < 3.5h, lens = kind > 3.5h;
                half3 polish = saturate(albedo * 1.35h);
                half metallic = lerp(ownMetal, 1.0h, chrome);
                half smoothness = lerp(ownSmooth, 0.78h, chrome);
                smoothness = grained > 0.5h ? 0.30h : gloss > 0.5h ? 0.86h : rubber > 0.5h ? 0.08h : smoothness;
                if (lens > 0.5h) smoothness = 0.86h;
                float height = 0.0;
                half clean = 1.0h;
                float3 carP, carN;
                CarSpace(_DirtFrame, v.positionWS, v.positionOS, n, carP, carN);
                float px = length(fwidth(v.positionWS));
                if (lens > 0.5h)                                    // a coloured lens is pressed in small pyramids inside; the atlas cars have them drawn
                {
                    float3 q = carP * 55.0;
                    float3 cell = frac(q) - 0.5, reach3 = abs(cell);
                    float facet = max(reach3.x, max(reach3.y, reach3.z));
                    half pressed = facet > 0.455 ? 0.70h : cell.y > 0.0 ? 1.14h : 0.82h;
                    albedo *= lerp(pressed, 0.95h, (half)saturate(px * 55.0 * 1.6 - 0.3));
                }
                float grain = grained * saturate(1.6 - px * 300.0);      // seen from close by only: gone before it could shimmer
                if (grain > 0.01)
                {
                    float bumps = Noise3(carP * 190.0) * 0.65 + Noise3(carP * 430.0 + 7.0) * 0.35;
                    albedo *= 1.0 + (bumps - 0.5) * 0.55 * grain;
                    height = bumps * 0.00060 * grain;
                }
                if (_Dirt > 0.001)
                {
                    GrimeLayers g = Grimed(carP, carN, _Dirt, px);
                    albedo = lerp(albedo, GrimeColour(g, _DirtColor.rgb), g.cover * 0.95);
                    metallic = lerp(metallic, 0.0, g.cover);
                    smoothness = lerp(smoothness, lerp(0.07, 0.42, g.wet), g.cover);
                    height = lerp(height, g.height, g.cover);
                    clean = (half)(1.0 - g.cover);
                    chrome *= clean;
                }
                n = Bump(n, v.positionWS, height * saturate(1.3 - px * 40.0));

                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.fogCoord = v.fog;
                inputData.bakedGI = SampleSHPixel(v.sh, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = metallic;
                surface.smoothness = smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = ContactShade(_DirtFrame, carP, carN);
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = Finite(color.rgb);
                if (chrome > 0.001h)                                // the lit metal (sun, lamps, the map's probe) under the drawn reflection
                {
                    half3 shown = ChromeReflection(reflect(-view, n), carP) * polish * surface.occlusion;
                    color.rgb = lerp(color.rgb, min(color.rgb * 0.4h, 0.55h) + shown, chrome);
                }
                // same sky rim as the paint (Fx.MapLook) so bumpers and mirrors keep the body's outline; dimmer under grime
                half facing = saturate(dot(n, view));
                half rim = pow(1.0 - facing, 4.0) * _CarRim * (grained > 0.5h ? 0.55h : rubber > 0.5h ? 0.12h : 1.0h);
                if (gloss + lens > 0.5h)                                   // lacquer: the surroundings, faint head on and strong at a glance
                    color.rgb = min(color.rgb, 0.5h) + ChromeReflection(reflect(-view, n), carP) * lerp(0.07h, 0.55h, pow(1.0h - facing, 4.0h)) * clean * surface.occlusion;
                if (grained > 0.5h)                                 // a broad soft sheen toward the sky, as moulded plastic has
                    color.rgb += Luminance(SampleSH(half3(0, 1, 0))) * 0.035h * saturate(n.y * 0.7h + 0.3h) * clean;
                color.rgb += rim * _MapRimColour.rgb * (0.5 + 0.5 * saturate(n.y + 0.6)) * (0.6h + 0.4h * clean);

                float peak = max(color.r, max(color.g, color.b));
                color.rgb *= 1.0 / (1.0 + max(peak - 1.0, 0.0) * 0.6);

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
