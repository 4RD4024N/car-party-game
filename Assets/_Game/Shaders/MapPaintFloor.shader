// the paint war's floor paint: the round's paint texture (a texel 0.5 m, colour times alpha, bare clear) on the arena's PAINT_ layer, looking splattered, not gridded.
// The texture is looked up a little off, by a cellular (Voronoi) field fixed in the world: a large wobble that pulls the paint's edge into blobs and a fine one that frays it;
// droplets a short throw outside the edge take the colour of the paint they flew from; a darker, glossier rim just inside it. Only the look: the score is the grid's.
// The mask (where paint can lie) is read straight, so the wobble never carries paint onto the solid things.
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
        _Edge ("Edge softness", Range(0.01, 0.3)) = 0.07
        _Rim ("Rim: darker", Range(0, 0.5)) = 0.16
        _RimSmoothness ("Rim: smoothness", Range(0, 1)) = 0.9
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
                float _FloorSize, _Smoothness, _Wobble, _WobblePeriod, _FineWobble, _FinePeriod, _Edge, _Rim, _RimSmoothness, _Specks, _SpeckReach, _SpeckPeriod;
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

            // a smooth cellular field: toward the nearby cells' points, the nearest pulling hardest; unbroken across the cells' walls, at most 1 long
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

            // the nearest point of a jittered grid: xy the cell it belongs to, z the distance to it (in cells), and the way from here to it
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

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float2 uv = input.uvFog.xy;
                float perMetre = 1.0 / max(_FloorSize, 1.0);

                // the edge: the texture read where the world's cellular field pulls it
                float2 pull = PaintPull(p.xz / _WobblePeriod) * _Wobble + PaintPull(p.xz / _FinePeriod + 37.2) * _FineWobble;
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + pull * perMetre);
                float soft = max(_Edge, fwidth(paint.a) * 0.75);
                float cover = smoothstep(0.5 - soft, 0.5 + soft, paint.a);
                half3 colour = paint.rgb / max(paint.a, 1e-3);
                float rim = cover * (1.0 - smoothstep(0.55, 0.95, paint.a));

                // droplets: some cells of a small grid hold one, thrown from a spot a little way off; it shows where that spot is painted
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
                // a droplet shows on bare floor only: inside the paint it is the paint
                speck *= 1.0 - cover;

                // nothing on what cannot take paint
                alpha *= smoothstep(0.35, 0.65, SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv).r);
                clip(alpha - 0.004);

                float3 n = normalize(input.normalWS);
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
                surface.albedo = colour * (1.0 - _Rim * rim);
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = lerp(_Smoothness, _RimSmoothness, max(rim, speck));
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
