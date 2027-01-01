// draws Fx.GroundPress's map. Pass 0: what the map was, fading, and nothing where it has wrapped round to new ground. Pass 1: tyres
Shader "Hidden/CarParty/Ground Press Stamp"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "Keep"
            Blend Zero SrcColor, Zero SrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _KeepArea;   // middle now x z, middle before x z, over the map's side
            float _Keep;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(id);
                o.uv = GetFullScreenTriangleTexCoord(id);
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                // which lap of the ground this texel stands for, now and before
                float2 now = round(_KeepArea.xy - i.uv), before = round(_KeepArea.zw - i.uv);
                float same = all(abs(now - before) < 0.5) ? 1.0 : 0.0;
                return float4(_Keep, _Keep, 1.0, _Keep) * same;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Tyre"
            BlendOp Max
            Blend One One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Lugs;
            // uv0: across -1..1, metres rolled; uv1: m deep, height 0..1, torn 0..1, how much is pushed up
            struct Attributes { float3 at : POSITION; float2 uv : TEXCOORD0; float4 press : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 press : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = float4(v.at.xy * 2.0 - 1.0, 0.5, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                    o.positionCS.y = -o.positionCS.y;
                #endif
                o.uv = v.uv;
                o.press = v.press;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float x = abs(i.uv.x);
                // the earth gives a little unevenly along the way
                float wave = 0.88 + 0.12 * sin(i.uv.y * 2.9 + sin(i.uv.y * 0.83) * 2.0);
                float tyre = 1.0 - smoothstep(0.46, 0.62, x);
                // chevrons of the tread, gone where it slides
                float lug = abs(frac(i.uv.y / 0.17 + x * 0.9) * 2.0 - 1.0);
                tyre *= 1.0 - 0.34 * _Lugs * smoothstep(0.35, 0.65, lug) * (1.0 - i.press.z) * step(x, 0.62);
                float rim = smoothstep(0.52, 0.70, x) * (1.0 - smoothstep(0.74, 0.96, x));
                return float4(tyre * i.press.x * wave, rim * i.press.x * i.press.w * (0.45 + 0.55 * i.press.z) * wave, i.press.y, tyre * i.press.z);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
