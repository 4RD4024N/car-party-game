// land of the countryside race tracks as a Unity Terrain material: control map picks grass, earth or rock drawn from
// world position, blended by relief; rock on steep slopes, snow on flatter ground above the snow line. Supports
// draw-instanced terrain and holes; no base map, the same shader draws the land out to the haze
Shader "CarParty/Race Terrain"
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
        _RockColor ("Rock light", Color) = (0.52, 0.5, 0.47, 1)
        _RockDark ("Rock dark", Color) = (0.22, 0.21, 0.2, 1)
        _Strata ("Rock beds", Range(0, 1)) = 0.6
        _Lichen ("Lichen", Range(0, 1)) = 0.4
        _SlopeRock ("Rock on steep ground the paint missed", Range(0, 1)) = 0.8
        _Snow ("Snow", Range(0, 1)) = 0
        _SnowLine ("Snow line (world y)", Float) = 40
        _GrassSmoothness ("Grass smoothness", Range(0, 1)) = 0.1
        _RockSmoothness ("Rock smoothness", Range(0, 1)) = 0.22
        _Relief ("Relief", Range(0, 1)) = 0.5
        _DetailFar ("Fine detail gone by (m)", Float) = 30
        _Trodden ("Earth trodden hard: finer grain, single stones", Range(0, 1)) = 0
        _Scorch ("Burnt ground where the fourth layer is painted", Range(0, 1)) = 0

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
        [NoScaleOffset] _RockTex ("Rock: albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _RockNrm ("Rock: normal", 2D) = "bump" {}
        _RockSet ("Rock set", Vector) = (6, 0.257, 0.235, 0)

        [HideInInspector] _Control ("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _TerrainHolesTexture ("Holes Map (RGB)", 2D) = "white" {}
        [HideInInspector] _MainTex ("BaseMap (RGB)", 2D) = "grey" {}
        [HideInInspector] _BaseColor ("Main Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Geometry-100" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "TerrainCompatible" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        #pragma multi_compile_fragment __ _ALPHATEST_ON

        CBUFFER_START(UnityPerMaterial)
            half4 _GrassLush, _GrassDry, _GrassDark, _FlowerColor, _DirtColor, _RockColor, _RockDark, _BaseColor;
            float4 _MainTex_ST;
            float _DryAmount, _Flowers, _Strata, _Lichen, _SlopeRock, _Snow, _SnowLine, _GrassSmoothness, _RockSmoothness, _Relief, _DetailFar, _Trodden, _Scorch;
            float4 _GrassSet, _DirtSet, _SnowSet, _RockSet;
            float _GroundMix;
        CBUFFER_END

        CBUFFER_START(_Terrain)
            float4 _Control_TexelSize;
            float4 _TerrainHeightmapRecipSize;   // 1/width, 1/height, 1/(width-1), 1/(height-1)
            float4 _TerrainHeightmapScale;
        CBUFFER_END

        TEXTURE2D(_Control); SAMPLER(sampler_Control);

        #ifdef UNITY_INSTANCING_ENABLED
            TYPED_TEXTURE2D(float4, _TerrainHeightmapTexture);
            TEXTURE2D(_TerrainNormalmapTexture); SAMPLER(sampler_TerrainNormalmapTexture);
        #endif

        UNITY_INSTANCING_BUFFER_START(Terrain)
            UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)  // xBase, yBase, skipScale
        UNITY_INSTANCING_BUFFER_END(Terrain)

        #ifdef _ALPHATEST_ON
            TEXTURE2D(_TerrainHolesTexture); SAMPLER(sampler_TerrainHolesTexture);
            void RaceClipHoles(float2 uv)
            {
                clip(SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, uv).r < 0.0005 ? -1 : 1);
            }
        #else
            void RaceClipHoles(float2 uv) {}
        #endif

        TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
        TEXTURE2D(_GrassNrm);
        TEXTURE2D(_DirtTex);
        TEXTURE2D(_DirtNrm);
        TEXTURE2D(_SnowTex);
        TEXTURE2D(_SnowNrm);
        #define CARPARTY_GROUND_TEXTURES
        #define CARPARTY_GROUND_EARTH
        TEXTURE2D(_RockTex);
        TEXTURE2D(_RockNrm);
        #define CARPARTY_GROUND_ROCK
        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        #include "RaceGround.hlsl"

        struct TerrainAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // draw-instanced patch vertex placed on the heightmap (URP's TerrainInstancing)
        void RaceTerrainInstancing(inout float4 positionOS, inout float3 normal, inout float2 uv)
        {
            #ifdef UNITY_INSTANCING_ENABLED
                float2 patchVertex = positionOS.xy;
                float4 instanceData = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
                float2 sampleCoords = (patchVertex.xy + instanceData.xy) * instanceData.z;
                float height = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(sampleCoords, 0)));
                positionOS.xz = sampleCoords * _TerrainHeightmapScale.xz;
                positionOS.y = height * _TerrainHeightmapScale.y;
                normal = _TerrainNormalmapTexture.Load(int3(sampleCoords, 0)).rgb * 2 - 1;
                uv = sampleCoords * _TerrainHeightmapRecipSize.zw;
            #endif
        }

        struct TerrainDepthVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
        };

        TerrainDepthVaryings TerrainDepthVert(TerrainAttributes input)
        {
            TerrainDepthVaryings o;
            UNITY_SETUP_INSTANCE_ID(input);
            RaceTerrainInstancing(input.positionOS, input.normalOS, input.uv);
            o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.uv = input.uv;
            return o;
        }

        half TerrainDepthFrag(TerrainDepthVaryings input) : SV_Target
        {
            RaceClipHoles(input.uv);
            return input.positionCS.z;
        }

        half4 TerrainNormalsFrag(TerrainDepthVaryings input) : SV_Target
        {
            RaceClipHoles(input.uv);
            float3 n = normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                return half4(PackFloat2To888(saturate(oct)), 0);
            #else
                return half4(n, 0);
            #endif
        }

        TerrainDepthVaryings TerrainShadowVert(TerrainAttributes input)
        {
            TerrainDepthVaryings o;
            UNITY_SETUP_INSTANCE_ID(input);
            RaceTerrainInstancing(input.positionOS, input.normalOS, input.uv);
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 toLight = normalize(_LightPosition - positionWS);
            #else
                float3 toLight = _LightDirection;
            #endif
            float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, toLight));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
            o.positionCS = positionCS;
            o.normalWS = normalWS;
            o.uv = input.uv;
            return o;
        }

        half4 TerrainShadowFrag(TerrainDepthVaryings input) : SV_Target
        {
            RaceClipHoles(input.uv);
            return 0;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
            };

            Varyings Vert(TerrainAttributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                RaceTerrainInstancing(input.positionOS, input.normalOS, input.uv);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float TerrainRelief(float2 w, float fine)
            {
                float h = MapNoise(w * 0.8 + 1.3) * 0.65;
                [branch] if (fine > 0.0) h += MapNoise(w * 3.3 + 4.1) * 0.35 * fine;
                return h;
            }

            // a field walked and driven over: soft shades, a fine grain, clods, and a stone here and there with its own shade side
            float3 TroddenEarth(float2 w, float fine, float mid)
            {
                float3 c = _DirtColor.rgb * (0.82 + 0.36 * MapFbm(w * 0.22 + 3.0));
                c *= 0.93 + 0.14 * lerp(0.5, MapNoise(w * 1.7 + 9.0), mid);
                c *= 0.95 + 0.1 * lerp(0.5, MapNoise(w * 7.0 + 2.0), fine);
                c *= 0.96 + 0.08 * lerp(0.5, MapNoise(w * 23.0), fine);
                float2 cell = floor(w / 0.55), q = w / 0.55 - cell;
                float3 dice = float3(MapHash22(cell), MapHash21(cell + 41.7));
                float size = lerp(0.06, 0.17, dice.x * dice.x) * step(dice.z, 0.3);
                float2 off = q - lerp(0.25, 0.75, dice.xy);
                float bump = length(off * float2(1.0, 1.25)) + (MapNoise(w * 14.0) - 0.5) * 0.05;
                float stone = smoothstep(size, size * 0.75, bump) * step(0.01, size) * fine;
                float shade = smoothstep(size * 1.5, size * 0.9, length((off + float2(0.02, 0.03)) * float2(1.0, 1.25))) * step(0.01, size) * fine;
                c *= 1.0 - 0.25 * shade;
                return lerp(c, lerp(_DirtColor.rgb, _RockColor.rgb, 0.55) * (0.85 + 0.3 * saturate(0.5 + off.y * 4.0)), stone);
            }

            // the ground from its texture sets: only the layers that can show at this point are read
            void TexturedGround(float3 p, float3 dx, float3 dy, float2 chunk, float fine, float mid, float3 paint, inout float3 n,
                out float3 albedo, out float smoothness, out float occlusion, out float hg, out float hd)
            {
                float2 w = p.xz;
                float camDist = distance(_WorldSpaceCameraPos, p);
                float steep = 0.0;
                [branch] if (n.y < 0.8) steep = smoothstep(0.66, 0.45, n.y + (MapNoise(w * 0.15) - 0.5) * 0.16 + chunk.x * 0.05);
                paint.b = max(paint.b, steep * _SlopeRock);
                // a layer's height adds up to 0.4 to its paint, and one 0.14 below the top is gone
                float reach = max(paint.r, max(paint.g, paint.b)) - 0.54;
                GroundLayer g = (GroundLayer)0, d = (GroundLayer)0, r = (GroundLayer)0;
                float3 s = -9.0;
                hg = hd = 0.5;
                [branch] if (paint.r > reach && paint.r > 0.002)
                {
                    g = GroundGrass(w, dx.xz, dy.xz, camDist, fine, mid);
                    hg = g.height;
                    s.x = paint.r + g.height * 0.4;
                }
                [branch] if (paint.g > reach && paint.g > 0.002)
                {
                    d = GroundEarth(w, dx.xz, dy.xz, camDist, fine);
                    hd = d.height;
                    s.y = paint.g + d.height * 0.4;
                }
                [branch] if (paint.b > reach && paint.b > 0.002)
                {
                    r = GroundRock(p, dx, dy, n, camDist, mid);
                    s.z = paint.b + r.height * 0.4;
                }
                float top = max(s.x, max(s.y, s.z));
                float3 b = saturate(s - top + 0.14);
                b /= max(b.x + b.y + b.z, 1e-4);
                albedo = g.colour * b.x + d.colour * b.y + r.colour * b.z;
                smoothness = _GrassSmoothness * g.gloss * b.x + 0.12 * d.gloss * b.y + _RockSmoothness * r.gloss * b.z;
                occlusion = 1.0 - 0.35 * (1.0 - r.height) * b.z - 0.15 * (1.0 - hg) * b.x * mid;
                float3 lean = (g.lean * b.x + d.lean * b.y + r.lean * b.z) * lerp(0.6, 1.2, saturate(_Relief));
                n = normalize(n + lean - n * dot(lean, n));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uvFog.xy;
                RaceClipHoles(uv);
                float3 p = input.positionWS;
                #ifdef UNITY_INSTANCING_ENABLED
                    float2 sc = (uv / _TerrainHeightmapRecipSize.zw + 0.5) * _TerrainHeightmapRecipSize.xy;
                    float3 n = TransformObjectToWorldNormal(normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, sc).rgb * 2 - 1));
                #else
                    float3 n = normalize(input.normalWS);
                #endif
                float2 splatUV = (uv * (_Control_TexelSize.zw - 1.0) + 0.5) * _Control_TexelSize.xy;
                // the paint read through voronoi cells up to a texel aside: borders between grounds break into chunks, not bilinear blobs
                // (worked out only where the paint changes within that reach, or the slope is near the rock's)
                float2 reach = _Control_TexelSize.xy * 0.8;
                float4 here = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
                float4 change = abs(SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV + reach) - here)
                    + abs(SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV - reach) - here)
                    + abs(SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV + reach * float2(1, -1)) - here)
                    + abs(SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV + reach * float2(-1, 1)) - here);
                float2 chunk = 0.0;
                [branch] if (dot(change, 1.0) > 0.01 || n.y < 0.8)
                    chunk = float2(MapVoronoiStep(p.xz * 0.45 + 1.3), MapVoronoiStep(p.xz * 0.45 + 7.9));
                splatUV += chunk * _Control_TexelSize.xy * 0.8;
                float4 control = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
                float3 paint = control.rgb;

                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.12) * near;
                float mid = RaceKeep(fp, 1.0);
                float2 w = p.xz;
                float3 pdx = ddx(p), pdy = ddy(p);

                float hg = 0.0, hd = 0.0, hr = 0.0;
                float3 albedo;
                float smoothness, occlusion;
                float3 flatN = n;
                [branch] if (_GroundMix > 0.0)
                    TexturedGround(p, pdx, pdy, chunk, fine, mid, paint, n, albedo, smoothness, occlusion, hg, hd);
                else
                {
                // the paint is coarse (one texel is metres): a steep pixel shows rock whatever it says
                float steep = 0.0;
                [branch] if (n.y < 0.8) steep = smoothstep(0.66, 0.45, n.y + (MapNoise(w * 0.15) - 0.5) * 0.16 + chunk.x * 0.05);
                paint.b = max(paint.b, steep * _SlopeRock);

                // the relief lifts a ground by 0.4 at most and grounds blend over 0.14: one painted further below the strongest
                // cannot show, so it is not worked out
                float3 shows = step(max(paint.r, max(paint.g, paint.b)) - 0.54, paint);
                float3 grass = 0.0, dirt = 0.0, rock = 0.0;
                [branch] if (shows.r > 0.0 || _Snow > 0.0) grass = RaceGrassColour(w, fine, mid, hg);
                [branch] if (shows.g > 0.0 || control.a * _Scorch > 0.0)
                {
                    dirt = RaceDirtColour(w, fine, mid, hd);
                    [branch] if (_Trodden > 0.0) dirt = lerp(dirt, TroddenEarth(w, fine, mid), _Trodden);
                }
                [branch] if (shows.b > 0.0) rock = RaceRockColour(p, n, fine, mid, hr);
                float3 s = paint + float3(hg, hd, hr) * 0.4;
                float top = max(s.x, max(s.y, s.z));
                float3 b = saturate(s - top + 0.14);
                b /= max(b.x + b.y + b.z, 1e-4);

                albedo = grass * b.x + dirt * b.y + rock * b.z;
                smoothness = _GrassSmoothness * b.x + 0.12 * b.y + _RockSmoothness * b.z;
                occlusion = 1.0 - 0.35 * (1.0 - hr) * b.z - 0.15 * (1.0 - hg) * b.x * mid;

                [branch] if (_Relief * mid > 0.0)
                {
                    float3 tu, tv;
                    RaceTangents(n, tu, tv);
                    const float stride = 0.15;
                    float h0 = TerrainRelief(w, fine);
                    float hu = TerrainRelief(w + tu.xz * stride, fine);
                    float hv = TerrainRelief(w + tv.xz * stride, fine);
                    n = RaceBend(n, tu, tv, h0, hu, hv, stride, _Relief * lerp(0.08, 0.45, b.z) * mid);
                }
                }

                // soot, thinner on the high grains
                float burnt = saturate(control.a * 1.35 - 0.3 * hd * control.a) * _Scorch;
                albedo = lerp(albedo, albedo * float3(0.2, 0.18, 0.17), burnt);
                smoothness = lerp(smoothness, 0.05, burnt);

                [branch] if (_Snow > 0.0)
                {
                    bool textured = _GroundMix > 0.0;
                    float snow = RaceSnow(p, textured ? flatN : n, hg);
                    float3 white = float3(0.86, 0.89, 0.93) * (0.94 + 0.06 * hg);
                    [branch] if (textured && snow > 0.0)
                    {
                        float3 lean;
                        white = GroundSnow(w, pdx.xz, pdy.xz, distance(_WorldSpaceCameraPos, p), lean);
                        n = normalize(lerp(n, normalize(flatN + lean - flatN * dot(lean, flatN)), snow));
                    }
                    albedo = lerp(albedo, white, snow);
                    smoothness = lerp(smoothness, 0.38, snow);
                    occlusion = lerp(occlusion, 1.0, snow);
                }

                half3 colour = RaceLit(p, input.positionCS, input.uvFog.z, n, (half3)albedo, 0, (half)smoothness, (half)occlusion);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex TerrainShadowVert
            #pragma fragment TerrainShadowFrag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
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
            #pragma vertex TerrainDepthVert
            #pragma fragment TerrainDepthFrag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex TerrainDepthVert
            #pragma fragment TerrainNormalsFrag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        // no motion pass: a drawn-instanced terrain keeps no matrices, the pass would write garbage speeds over the whole ground;
        // standing ground gets its motion from the depth picture
    }
    FallBack Off
}
