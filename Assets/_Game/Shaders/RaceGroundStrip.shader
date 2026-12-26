// the strips beside the race tracks' road: grass verge from the same grass and snow as the land (RaceGround.hlsl),
// so verge and terrain meet without a seam, worn to earth near the road; with Gravel on, the gravel trap:
// pebbles near, loose and darker in ruts cars left, the verge's own turf and earth creeping over its edges
Shader "CarParty/Race Ground Strip"
{
    Properties
    {
        _GrassLush ("Grass lush", Color) = (0.25, 0.46, 0.12, 1)
        _GrassDry ("Grass dry", Color) = (0.55, 0.55, 0.26, 1)
        _GrassDark ("Grass dark patches", Color) = (0.13, 0.3, 0.08, 1)
        _DryAmount ("Dry drifts", Range(0, 1)) = 0.5
        _FlowerColor ("Flowers", Color) = (0.95, 0.82, 0.25, 1)
        _Flowers ("Flower fields", Range(0, 1)) = 0
        _DirtColor ("Earth", Color) = (0.33, 0.25, 0.17, 1)
        _RockColor ("Stones", Color) = (0.52, 0.5, 0.47, 1)
        _RockDark ("Stones dark", Color) = (0.22, 0.21, 0.2, 1)
        _Snow ("Snow", Range(0, 1)) = 0
        _SnowLine ("Snow line (world y)", Float) = 40
        _Worn ("Worn to earth by the road", Range(0, 1)) = 0.4
        [ToggleUI] _Gravel ("Gravel trap", Float) = 0
        _GravelColor ("Gravel", Color) = (0.6, 0.56, 0.5, 1)
        _GravelDark ("Gravel dark", Color) = (0.36, 0.34, 0.31, 1)
        _DetailFar ("Fine detail gone by (m)", Float) = 26

        [Header(Texture sets from Art Ground)] // a set: tile m, mean albedo, mean smoothness, 1 = laid straight
        _GroundMix ("Texture sets over the drawn ground", Range(0, 1.5)) = 0
        [NoScaleOffset] _GrassTex ("Grass: albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _GrassNrm ("Grass: normal", 2D) = "bump" {}
        _GrassSet ("Grass set", Vector) = (3, 0.169, 0.19, 0)
        [NoScaleOffset] _DirtTex ("Earth: albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _DirtNrm ("Earth: normal", 2D) = "bump" {}
        _DirtSet ("Earth set", Vector) = (3, 0.25, 0.138, 0)
        [NoScaleOffset] _SnowTex ("Snow: albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _SnowNrm ("Snow: normal", 2D) = "bump" {}
        _SnowSet ("Snow set", Vector) = (4, 0.3, 0.1, 0)
        [NoScaleOffset] _GravelTex ("Gravel: albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _GravelNrm ("Gravel: normal", 2D) = "bump" {}
        _GravelSet ("Gravel set", Vector) = (2, 0.279, 0.212, 0)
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
            half4 _GrassLush, _GrassDry, _GrassDark, _FlowerColor, _DirtColor, _RockColor, _RockDark, _GravelColor, _GravelDark;
            float _DryAmount, _Flowers, _Snow, _SnowLine, _Worn, _Gravel, _DetailFar;
            float4 _GrassSet, _DirtSet, _SnowSet, _GravelSet;
            float _GroundMix;
        CBUFFER_END

        TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
        TEXTURE2D(_GrassNrm);
        TEXTURE2D(_DirtTex);
        TEXTURE2D(_DirtNrm);
        TEXTURE2D(_SnowTex);
        TEXTURE2D(_SnowNrm);
        TEXTURE2D(_GravelTex);
        TEXTURE2D(_GravelNrm);
        #define CARPARTY_GROUND_TEXTURES
        #define CARPARTY_GROUND_EARTH

        // rock beds and lichen are the terrain's; the strip shows none
        #define _Strata 0.0
        #define _Lichen 0.0
        #define CARPARTY_RACE_DEPTH_PASSES
        #define CARPARTY_RACE_SEAM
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
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            struct Ground
            {
                float3 albedo, normal;
                float smoothness, occlusion, height;
            };

            // turf, worn to earth in clods by the road (beyond: m past the road's edge) and wherever `bare` asks, snow over both.
            // From the world position alone, so the verge and the turf creeping over the gravel meet unseen
            Ground Turf(float3 p, float3 n, float3 pdx, float3 pdy, float camDist, float fine, float mid, float along, float across, float beyond, float bare)
            {
                Ground o;
                float2 w = p.xz;
                float hg, hd;
                float3 grass, dirt = 0, leanG = 0, leanD = 0;
                float glossG = 1.0, glossD = 1.0;
                bool textured = _GroundMix > 0.0;
                [branch] if (textured)
                {
                    GroundLayer g = GroundGrass(w, pdx.xz, pdy.xz, camDist, fine, mid);
                    grass = g.colour; hg = g.height; glossG = g.gloss; leanG = g.lean;
                }
                else
                {
                    grass = RaceGrassColour(w, fine, mid, hg);
                    dirt = RaceDirtColour(w, fine, mid, hd);
                }
                // bald and rutted where wheels drop off the road, fewer further out
                // in clods (voronoi), so the bare patches end in broken edges, not blobs
                float clods = MapVoronoiStep(w * 1.4 + 8.1);
                float worn = smoothstep(0.55, 0.75, MapFbm(float2(along * 0.06, across * 0.3 + 2.0)) + hg * 0.15 + clods * 0.1);
                worn *= (1.0 - smoothstep(1.0, 3.5, beyond + clods * 0.7)) * _Worn;
                worn = max(worn, smoothstep(0.3, 0.7, bare * 1.2 - hg * 0.4));
                [branch] if (textured && worn > 0.0)
                {
                    GroundLayer d = GroundEarth(w, pdx.xz, pdy.xz, camDist, fine);
                    dirt = d.colour; glossD = d.gloss; leanD = d.lean;
                }
                o.albedo = lerp(grass, dirt, worn);
                o.smoothness = lerp(0.1 * glossG, 0.12 * glossD, worn);
                o.normal = normalize(n + lerp(leanG, leanD, worn));
                o.occlusion = 1.0 - 0.15 * (1.0 - hg) * mid;
                o.height = hg;
                [branch] if (_Snow > 0.0)
                {
                    float snow = RaceSnow(p, n, hg);
                    float3 white = float3(0.86, 0.89, 0.93) * (0.94 + 0.06 * hg);
                    [branch] if (textured && snow > 0.0)
                    {
                        float3 lean;
                        white = GroundSnow(w, pdx.xz, pdy.xz, camDist, lean);
                        o.normal = normalize(lerp(o.normal, normalize(n + lean), snow));
                    }
                    o.albedo = lerp(o.albedo, white, snow);
                    o.smoothness = lerp(o.smoothness, 0.38, snow);
                }
                return o;
            }

            Ground Pebbles(float2 w, float3 n, float2 dx, float2 dy, float camDist, float fine, float across, float along)
            {
                Ground o;
                float big = MapFbm(w * 0.25 + 1.0);
                float pebbleA = lerp(0.5, MapNoise(w * 17.0), fine);
                float pebbleB = lerp(0.5, MapNoise(float2(w.x * 0.8 - w.y * 0.6, w.x * 0.6 + w.y * 0.8) * 29.0 + 3.0), fine);
                float3 c = lerp(_GravelDark.rgb, _GravelColor.rgb, saturate(0.35 + big * 0.5 + (pebbleA - 0.5) * 0.9));
                c *= 0.9 + 0.2 * pebbleB;
                float gloss = 1.0;
                [branch] if (_GroundMix > 0.0)
                {
                    RoadStones t = GroundRead(TEXTURE2D_ARGS(_GravelTex, sampler_GrassTex), TEXTURE2D_ARGS(_GravelNrm, sampler_GrassTex), w, dx, dy, camDist, _GravelSet);
                    c = lerp(_GravelDark.rgb, _GravelColor.rgb, saturate(0.45 + big * 0.7)) * t.ratio;
                    pebbleA = saturate(t.ratio.g * 0.5);
                    fine = 1.0;
                    gloss = t.gloss;
                    n = normalize(n + float3(t.lean.x, 0.0, t.lean.y));
                }
                // ruts where cars ploughed through, the gravel pushed up and darker
                float rut = smoothstep(0.62, 0.8, MapNoise(float2(across * 1.8, along * 0.035)) * (0.6 + 0.6 * MapNoise(float2(along * 0.02, 5.0))));
                o.albedo = c * (1.0 - 0.3 * rut);
                o.normal = n;
                o.smoothness = (0.12 + 0.05 * rut) * gloss;
                o.occlusion = 1.0 - 0.3 * (1.0 - pebbleA) * fine;
                o.height = pebbleA;
                return o;
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float across = input.uv.x;
                float along = input.uv.y;

                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.12) * near;
                float mid = RaceKeep(fp, 1.0);
                float width = RaceRoadWidth(input.uv, 12.0);
                float beyond = RaceBeyondEdge(input.uv, width);

                float3 pdx = ddx(p), pdy = ddy(p);
                float camDist = distance(_WorldSpaceCameraPos, p);
                Ground g;
                [branch] if (_Gravel > 0.5)
                {
                    // turf and earth creep in from both edges, a hand to a metre; at the very edge it is all turf, as beside it.
                    // margin: m the turf reaches past this point; well past or well short of it only one ground is read
                    float in1 = min(input.seam.x, input.seam.y);
                    float margin = -9.0;
                    [branch] if (in1 < 1.6) margin = 0.04 + 0.95 * RaceRagged(w) - in1;
                    float edge = 0.09 + fp;
                    float rim = 1.0 - smoothstep(0.0, 0.05 + fp, in1);
                    float all = 0.5 * edge + 0.16;
                    g = (Ground)0;
                    [branch] if (margin < all && rim < 1.0) g = Pebbles(w, n, pdx.xz, pdy.xz, camDist, fine, across, along);
                    // earth trodden among the stones in front of the turf
                    float soil = smoothstep(-0.5, 0.02, margin + (0.5 - g.height) * 0.3) * 0.5;
                    g.albedo = lerp(g.albedo, g.albedo * _DirtColor.rgb * 1.9, soil);
                    [branch] if (margin > -all || rim > 0.0)
                    {
                        Ground t = Turf(p, n, pdx, pdy, camDist, fine, mid, along, across, 99.0, 0.75 * smoothstep(0.26, 0.0, margin) * smoothstep(0.0, 0.2, in1));
                        float cover = margin >= all ? 1.0 : saturate(0.5 + (margin + (t.height - g.height) * 0.16) / edge);
                        cover = max(cover, rim);
                        // the turf's edge stands a finger proud: a thin shade on the stones below it
                        g.occlusion *= 1.0 - 0.3 * smoothstep(-0.12, 0.0, margin) * near;
                        g.albedo = lerp(g.albedo, t.albedo, cover);
                        g.normal = normalize(lerp(g.normal, t.normal, cover));
                        g.smoothness = lerp(g.smoothness, t.smoothness, cover);
                        g.occlusion = lerp(g.occlusion, t.occlusion, cover);
                    }
                }
                else
                {
                    // beside tarmac the turf ends in a worn lip of earth
                    float lip = input.seam.z > 1.5 ? smoothstep(0.1 + 0.4 * RaceRagged(w), 0.0, -input.seam.x) * saturate(_Worn * 3.0) : 0.0;
                    g = Turf(p, n, pdx, pdy, camDist, fine, mid, along, across, beyond, lip);
                }

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, g.normal, (half3)g.albedo, 0, (half)g.smoothness, (half)g.occlusion);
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

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
