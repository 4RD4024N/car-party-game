// the one look of every palette-coloured map mesh (docs/ART_DIRECTION.md): the palette's flat colours as clean paint, with the
// palette cells that are ground drawn like the race tracks' ground: asphalt as RaceAsphalt's (slate, long calm drifts, no dirt),
// grass as RaceGround's. What a cell is comes from the surface table (_SurfaceIds, built by SurfaceSetup), only faces that look
// up take the ground's drawing. No texture sets, no weathering, no metal: form and colour do the work.
Shader "CarParty/Map Track Palette"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _SurfaceIds ("Palette cell surfaces", 2D) = "black" {}
        _Asphalt ("Asphalt", Color) = (0.225, 0.24, 0.28, 1)
        _AsphaltAged ("Asphalt aged", Color) = (0.33, 0.345, 0.38, 1)
        _Drift ("Asphalt drifts", Range(0, 1)) = 0.35
        _Patches ("Model's own asphalt tones kept", Range(0, 1)) = 0.4
        _Grain ("Asphalt grain", Range(0, 1)) = 0.3
        _GrassLush ("Grass lush", Color) = (0.35, 0.6, 0.15, 1)
        _GrassDry ("Grass dry", Color) = (0.66, 0.64, 0.36, 1)
        _GrassDark ("Grass dark patches", Color) = (0.2, 0.4, 0.1, 1)
        [Enum(Painted, 0, By the palette cell, 1, Everywhere level, 2)] _Grass ("Grass", Float) = 1
        _DryAmount ("Dry drifts", Range(0, 1)) = 0.2
        _FlowerColor ("Flowers", Color) = (1, 0.86, 0.25, 1)
        _Flowers ("Flower fields", Range(0, 1)) = 0
        _DirtColor ("Earth", Color) = (0.47, 0.36, 0.24, 1)
        _RockColor ("Rock light", Color) = (0.64, 0.61, 0.56, 1)
        _RockDark ("Rock dark", Color) = (0.37, 0.35, 0.32, 1)
        _Mottle ("Paint's slow shade", Range(0, 0.2)) = 0.05
        _Smoothness ("Paint smoothness", Range(0, 1)) = 0.28
        _DetailFar ("Fine detail gone by (m)", Float) = 26
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Asphalt, _AsphaltAged, _GrassLush, _GrassDry, _GrassDark, _FlowerColor, _DirtColor, _RockColor, _RockDark;
            float _Drift, _Patches, _Grain, _Grass, _DryAmount, _Flowers, _Mottle, _Smoothness, _DetailFar;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SurfaceIds);

        // the race terrain's rock beds and snow are not drawn here
        #define _Strata 0.0
        #define _Lichen 0.0
        #define _Snow 0.0
        #define _SnowLine 0.0
        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        #include "RaceGround.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float2 uv = input.uv.xy;

                float fp = RaceFootprint(p);
                float fine = RaceKeep(fp, 0.1) * RaceNear(p, _DetailFar);
                float mid = RaceKeep(fp, 1.2);

                // each face's UVs sit in one cell of the palette: mip 0, or far faces bleed into the next cell
                half3 flat = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw, 0).rgb * _BaseColor.rgb;
                int2 cell = clamp((int2)floor(frac(uv) * 16.0), 0, 15);
                float3 id = round(LOAD_TEXTURE2D(_SurfaceIds, cell).rgb * 255.0);
                // the table's order is surfaces.json's, one up: 1-2 asphalt, 7-8 grass, 11 hedge; finish 1 gloss, 3 chrome, 4 glass, 5 rubber
                float up = step(0.75, n.y);
                // level ground in a dark neutral tone is asphalt too, whatever the table took it for elsewhere
                float lum = dot(flat, float3(0.2126, 0.7152, 0.0722));
                float neutral = step(max(flat.r, max(flat.g, flat.b)) - min(flat.r, min(flat.g, flat.b)), 0.02) * step(lum, 0.06);
                float asphalt = max(step(0.5, id.r) * step(id.r, 2.5), neutral) * up;
                float green = step(flat.r, flat.g) * step(flat.b, flat.g);
                float grass = max(step(6.5, id.r) * step(id.r, 8.5), step(10.5, id.r) * step(id.r, 11.5)) * up * green;
                // green paint is paint (a ferry's deck); bare land round a lot is all grass
                grass = _Grass < 0.5 ? 0.0 : _Grass > 1.5 ? up : grass;
                asphalt *= step(_Grass, 1.5);

                float slow = MapFbm(w * 0.045 + p.y * 0.07 + 2.3);
                float3 albedo = flat * (1.0 + (slow - 0.5) * 2.0 * _Mottle);
                float smoothness = _Smoothness;
                smoothness = lerp(smoothness, 0.55, step(0.5, id.b) * step(id.b, 3.5));
                smoothness = lerp(smoothness, 0.85, step(3.5, id.b) * step(id.b, 4.5));
                smoothness = lerp(smoothness, 0.12, step(4.5, id.b) * step(id.b, 5.5));

                if (asphalt > 0.5)
                {
                    // the model's own darker and paler patches stay, pulled round the tracks' slate
                    float tone = clamp(pow(max(lum, 1e-4) / 0.027, _Patches), 0.82, 1.2);
                    float drift = MapFbm(w * 0.028 + 3.1);
                    albedo = lerp(_Asphalt.rgb, _AsphaltAged.rgb, saturate(drift * 1.4 - 0.35) * _Drift) * tone;
                    float mottle = lerp(0.5, MapNoise(w * 0.9 + 2.3), mid);
                    float stone = lerp(0.5, MapNoise(w * 15.0), fine);
                    albedo *= (0.95 + 0.1 * mottle) * (1.0 + (stone - 0.5) * 0.4 * _Grain);
                    smoothness = 0.22;
                }
                else if (grass > 0.5)
                {
                    float hg;
                    float tone = _Grass > 1.5 ? 1.0 : clamp(lum / 0.1, 0.72, 1.12);
                    albedo = RaceGrassColour(w, fine, mid, hg) * tone;
                    smoothness = 0.1;
                }

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, 0, (half)smoothness, 1);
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
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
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
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
