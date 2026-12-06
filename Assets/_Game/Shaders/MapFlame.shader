// a fire's flames on the modelled maps: one upright card per flame that turns to the camera about its foot, the flame drawn on it in three hard tones
// (pale heart, orange, red tongue) out of noise that climbs it. Its own light, bright enough to bloom; no texture.
// The builder stands a unit quad at each fire (PrototypeBuilder.MapFlames): the quad's scale is the flame's width and height, its place the flame's foot.
Shader "CarParty/Map Flame"
{
    Properties
    {
        [HDR] _Inner ("Heart", Color) = (3.2, 2.6, 1.2, 1)
        [HDR] _Mid ("Body", Color) = (2.6, 1.15, 0.2, 1)
        [HDR] _Outer ("Tongues", Color) = (1.7, 0.3, 0.05, 1)
        _Speed ("Climb speed", Float) = 1.5
        _Scale ("Noise size", Float) = 2.6
        _Sway ("Sway", Range(0, 0.3)) = 0.07
        _Phase ("Phase", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Inner, _Mid, _Outer;
                float _Speed, _Scale, _Sway, _Phase;
            CBUFFER_END

            #include "MapShared.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvPhase : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 foot = UNITY_MATRIX_M._m03_m13_m23;
                float width = length(UNITY_MATRIX_M._m00_m10_m20), tall = length(UNITY_MATRIX_M._m01_m11_m21);
                float3 toCamera = _WorldSpaceCameraPos - foot;
                float3 right = cross(float3(0, 1, 0), toCamera);
                right = dot(right, right) > 1e-6 ? normalize(right) : float3(1, 0, 0);
                float phase = _Phase + frac(foot.x * 0.37 + foot.z * 0.71) * 20;
                float up = input.uv.y;
                float sway = sin(_Time.y * 2.3 + phase) * 0.6 + sin(_Time.y * 5.1 + phase * 1.7) * 0.4;
                float3 positionWS = foot + right * (input.positionOS.x * width + sway * _Sway * up * up * tall) + float3(0, up * tall, 0);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uvPhase = float3(input.uv, phase);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uvPhase.xy;
                float climb = _Time.y * _Speed;
                float2 q = float2(uv.x * _Scale + input.uvPhase.z, uv.y * _Scale * 0.8 - climb);
                float coarse = MapNoise(q), fine = MapNoise(q * 2.3 + 5.1);
                float lick = coarse * 0.65 + fine * 0.35;

                // a flame's outline: wide low down, a point at the top, its sides pushed about more the higher up
                float x = (uv.x - 0.5) * 2 + (coarse - 0.5) * 0.7 * uv.y;
                float half_ = 0.82 * pow(saturate(1 - uv.y), 0.75) * smoothstep(0, 0.12, uv.y + 0.05);
                float body = 1 - abs(x) / max(half_, 1e-3);
                float heat = saturate(body) * (0.55 + 0.9 * lick) - uv.y * 0.35 * (1.2 - lick);

                float alpha = smoothstep(0.1, 0.16, heat);
                half3 colour = lerp(_Outer.rgb, _Mid.rgb, smoothstep(0.3, 0.36, heat));
                colour = lerp(colour, _Inner.rgb, smoothstep(0.62, 0.7, heat));
                return half4(colour, alpha * saturate(uv.y * 14));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
