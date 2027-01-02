// What a car park's ground has taken: oil under the engines, drains and covers let into it, cracks run over with tar. Laid on the asphalt as a multiply,
// so it takes the light of whatever lies under it. ParkKit.Wear draws the quads: uv -1..1, colour r = seed, g = kind / 4, a = how strong.
// Kind 4 is a tyre's mark (the sumo's SumoDetail.marks): uv.x -1..1 across, uv.y in metres, a fades its ends.
Shader "CarParty/Park Wear"
{
    Properties
    {
        _Far ("Gone by (m)", Float) = 110
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Far;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 colour : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; half4 colour : COLOR; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = i.uv;
                o.colour = i.colour;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 w = i.positionWS.xz, uv = i.uv;
                float kind = round(i.colour.g * 4.0), seed = i.colour.r * 57.0, r = length(uv);
                float soft = max(fwidth(r), 1e-4);
                half3 tint = half3(0.3, 0.29, 0.3);
                float a = 0.0;
                if (kind < 0.5)
                {
                    // dropped over years: a dark middle, rings of older ones, drips beside it
                    float n = MapFbm(w * 2.3 + seed);
                    float edge = r + (n - 0.5) * 0.9;
                    a = (1.0 - smoothstep(0.25, 0.8, edge)) * (0.55 + 0.45 * MapFbm(w * 7.0 + seed));
                    float drip = smoothstep(0.66, 0.74, MapNoise(w * 6.5 + seed * 3.0)) * (1.0 - smoothstep(0.6, 0.95, r));
                    a = max(a, drip * 0.55);
                }
                else if (kind < 1.5)
                {
                    // a drain: its frame, and slots across it
                    float2 d = abs(uv);
                    float frame = smoothstep(0.84, 0.84 + soft * 2.0, max(d.x, d.y));
                    float slots = smoothstep(0.1, 0.1 + soft * 4.0, 0.25 - abs(frac(uv.x * 4.0) - 0.5));
                    a = frame * 0.45 + (1.0 - frame) * lerp(0.35, 1.0, slots * step(d.y, 0.72));
                    tint = half3(0.14, 0.15, 0.17);
                }
                else if (kind < 2.5)
                {
                    // tar poured along a crack that wanders
                    float off = (MapFbm(float2(uv.x * 3.0 + seed, seed)) - 0.5) * 1.3 + (MapNoise(float2(uv.x * 22.0, seed)) - 0.5) * 0.3;
                    float wide = 0.06 + 0.05 * MapNoise(float2(uv.x * 9.0, seed + 4.0));
                    a = (1.0 - smoothstep(wide, wide + 0.05 + fwidth(uv.y), abs(uv.y - off))) * smoothstep(1.0, 0.93, abs(uv.x)) * 0.9;
                    tint = half3(0.3, 0.3, 0.33);
                }
                else if (kind < 3.5)
                {
                    // a round cover: its rim, and studs
                    float rim = smoothstep(0.82, 0.82 + soft, r) * (1.0 - smoothstep(0.96, 0.96 + soft, r));
                    float2 c = abs(frac(uv * 3.5) - 0.5);
                    float stud = smoothstep(0.3, 0.3 - soft * 4.0, max(c.x, c.y)) * step(r, 0.82);
                    a = max(rim, step(r, 0.82) * (0.62 - 0.3 * stud));
                    a *= step(r, 0.97);
                    tint = half3(0.2, 0.21, 0.23);
                }
                else
                {
                    // rubber left by a tyre: uv.x across it, uv.y metres along; darker by its shoulders, torn where the tyre skipped
                    float across = abs(uv.x), grain = MapNoise(float2(uv.x * 5.0 + seed, uv.y * 0.35));
                    float torn = MapFbm(float2(uv.x * 2.2 + seed * 3.0, uv.y * 1.3));
                    a = (1.0 - smoothstep(0.72, 1.0, across)) * (0.55 + 0.45 * smoothstep(0.25, 0.7, across)) * (0.55 + 0.45 * grain) * smoothstep(0.2, 0.55, torn);
                    tint = half3(0.34, 0.33, 0.34);
                }
                a *= i.colour.a * saturate(2.0 - 2.0 * distance(i.positionWS, _WorldSpaceCameraPos) / _Far);
                return half4(lerp(half3(1, 1, 1), tint, saturate(a)), 1);
            }
            ENDHLSL
        }
    }
}
