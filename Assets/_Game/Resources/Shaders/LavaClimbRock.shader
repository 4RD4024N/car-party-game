// the volcano of rising lava's climb (LavaClimbRoad): faceted rock in its vertex colours, split and layered as cooled flows are, ash where it lies flat,
// lava showing in cracks here and there, by the streams (vertex alpha) and along the lava's edge as it climbs (_LavaY, set by the map)
Shader "CarParty/Lava Climb Rock"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Grain ("Rock grain", Range(0, 1)) = 0.6
        _Relief ("Rock relief", Range(0, 2)) = 0.9
        _Ash ("Ash on ledges", Color) = (0.2, 0.182, 0.185, 1)
        _CrackSize ("Crack plates (m)", Float) = 7
        _CrackShare ("Share of the rock that is cracked", Range(0, 1)) = 0.34
        _CrackGlow ("Crack glow", Float) = 1.7
        _HeatHeight ("Heat climbs over the lava (m)", Float) = 7
        _LavaY ("Lava's height (world)", Float) = -10000
        _Axis ("Mountain's axis (world)", Vector) = (0, 0, 0, 0)
        [ToggleUI] _Loose ("A loose rock: drawn on itself, not on the mountain", Float) = 0
        [ToggleUI] _Facing ("Walls run any way (a canyon), not round the axis", Float) = 0
        _Layer ("Layers of another stone (A: how strong)", Color) = (0, 0, 0, 0)
        [ToggleUI] _Hex ("Stands in basalt columns", Float) = 0
        _Fire ("How hot a loose rock still is", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Ash, _Layer;
            float4 _Axis;
            float _Grain, _Relief, _CrackSize, _CrackShare, _CrackGlow, _HeatHeight, _LavaY, _Loose, _Fire, _Facing, _Hex;
        CBUFFER_END

        #define CALDERA_DEPTH_PASSES
        #include "TronCalderaShared.hlsl"
        #include "LavaRealm.hlsl"
        #include "Assets/_Game/Shaders/MapShared.hlsl"
        #include "Assets/_Game/Shaders/MapSets.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 normalFog : TEXCOORD1;
                half4 color : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalFog = float4(TransformObjectToWorldNormal(input.normalOS), ComputeFogFactor(o.positionCS.z));
                o.color = input.color;
                return o;
            }

            // the splits between plates. x: how much of one is here (they widen, thin out and end), y: the charred, warm banks of one, z: its middle;
            // far off, where a split is under a pixel, they fade out
            half3 Joint(float2 p, float wide)
            {
                float2 bent = float2(CalderaNoise(p * 1.7 + 3.1), CalderaNoise(p * 1.7 + 41.7)) - 0.5;
                float2 jagged = float2(CalderaNoise(p * 7.0 + 11.3), CalderaNoise(p * 7.0 + 23.9)) - 0.5;
                float room = 0.35 + 1.0 * CalderaNoise(p * 1.1 + 71.0);
                p += bent * 0.42 + jagged * 0.13;
                float2 i = floor(p), f = frac(p);
                float nearest = 8.0, second = 8.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 cell = float2(x, y);
                    float2 to = cell + 0.15 + 0.7 * CalderaHash2(CalderaCell(i + cell)) - f;
                    float d = dot(to, to);
                    if (d < nearest) { second = nearest; nearest = d; }
                    else if (d < second) second = d;
                }
                float gap = sqrt(second) - sqrt(nearest);
                half seen = saturate(1.4 - 6.0 * wide);
                return half3(1.0 - smoothstep(0.024 * room, 0.04 * room + wide, gap), exp(-gap * 11.0), 1.0 - smoothstep(0.0, 0.02 * room + wide * 0.5, gap)) * seen;
            }

            // the rock's height at a place on the wall (m along, m up): long upright blocks and grit
            float Height(float2 q, float2 keep)
            {
                return CalderaNoise(float2(q.x * 0.5, q.y * 0.22)) * 0.65 + lerp(0.5, CalderaNoise(float2(q.x * 2.3, q.y * 1.1) + 7.0), keep.y) * 0.35;
            }

            // basalt columns: x a shade of the column's own, y 0 in the split between two
            float2 Columns(float2 q, float2 keep)
            {
                float2 p = float2(q.x * 0.62 + CalderaNoise(q * 0.12) * 1.2, q.y * 0.17);
                float2 i = floor(p), f = frac(p);
                float nearest = 8.0, second = 8.0, own = 0.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 cell = float2(x, y);
                    float2 h = CalderaHash2(CalderaCell(i + cell));
                    float2 to = abs(cell + 0.15 + 0.7 * h - f);
                    // straight edges, not rounded cells
                    float d = to.x + to.y * 0.55;
                    if (d < nearest) { second = nearest; nearest = d; own = h.x; }
                    else if (d < second) second = d;
                }
                return float2(lerp(0.5, own, keep.x), lerp(1.0, smoothstep(0.0, 0.11, second - nearest), keep.x));
            }

            // where one column ends and the next begins, in columns
            float Between(float k) { return k + 0.45 * CalderaHash(float2(k - 256.0 * floor(k / 256.0), 3.0)); }

            // six-sided basalt seen from the side: three faces of each, a dark split between two, broken across at its own heights
            // x: shade, y: 0 in a split, z: which way the face is turned along the wall (-1..1)
            float3 Hex(float2 q, float keep, float pixel)
            {
                const float wide = 1.7, tall = 3.4;
                float x = (q.x + q.y * 0.1) / wide + CalderaNoise(float2(q.y * 0.07, 8.0)) * 0.5;
                float c = floor(x);
                if (x < Between(c)) c -= 1.0;
                float from = Between(c), room = Between(c + 1.0) - from, u = (x - from) / room;
                float2 own = CalderaHash2(float2(c - 256.0 * floor(c / 256.0), 17.0));
                float y = q.y / tall + own.x * 7.0, block = floor(y), v = frac(y);
                float mine = CalderaHash(CalderaCell(float2(c, block)));
                // faces a third each, no two columns turned alike
                float a = 0.2 + 0.2 * own.y, b = 0.62 + 0.2 * own.x, soft = 0.02 + pixel / wide;
                float faces = smoothstep(b - soft, b + soft, u) - 1.0 + smoothstep(a - soft, a + soft, u);
                float split = min(u, 1.0 - u) * room * wide, across = min(v, 1.0 - v) * tall + step(mine, 0.3);
                float open = smoothstep(0.02, 0.1 + pixel, split) * lerp(0.45, 1.0, smoothstep(0.015, 0.05 + pixel, across));
                return float3(lerp(0.5, 0.25 + 0.5 * mine + 0.12 * faces, keep), lerp(0.88, open, keep), faces * keep);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalFog.xyz);
                float3 p = input.positionWS, place = p - _Axis.xyz;
                // about three metres of rock across, whatever its size
                if (_Loose > 0.5) place = TransformWorldToObject(p) * 3.0 + 40.0;

                float3 step3 = fwidth(place);
                float fine = max(step3.x, max(step3.y, step3.z));
                // the wall unrolled along whichever way it runs, crossfaded where it turns; ledges take the same drawing
                float turned = smoothstep(-0.08, 0.08, (abs(place.x) - abs(place.z)) / (abs(place.x) + abs(place.z) + 1.0));
                if (_Facing > 0.5) turned = smoothstep(-0.12, 0.12, abs(n.x) - abs(n.z));
                float2 keep = saturate(1.3 - fine * float2(1.6, 5.0));
                const float reach = 0.18;
                float3 h = 0;
                float2 columns = 0;
                float3 hex = 0;
                [branch] if (turned < 0.99)
                {
                    float2 q = float2(place.x, place.y + place.z * 0.35);
                    h += float3(Height(q, keep), Height(q + float2(reach, 0), keep), Height(q + float2(0, reach), keep)) * (1.0 - turned);
                    [branch] if (_Hex > 0.5) hex += Hex(q, saturate(1.5 - fine * 3.2), fine) * (1.0 - turned);
                    else columns += Columns(q, keep) * (1.0 - turned);
                }
                [branch] if (turned > 0.01)
                {
                    float2 q = float2(place.z + 61.0, place.y + place.x * 0.35);
                    h += float3(Height(q, keep), Height(q + float2(reach, 0), keep), Height(q + float2(0, reach), keep)) * turned;
                    [branch] if (_Hex > 0.5) hex += Hex(q, saturate(1.5 - fine * 3.2), fine) * turned;
                    else columns += Columns(q, keep) * turned;
                }
                [branch] if (_Hex > 0.5)
                {
                    columns = hex.xy;
                    // from above, the columns' broken ends
                    half top = smoothstep(0.72, 0.85, abs(n.y));
                    [branch] if (top > 0.0)
                    {
                        columns = lerp(columns, Columns(float2(place.x, place.z * 3.6), keep), top);
                        hex.z *= 1.0 - top;
                    }
                    // blotches would be soot on clean faces: less of the rock's own unevenness
                    h = 0.5 + (h - 0.5) * 0.4;
                }
                float2 lean = (h.yz - h.x) * _Relief * keep.x * (1.0 - 0.7 * _Loose);
                float3 faceN = n;
                n = normalize(n - float3(lean.x * (1.0 - turned), lean.y, lean.x * turned) / reach * 0.35 + float3(1.0 - turned, 0.0, turned) * hex.z * 0.55);

                half3 albedo = input.color.rgb * _BaseColor.rgb;
                // bands of old flows, bent a little
                float bent = place.y * 0.16 + CalderaNoise(place.xz * 0.05) * 3.0;
                albedo *= 0.85 + 0.3 * CalderaNoise(float2(bent, 4.5));
                [branch] if (_Layer.a > 0.0)
                {
                    // beds of stone, level the world over: broad ones and thin ones between, their edges worn
                    float bed = place.y * 0.23 + CalderaNoise(place.xz * 0.03) * 1.6 + (h.x - 0.5) * 0.25;
                    float broad = CalderaNoise(float2(bed, 9.5)), thin = CalderaNoise(float2(bed * 4.3, 2.5));
                    albedo = lerp(albedo, _Layer.rgb, _Layer.a * smoothstep(0.52, 0.6, broad));
                    albedo *= 1.0 - 0.45 * _Layer.a * smoothstep(0.6, 0.7, thin) * keep.x;
                    // no basalt columns in it
                    columns = lerp(columns, float2(0.5, 1.0), 0.8);
                }
                half cavity = columns.y;
                albedo *= lerp(1.0, (0.7 + 0.6 * h.x) * (0.72 + 0.56 * columns.x), _Grain) * lerp(1.0, 0.45 + 0.55 * cavity, _Grain);
                albedo = lerp(albedo, _Ash.rgb * (0.8 + 0.4 * h.x), smoothstep(0.5, 0.85, faceN.y) * 0.7);

                // cracks with lava in them
                half cracked = smoothstep(1.0 - _CrackShare, 1.12 - _CrackShare, CalderaNoise(float2(place.x + place.z, place.y * 1.4 - place.x * 0.4) * 0.03 + 9.0));
                float over = p.y - _LavaY;
                half near = exp(-max(over, 0.0) / _HeatHeight);
                half bank = input.color.a * lerp(1.0, _Fire, _Loose);
                cracked = lerp(cracked, 1.0, _Loose);
                half opened = saturate(cracked + near + bank * 0.7);
                half3 glow = 0;
                float wide = fine / _CrackSize;
                [branch] if (opened > 0.01)
                {
                    // whichever wall it is: drawing both only to blend them would cost twice
                    half3 joint = Joint((turned > 0.5 ? place.zy : place.xy) / _CrackSize + 17.0, wide);
                    half beat = 0.75 + 0.25 * sin(_Time.y * 1.1 + place.y * 0.15 + place.x * 0.05);
                    half fire = saturate(opened * 1.7) * beat * lerp(1.0, _Fire, _Loose);
                    // the generated maps' lava: hot threads run in the split's middle, skin and dull red at its banks
                    float2 run = (turned > 0.5 ? place.zy : place.xy) * float2(1.5, 1.0) + float2(0.0, CalderaLoop(_Time.y * 0.5));
                    half thread = CalderaNoise(run) * 0.6 + CalderaNoise(run * 3.0 + 5.0) * 0.4;
                    half heat = max(joint.x * (0.55 + 0.3 * joint.z + 0.4 * thread), joint.y * 0.46);
                    glow = LavaHeat(saturate(heat * lerp(0.7, 1.0, fire))) * smoothstep(0.1, 0.28, heat) * smoothstep(0.0, 0.6, fire) * _CrackGlow * 0.7;
                    albedo *= 1.0 - 0.6 * saturate(joint.y * 1.3) * opened;
                }
                glow += half3(0.9, 0.13, 0.008) * (near * near * 0.6 + bank * bank * 0.32) * (0.6 + 0.8 * h.x);

                float gloss = 1.0;
                MapSetOver(MAPSET_CLIFF, 0.7 * saturate(_Grain / 0.6), p, albedo, gloss, n);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(input.positionWS, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = 0.12;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = lerp(1.0, cavity, _Grain * 0.6);
                surface.alpha = 1;
                surface.emission = glow;

                half4 colour = UniversalFragmentPBR(inputData, surface);
                colour.rgb = MixFog(colour.rgb, input.normalFog.w);
                return half4(colour.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex CalderaShadowVert
            #pragma fragment CalderaShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
