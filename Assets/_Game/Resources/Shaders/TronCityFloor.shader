// asphalt of Neon City's plaza (TronMode.Map.NeonCity.cs, model TronCityFloor): palette colour under URP lighting with shadows.
// Dry and flat as it ships (_Wet 0, docs/ART_DIRECTION.md: no wet ground, no puddles). _Wet brings back the rain rings, the puddles
// and the signs round the plaza showing in the wet: columns of colour on a wall _WallDistance out, found along the mirrored view ray
// UV1 from the model (ArtSource/Maps/_build/TronCity.py): x 1 at a puddle's middle to 0 at its rim, y 1 on a puddle's faces
Shader "CarParty/Tron City Floor"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Asphalt ("Asphalt round a puddle", Color) = (0.11, 0.11, 0.118, 1)
        _Middle ("Arena middle (world)", Vector) = (0, 0, 0, 0)
        _Wet ("Wet: puddles, damp, rain rings, signs in it", Range(0, 1)) = 0
        _Smoothness ("Smoothness, asphalt", Range(0, 1)) = 0.3
        _DampSmoothness ("Smoothness, damp patch", Range(0, 1)) = 0.8
        _PuddleSmoothness ("Smoothness, puddle", Range(0, 1)) = 0.95
        _DampScale ("Damp patch size (1/m)", Float) = 0.09
        _NoisePuddles ("Puddles from noise (model without its own)", Range(0, 1)) = 0
        _Darken ("Wet darkening", Range(0, 0.8)) = 0.3
        _Grain ("Asphalt grain", Range(0, 1)) = 0.3
        _SkyReflect ("Sky in the wet", Range(0, 1)) = 1
        _RippleSize ("Rain ring cell (m)", Float) = 1.5
        _RippleRate ("Drops a second in a cell", Float) = 0.9
        _RippleShare ("Share of drops that land", Range(0, 1)) = 0.6
        _RippleStrength ("Rain ring strength", Range(0, 1)) = 0.4
        _RippleFar ("Rain rings seen up to (m)", Float) = 70
        [HDR] _RippleGlint ("Rain ring glint", Color) = (0.1, 0.13, 0.2, 1)
        _Reflect ("Signs in the wet", Range(0, 2)) = 0.4
        [HDR] _NeonA ("Sign colour 1", Color) = (1, 0.17, 0.84, 1)
        [HDR] _NeonB ("Sign colour 2", Color) = (0.13, 0.9, 1, 1)
        [HDR] _NeonC ("Sign colour 3", Color) = (0.48, 0.24, 1, 1)
        _WallDistance ("Signs stand this far out (m)", Float) = 125
        _ColumnWidth ("Streak width (m)", Float) = 13
        _SignTop ("Signs reach this high (m)", Float) = 170
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _Middle;
            half4 _BaseColor, _Asphalt, _RippleGlint, _NeonA, _NeonB, _NeonC;
            float _Wet, _Smoothness, _DampSmoothness, _PuddleSmoothness, _DampScale, _NoisePuddles, _Darken, _Grain, _SkyReflect;
            float _RippleSize, _RippleRate, _RippleShare, _RippleStrength, _RippleFar;
            float _Reflect, _WallDistance, _ColumnWidth, _SignTop;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "Assets/_Game/Shaders/MapShared.hlsl"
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 pool : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
                float2 pool : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(o.positionCS.z));
                o.pool = input.pool;
                return o;
            }

            // one drop's ring in each cell of a grid, somewhere else every time: xy tips the normal, z is how much of a ring is here
            float3 Ripple(float2 q, float clock)
            {
                float2 cell = floor(q), f = frac(q);
                clock += MapHash21(cell) * 9.7;
                float age = frac(clock);
                float turn = floor(clock);
                turn -= 61.0 * floor(turn / 61.0);
                float2 seed = cell + turn * float2(7.13, 3.71);
                // the ring stays inside its cell: middle 0.32..0.68, widest 0.3
                float2 d = f - (0.32 + 0.36 * MapHash22(seed));
                float r = length(d);
                float x = (r - age * 0.3) / 0.045;
                float ring = exp(-x * x) * (1.0 - age) * (1.0 - age) * step(MapHash21(seed + 19.3), _RippleShare);
                return float3(d / max(r, 1e-3) * (-2.0 * x * ring), ring);
            }

            // the signs as the wet shows them: columns of colour along a wall, some dark, each pulsing slowly
            half3 SignColumns(float along, float wall, float width, float t)
            {
                float x = along / max(width, 0.5);
                float column = floor(x), f = frac(x);
                float a = MapHash21(float2(column, wall * 17.0 + 3.0));
                float b = MapHash21(float2(wall * 5.0 + 11.0, column));
                half3 tint = b < 0.4 ? _NeonA.rgb : (b < 0.75 ? _NeonB.rgb : _NeonC.rgb);
                float shape = smoothstep(0.0, 0.3, f) * (1.0 - smoothstep(0.7, 1.0, f));
                float pulse = 0.75 + 0.25 * sin(t * (0.4 + a) + b * 40.0);
                return tint * (step(0.45, a) * shape * pulse);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                // metres from the arena's middle: the arena stands far from the world's origin, where the noise would go coarse
                float2 at = p.xz - _Middle.xz;
                float3 facet = normalize(input.normalWS);
                float level = smoothstep(0.8, 0.97, facet.y);
                float3 view = GetWorldSpaceNormalizeViewDir(p);
                float away = distance(p, _WorldSpaceCameraPos);
                float t = _Time.y;

                // water: the model's puddles thinning out to a ragged rim, damp patches from noise (their deepest parts puddles too, if asked)
                float soak = MapFbm(at * _DampScale + 9.1);
                float damp = smoothstep(0.35, 0.7, soak) * level * _Wet;
                float ragged = MapNoise(at * 1.7 + 3.3);
                float pool = smoothstep(0.12, 0.45, input.pool.x + (ragged - 0.6) * 0.3) * input.pool.y;
                float sunk = lerp(1.0, 0.55, _NoisePuddles);
                pool = saturate(max(pool, smoothstep(sunk, sunk + 0.05, soak) * step(0.001, _NoisePuddles))) * level * _Wet;

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                albedo = lerp(albedo, lerp(_Asphalt.rgb, albedo, pool), input.pool.y);
                albedo *= 1.0 - _Darken * saturate(pool + damp * 0.6);

                // rain: rings on the water, fainter on bare asphalt, none far off where they would only glitter
                float reach = saturate(1.2 - away / max(_RippleFar, 1.0)) * level;
                float2 q = at / max(_RippleSize, 0.1);
                float3 rain = (Ripple(q, t * _RippleRate) + Ripple(q * 0.63 + 11.7, t * _RippleRate * 0.83 + 0.37)) * (reach * _Wet);
                float film = lerp(0.3, 1.0, saturate(pool + damp * 0.5));

                // grain tips the asphalt's normal about, the rings tip the water's
                const float e = 0.05;
                float2 g = at * 6.0;
                float h = MapNoise(g), hx = MapNoise(g + float2(e, 0.0)), hz = MapNoise(g + float2(0.0, e));
                float rough = _Grain * level * (1.0 - pool) * saturate(1.5 - away / 50.0);
                float3 n = facet;
                n.xz += float2(h - hx, h - hz) * (rough * 0.15 / e) + rain.xy * (_RippleStrength * film);
                n = normalize(n);

                // the signs in the wet: where the mirrored view ray meets the square of walls round the plaza, and how high up them
                float3 ray = reflect(-view, n);
                float2 run = float2(abs(ray.x) > 1e-4 ? ray.x : 1e-4, abs(ray.z) > 1e-4 ? ray.z : 1e-4);
                float2 toWall = max((sign(run) * _WallDistance - at) / run, 0.0);
                float onX = step(toWall.x, toWall.y);
                float span = min(toWall.x, toWall.y);
                float2 hit = at + run * span;
                float along = lerp(hit.x, hit.y, onX);
                float wall = lerp(run.y > 0.0 ? 3.0 : 4.0, run.x > 0.0 ? 1.0 : 2.0, onX);
                float height = max(ray.y, 0.0) * span;
                float seen = smoothstep(0.0, 9.0, height) * (1.0 - smoothstep(_SignTop * 0.35, _SignTop, height));
                // asphalt smears and breaks them up, a puddle shows them clean
                along += (h - 0.5) * 3.0 * (1.0 - pool);
                half3 signs = SignColumns(along, wall, _ColumnWidth, t) + SignColumns(along + 37.0, wall + 7.0, _ColumnWidth * 0.47, t) * 0.6;
                float fresnel = 0.08 + 0.92 * pow(1.0 - saturate(dot(n, view)), 3.0);
                float wet = lerp((0.3 + 0.4 * damp) * (0.5 + h), 1.0, pool) * _Wet;
                half3 glow = signs * (_Reflect * fresnel * seen * wet * level) + _RippleGlint.rgb * (rain.z * film);

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = saturate(lerp(lerp(_Smoothness, _DampSmoothness, damp), _PuddleSmoothness, pool));
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = _SkyReflect;
                surface.alpha = 1;
                surface.emission = glow;

                half4 colour = UniversalFragmentPBR(inputData, surface);
                colour.rgb = MixFog(colour.rgb, input.uvFog.z);
                return half4(colour.rgb, 1);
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

            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
