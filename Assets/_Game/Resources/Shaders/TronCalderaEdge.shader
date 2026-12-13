// the deadly edge of the Volcano Caldera tron map (the EdgeLight mesh CalderaMap builds: a ring wall with flames over it and
// the lava that has flooded the floor behind it), and the hot rings round its rocks. See-through, unlit, drawn before the trails.
// The lava lies in the floor's own metres and turns slowly round the middle; up the wall the same lava goes on, so wall and
// flood join at its foot, and flames rise over it. _Hot is set by the map: it beats redder while the edge closes in.
// UV0 from the mesh: x 1 on the wall, 0 on the floor; y how much of the lava is open melt there. Vertex alpha: how solid.
Shader "CarParty/Tron Caldera Edge"
{
    Properties
    {
        [HDR] _Hot ("Melt (the map sets it)", Color) = (1, 0.5, 0.1, 1)
        _Crust ("Crust", Color) = (0.05, 0.022, 0.02, 1)
        _Glow ("Glow (the map sets it)", Float) = 2
        _Scale ("Plate size (m)", Float) = 2.6
        _Swirl ("Turns round the middle (rad / s)", Float) = 0.012
        _Center ("Middle of the floor (world)", Vector) = (0, 0, 0, 0)
        _WallHeight ("Solid wall (m)", Float) = 1.3
        _WallOpen ("Open melt on the wall", Range(0, 1)) = 0.9
        _FlameCells ("Flame tongues round the ring", Float) = 200
        _FlameSpeed ("Flames rise (m / s)", Float) = 2.2
        _Alpha ("Opacity", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Hot, _Crust;
                float4 _Center;
                float _Glow, _Scale, _Swirl, _WallHeight, _WallOpen, _FlameCells, _FlameSpeed, _Alpha;
            CBUFFER_END

            #include "TronCalderaShared.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 placeFog : TEXCOORD0;    // xy: metres from the middle on the floor, z: metres above it, w: fog
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                float3 place = positionWS - _Center.xyz;
                o.placeFog = float4(place.x, place.z, place.y, ComputeFogFactor(o.positionCS.z));
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 plan = input.placeFog.xy;
                float height = max(input.placeFog.z, 0.0);
                float r = max(length(plan), 0.001);
                float2 outward = plan / r;
                half wall = saturate(input.uv.x);
                float size = max(_Scale, 0.1);
                float solid = max(_WallHeight, 0.05);

                // a step up the wall is a step further out in the lava
                float2 still = (plan + outward * (height * 0.8 * wall)) / size;
                float turnS, turnC;
                sincos(t * _Swirl, turnS, turnC);
                float2 p = float2(still.x * turnC - still.y * turnS, still.x * turnS + still.y * turnC);
                half open = lerp(saturate(input.uv.y), _WallOpen, wall);
                half grain;
                half heat = CalderaLava(p, still, t, open, grain);

                // flames: noise rising round the ring, a finer one over a coarser
                float around = atan2(plan.x, plan.y) * (0.5 / PI) + 0.5;
                float cells = max(round(_FlameCells), 8.0);
                half tongue = CalderaNoiseRound(around, cells, height * 1.25 - CalderaLoop(t * _FlameSpeed * 1.25)) * 0.65
                    + CalderaNoiseRound(around, cells * 2.0, height * 2.75 - CalderaLoop(t * _FlameSpeed * 2.25)) * 0.35;

                // the wall: never crusted dark, hottest at its foot, flames reddening to their tips
                half foot = 1.0 - saturate(height / solid);
                half tip = saturate((height - solid) / solid);
                half wallHeat = saturate(max(heat, 0.55) + 0.25 * foot + (tongue - 0.5) * 0.5) * (1.0 - 0.45 * tip);
                heat = lerp(heat, wallHeat, wall);

                // the mesh fades to nothing at the flames' tips: the noise cuts that fade into licks
                half alpha = input.color.a;
                half lick = saturate((alpha - (1.0 - tongue) * (1.0 - alpha) * 1.7) * 3.0);
                alpha = lerp(alpha, lick, wall) * _Alpha;

                half3 color = CalderaLavaColor(heat, grain, _Hot.rgb, _Crust.rgb, _Glow);
                color = lerp(color, MixFog(color, input.placeFog.w), 0.6);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
