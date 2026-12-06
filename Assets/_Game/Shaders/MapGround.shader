// The ground of the modelled maps: sand, bare rock and turf drawn over the palette's flat colours, where the palette's own surfaces (CarParty/Surface Triplanar)
// would give each triangle the texture its colour happens to stand for elsewhere. _GroundCells (16 x 16, a pixel a palette cell) says what a cell is on this map:
// alpha the kind (0: not ground, drawn as Surface Triplanar draws it; 1 sand, 2 rock, 3 mown turf, 4 rough, 5 a green), the colour what the kind is drawn in,
// so the shades a model scatters over its triangles come together into one ground. Over that colour: slow patches of another tone, the library's surface of the kind
// as a detail, grain at three sizes (each fading before a pixel outgrows it), and the kind's own marks: wind ripples and pebbles on sand, dark and wet by the water,
// cracks and blotches on rock, the mower's streaks on turf, clumps in the rough. A sand cell's steep faces stay bare rock in the cell's own colour.
Shader "CarParty/Map Ground"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _GroundCells ("Palette cell grounds (colour; alpha: kind)", 2D) = "black" {}
        _Unify ("Ground colour over the cell's own", Range(0, 1)) = 1
        _Soften ("Level facets lit as one", Range(0, 1)) = 0.4
        _SandSurface ("Sand's surface (-1 none)", Float) = -1
        _RockSurface ("Rock's surface (-1 none)", Float) = -1
        _TurfSurface ("Turf's surface (-1 none)", Float) = -1
        _MacroSize ("Tone patches (m)", Float) = 26
        _MacroColor ("Tone of the patches", Color) = (0.86, 0.86, 0.86, 1)
        _MacroAmount ("Tone patches", Range(0, 1)) = 0.6
        _Grain ("Grain", Range(0, 1)) = 0.4
        _RippleLength ("Sand ripple length (m)", Float) = 0.7
        _Ripples ("Sand ripples", Range(0, 1)) = 0.35
        _WindAngle ("Wind (degrees)", Float) = 30
        _Speckle ("Sand pebbles", Range(0, 1)) = 0.3
        _WetLevel ("Water level (world y)", Float) = -100000
        _WetBand ("Wet sand above the water (m)", Float) = 0.4
        _WetColor ("Wet sand tint", Color) = (0.7, 0.6, 0.5, 1)
        _Cracks ("Rock cracks", Range(0, 1)) = 0.4
        _CrackSize ("Rock crack cells (m)", Float) = 2.6
        _Blotches ("Rock blotches", Range(0, 1)) = 0.4
        _MowAngle ("Mowing direction (degrees)", Float) = 0
        _Mow ("Mower's streaks", Range(0, 1)) = 0.4
        _Clumps ("Rough's clumps", Range(0, 1)) = 0.5
        _Metallic ("Metallic (no surface)", Range(0, 1)) = 0
        _Smoothness ("Smoothness (no surface)", Range(0, 1)) = 0.12
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _SurfaceIndex ("Surface (-1: the palette cell's)", Float) = -1
        _SurfaceUse ("Surface use (0 its colour, 1 detail)", Float) = 1
        _SurfaceStrength ("Surface strength", Range(0, 1)) = 1
        _NormalStrength ("Relief strength", Range(0, 3)) = 1.5
        _DetailContrast ("Detail contrast (over the flat colour)", Range(0, 6)) = 3
        _BaseContrast ("Own colour contrast", Range(0, 3)) = 1.6
        _TileBreak ("Break up the tiling (0 off)", Range(0, 1)) = 1
        _MacroShade ("Slow shade over many tiles", Range(0, 0.5)) = 0.1
        _SurfaceObjectSpace ("Follow the object (moving objects)", Float) = 0
        _Finish ("Finish (-1: the palette cell's)", Float) = -1
        _Weathering ("Weathering (tone drift, dust, streaks)", Range(0, 2)) = 1
        [NoScaleOffset] _SurfaceIds ("Palette cell surfaces", 2D) = "black" {}
        [NoScaleOffset] _SurfaceParams ("Surface scales", 2D) = "black" {}
        [NoScaleOffset] _SurfaceAlbedo ("Surface colour", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceDetail ("Surface detail", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceNormal ("Surface relief", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceMask ("Surface metallic / smoothness", 2DArray) = "" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _EmissionColor;
            float _Metallic, _Smoothness, _SurfaceIndex, _SurfaceUse, _SurfaceStrength, _NormalStrength, _SurfaceObjectSpace;
            float _DetailContrast, _BaseContrast, _TileBreak, _MacroShade;
            float _Finish, _Weathering;
            half4 _MacroColor, _WetColor;
            float _Unify, _Soften, _SandSurface, _RockSurface, _TurfSurface, _MacroSize, _MacroAmount, _Grain;
            float _RippleLength, _Ripples, _WindAngle, _Speckle, _WetLevel, _WetBand, _Cracks, _CrackSize, _Blotches, _MowAngle, _Mow, _Clumps;
        CBUFFER_END

        TEXTURE2D(_GroundCells);

        #include "SurfaceTriplanar.hlsl"
        #define CARPARTY_MAP_DEPTH_PASSES
        #include "MapShared.hlsl"

        // 1 while a pixel is well inside a mark of this size (metres), 0 from where it covers half of one: fine marks go before they can shimmer
        float GroundSeen(float size, float pixel)
        {
            return saturate((size * 0.5 - pixel) / (size * 0.35));
        }

        SurfaceResult SampleGround(float2 uv, float3 positionWS, float3 normalWS)
        {
            half3 flat = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw) * _BaseColor).rgb;
            int2 cell = clamp((int2)floor(frac(uv) * 16), 0, 15);
            float4 id = LOAD_TEXTURE2D(_SurfaceIds, cell);
            half4 ground = LOAD_TEXTURE2D(_GroundCells, cell);
            float kind = round(ground.a * 255);
            bool isGround = kind > 0.5, sand = isGround && kind < 1.5, rock = kind > 1.5 && kind < 2.5;
            bool mown = kind > 2.5 && kind < 3.5, rough = kind > 3.5 && kind < 4.5, green = kind > 4.5;

            float3 p = positionWS;
            float2 q = p.xz, slant = float2(p.x + p.y * 0.37, p.z - p.y * 0.53);
            // what a pixel covers: its longer side for the marks that repeat (they would beat against the pixels), the mean of its sides for the grain
            float across = length(ddx(p)), down = length(ddy(p));
            float pixelLong = max(across, down), pixel = sqrt(across * down);
            float level = smoothstep(0.72, 0.88, normalWS.y);
            // sand lies on what is level: its cells' steep faces are bare rock in the cell's own colour
            bool bare = sand && level < 0.5;
            if (bare) { sand = false; rock = true; }

            float index = round(id.r * 255) - 1, finish = round(id.b * 255);
            bool asDetail = id.g > 0.5;
            float wet = 0;
            float3 n = normalWS;
            if (isGround)
            {
                half3 colour = lerp(flat, ground.rgb, _Unify * (kind < 1.5 ? level : 1.0));
                float patches = smoothstep(0.38, 0.68, MapFbm(slant / max(_MacroSize, 0.01)));
                float drift = MapNoise(slant / max(_MacroSize * 2.7, 0.01) + 5.7) - 0.5;
                colour *= lerp(half3(1, 1, 1), _MacroColor.rgb, patches * _MacroAmount) * (1.0 + drift * 0.2 * _MacroAmount);
                if (sand)
                {
                    float over = p.y - _WetLevel + (MapNoise(q * 0.9) - 0.5) * 0.6 * _WetBand;
                    wet = 1.0 - smoothstep(_WetBand * 0.3, _WetBand, over);
                    colour = lerp(colour, colour * _WetColor.rgb, wet);
                }
                flat = colour;
                index = sand ? _SandSurface : rock ? _RockSurface : _TurfSurface;
                asDetail = true;
                finish = 0;
                n = normalize(lerp(n, float3(0, 1, 0), _Soften * level));
            }

            SurfaceResult r = SampleSurfaceAs(flat, index, asDetail, positionWS, n);
            if (isGround)
            {
                float shade = 1.0;
                float grain = (MapNoise(slant * 27.0) - 0.5) * GroundSeen(0.07, pixel)
                            + (MapNoise(slant * 7.3 + 3.3) - 0.5) * 0.8 * GroundSeen(0.27, pixel)
                            + (MapNoise(slant * 1.9 + 8.1) - 0.5) * 0.55 * GroundSeen(1.05, pixel);
                shade += grain * _Grain * (green ? 0.25 : 0.55);
                if (sand)
                {
                    float dry = (1.0 - wet) * level;
                    float angle = radians(_WindAngle);
                    float2 wind = float2(cos(angle), sin(angle));
                    float warp = MapNoise(q * 0.31) * 2.4 + MapNoise(q * 0.83 + 7.0) * 0.7;
                    float phase = dot(q, wind) * (6.2832 / max(_RippleLength, 0.05)) + warp * 3.1;
                    float field = smoothstep(0.3, 0.62, MapNoise(q * 0.06 + 13.0)) * dry * GroundSeen(_RippleLength, pixelLong) * _Ripples;
                    float crest = sin(phase) * 0.5 + 0.5;
                    shade += (crest * crest - 0.38) * 0.2 * field;
                    r.normalWS = normalize(r.normalWS + float3(wind.x, 0, wind.y) * cos(phase) * 0.3 * field);
                    // pebbles: a dark grain in one cell of seven
                    float2 at = q * 2.6, home = floor(at);
                    float2 to = frac(at) - 0.5 - (MapHash22(home) - 0.5) * 0.6;
                    float pebble = step(0.86, MapHash21(home + 7.7)) * smoothstep(0.13, 0.05, length(to));
                    shade *= 1.0 - pebble * 0.4 * _Speckle * dry * GroundSeen(0.3, pixel);
                    r.smoothness = lerp(r.smoothness, 0.62, wet * 0.8);
                }
                else if (rock)
                {
                    float along = p.x * normalWS.z - p.z * normalWS.x;
                    float2 face = lerp(float2(along, p.y), q, level);
                    shade += (MapFbm(face * 0.33 + 3.1) - 0.5) * 0.5 * _Blotches;
                    float2 cells = face / max(_CrackSize, 0.1);
                    float crack = MapCrack(cells + (MapNoise(face * 0.7) - 0.5) * 0.35);
                    float fissure = (1.0 - smoothstep(0.0, 0.05, crack)) * smoothstep(0.42, 0.68, MapNoise(face * 0.27 + 11.0));
                    shade *= 1.0 - fissure * 0.5 * _Cracks * GroundSeen(_CrackSize * 0.16, pixel);
                }
                else
                {
                    float angle = radians(_MowAngle);
                    float2 way = float2(cos(angle), sin(angle));
                    float2 m = float2(dot(q, float2(-way.y, way.x)), dot(q, way));
                    if (rough)
                    {
                        float clump = smoothstep(0.42, 0.7, MapFbm(q * 0.6 + 9.0)) * GroundSeen(1.6, pixel) + smoothstep(0.4, 0.75, MapFbm(q * 0.17 + 4.0));
                        shade *= 1.0 - clump * 0.2 * _Clumps;
                        shade += (MapNoise(q * 3.9 + 1.7) - 0.5) * 0.24 * _Clumps * GroundSeen(0.5, pixel);
                    }
                    else if (green)
                    {
                        float cut = sin(m.x * 6.2832 / 0.9) * sin(m.y * 6.2832 / 0.9);
                        shade += cut * 0.035 * _Mow * GroundSeen(0.9, pixelLong);
                    }
                    else
                    {
                        float streak = MapNoise(float2(m.x * 8.5, m.y * 0.6)) - 0.5, sweep = MapNoise(float2(m.x * 1.9 + 4.0, m.y * 0.11)) - 0.5;
                        shade += (streak * 0.26 * GroundSeen(0.24, pixel) + sweep * 0.14 * GroundSeen(1.0, pixel)) * _Mow;
                    }
                }
                r.albedo *= max(shade, 0.0);
            }
            FinishAndWeather(r, finish, positionWS, r.normalWS);
            return r;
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
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            #pragma multi_compile_instancing
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float2 lightmapUV:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1;
                float2 uv:TEXCOORD2; float fog:TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            V Vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv; o.fog = ComputeFogFactor(p.positionCS.z);
                OUTPUT_LIGHTMAP_UV(v.lightmapUV, unity_LightmapST, o.lightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }
            half4 Frag(V v):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SurfaceResult s = SampleGround(v.uv, v.positionWS, normalize(v.normalWS));
                float3 n = s.normalWS;
                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.bakedGI = SAMPLE_GI(v.lightmapUV, v.vertexSH, n);
                inputData.vertexLighting = VertexLighting(v.positionWS, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(v.lightmapUV);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = s.albedo;
                surface.metallic = s.metallic;
                surface.smoothness = s.smoothness;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = 1;
                surface.emission = _EmissionColor.rgb;
                surface.alpha = 1;
                #if defined(_DBUFFER)
                    ApplyDecalToSurfaceData(v.positionCS, surface, inputData);
                #endif
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, v.fog);
                return color;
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
            Cull [_Cull]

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
            Cull [_Cull]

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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
