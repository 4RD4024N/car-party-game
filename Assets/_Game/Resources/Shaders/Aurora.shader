// northern lights: a bent curtain (NumberIceAurora: second UV x along it, y up it) added over the night sky, looks only
// tall rays drift along it, green at the foot, violet where they thin out
Shader "CarParty/Aurora"
{
    Properties
    {
        [HDR] _Low ("At the foot", Color) = (0.12, 1.15, 0.62, 1)
        [HDR] _High ("Higher up", Color) = (0.42, 0.2, 0.95, 1)
        _Strength ("Strength", Float) = 0.6
        _Drift ("Drift", Float) = 0.05
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-390" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Low, _High;
                float _Strength, _Drift;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 up : TEXCOORD1; };
            struct V { float4 positionCS : SV_POSITION; float4 at : TEXCOORD0; };

            V Vert(A v)
            {
                V o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                float3 to = w - TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                o.at = float4(to.x, v.up.y, to.z, v.up.x);
                o.positionCS = TransformWorldToHClip(w);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float a = atan2(i.at.x, i.at.z) * 22.0, t = _Time.y * _Drift, up = i.at.y;
                float bend = MapNoise(float2(a * 0.22, t * 2.0)) * 5.0;
                float rays = 0.45 * MapNoise(float2(a * 1.6 + bend, t * 3.0)) + 0.55 * MapNoise(float2(a * 0.45 - bend * 0.4, t * 1.7 + 8.0));
                rays = 0.25 + 1.5 * smoothstep(0.25, 0.85, rays);
                float reach = 0.45 + 0.55 * MapNoise(float2(a * 0.8 + 3.0, t * 2.0));
                float body = smoothstep(0.0, 0.1, up) * exp(-up / reach * 2.6) * smoothstep(1.0, 0.7, up);
                // the ends fade into the night: the curtain spans east to west over the north
                float ends = smoothstep(0.0, 0.35, i.at.z / 400.0) * smoothstep(0.02, 0.28, i.at.w) * smoothstep(0.98, 0.72, i.at.w);
                half3 colour = lerp(_Low.rgb, _High.rgb, smoothstep(0.12, 0.7, up)) * (body * rays * ends * _Strength);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
