// worn country road: procedural asphalt wear, cracks, worn paint and verge earth on the road mesh's own coordinates
// UV0 = (m across from centre line, m along), UV2 = (m in from nearest edge, m across from true middle), written by CombatGen
Shader "CarParty/Worn Road"
{
    Properties
    {
        [Header(Asphalt)]
        _BaseMap("Asphalt", 2D) = "white" {}
        _BaseColor("Asphalt tint", Color) = (0.82,0.82,0.84,1)
        [ToggleUI] _Drawn("Drawn like the race tracks (no textures)", Float) = 0
        _Asphalt("Drawn asphalt", Color) = (0.235,0.24,0.26,1)
        _AsphaltAged("Drawn asphalt, aged", Color) = (0.38,0.38,0.385,1)
        _Tiling("Asphalt tiling (per metre)", Float) = 0.125
        _Relief("Relief from the texture", Range(0,2)) = 0.6
        _Smoothness("Smoothness", Range(0,1)) = 0.25

        [Header(Asphalt texture set (Art Roads))]
        _AsphaltMix("Texture set on the drawn asphalt", Range(0,1)) = 0
        [NoScaleOffset] _AsphaltTex("Albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _AsphaltNrm("Normal", 2D) = "bump" {}
        _AsphaltTile("Tile size (m)", Float) = 3
        _AsphaltFar("Five-times-larger read from (m)", Float) = 28
        _AsphaltKeep("Contrast given back far off", Range(0,2)) = 0.8
        _AsphaltMean("Texture's mean albedo (linear)", Float) = 0.18
        _AsphaltSmooth("Texture's mean smoothness", Float) = 0.25
        [NoScaleOffset] _WearMap("Wear (R tone, G height, B gloss, A crack; linear)", 2D) = "grey" {}
        _WearAmount("Wear map strength", Range(0,1)) = 0
        _WearSize("Wear map tile (m)", Float) = 24
        _WearDepth("Crack depth (m)", Range(0,0.05)) = 0.012

        [Header(Age)]
        _Fade("Faded, oxidised asphalt", Range(0,1)) = 0.4
        _FadeColor("Faded colour", Color) = (0.6,0.59,0.56,1)
        _Patches("Repair patches", Range(0,1)) = 0.25
        _PatchColor("Patch colour", Color) = (0.2,0.2,0.21,1)
        _Cracks("Crack webs", Range(0,1)) = 0.35
        _CrackWidth("Crack width", Range(0.005,0.15)) = 0.05
        _EdgeCracks("Long cracks near the edges", Range(0,1)) = 0.5
        _Dust("Earth spread over the road", Range(0,1)) = 0.25

        [Header(Paint)]
        _LineColor("Line colour", Color) = (0.92,0.9,0.82,1)
        _CentreLine("Centre line", Range(0,1)) = 1
        _EdgeLines("Edge lines", Range(0,1)) = 1
        _LineWidth("Line width (m)", Float) = 0.14
        _EdgeLineInset("Edge line in from the edge (m)", Float) = 0.35
        _Dash("Dash length (m)", Float) = 3
        _Gap("Gap length (m)", Float) = 5
        _LineWear("Paint worn away", Range(0,1)) = 0.45
        [HDR] _LineGlow("Line glow (emission)", Color) = (0,0,0,0)

        [Header(Earth at the edges)]
        _DirtMap("Earth", 2D) = "white" {}
        _DirtColor("Earth tint", Color) = (1.08,1.04,0.98,1)
        _DirtTiling("Earth tiling (per metre)", Float) = 0.125
        _EdgeEarth("Earth eats in this far (m)", Range(0,3)) = 0.8
        _EdgeRagged("Raggedness of the edge", Range(0,1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DirtMap); SAMPLER(sampler_DirtMap);
        TEXTURE2D(_AsphaltTex); SAMPLER(sampler_AsphaltTex);
        TEXTURE2D(_AsphaltNrm); SAMPLER(sampler_AsphaltNrm);
        TEXTURE2D(_WearMap); SAMPLER(sampler_WearMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _DirtMap_ST;
            half4 _BaseColor, _FadeColor, _PatchColor, _LineColor, _DirtColor, _LineGlow, _Asphalt, _AsphaltAged;
            float _Drawn, _Tiling, _Relief, _Smoothness, _Fade, _Patches, _Cracks, _CrackWidth, _EdgeCracks, _Dust;
            float _CentreLine, _EdgeLines, _LineWidth, _EdgeLineInset, _Dash, _Gap, _LineWear;
            float _DirtTiling, _EdgeEarth, _EdgeRagged;
            float _AsphaltMix, _AsphaltTile, _AsphaltFar, _AsphaltKeep, _AsphaltMean, _AsphaltSmooth, _WearAmount, _WearSize, _WearDepth;
        CBUFFER_END

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "Assets/_Game/Shaders/MapShared.hlsl"
        #include "Assets/_Game/Shaders/RoadTexture.hlsl"

        float Hash(float2 p) { return MapHash21(p); }

        float2 Hash2(float2 p)
        {
            float n = Hash(p);
            return float2(n, Hash(p + n + 17.17));
        }

        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * (3 - 2 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
        }

        float Fbm(float2 p)
        {
            float sum = 0, amplitude = 0.5;
            for (int o = 0; o < 4; o++)
            {
                sum += amplitude * Noise(p);
                p = p * 2.03 + 17.1;
                amplitude *= 0.5;
            }
            return sum;
        }

        // distance to the nearest cell border of a jittered grid: thin lines where it is small
        float CellBorder(float2 p)
        {
            float2 cell = floor(p), f = frac(p);
            float first = 8, second = 8;
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float2 o = float2(x, y);
                float2 r = o + Hash2(cell + o) - f;
                float d = dot(r, r);
                if (d < first) { second = first; first = d; }
                else if (d < second) second = d;
            }
            return sqrt(second) - sqrt(first);
        }

        // share of a pixel `fw` wide round x that falls inside lo..hi (a box filter: clean edges near, the right coverage far)
        float Cover(float x, float lo, float hi, float fw)
        {
            fw = max(fw, 1e-4);
            return saturate((min(x + 0.5 * fw, hi) - max(x - 0.5 * fw, lo)) / fw);
        }

        struct Road
        {
            half3 albedo;
            half smoothness;
            half3 emission;
            float2 lean;        // the stones' slope along the world's x and z
            float2 wearLean;    // the cracks' slope across and along the road
        };

        // lateral, along: metres from the centre line; edge: metres in from the nearest edge; middle: metres from the true middle
        Road Surface(float lateral, float along, float edge, float middle, float tidy, float2 w, float camDist)
        {
            float2 m = float2(lateral, along);
            // derivatives up here, out of the branch below
            float2 fm = max(fwidth(m), 1e-5);
            float fEdge = fwidth(edge), fMiddle = fwidth(middle);
            half3 asphalt = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, m * _Tiling).rgb * _BaseColor.rgb;
            // as RaceAsphalt's: calm drifts of newer and older, mottled, stones near
            float pixelSize = max(length(ddx(w)), length(ddy(w)));
            float near = saturate((0.07 / max(pixelSize, 1e-5) - 2) * 0.25);
            float stone = lerp(0.5, MapNoise(w * 15), near);
            float mottle = MapNoise(w * 0.9 + 2.3);
            half3 drawn = lerp(_Asphalt.rgb, _AsphaltAged.rgb, saturate(MapFbm(float2(along * 0.012, lateral * 0.05) + 3.1) * 1.4 - 0.35) * 0.6);
            drawn *= (0.93 + 0.14 * mottle) * (1 + (stone - 0.5) * 0.3);
            Road road;
            road.smoothness = _Smoothness;
            road.emission = 0;
            road.lean = 0;
            road.wearLean = 0;
            float3 stones = 1;
            float4 worn = float4(0.5, 1, 0.5, 0);
            if (_AsphaltMix > 0)
            {
                RoadStones set = RoadStonesAt(TEXTURE2D_ARGS(_AsphaltTex, sampler_AsphaltTex), TEXTURE2D_ARGS(_AsphaltNrm, sampler_AsphaltNrm),
                    w, camDist, _AsphaltTile, _AsphaltFar, _AsphaltKeep, _AsphaltMean);
                stones = lerp(1, set.ratio, _AsphaltMix);
                road.lean = set.lean * _AsphaltMix;
                road.smoothness *= lerp(1, set.gloss / max(_AsphaltSmooth, 1e-3), 0.8 * _AsphaltMix);
                // the wear lies from the road's true middle, so its lanes are where the lanes are
                float2 metres = float2(middle, along), mx = ddx(metres), my = ddy(metres);
                worn = RoadWearAt(TEXTURE2D_ARGS(_WearMap, sampler_WearMap), metres, mx, my, _WearSize, 1);
                road.wearLean = RoadWearLean(TEXTURE2D_ARGS(_WearMap, sampler_WearMap), worn.g, metres, mx, my, _WearSize, 1, _WearDepth * _WearAmount, camDist);
                worn = lerp(float4(0.5, 1, 0.5, 0), worn, _WearAmount);
                drawn *= stones * worn.r * 2;
                road.smoothness += (worn.b - 0.5) * 0.6;
            }
            asphalt = _Drawn > 0.5 ? drawn : asphalt;

            float fade = saturate(Fbm(m * 0.045) * 1.6 - 0.35) * _Fade;
            float grain = dot(asphalt, float3(0.333, 0.333, 0.333));
            // sun-bleached binder: lighter and greyer, the stones' grain still showing through
            asphalt = lerp(asphalt, _FadeColor.rgb * (0.55 + 0.9 * grain), fade);

            // repair patches: a few cells of a 7 x 11 m grid get a darker patch, its sides cut by hand (wobbly, not ruled)
            float2 cellSize = float2(7, 11);
            float2 cell = floor(m / cellSize);
            float2 inCell = frac(m / cellSize) - 0.5 + (float2(Noise(m * 0.7), Noise(m * 0.7 + 7.7)) - 0.5) * 0.06;
            float2 halfSize = float2(0.12, 0.1) + float2(0.2, 0.25) * Hash2(cell + 3.3);
            // a crisp, pixel-wide edge (cell units per pixel from the metres the pixel spans)
            float patchPixel = max(max(fm.x / cellSize.x, fm.y / cellSize.y), 0.004);
            float repairShape = saturate(min(halfSize.x - abs(inCell.x), halfSize.y - abs(inCell.y)) / patchPixel + 0.5);
            float repair = repairShape * step(Hash(cell + 9.1), _Patches * 0.35);
            // newer, darker tar than the road round it, not a hole
            asphalt = lerp(asphalt, _PatchColor.rgb * (0.75 + 0.6 * grain), repair * 0.85);
            road.smoothness = lerp(road.smoothness, road.smoothness + 0.12, repair);

            // crack webs where a slow noise allows; long wavy cracks a little in from each edge
            // widened where a pixel covers more ground than a crack is wide, and faded by as much: no shimmer far off.
            // Past ~40 m they are gone (the width rule has faded most of them by then) and their noise is skipped
            float crack = 0;
            float crackNear = 1 - smoothstep(28.0, 40.0, length(w - _WorldSpaceCameraPos.xz));
            UNITY_BRANCH
            if (crackNear > 0 && _Cracks + _EdgeCracks > 0)
            {
                float border = CellBorder(m * float2(0.45, 0.32));
                // fwidth(border) from the metres a pixel spans (border runs about one unit per cell unit)
                float pixel = max(fm.x * 0.45, fm.y * 0.32);
                float width = max(_CrackWidth, pixel * 1.5);
                float web = (1 - smoothstep(0, width, border)) * saturate(_CrackWidth / width + 0.25);
                web *= smoothstep(0.62 - _Cracks * 0.3, 0.75 - _Cracks * 0.3, Fbm(m * 0.06 + 31.7)) * (1 - repair) * saturate(_Cracks * 20);
                float wobble = (Fbm(float2(along * 0.08, middle > 0 ? 5 : 9)) - 0.5) * 0.9;
                float along1 = abs(edge - 0.9 - wobble);
                float lengthWidth = max(_CrackWidth * 1.6, fEdge * 1.5);
                float lengthwise = (1 - smoothstep(0, lengthWidth, along1)) * saturate(_CrackWidth * 1.6 / lengthWidth + 0.25);
                lengthwise *= step(0.55 - _EdgeCracks * 0.4, Fbm(float2(along * 0.03, middle > 0 ? 2 : 7)));
                crack = saturate(max(web, lengthwise * _EdgeCracks)) * crackNear;
            }
            asphalt = lerp(asphalt, half3(0.06, 0.06, 0.065), 0.85 * crack);
            road.smoothness = lerp(road.smoothness, 0.45, crack);

            float wear = Fbm(m * float2(1.6, 0.35) + 4.4);
            float keep = smoothstep(_LineWear * 0.75, _LineWear * 0.75 + 0.18, wear);
            float period = max(0.1, _Dash + _Gap);
            // dashes and lines box-filtered over the pixel: clean edges near, no crawling far
            float phase = frac(along / period), dashShare = _Dash / period, fPhase = fm.y / period;
            float dash = saturate(Cover(phase, 0, dashShare, fPhase) + Cover(phase, 1, 1 + dashShare, fPhase)
                + Cover(phase, -1, dashShare - 1, fPhase));
            float halfWidth = _LineWidth * 0.5;
            float centre = Cover(middle, -halfWidth, halfWidth, fMiddle) * dash * _CentreLine;
            float edgeLine = Cover(edge - _EdgeLineInset, -halfWidth, halfWidth, fEdge) * _EdgeLines;
            float paint = saturate(max(centre, edgeLine)) * keep * (1 - crack);
            asphalt = lerp(asphalt, _LineColor.rgb * (0.85 + 0.15 * wear) * lerp(1, stones, 0.35), paint * 0.9);
            road.emission = _LineGlow.rgb * paint;
            road.smoothness = lerp(road.smoothness, 0.35, paint);

            half3 earth = SAMPLE_TEXTURE2D(_DirtMap, sampler_DirtMap, m * _DirtTiling).rgb * _DirtColor.rgb;
            float clod = MapFbm(w * 0.35 + 7.0);
            half3 drawnEarth = _DirtColor.rgb * (0.78 + 0.44 * clod) * (0.9 + 0.2 * MapNoise(w * 2.7 + 2.0));
            earth = _Drawn > 0.5 ? drawnEarth : earth;
            float ragged = (Fbm(m * float2(0.9, 0.25) + 11.0) - 0.5) * 2 * _EdgeRagged;
            float crumbs = (Noise(m * 3.1) * 0.35 + MapVoronoiStep(w * 1.8 + 2.7) * 0.3) * _EdgeRagged;
            float intoRoad = edge + (ragged + crumbs) * _EdgeEarth;
            float earthy = 1 - smoothstep(_EdgeEarth * 0.35, _EdgeEarth, intoRoad);
            float dust = smoothstep(0.62, 0.9, Fbm(m * 0.12 + 50.0)) * _Dust * 0.6;
            earthy = saturate(max(earthy, dust * (1 - paint)));
            // past the edge it is the shoulder's earth outright, so road and shoulder meet without a line
            earthy = edge <= 0 ? 1 : earthy;
            earthy *= 1 - saturate(tidy);
            road.albedo = lerp(asphalt, earth, earthy);
            road.smoothness = lerp(road.smoothness, 0.08, earthy);
            road.lean *= 1 - 0.7 * earthy;
            road.wearLean *= 1 - earthy;
            return road;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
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
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float2 edge:TEXCOORD2; float2 tidy:TEXCOORD3; };
            struct V
            {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1;
                float4 road:TEXCOORD2; float fog:TEXCOORD3; half3 sh:TEXCOORD4; float tidy:TEXCOORD5;
            };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.road = float4(v.uv, v.edge);
                o.tidy = v.tidy.x;
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.sh = SampleSH(o.normalWS);
                return o;
            }
            half4 Frag(V v):SV_Target
            {
                Road road = Surface(v.road.x, v.road.y, v.road.z, v.road.w, v.tidy, v.positionWS.xz, distance(_WorldSpaceCameraPos, v.positionWS));
                float3 n = normalize(v.normalWS);
                // relief from the albedo's brightness, as the parking floor does: no tangents needed
                float luminance = dot(road.albedo, float3(0.2126, 0.7152, 0.0722));
                float3 dpdx = ddx(v.positionWS), dpdy = ddy(v.positionWS);
                float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
                float det = dot(dpdx, r1);
                float3 grad = sign(det) * (ddx(luminance) * r1 + ddy(luminance) * r2);
                n = normalize(abs(det) * n - _Relief * (_Drawn > 0.5 ? 0.06 * (1 - _AsphaltMix) : 0.24) * grad + 1e-10 * n);

                if (_AsphaltMix > 0)
                {
                    // the road's across and along in the world, from what its metres do over the screen
                    float2 mx = ddx(v.road.wy), my = ddy(v.road.wy);
                    float turn = mx.x * my.y - mx.y * my.x;
                    float3 bent = n + float3(road.lean.x, 0, road.lean.y);
                    if (abs(turn) > 1e-10)
                    {
                        float3 across = normalize((dpdx * my.y - dpdy * mx.y) / turn + 1e-6), down = normalize((dpdy * mx.x - dpdx * my.x) / turn + 1e-6);
                        bent += across * road.wearLean.x + down * road.wearLean.y;
                    }
                    n = normalize(bent);
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.bakedGI = v.sh;
                inputData.vertexLighting = VertexLighting(v.positionWS, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = road.albedo;
                surface.smoothness = road.smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = road.emission;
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
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct DA { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct DV { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; };
            DV DNVert(DA v) { DV o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 DNFrag(DV v):SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * .5 + .5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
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
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
}
