// paint war floor: the round's paint texture (0.5 m texel, colour times alpha) on the PAINT_ layer; look only, the score is the grid's.
// Wet house paint: each texel's four neighbours vote, so two paints meet in a crisp seam, and how far a spot is from that seam is how
// thick the paint stands there: a rounded lip at every edge, a groove between two colours, brush ridges and pooled gloss inside.
// Read through a world-fixed Voronoi wobble; the mask is read straight so paint never lands on solids
Shader "CarParty/Map Paint Floor"
{
    Properties
    {
        [MainTexture] _BaseMap ("Paint (colour x alpha)", 2D) = "black" {}
        _MaskMap ("Paintable (R)", 2D) = "white" {}
        _FloorSize ("Floor side (m)", Float) = 120
        _Smoothness ("Smoothness", Range(0, 1)) = 0.62
        _Wobble ("Edge wobble (m)", Range(0, 0.6)) = 0.36
        _WobblePeriod ("Wobble cell (m)", Range(0.3, 4)) = 1.25
        _FineWobble ("Fine wobble (m)", Range(0, 0.2)) = 0.07
        _FinePeriod ("Fine cell (m)", Range(0.1, 1)) = 0.3
        _Rim ("Rim: darker", Range(0, 0.5)) = 0.16
        _RimSmoothness ("Rim: smoothness", Range(0, 1)) = 0.9
        _Thickness ("Thickness (m)", Range(0, 0.12)) = 0.05
        _Lip ("Lip over the edge", Range(0, 1)) = 0.5
        _Ridges ("Brush ridges", Range(0, 1)) = 0.35
        _Runs ("Runs: reach past the edge (m)", Range(0, 1)) = 0.5
        _Specks ("Droplets: how many", Range(0, 1)) = 0.34
        _SpeckReach ("Droplets: throw (m)", Range(0, 1.2)) = 0.6
        _SpeckPeriod ("Droplets: cell (m)", Range(0.1, 1)) = 0.24
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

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
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _MaskMap_ST;
                float _FloorSize, _Smoothness, _Wobble, _WobblePeriod, _FineWobble, _FinePeriod, _Rim, _RimSmoothness, _Thickness, _Lip, _Ridges, _Runs, _Specks, _SpeckReach, _SpeckPeriod;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

            #include "MapShared.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            // smooth cellular field, continuous across cell walls, at most 1 long
            float2 PaintPull(float2 q)
            {
                float2 cell = floor(q), f = frac(q);
                float2 sum = 0;
                float weight = 0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 r = g + MapHash22(cell + g) - f;
                    float w = exp(-7.0 * dot(r, r));
                    sum += r * w;
                    weight += w;
                }
                float2 pull = sum / max(weight, 1e-4) * 1.7;
                return pull / max(1.0, length(pull));
            }

            // nearest point of a jittered grid: xy its cell, z distance (cells), plus the way to it
            float3 PaintCell(float2 q, out float2 toPoint)
            {
                float2 cell = floor(q), f = frac(q);
                float3 best = float3(0, 0, 8);
                toPoint = 0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 r = g + MapHash22(cell + g) - f;
                    float d = dot(r, r);
                    if (d < best.z)
                    {
                        best = float3(cell + g, d);
                        toPoint = r;
                    }
                }
                best.z = sqrt(best.z);
                return best;
            }

            // the paint at a spot (texels): the colour most of its four neighbours hold and how far it leads the next, 0 on a seam .. 1
            float PaintVote(float2 t, out half4 first, out half4 second)
            {
                float side;
                _BaseMap.GetDimensions(side, side);
                t = clamp(t - 0.5, 0.0, side - 1.001);
                int2 i = (int2)floor(t);
                float2 f = t - i;
                half4 c[4];
                c[0] = LOAD_TEXTURE2D(_BaseMap, i);
                c[1] = LOAD_TEXTURE2D(_BaseMap, i + int2(1, 0));
                c[2] = LOAD_TEXTURE2D(_BaseMap, i + int2(0, 1));
                c[3] = LOAD_TEXTURE2D(_BaseMap, i + int2(1, 1));
                float4 w = float4((1.0 - f.x) * (1.0 - f.y), f.x * (1.0 - f.y), (1.0 - f.x) * f.y, f.x * f.y);
                float2 best = float2(-1, 0);
                first = second = c[0];
                [unroll] for (int k = 0; k < 4; k++)
                {
                    // a texel's shade swings a tenth (the grain); two paints lie further apart than that
                    float sum = 0;
                    [unroll] for (int j = 0; j < 4; j++)
                    {
                        half3 apart = normalize(c[k].rgb + 1e-3) - normalize(c[j].rgb + 1e-3);
                        sum += abs(c[k].a - c[j].a) < 0.5 && (c[k].a < 0.5 || dot(apart, apart) < 0.006) ? w[j] : 0.0;
                    }
                    if (sum > best.x) { best.x = sum; first = c[k]; }
                }
                best.y = 1.0 - best.x;
                [unroll] for (int m = 0; m < 4; m++)
                {
                    half3 apart = first.rgb - c[m].rgb;
                    if (abs(first.a - c[m].a) > 0.5 || dot(apart, apart) > 0.02) second = c[m];
                }
                return saturate(best.x - best.y);
            }

            // how high the paint stands: up over a lip, then level; nothing where the floor is bare
            float PaintStand(float lead, half painted)
            {
                float up = 1.0 - pow(1.0 - saturate(lead * 2.2), 3.0);
                float lip = _Lip * exp(-pow((lead - 0.42) * 4.5, 2.0));
                return painted * (up + lip);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float2 uv = input.uvFog.xy;
                float perMetre = 1.0 / max(_FloorSize, 1.0);
                float side;
                _BaseMap.GetDimensions(side, side);

                float2 pull = PaintPull(p.xz / _WobblePeriod) * _Wobble + PaintPull(p.xz / _FinePeriod + 37.2) * _FineWobble;
                // here and there the edge has run on ahead in a tongue
                float tongue = MapNoise(p.xz * 2.1 + 5.0);
                pull *= 1.0 + _Runs * smoothstep(0.62, 0.9, tongue);
                float2 t = (uv + pull * perMetre) * side;
                half4 paint, other, skip, skip2;
                float lead = PaintVote(t, paint, other);
                float2 pixel = fwidth(uv) * side;
                float wide = max(pixel.x, pixel.y);
                // far off a pixel holds many texels: the plain filtered picture there
                half4 even = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                float far = smoothstep(0.35, 1.0, wide);
                float soft = max(0.05, wide * 1.2);
                float sure = smoothstep(0.0, soft, lead);
                half4 mixed = lerp((paint + other) * 0.5, paint, sure);
                mixed = lerp(mixed, even, far);
                float cover = mixed.a;
                half3 colour = mixed.rgb / max(mixed.a, 1e-3);

                // relief: the same reading a little to either side; the wobble turns slowly enough to be taken as one
                float near = 1.0 - far;
                float stepTexels = max(0.09, wide);
                float stand = PaintStand(lead, paint.a);
                float sx = PaintStand(PaintVote(t + float2(stepTexels, 0), skip, skip2), skip.a);
                float sz = PaintStand(PaintVote(t + float2(0, stepTexels), skip, skip2), skip.a);
                float2 slope = float2(sx - stand, sz - stand) * _Thickness / (stepTexels * _FloorSize / side);
                // inside: slow swells where it was poured, finer ridges where it was spread
                float2 q = p.xz;
                float e = 0.05;
                float swell = MapNoise(q * 1.7) + 0.5 * MapNoise(q * 4.3);
                float2 swells = float2(MapNoise((q + float2(e, 0)) * 1.7) + 0.5 * MapNoise((q + float2(e, 0)) * 4.3),
                                       MapNoise((q + float2(0, e)) * 1.7) + 0.5 * MapNoise((q + float2(0, e)) * 4.3)) - swell;
                float2 lane = float2(q.x * 0.5 + q.y * 7.0, q.x * 0.6 - q.y * 0.3);
                float ridge = MapNoise(lane * 2.6) - 0.5;
                slope += swells * (0.035 / e) * _Ridges * cover;
                slope.y += ridge * 0.09 * _Ridges * cover * smoothstep(0.3, 0.9, lead);
                slope *= near;
                float rim = cover * (1.0 - smoothstep(0.1, 0.5, lead)) * near;

                // droplets thrown from a nearby spot, shown where it is painted
                float2 toPoint;
                float3 drop = PaintCell(p.xz / _SpeckPeriod, toPoint);
                float2 dice = MapHash22(drop.xy + 7.7);
                float turn = MapHash21(drop.xy + 3.3) * 6.2832;
                float2 from = (toPoint * _SpeckPeriod + float2(cos(turn), sin(turn)) * _SpeckReach * (0.3 + 0.7 * dice.y)) * perMetre;
                half4 thrown = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + from, 0);
                float size = 0.1 + 0.26 * dice.y * dice.y;
                float speck = step(dice.x, _Specks) * step(0.6, thrown.a) * (1.0 - smoothstep(size * 0.7, size, drop.z));
                colour = lerp(thrown.rgb / max(thrown.a, 1e-3), colour, step(speck, cover));
                float alpha = max(cover, speck);
                speck *= 1.0 - cover;

                alpha *= smoothstep(0.35, 0.65, SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv).r);
                clip(alpha - 0.004);

                float3 n = normalize(input.normalWS);
                n = normalize(n - float3(slope.x, 0, slope.y) * (1.0 - speck));
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.fogCoord = input.uvFog.z;
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                // pooled paint is a little deeper, the thin edge a little darker where the floor shows
                surface.albedo = colour * (1.0 - _Rim * rim) * (0.93 + 0.1 * swell);
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = lerp(_Smoothness + 0.1 * (swell - 0.75), _RimSmoothness, max(rim, speck));
                // seen flat on, a mirror would take the colour away: duller there, so whose paint it is can be read across the floor
                surface.smoothness *= lerp(0.5, 1.0, smoothstep(0.03, 0.4, saturate(dot(input.normalWS, inputData.viewDirectionWS))));
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = alpha;

                half4 lit = UniversalFragmentPBR(inputData, surface);
                lit.rgb = MixFog(lit.rgb, input.uvFog.z);
                return half4(lit.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
