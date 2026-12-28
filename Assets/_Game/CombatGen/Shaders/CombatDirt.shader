// the combat race's dirt roads (Map_Combat_Gen_*), in the race tracks' family (RaceShared, RaceGround): calm earth in broad drifts,
// two lanes of packed, paler wheel ruts wandering down the road, loose stones between and beside them, and a ragged edge in the very
// earth the land is painted with, so road, shoulder and terrain meet without a line. An earth set of Art/Roads gives the ground its clods, grit and pebbles (RoadTexture.hlsl).
// UV0 = (m across, m along), UV2 = (m in from the nearest edge, m across from the true middle), written by CombatGen.
// Shoulder: the land's earth alone. Seam: the skin of dirt carried over asphalt, its vertex alpha broken up into crumbs.
Shader "CarParty/Combat Dirt"
{
    Properties
    {
        _Earth ("Earth", Color) = (0.54, 0.39, 0.25, 1)
        _EarthDark ("Earth dark drifts", Color) = (0.38, 0.26, 0.16, 1)
        _Packed ("Packed wheel ruts", Color) = (0.7, 0.54, 0.36, 1)
        _DirtColor ("The land's earth (as the terrain's)", Color) = (0.47, 0.36, 0.24, 1)
        _RockColor ("Stones", Color) = (0.64, 0.61, 0.56, 1)
        _Ruts ("Wheel ruts", Range(0, 1)) = 0.8
        _Stones ("Loose stones", Range(0, 1)) = 0.5
        _Relief ("Relief", Range(0, 1)) = 0.6
        _EdgeReach ("The land's earth reaches in (m)", Range(0, 4)) = 1.6
        [ToggleUI] _Shoulder ("Shoulder", Float) = 0
        [ToggleUI] _Seam ("Seam over asphalt", Float) = 0
        _DetailFar ("Fine detail gone by (m)", Float) = 32
        [Header(Earth texture set (Art Roads))]
        _AsphaltMix ("Texture set", Range(0, 1)) = 0
        [NoScaleOffset] _AsphaltTex ("Albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _AsphaltNrm ("Normal", 2D) = "bump" {}
        _AsphaltTile ("Tile size (m)", Float) = 3
        _AsphaltFar ("Five-times-larger read from (m)", Float) = 28
        _AsphaltKeep ("Contrast given back far off", Range(0, 2)) = 0.8
        _AsphaltMean ("Texture's mean albedo (linear)", Float) = 0.25
        [NoScaleOffset] _WearMap ("Wear (R tone, G height, B gloss; linear)", 2D) = "grey" {}
        _WearAmount ("Wear map strength", Range(0, 1)) = 0
        _WearSize ("Wear map tile (m)", Float) = 24
        _WearDepth ("Wear relief (m)", Range(0, 0.1)) = 0.03
        [HideInInspector] _SrcBlend ("", Float) = 1
        [HideInInspector] _DstBlend ("", Float) = 0
        [HideInInspector] _ZWrite ("", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // Unity gives a terrain no sky reflection: ground that meets it goes without too, or the border shows as a straight line at a low angle
        #define _ENVIRONMENTREFLECTIONS_OFF
        #define _GlossyEnvironmentColor half4(0, 0, 0, 0)
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Earth, _EarthDark, _Packed, _DirtColor, _RockColor;
            float _Ruts, _Stones, _Relief, _EdgeReach, _Shoulder, _Seam, _DetailFar;
            float _AsphaltMix, _AsphaltTile, _AsphaltFar, _AsphaltKeep, _AsphaltMean, _WearAmount, _WearSize, _WearDepth;
        CBUFFER_END
        TEXTURE2D(_AsphaltTex); SAMPLER(sampler_AsphaltTex);
        TEXTURE2D(_AsphaltNrm); SAMPLER(sampler_AsphaltNrm);
        TEXTURE2D(_WearMap); SAMPLER(sampler_WearMap);

        #define _GrassLush half4(0, 0, 0, 1)
        #define _GrassDry half4(0, 0, 0, 1)
        #define _GrassDark half4(0, 0, 0, 1)
        #define _FlowerColor half4(0, 0, 0, 1)
        #define _RockDark half4(0, 0, 0, 1)
        #define _DryAmount 0.0
        #define _Flowers 0.0
        #define _Strata 0.0
        #define _Lichen 0.0
        #define _Snow 0.0
        #define _SnowLine 0.0
        #define CARPARTY_RACE_DEPTH_PASSES
        #include "Assets/_Game/Shaders/RaceShared.hlsl"
        #include "Assets/_Game/Shaders/RaceGround.hlsl"
        #include "Assets/_Game/Shaders/RoadTexture.hlsl"
        #include "Assets/_Game/Shaders/MapSets.hlsl"

        float Packing(float middle, float along, float halfWidth, out float rut, out float lane)
        {
            rut = 0.0;
            lane = 0.0;
            for (int i = 0; i < 2; i++)
            {
                float side = i * 2.0 - 1.0;
                float centre = side * halfWidth * 0.36 + (MapNoise(float2(along * 0.018, 3.1 + i * 7.7)) - 0.5) * halfWidth * 0.42;
                float d = abs(middle - centre);
                float used = 0.55 + 0.45 * smoothstep(0.25, 0.7, MapNoise(float2(along * 0.03, 11.0 + i * 5.3)));
                float groove = (d - 0.82) / 0.36;
                rut = max(rut, exp(-groove * groove) * used);
                lane = max(lane, exp(-d * d / 4.5) * used);
            }
            return saturate(rut + lane * 0.45);
        }

        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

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
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 edge : TEXCOORD2;
                half4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionFog : TEXCOORD0;
                float4 normalAlpha : TEXCOORD1;
                float4 road : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionFog.xyz = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionFog.xyz);
                o.positionFog.w = ComputeFogFactor(o.positionCS.z);
                o.normalAlpha = float4(TransformObjectToWorldNormal(input.normalOS), input.colour.a);
                o.road = float4(input.uv, input.edge);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionFog.xyz;
                float3 n = normalize(input.normalAlpha.xyz);
                float2 w = p.xz;
                float along = input.road.y, edge = input.road.z, middle = input.road.w;
                float halfWidth = max(edge + abs(middle), 3.0);

                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.1) * near;
                float small = RaceKeep(fp, 0.25) * near;
                float mid = RaceKeep(fp, 1.0);

                float landHeight;
                float3 land = RaceDirtColour(w, fine, mid, landHeight);

                float rut, lane;
                float packed = Packing(middle, along, halfWidth, rut, lane) * _Ruts;
                // broad drifts, then clumps a step across, then grain: each calmer than the last
                float drift = MapFbm(w * 0.028 + 5.0);
                float clump = lerp(0.5, MapNoise(w * 0.85 + 2.3), mid);
                float grain = lerp(0.5, MapNoise(w * 9.0 + 0.7), fine);
                float3 albedo = lerp(_Earth.rgb, _EarthDark.rgb, smoothstep(0.42, 0.72, drift * 0.8 + clump * 0.2) * 0.75);
                albedo = lerp(albedo, _Packed.rgb, packed * 0.85);
                float wall = saturate(rut * (1.0 - rut) * 4.0);
                albedo *= 1.0 - 0.16 * wall * _Ruts;
                float lines = lerp(0.5, MapNoise(float2(middle * 7.0, along * 0.16)), small);
                albedo *= 1.0 + (lines - 0.5) * 0.22 * lane * _Ruts;
                albedo *= (0.92 + 0.16 * clump) * (0.94 + 0.12 * grain);

                float loose = (1.0 - packed) * (0.35 + 0.65 * smoothstep(halfWidth * 0.5, 0.0, edge)) * smoothstep(0.35, 0.6, MapFbm(w * 0.09 + 21.0));
                // single stones over the texture set too: fewer there, its own grit is finer
                float3 big = RaceStones(w, 0.5, 0.3 * loose), little = RaceStones(w + 3.7, 0.22, 0.4 * loose);
                float holds = small * saturate(_Stones * 2.0) * (_AsphaltMix < 0.5 ? 1.0 : 0.75);
                float stones = max(big.x, little.x) * holds;
                albedo *= 1.0 - 0.28 * max(big.z, little.z * 0.6) * holds;
                float tone = big.x > 0.0 ? big.y : little.y;
                albedo = lerp(albedo, lerp(_Earth.rgb, _RockColor.rgb, 0.6) * (0.75 + 0.4 * tone), stones * 0.9);

                float ragged = (MapFbm(float2(along * 0.22, sign(middle) * 4.0 + edge * 0.5)) - 0.5) * 1.7 + (MapNoise(w * 2.3) - 0.5) * 0.5;
                // the edge breaks in clods, not only in waves
                ragged += MapVoronoiStep(w * 1.6 + 5.3) * 0.45;
                float in01 = _EdgeReach > 0.01 ? smoothstep(0.1, 0.8, edge / _EdgeReach + ragged * 0.6) : 1.0;
                in01 = _Shoulder > 0.5 ? 0.0 : _Seam > 0.5 ? 1.0 : in01;
                albedo = lerp(land, albedo, in01);
                packed *= in01;
                float2 lean = 0.0, wearLean = 0.0;
                if (_AsphaltMix > 0.0)
                {
                    // clods, grit and pressed-in pebbles, smoother where wheels packed it; at the rim the land's own earth takes over
                    float camDist = distance(_WorldSpaceCameraPos, p);
                    float hold = _AsphaltMix * lerp(0.35, 1.0, in01);
                    RoadStones set = RoadStonesAt(TEXTURE2D_ARGS(_AsphaltTex, sampler_AsphaltTex), TEXTURE2D_ARGS(_AsphaltNrm, sampler_AsphaltNrm),
                        w, camDist, _AsphaltTile, _AsphaltFar, _AsphaltKeep, _AsphaltMean);
                    albedo *= lerp(1.0, set.ratio, hold * (1.0 - 0.35 * packed));
                    lean = set.lean * hold * (1.0 - 0.5 * packed);
                    float2 metres = float2(middle, along), mx = ddx(metres), my = ddy(metres);
                    float4 worn = RoadWearAt(TEXTURE2D_ARGS(_WearMap, sampler_WearMap), metres, mx, my, _WearSize, 1.0);
                    albedo *= lerp(1.0, worn.r * 2.0, _WearAmount * in01);
                    wearLean = RoadWearLean(TEXTURE2D_ARGS(_WearMap, sampler_WearMap), worn.g, metres, mx, my, _WearSize, 1.0, _WearDepth * _WearAmount * in01, camDist);
                }

                float smoothness = lerp(0.08, 0.2, packed);
                float occlusion = 1.0 - 0.2 * wall * in01 - 0.12 * stones;

                float3 tu, tv;
                RaceTangents(n, tu, tv);
                const float stride = 0.06;
                #define DIRT_HEIGHT(q) (MapNoise((q) * 1.6 + 2.3) * 0.6 + MapNoise((q) * 6.3 + 8.0) * 0.4 * small)
                [branch] if (_AsphaltMix < 0.5)
                {
                    float h0 = DIRT_HEIGHT(w), hu = DIRT_HEIGHT(w + tu.xz * stride), hv = DIRT_HEIGHT(w + tv.xz * stride);
                    n = RaceBend(n, tu, tv, h0, hu, hv, stride, 0.07 * _Relief * mid * (1.0 - 0.6 * packed));
                }
                if (_AsphaltMix > 0.0)
                {
                    float2 mx = ddx(input.road.wy), my = ddy(input.road.wy);
                    float3 pX = ddx(p), pY = ddy(p);
                    float turn = mx.x * my.y - mx.y * my.x;
                    float3 bent = n + float3(lean.x, 0.0, lean.y);
                    if (abs(turn) > 1e-10)
                        bent += normalize((pX * my.y - pY * mx.y) / turn + 1e-6) * wearLean.x + normalize((pY * mx.x - pX * my.x) / turn + 1e-6) * wearLean.y;
                    n = normalize(bent);
                }

                // a yard laid without a road's own textures
                float gloss = 1.0;
                half3 bare = albedo;
                [branch] if (_AsphaltMix < 0.01) MapSetOver(MAPSET_EARTH, 1.0 - 0.35 * packed, p, bare, gloss, n);
                albedo = bare;

                float alpha = 1.0;
                if (_Seam > 0.5)
                {
                    float crumb = MapNoise(w * 2.1 + 4.0) * 0.55 + lerp(0.5, MapNoise(w * 8.0), small) * 0.45;
                    alpha = smoothstep(crumb - 0.12, crumb + 0.12, input.normalAlpha.w * 1.24 - 0.12);
                }
                half3 colour = RaceLit(p, input.positionCS, input.positionFog.w, n, (half3)albedo, 0, (half)smoothness, (half)occlusion);
                return half4(colour, alpha);
            }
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

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
