// the gas giant's rings (TronMode.Map.Orbit.cs, the TronOrbitRings model: a flat disc with a hole, both faces, its middle the
// planet's, UV x from its inner edge to its outer): no textures. Rings and gaps by how far out a point is, see-through where
// they are thin, lit by the main light (dimmer seen from the side the sun is not on) and dark where the planet's shadow falls
Shader "CarParty/Tron Orbit Rings"
{
    Properties
    {
        _ColorA ("Dust", Color) = (0.62, 0.52, 0.66, 1)
        _ColorB ("Ice", Color) = (0.95, 0.86, 0.8, 1)
        _Brightness ("Brightness", Float) = 0.5
        _Opacity ("Opacity", Range(0, 1)) = 1
        _Unlit ("Seen from the unlit side", Range(0, 1)) = 0.4
        _PlanetRadius ("Planet radius (m, for its shadow)", Float) = 250
        _Shadow ("Planet's shadow", Range(0, 1)) = 0.92
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB;
                float _Brightness, _Opacity, _Unlit, _PlanetRadius, _Shadow;
            CBUFFER_END
            #include "TronOrbit.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 fromMiddle : TEXCOORD3;  // from the planet's middle, world
            };

            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.fromMiddle = p.positionWS - TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float u = i.uv.x;
                float density = OrbitRingDensity(u, fwidth(u));
                half3 tint = lerp(_ColorA.rgb, _ColorB.rgb, 0.5 + 0.5 * sin(u * 9.0 + 0.8));

                Light sun = GetMainLight();
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 n = normalize(i.normalWS);
                n = dot(n, view) < 0.0 ? -n : n;
                float face = lerp(_Unlit, 1.0, smoothstep(-0.05, 0.05, dot(n, sun.direction)));

                // the planet's shadow: behind it as the sun sees it, and nearer its axis than its radius
                float3 p = i.fromMiddle / max(_PlanetRadius, 1e-3);
                float along = dot(p, sun.direction);
                float aside = sqrt(max(dot(p, p) - along * along, 0.0));
                float shade = (1.0 - smoothstep(0.96, 1.03, aside)) * step(along, 0.0) * _Shadow;

                half3 color = tint * sun.color * (_Brightness * face * (1.0 - shade));
                return half4(color, density * _Opacity);
            }
            ENDHLSL
        }
    }
}
