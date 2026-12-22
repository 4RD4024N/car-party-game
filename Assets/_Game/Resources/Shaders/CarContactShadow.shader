// the dark patch under a car (Cars.CarContactShadow): a box on the ground, its shape laid over whatever the depth texture shows inside it,
// so it works on every ground shader. Multiplies what is there; the box's own axes are the car's, y up from the ground
Shader "CarParty/Car Contact Shadow"
{
    SubShader
    {
        // after everything solid, before smoke and the other see-through things
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-400" }
        Pass
        {
            Name "ContactShadow"
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor Zero, Zero One
            ZWrite Off
            // the far faces, so it still draws with the lens inside the box
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _Wheels[4];  // x, z on the ground (m from the middle), how much it touches, radius
            float4 _Size;       // half width, half length, half height (m), draw distance
            float4 _Tyre;       // strength, soft edge across and along the tyre (m)
            float _Body;

            struct V { float4 positionCS : SV_POSITION; };

            V Vert(float4 positionOS : POSITION)
            {
                V o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                return o;
            }

            half4 Frag(V v) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(v.positionCS);
                float raw = SampleSceneDepth(uv);
                float3 world = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 p = TransformWorldToObject(world) * float3(_Size.x, _Size.z, _Size.y) * 2.0;
                clip(_Size.xzy - abs(p));

                // the ground itself: the car's own sills and tyres stand above it, a wall does not face up
                float3 up = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                float3 n = normalize(cross(ddy(world), ddx(world)));
                float ground = smoothstep(0.55, 0.85, abs(dot(n, up))) * (1.0 - smoothstep(0.06, 0.2, p.y));

                // a rounded footprint: full under the middle, gone at the box's edge
                float2 inner = _Size.xy - 0.62;
                float d = length(max(abs(p.xz) - inner, 0.0)) / 0.62;
                float shade = saturate(1.0 - d);
                shade = shade * shade * (3.0 - 2.0 * shade) * _Body;

                float open = 1.0 - shade;
                for (int i = 0; i < 4; i++)
                {
                    float2 q = (p.xz - _Wheels[i].xy) / _Tyre.yz;
                    open *= 1.0 - _Tyre.x * _Wheels[i].z * exp(-dot(q, q) * 1.6);
                }
                float far = distance(world, GetCameraPositionWS());
                float shown = ground * (1.0 - smoothstep(_Size.w * 0.7, _Size.w, far));
                return half4(lerp(1.0, open, shown).xxx, 1.0);
            }
            ENDHLSL
        }
    }
}
