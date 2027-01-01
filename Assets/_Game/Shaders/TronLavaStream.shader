// lava that runs down a channel (PartyTron.py, caldera): u counts half widths from its middle, v metres down the flow. Hot in the middle, a dark
// crust to the sides that thins out over the rock, and past it only the light it throws on the rock (added, covers nothing).
Shader "CarParty/Tron Lava Stream"
{
    Properties
    {
        [HDR] _Hot ("Middle", Color) = (1.9, 0.95, 0.28, 1)
        [HDR] _Warm ("Body", Color) = (1.35, 0.3, 0.03, 1)
        _Crust ("Crust", Color) = (0.05, 0.022, 0.018, 1)
        _Glow ("Light on the rock", Range(0, 3)) = 1
        _Speed ("Flow (m/s)", Float) = 3
    }
    SubShader
    {
        // before the trails, which are see-through too
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-200" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Hot, _Warm, _Crust;
                float _Glow, _Speed;
            CBUFFER_END
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = float3(input.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = input.uv.x, v = input.uv.y, run = v - _Time.y * _Speed;
                // far off the strands run together
                float fine = saturate(1.4 - fwidth(u) * 3.5);
                float sway = (MapNoise(float2(u * 0.7 + 3.0, v * 0.11)) - 0.5) * 0.3 + (MapNoise(float2(u * 2.0 + 9.0, v * 0.5)) - 0.5) * 0.14 * fine;
                float side = abs(u) + sway;
                float strand = lerp(0.5, MapNoise(float2(u * 5.0 + sway * 6.0, run * 0.1)) * 0.6 + MapNoise(float2(u * 11.0 + 40.0, run * 0.22)) * 0.4, fine);
                float pulse = 0.8 + 0.4 * MapNoise(float2(7.0, run * 0.045));
                float heat = saturate(1.1 - side * side * 1.15 + (strand - 0.5) * 0.75) * pulse;
                half3 lava = lerp(_Warm.rgb * 0.35, _Warm.rgb, smoothstep(0.05, 0.5, heat));
                lava = lerp(lava, _Hot.rgb, smoothstep(0.55, 1.0, heat));
                // plates of crust, drawn out along the flow, more of them toward the sides
                float plate = lerp(0.5, MapNoise(float2(u * 3.4 + 21.0, run * 0.16)) * 0.65 + MapNoise(float2(u * 8.0, run * 0.4 + 5.0)) * 0.35, fine);
                float crust = smoothstep(0.62, 0.98, side * 0.85 + (plate - 0.42) * 0.7);
                half3 colour = lerp(lava, _Crust.rgb + _Warm.rgb * 0.07, crust * 0.92);
                float cover = 1.0 - smoothstep(0.78, 1.25, side);
                float past = max(abs(u) - 0.75, 0.0);
                half3 glow = _Warm.rgb * (_Glow * 0.5 * exp(-past * 1.7) * saturate((3.0 - abs(u)) * 0.8) * pulse);
                // out of the dark behind the lip
                float from = saturate(v / 5.0);
                cover *= from;
                float clear = ComputeFogIntensity(input.uv.z);
                half3 shown = (colour * cover + glow * (1.0 - cover) * from) * clear + unity_FogColor.rgb * ((1.0 - clear) * cover);
                return half4(shown, cover);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
