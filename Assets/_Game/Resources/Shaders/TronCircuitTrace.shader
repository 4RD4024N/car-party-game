// the glowing copper buses of the Tron arena Circuit Board (CircuitMap) (the TronCircuitTraces model): lit copper with its own
// low glow, and packets of data running along every trace: a hot tip, a tail broken into bits, each trace with its own speed and
// timing, most running out from the middle and a few back in.
// UV2 of the model: x metres along the bus from the board's middle, y the trace's own number (TronCircuit.py writes it).
// Without it (_Radial 1) the packets run straight out from _Center, timed by the compass sector. Dark palette cells (via holes) stay dark.
Shader "CarParty/Tron Circuit Trace"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0.7
        _Smoothness ("Smoothness", Range(0, 1)) = 0.55
        _Idle ("Own glow", Range(0, 2)) = 0.5
        _PulseColor ("Packet colour", Color) = (1, 0.78, 0.42, 1)
        _PulseGlow ("Packet glow", Float) = 1.5
        _PulseSpeed ("Packet speed (m/s)", Float) = 9
        _PulseSpacing ("Packet slot (m)", Float) = 14
        _PulseLength ("Packet length (m)", Float) = 3
        _PulseDensity ("Slots filled", Range(0, 1)) = 0.5
        _BitLength ("Bit length (m)", Float) = 0.4
        _Inward ("Traces running inward", Range(0, 1)) = 0.3
        _Center ("Arena middle (world)", Vector) = (0, 0, 0, 0)
        _Radial ("No UV2: run out from the middle", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Center;
            half4 _BaseColor, _PulseColor;
            float _Metallic, _Smoothness, _Idle, _PulseGlow, _PulseSpeed, _PulseSpacing, _PulseLength, _PulseDensity, _BitLength, _Inward, _Radial;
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

            half4 Frag(CircuitVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                half3 copper = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float2 grain = fwidth(p.xz);

                // where along its bus, and which trace
                float along = input.flow.x;
                float lane = floor(input.flow.y + 0.5);
                if (_Radial > 0.5)
                {
                    float2 outward = p.xz - _Center.xz;
                    along = length(outward);
                    lane = floor(atan2(outward.x, outward.y + 0.0001) * 2.5465 + 8.0);
                }
                float h = MapHash21(float2(lane, 7.31));
                float way = MapHash21(float2(lane, 91.7)) < _Inward ? -1.0 : 1.0;

                // the trace in slots that travel along it; a filled slot carries a packet, its tip near the slot's front
                float slot = max(_PulseSpacing, 1.0);
                float x = (along * way - _Time.y * _PulseSpeed * (0.75 + 0.5 * h)) / slot + h * 53.0;
                float cell = floor(x);
                float hc = MapHash21(float2(cell, lane + 13.0));
                float filled = step(hc, _PulseDensity);
                float behind = (0.85 - (x - cell)) * slot;                         // metres behind the tip, negative ahead of it
                float reach = min(_PulseLength * (0.6 + 0.8 * frac(hc * 17.0)), slot * 0.8);
                float tail = saturate(1.0 - behind / max(reach, 0.01));
                float bitLength = max(_BitLength, 0.05);
                float bit = step(0.38, MapHash21(float2(floor(behind / bitLength), cell * 3.0 + lane)));
                float bits = lerp(1.0, 0.2 + 0.8 * bit, saturate(1.5 - max(grain.x, grain.y) * 3.0 / bitLength));
                float tip = exp(-max(behind, 0.0) * 2.5);
                float packet = filled * smoothstep(-0.25, 0.0, behind) * (0.75 * tail * tail * bits + 0.6 * tip);

                float glowing = smoothstep(0.03, 0.2, max(copper.r, max(copper.g, copper.b)));
                float breathe = 0.92 + 0.08 * sin(_Time.y * 0.9 - along * 0.07);
                half3 emission = copper * (_Idle * breathe) + _PulseColor.rgb * (_PulseGlow * packet * glowing);

                half3 colour = CircuitLit(input, n, v, copper, _Metallic, _Smoothness, emission);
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
