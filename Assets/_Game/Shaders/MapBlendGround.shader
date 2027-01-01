// one ground running into another without a cut line: a dirt track into its verge, a lawn worn through to earth.
// UV0.x: metres across the track (ruts run along it), UV0.y: metres past the border, over the second ground (minus: on the first).
// The mesh is party recipes' blend_ground (PartyKit.py)
Shader "CarParty/Map Blend Ground"
{
    Properties
    {
        [MainColor] _BaseColor ("First ground", Color) = (0.4, 0.32, 0.26, 1)
        _BaseKind ("Its texture set (MapSets.hlsl)", Float) = 1
        _DryColor ("Its dry patches", Color) = (0.55, 0.45, 0.35, 1)
        _Dry ("Dry patches", Range(0, 1)) = 0.6
        _Wet ("Damp patches", Range(0, 1)) = 0.4
        _Pools ("Water stands in them", Range(0, 1)) = 0.3
        _OverColor ("Second ground", Color) = (0.3, 0.35, 0.2, 1)
        _OverKind ("Its texture set", Float) = 0
        _Ragged ("Ragged border (m)", Float) = 0.9
        _Worn ("Worn strip along it (m)", Float) = 1.2
        _RutFrom ("Ruts from (m across)", Float) = 0
        _RutTo ("Ruts to", Float) = 0
        _Ruts ("Ruts", Range(0, 1)) = 0
        _MowWidth ("Mown bands (m)", Float) = 5
        _Mow ("Mown bands", Range(0, 0.3)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _DryColor, _OverColor;
            float _BaseKind, _OverKind, _Dry, _Wet, _Pools, _Ragged, _Worn, _RutFrom, _RutTo, _Ruts, _MowWidth, _Mow;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        #include "MapSets.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // height of the ruts at this distance across: no two lanes alike, each fading in and out along the way
            float Rut(float r, float2 w)
            {
                float wide = MapNoise(float2(r * 1.15, 3.1)) - 0.5, narrow = MapNoise(float2(r * 3.4, 9.7)) - 0.5;
                return wide * lerp(0.5, 1.0, MapNoise(w * 0.09 + 5.0)) + narrow * 0.55 * MapNoise(w * 0.16 + 17.0);
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = input.positionWS, n = normalize(input.normalWS);
                float3 dx = ddx(p), dy = ddy(p);
                float2 uv = input.uv.xy, uvx = ddx(uv), uvy = ddy(uv);
                float away = distance(_WorldSpaceCameraPos, p), pixel = max(length(dx), length(dy));
                half occlusion = 1;

                // the border wanders by metres, frays by hands and ends in single tufts
                float fray = (MapFbm(p.xz * 0.42 + 2.3) - 0.5) * 1.5 + (MapNoise(p.xz * 2.1 + 7.7) - 0.5) * 0.55 + (MapNoise(p.xz * 6.7) - 0.5) * 0.35 * saturate(1.0 - pixel * 6.0);
                float past = uv.y + fray * _Ragged;
                float soft = 0.1 + pixel;
                float over = smoothstep(-soft, soft, past);
                float worn = smoothstep(-_Worn, 0.0, past) * (1.0 - over) + (1.0 - smoothstep(0.0, _Worn, past)) * over;

                half3 albedo = 0;
                float gloss = 0;
                float3 lean = 0;
                [branch] if (over < 0.999)
                {
                    half3 c = _BaseColor.rgb;
                    float slow = MapFbm(p.xz * 0.075 + 31.0) + (MapFbm(p.xz * 0.5 + 3.0) - 0.5) * 0.3;
                    c = lerp(c, _DryColor.rgb, smoothstep(0.46, 0.66, slow) * _Dry);
                    float smoothness = 0.12, low = 0;
                    float3 rut = 0;
                    float lane = _Ruts * smoothstep(_RutFrom, _RutFrom + 2.0, uv.x) * (1.0 - smoothstep(_RutTo - 2.0, _RutTo, uv.x));
                    lane *= 1.0 - smoothstep(0.1, 0.45, pixel);
                    [branch] if (lane > 0.01)
                    {
                        float r = uv.x + (MapFbm(p.xz * 0.06 + 12.0) - 0.5) * 5.0;
                        const float e = 0.07;
                        float a = Rut(r - e, p.xz), b = Rut(r + e, p.xz);
                        low = -(a + b) * 0.5 * lane;
                        // which way "across" points in the world, from the pixel's own steps
                        float det = dx.x * dy.z - dx.z * dy.x;
                        float2 to = float2(uvx.x * dy.z - uvy.x * dx.z, uvy.x * dx.x - uvx.x * dy.x) * (abs(det) > 1e-9 ? 1.0 / det : 0.0);
                        to *= min(1.0, 1.4 / max(length(to), 1e-3));
                        rut = float3(to.x, 0, to.y) * (a - b) / (2.0 * e) * 0.3 * lane;
                        c *= 1.0 - low * 0.55;
                        occlusion = 1.0 - saturate(low) * 0.5;
                    }
                    MapSet set = (MapSet)0;
                    set.ratio = 1; set.gloss = 1;
                    [branch] if (_MapSetsOn > 0.5) set = MapSetAt(_BaseKind, p, dx, dy, n, away);
                    c = lerp(c, MapSetDrift(_BaseKind, p.xz, c), 0.7) * set.ratio;
                    smoothness *= set.gloss;
                    float3 l = set.lean + rut;
                    [branch] if (_Wet > 0.0)
                    {
                        // the wet lies in the low ruts first
                        float at = MapFbm(p.xz * 0.085 + 21.0) + (MapFbm(p.xz * 0.6) - 0.5) * 0.22 + low * 0.3;
                        float damp = smoothstep(0.66 - _Wet * 0.3, 0.84 - _Wet * 0.3, at);
                        float pool = smoothstep(0.84 - _Wet * 0.3, 0.87 - _Wet * 0.3, at) * _Pools;
                        c *= 1.0 - 0.4 * damp;
                        smoothness = lerp(lerp(smoothness, 0.32, damp), 0.9, pool);
                        l *= 1.0 - pool * 0.92;
                    }
                    [branch] if (_Mow > 0.0)
                        c *= 1.0 + _Mow * smoothstep(-0.45, 0.45, sin(p.x * 3.14159 / _MowWidth + (MapNoise(p.xz * 0.35) - 0.5) * 0.5)) - _Mow * 0.5;
                    c = lerp(c, c * 0.6 + _OverColor.rgb * 0.35, worn * 0.5);
                    albedo += c * (1.0 - over); gloss += smoothness * (1.0 - over); lean += l * (1.0 - over);
                }
                [branch] if (over > 0.001)
                {
                    half3 c = _OverColor.rgb;
                    MapSet set = (MapSet)0;
                    set.ratio = 1; set.gloss = 1;
                    [branch] if (_MapSetsOn > 0.5) set = MapSetAt(_OverKind, p, dx, dy, n, away);
                    c = lerp(c, MapSetDrift(_OverKind, p.xz, c), 0.7) * set.ratio;
                    c = lerp(c, c * 0.65 + _BaseColor.rgb * 0.35, worn * 0.7);
                    albedo += c * over; gloss += 0.12 * set.gloss * over; lean += set.lean * over;
                }
                return half4(RaceLit(p, input.positionCS, input.pivotFog.w, MapSetNormal(n, lean), albedo, 0, saturate(gloss), occlusion), 1);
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
