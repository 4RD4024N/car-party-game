// the floor of a dyno hall: what it is made of (a ground texture set under a seal of its own gloss), sawn joints, and the marks the work
// leaves where the work is: two tyre tracks into every bay, oil where the cars wait and by the benches, a dull path where people walk,
// the dark at the foot of the back wall and round the dynos. The bays move with the number of players (_HallRow), the marks with them
Shader "CarParty/Hall Floor"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0.5, 0.5, 0.5, 1)
        _Second ("Colour of the laid-in patches", Color) = (0.42, 0.42, 0.42, 1)
        _Oil ("Oil and rubber", Color) = (0.05, 0.045, 0.04, 1)
        _Smoothness ("Gloss of the seal", Range(0, 1)) = 0.8
        _Seal ("Clear coat: how much it mirrors", Range(0, 1)) = 0
        _Set ("Ground texture set (MapSets)", Float) = 10
        _SetAmount ("How much of it shows", Range(0, 1)) = 0.5
        _Joint ("Joints apart (m, 0: none)", Float) = 4.6
        _JointWide ("Joint width (m)", Float) = 0.012
        _Patches ("Patches", Range(0, 1)) = 0
        _Marks ("Tyre tracks", Range(0, 1)) = 0.5
        _Stains ("Oil", Range(0, 1)) = 0.3
        _Worn ("Seal worn off where people walk", Range(0, 1)) = 0.3
        _Wave ("Unevenness of the seal", Range(0, 1)) = 0.3
        _Wet ("Standing water", Range(0, 1)) = 0
        _Rain ("Rain falling in it", Range(0, 1)) = 0
        _Dust ("Blown sand", Color) = (0.6, 0.45, 0.3, 0)
        _Wall ("The back wall's z from the row (m)", Float) = 9
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SafeReflection.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Second, _Oil, _Dust;
            float _Smoothness, _Seal, _Set, _SetAmount, _Joint, _JointWide, _Patches, _Marks, _Stains, _Worn, _Wave, _Wet, _Rain, _Wall;
        CBUFFER_END

        #include "HallShared.hlsl"
        #include "MapSets.hlsl"

        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HallVert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            // one round mark: dark in the middle, a ragged rim
            float Spot(float2 q, float r, float seed)
            {
                float d = length(q) + (MapNoise(q * 5.0 + seed) - 0.5) * r * 0.7;
                return 1.0 - smoothstep(r * 0.55, r, d);
            }

            // rings of drops, each cell of ground with its own beat
            float2 Drops(float2 w, float cell, float speed)
            {
                float2 i = floor(w / cell), f = frac(w / cell) - 0.5;
                float2 h = MapHash22(i);
                float t = frac(_Time.y * speed + h.x);
                float2 q = f - (h - 0.5) * 0.5;
                float d = length(q);
                float ring = sin((d - t * 0.42) * 62.0) * exp(-abs(d - t * 0.42) * 26.0) * (1.0 - t);
                return q / max(d, 1e-3) * ring;
            }

            half4 Frag(HallVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = input.positionWS, n = normalize(input.normalWS);
                float3 dx = ddx(p), dy = ddy(p);
                float fp = max(length(dx), length(dy)), far = distance(_WorldSpaceCameraPos, p);
                float2 w = p.xz;
                float3 bay = HallBay(p);
                float2 q = bay.xy;
                float own = MapHash21(float2(bay.z + 3.0, 7.0));

                half3 albedo = _BaseColor.rgb;
                float gloss = _Smoothness;
                // laid in later: whole fields between joints, and a few cut out by hand
                [branch] if (_Patches > 0.0)
                {
                    float2 cell = floor(w / 2.3 + 0.37);
                    float laid = step(1.0 - _Patches * 0.3, MapHash21(cell)) + step(0.5, MapHash21(floor(w / 9.2)))  * 0.25;
                    albedo = lerp(albedo, _Second.rgb, saturate(laid));
                }
                float slow = MapFbm(w * 0.33 + 5.0), fine = MapFbm(w * 2.1 + 9.0);
                albedo *= 1.0 + (slow - 0.5) * 0.34 * saturate(_SetAmount + 0.2);
                [branch] if (_MapSetsOn > 0.5)
                {
                    MapSet set = MapSetFade(MapSetAt(_Set, p, dx, dy, n, far), _SetAmount);
                    albedo *= set.ratio;
                    gloss *= lerp(1.0, saturate(set.gloss), 0.35);
                    n = MapSetNormal(n, set.lean * lerp(1.0, 0.15, smoothstep(0.5, 0.8, _Smoothness)));
                }

                // where people walk: along the benches, between the bays, along the back
                float path = (1.0 - smoothstep(0.35, 1.1, abs(q.y - _Wall + 2.1 + (slow - 0.5)))) + (1.0 - smoothstep(0.15, 0.5, abs(abs(q.x) - _HallRow.y * 0.5))) * step(-5.0, q.y);
                float worn = saturate(path) * smoothstep(0.35, 0.7, fine) * _Worn;
                gloss *= 1.0 - 0.45 * worn;
                albedo *= 1.0 + 0.10 * worn;

                // tyres: two tracks up to the ramp, older ones beside them that came in crooked, black where the wheels last turned
                float back = -4.5 - q.y;
                [branch] if (back > -0.4 && _Marks > 0.0)
                {
                    float rubber = 0.0;
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        float h = MapHash21(float2(bay.z * 3.0 + k, 11.0)) - 0.5;
                        float x = q.x + (k > 0 ? h * 0.09 * back * back * 0.35 + h * 0.3 : h * 0.06);
                        float tread = 1.0 - smoothstep(0.075, 0.125, abs(abs(x) - 0.78));
                        float groove = 0.75 + 0.25 * smoothstep(0.012, 0.02, abs(abs(abs(x) - 0.78) - 0.04));
                        float went = smoothstep(0.25, 0.65, MapNoise(float2(q.y * 0.7 + k * 9.0, x * 2.0 + bay.z * 5.0)));
                        rubber = max(rubber, tread * lerp(1.0, groove, RaceKeep(fp, 0.02)) * went * (k == 0 ? 0.9 : 0.5));
                    }
                    rubber *= smoothstep(-0.4, 0.3, back) * _Marks;
                    albedo = lerp(albedo, _Oil.rgb, rubber * 0.85);
                    gloss = lerp(gloss, gloss * 0.72, rubber);
                }

                // oil: under the engine of whatever waits behind the bay, by the bench in front of it
                [branch] if (_Stains > 0.0)
                {
                    float oil = 0.0;
                    oil = max(oil, Spot(q - float2(0.1 + own * 0.3, -7.2 + own), 0.34 + 0.3 * own, 1.0 + bay.z));
                    oil = max(oil, Spot(q - float2(-0.35, -7.9 + own * 1.6), 0.13 + 0.1 * own, 2.0) * 0.8);
                    oil = max(oil, Spot(q - float2(1.3 - own * 2.2, _Wall - 1.5), 0.3 + 0.25 * own, 4.0 + bay.z));
                    oil = max(oil, Spot(q - float2(2.05, 1.1 - own * 2.0), 0.16 + 0.1 * own, 6.0) * 0.9);
                    oil = max(oil, Spot(q - float2(-2.1, -1.2 + own * 3.0), 0.12 + 0.12 * own, 8.0) * 0.7);
                    // old drops that were wiped and came back
                    float2 c = floor(w * 1.3), f = frac(w * 1.3) - 0.5;
                    float2 h = MapHash22(c);
                    oil = max(oil, step(0.86 - 0.2 * _Stains, h.x) * (1.0 - smoothstep(0.03, 0.05 + 0.13 * h.y, length(f - (h - 0.5) * 0.5))) * 0.6);
                    oil *= _Stains;
                    albedo = lerp(albedo, _Oil.rgb, oil * 0.85);
                    gloss = lerp(gloss, max(gloss, 0.78), oil);
                }

                // sawn joints, dirt in them
                float cut = 0.0;
                [branch] if (_Joint > 0.0)
                {
                    float2 g = float2(p.x - _HallRow.x + _HallRow.y * 0.5, q.y + 0.35) / _Joint;
                    float2 to = abs(frac(g + 0.5) - 0.5) * _Joint;
                    float half_ = _JointWide * 0.5;
                    float2 line_ = (1.0 - smoothstep(half_, half_ + max(fp, 0.004), to)) * saturate(_JointWide / max(fp, 1e-4));
                    cut = max(line_.x, line_.y);
                    float grime = (1.0 - smoothstep(0.0, 0.09, min(to.x, to.y))) * 0.16 * _SetAmount;
                    albedo *= 1.0 - grime;
                    albedo = lerp(albedo, albedo * 0.3, cut);
                    gloss *= 1.0 - 0.6 * cut;
                }

                // sand drifts in from the open side and lies against what stands
                [branch] if (_Dust.a > 0.0)
                {
                    float drift = smoothstep(0.50, 0.78, MapFbm(float2(w.x * 0.10 + 3.0, w.y * 0.32)) + (fine - 0.5) * 0.35 + smoothstep(2.0, 9.0, q.y) * 0.1);
                    albedo = lerp(albedo, _Dust.rgb * (0.85 + 0.3 * fine), drift * _Dust.a);
                    gloss *= 1.0 - 0.7 * drift * _Dust.a;
                }

                // the seal is never quite flat: lamps bend in it
                float2 lean = 0;
                float calm = saturate(1.0 - far / 45.0) * _Wave;
                [branch] if (calm > 0.0)
                {
                    const float e = 0.06;
                    float2 u = w * 0.9;
                    float h0 = MapNoise(u) + MapNoise(u * 3.7) * 0.22;
                    lean = (float2(MapNoise(u + float2(e, 0)) + MapNoise((u + float2(e, 0)) * 3.7) * 0.22, MapNoise(u + float2(0, e)) + MapNoise((u + float2(0, e)) * 3.7) * 0.22) - h0) / e * 0.012 * calm;
                }
                [branch] if (_Wet > 0.0)
                {
                    float low = MapFbm(w * 0.16 + 21.0) + (MapFbm(w * 0.7) - 0.5) * 0.3;
                    float damp = smoothstep(0.66 - _Wet * 0.5, 0.78 - _Wet * 0.5, low), pool = smoothstep(0.74 - _Wet * 0.34, 0.79 - _Wet * 0.34, low);
                    albedo *= 1.0 - 0.45 * damp;
                    gloss = lerp(lerp(gloss, 0.74, damp), 0.95, pool);
                    n = normalize(lerp(n, float3(0, 1, 0), pool * 0.95));
                    float near = saturate(1.3 - far / 26.0) * _Rain * pool;
                    [branch] if (near > 0.0) lean += (Drops(w, 0.42, 1.3) + Drops(w + 3.7, 0.29, 1.7)) * 0.14 * near;
                }
                n = normalize(n + float3(lean.x, 0.0, lean.y));

                // the light a wall and the dynos keep off the floor at their foot
                float2 box = abs(q) - float2(1.72, 2.65);
                float off = length(max(box, 0.0)) + min(max(box.x, box.y), 0.0);
                half occlusion = lerp(0.35, 1.0, smoothstep(-0.05, 0.75, off)) * lerp(0.45, 1.0, smoothstep(0.0, 1.5, abs(_Wall - q.y)));
                albedo *= lerp(0.72, 1.0, occlusion);
                return half4(HallLit(input, n, albedo, _Seal * saturate(gloss * 1.6 - 0.6), saturate(gloss), occlusion, 0), 1);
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex HallVert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 Normals(HallVaryings input) : SV_Target
            {
                half gloss = 0;
                #if defined(_WRITE_SMOOTHNESS)
                    // screen space reflections of the lamps come out in shreds: only the wet street has them, the halls mirror their probe
                    gloss = _Wet > 0.0 ? _Smoothness : 0.0;
                #endif
                return HallNormals(normalize(input.normalWS), gloss);
            }
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
