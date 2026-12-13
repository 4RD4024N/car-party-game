// the board of the Tron arena Circuit Board (CircuitMap) (the floor and the TronCircuitBoard model's print on it): palette colour under URP lighting
// with the sheen of solder mask (a smooth coat, a pale lift at a low angle), fine traces under the mask drawn in world space with now
// and then a glint of data along one, and a slow swell of current out from the middle. All of it kept low: the cars' trails stay
// the brightest thing. _Center is set by the map.
Shader "CarParty/Tron Circuit Board"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Mask smoothness", Range(0, 1)) = 0.6
        _SheenColor ("Sheen colour (low angle)", Color) = (0.3, 0.75, 0.6, 1)
        _Sheen ("Sheen", Range(0, 1)) = 0.1
        _Center ("Arena middle (world)", Vector) = (0, 0, 0, 0)
        _Detail ("Micro traces", Range(0, 1)) = 0.35
        _DetailCell ("Routing block (m)", Float) = 4.5
        _DetailPitch ("Micro trace pitch (m)", Float) = 0.4
        _DetailRun ("Micro trace run (m)", Float) = 2.4
        _DetailBare ("Bare blocks", Range(0, 1)) = 0.3
        _ActivityColor ("Data glint colour", Color) = (1, 0.6, 0.22, 1)
        _Activity ("Data glints", Range(0, 2)) = 0.22
        _ActivitySpeed ("Data glint speed (m/s)", Float) = 3
        _Wave ("Swell of current", Range(0, 2)) = 0
        _WaveLength ("Swell spacing (m)", Float) = 48
        _WaveSpeed ("Swell speed (m/s)", Float) = 11
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Center;
            half4 _BaseColor, _SheenColor, _ActivityColor;
            float _Smoothness, _Sheen, _Detail, _DetailCell, _DetailPitch, _DetailRun, _DetailBare;
            float _Activity, _ActivitySpeed, _Wave, _WaveLength, _WaveSpeed;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "TronCircuitShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CircuitVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // what lies under the mask at p (metres from the arena's middle): x copper (a trace, or the pad at its end), y a glint of
            // data running along it. The board is in square blocks, each routed one way (along x, along z or a diagonal) or left bare;
            // a lane's line is broken into runs. px, py: p's change to the next pixel right and down, to draw no finer than the screen.
            float2 MicroTraces(float2 p, float2 px, float2 py)
            {
                float cell = max(_DetailCell, 0.5);
                float pitch = max(_DetailPitch, 0.05);
                float2 q = p / cell;
                float2 block = floor(q + 0.5);
                float2 local = (q - block) * cell;
                float kind = MapHash21(block + 3.7);
                float routed = step(_DetailBare, kind);
                float pick = saturate((kind - _DetailBare) / max(1.0 - _DetailBare, 0.001)) * 4.0;
                float2 dir = pick < 1.0 ? float2(1.0, 0.0) : (pick < 2.0 ? float2(0.0, 1.0) : (pick < 3.0 ? float2(0.70711, 0.70711) : float2(0.70711, -0.70711)));
                float2 side = float2(-dir.y, dir.x);
                float along = dot(local, dir);
                float across = dot(local, side);
                float pixelAcross = max(abs(dot(px, side)) + abs(dot(py, side)), 0.0001);
                float pixelAlong = max(abs(dot(px, dir)) + abs(dot(py, dir)), 0.0001);

                float lane = across / pitch;
                float laneId = floor(lane);
                float off = abs(lane - laneId - 0.5) * pitch;
                float h = MapHash21(float2(laneId + block.x * 17.0, block.y * 29.0 + 5.3));
                float runLength = max(_DetailRun, pitch * 3.0) * (0.7 + 0.6 * h);
                float r = along / runLength + h * 9.0;
                float runId = floor(r);
                float runAt = r - runId;
                float hr = MapHash21(float2(runId + laneId * 13.0, h * 61.0 + block.x));
                float there = step(0.42, hr) * routed;

                // metres in from the nearer end of the run (it stops short, with a pad there)
                float toEnd = min(runAt, 1.0 - runAt) * runLength - pitch * 0.6;
                float halfWidth = pitch * 0.17;
                float trace = (1.0 - smoothstep(halfWidth - pixelAcross, halfWidth + pixelAcross, off)) * smoothstep(-pixelAlong, pixelAlong, toEnd);
                float padRadius = pitch * 0.34;
                float padPixel = max(pixelAcross, pixelAlong);
                float pad = 1.0 - smoothstep(padRadius - padPixel, padRadius + padPixel, length(float2(toEnd, off)));
                // nothing across a block's edge, nothing finer than the screen shows
                float room = cell * 0.5 - max(abs(local.x), abs(local.y)) - pitch;
                float shown = there * smoothstep(0.0, pitch * 0.5, room);
                shown *= saturate(1.5 - pixelAcross * 3.0 / pitch) * saturate(2.0 - pixelAlong * 4.0 / runLength);

                float hg = frac(hr * 37.0);
                float way = hg < 0.5 ? 1.0 : -1.0;
                float glintAt = frac(_Time.y * _ActivitySpeed / runLength * way + hg * 5.0);
                float glint = 1.0 - smoothstep(0.0, pitch * 1.3, abs(runAt - glintAt) * runLength);
                glint *= trace * step(0.6, frac(hr * 91.0));
                return float2(max(trace, pad), glint) * shown;
            }

            half4 Frag(CircuitVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float nv = saturate(dot(n, v));
                float level = smoothstep(0.5, 0.9, n.y);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float2 plan = p.xz - _Center.xz;

                float2 planX = ddx(plan), planY = ddy(plan);
                float2 under = float2(0.0, 0.0);
                if (_Detail + _Activity > 0.001)
                    under = MicroTraces(plan, planX, planY) * level;
                albedo *= 1.0 + _Detail * under.x;

                // current swelling out from the middle: what it passes brightens a little
                float ring = frac((length(plan) - _Time.y * _WaveSpeed) / max(_WaveLength, 1.0));
                float swell = smoothstep(0.0, 0.25, ring) * (1.0 - smoothstep(0.25, 0.9, ring));

                half3 emission = _SheenColor.rgb * (_Sheen * level * pow(1.0 - nv, 4.0));
                emission += _ActivityColor.rgb * (_Activity * under.y);
                emission += albedo * (_Wave * swell);

                half3 colour = CircuitLit(input, n, v, albedo, 0, saturate(_Smoothness + 0.1 * under.x), emission);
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
