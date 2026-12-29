// a fixed amount of arithmetic on every pixel: Core.CardSpeed times it to learn how fast this graphics card is
Shader "Hidden/CarParty/Card Speed"
{
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings { float4 position : SV_POSITION; };

            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings o;
                o.position = float4(id == 1 ? 3.0 : -1.0, id == 2 ? 3.0 : -1.0, 0.5, 1.0);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float4 a = float4(i.position.xy, i.position.yx * 0.5) * 0.001 + 0.1;
                [loop] for (int n = 0; n < 256; n++)
                {
                    a = frac(a * a.yzwx * 7.31 + a.wxyz * 1.17 + 0.137);
                    a += dot(a, a.zwxy + 0.33) * 0.21;
                }
                return a;
            }
            ENDHLSL
        }
    }
}
