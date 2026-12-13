// the Orbit arena's deck (TronMode.Map.Orbit.cs, the TronOrbitDeck model: floor, wall, apron, hull and masts in one mesh).
// The floor inside the wall (flat, at the deck's height, within _DeckIn of the middle, measured as the map measures its hexagon)
// is drawn here without textures: dark brushed metal panels on the model's own grid (_Panel metres, every other row half a panel
// along), each a touch its own tone, thin glowing seams between them, faint scan lines, and a hexagon of light that runs out
// from the middle now and then. Everything else keeps the models' palette (_BaseMap). Lit as any metal is, shadows and all, but
// held down (_Ceiling): the cars' trails are the bright things here. _Centre (world) is set by the code
Shader "CarParty/Tron Orbit Deck"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Palette (wall, hull, masts)", 2D) = "white" {}
        _HullTint ("Palette tint", Color) = (1, 1, 1, 1)
        _PanelColor ("Panels", Color) = (0.105, 0.11, 0.13, 1)
        _Tone ("Tone from panel to panel", Range(0, 0.5)) = 0.14
        _Metallic ("Panel metallic", Range(0, 1)) = 0.6
        _Smoothness ("Panel smoothness", Range(0, 1)) = 0.46
        _Brush ("Brushing", Range(0, 1)) = 0.5
        _Panel ("Panel size (m)", Float) = 8
        _SeamWidth ("Seam width (m)", Float) = 0.08
        [HDR] _SeamColor ("Seam glow", Color) = (0.3, 0.34, 1, 1)
        _SeamGlow ("Seam glow strength", Float) = 0.5
        _Scan ("Scan lines", Range(0, 1)) = 0.3
        _ScanPitch ("Scan line pitch (m)", Float) = 0.5
        _Sweep ("Sweep (x m/s outward, y m between two, z tail m, w strength)", Vector) = (14, 130, 9, 1)
        _Centre ("Deck middle (world)", Vector) = (0, 0, 0, 0)
        _DeckIn ("Floor reach (m)", Float) = 92
        _Ceiling ("Lit metal held down past", Float) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _HullTint, _PanelColor, _SeamColor;
            float4 _Sweep, _Centre;
            float _Tone, _Metallic, _Smoothness, _Brush, _Panel, _SeamWidth, _SeamGlow, _Scan, _ScanPitch, _DeckIn, _Ceiling;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #include "TronOrbit.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; float fog : TEXCOORD3; half3 sh : TEXCOORD4;
            };

            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.sh = SampleSHVertex(o.normalWS);
                return o;
            }

            // a thin line's share of a pixel: reach metres from its middle, wide metres across, px the pixel's size there. It thins
            // out to nothing far away instead of breaking into dots
            float Stripe(float reach, float wide, float px)
            {
                float halfWide = wide * 0.5;
                return saturate((halfWide - reach) / (2.0 * px) + 0.5) * saturate(wide / px);
            }

            half4 Frag(V v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(v.positionWS);
                float3 rel = v.positionWS - _Centre.xyz;
                float2 p = rel.xz;
                float px = max(length(fwidth(p)) * 0.71, 1e-4);

                // the map's hexagon: how far out along the three axes its sides face
                float out3 = max(abs(p.x), max(abs(0.5 * p.x + 0.8660254 * p.y), abs(0.8660254 * p.y - 0.5 * p.x)));
                float onDeck = step(0.9, n.y) * step(abs(rel.y), 0.2) * step(out3, _DeckIn);

                // panels: rows along z, every other one half a panel along x
                float2 q = p / max(_Panel, 0.01);
                float rowAt = floor(q.y);
                q.x -= frac(rowAt * 0.5);
                float2 id = float2(floor(q.x), rowAt);
                float2 inPanel = q - id;
                float2 toWall = min(inPanel, 1.0 - inPanel) * _Panel;
                float toSeam = min(toWall.x, toWall.y);
                float seam = Stripe(toSeam, _SeamWidth, px);

                float tone = OrbitHash21(id + 0.5);
                float turned = step(0.5, OrbitHash21(id + 17.5));
                // brushing: long along the grain, fine across it; each layer gone before its lines are a pixel thin
                float2 grain = turned > 0.5 ? p.yx : p.xy;
                float coarse = OrbitNoise2(float2(grain.x * 0.3, grain.y * 9.0) + id * 3.7);
                float fine = OrbitNoise2(float2(grain.x * 1.1, grain.y * 55.0) + id * 9.1);
                float brush = (coarse - 0.5) * 0.6 * saturate(1.0 - px * 11.0) + (fine - 0.5) * 0.4 * saturate(1.0 - px * 66.0);
                brush *= _Brush;
                float wear = OrbitNoise2(p * 0.07 + 5.3);

                half3 panel = _PanelColor.rgb * (1.0 + (tone - 0.5) * 2.0 * _Tone) * (0.92 + 0.16 * wear) * (1.0 + brush * 0.5);
                // a soft dip toward the panel's edge, the seam itself a dark groove
                panel *= 1.0 - 0.3 * (1.0 - smoothstep(0.0, 0.3, toSeam)) * saturate(1.0 - px * 3.0);
                panel *= 1.0 - 0.75 * seam;

                half3 painted = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).rgb * _HullTint.rgb;
                half3 albedo = lerp(painted, panel, onDeck);
                half metallic = _Metallic * (1.0 - seam) * onDeck;
                half smoothness = lerp(0.3, saturate(_Smoothness + (tone - 0.5) * 0.1 + brush * 0.3) * (1.0 - 0.6 * seam), onDeck);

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
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(inputData, surface);

                // held down: the sun's glare on the metal never outshines a trail
                float peak = max(color.r, max(color.g, color.b));
                color.rgb *= 1.0 / (1.0 + max(peak - _Ceiling, 0.0) * 1.5);

                // light: the seams, a spill of it either side, scan lines across the panels; all of it swells as the sweep passes
                float behind = frac((_Time.y * _Sweep.x - out3) / max(_Sweep.y, 1.0)) * _Sweep.y;
                float sweep = exp(-behind / max(_Sweep.z, 0.01)) * smoothstep(0.0, 0.6, behind) * _Sweep.w;
                float toScan = abs(frac(p.y / max(_ScanPitch, 0.01)) - 0.5) * _ScanPitch;
                float scan = Stripe(toScan, 0.016, px) * (1.0 - seam);
                float spill = exp(-toSeam * 7.0) * 0.12 * saturate(1.0 - px * 3.0);
                float flow = 0.75 + 0.25 * sin(_Time.y * 0.7 + wear * 12.0);
                float lightUp = (seam + spill) * _SeamGlow * (flow + 1.6 * sweep) + scan * _Scan * _SeamGlow * (0.3 + 1.2 * sweep);
                color.rgb += _SeamColor.rgb * (lightUp * onDeck);

                color.rgb = MixFog(color.rgb, v.fog);
                return half4(color.rgb, 1);
            }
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
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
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
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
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
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }
    }
}
