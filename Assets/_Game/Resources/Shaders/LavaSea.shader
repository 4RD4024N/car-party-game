// the lava that climbs after the cars on the generated lava maps (LavaMode.Arena's sheet): black crust in plates that drift and part over open melt,
// lit by the map's sun, one even orange far off. Drawn on the world, so the sheet can go along with the camera
Shader "CarParty/Lava Sea"
{
    Properties
    {
        _Glow ("Glow (the map sets it, higher while it climbs)", Float) = 1
        _Scale ("Plate size (m)", Float) = 11
        _Open ("Open melt", Range(0, 1)) = 0.42
        _Drift ("Drift (m / s)", Vector) = (0.5, 1.1, 0, 0)
        _FogBlend ("Fog over the glow", Range(0, 1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+50" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Drift;
            float _Glow, _Scale, _Open, _FogBlend;
        CBUFFER_END

        #define CALDERA_DEPTH_PASSES
        #include "TronCalderaShared.hlsl"
        #include "LavaRealm.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 placeFog : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.placeFog = float4(p, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y, size = max(_Scale, 0.1);
                float2 still = input.placeFog.xz / size;
                float2 p = still - float2(CalderaLoop(t * _Drift.x / size), CalderaLoop(t * _Drift.y / size));
                half2 lies = LavaCrust(p, still, _Open, t);
                // the swell: the heat of a whole stretch comes and goes
                half swell = 0.9 + 0.2 * CalderaNoise(still * 0.5 + float2(CalderaLoop(t * 0.125), 3.0));
                half3 colour = LavaHeat(saturate(lies.x * swell)) * _Glow;
                // the crust takes the sun, rough as it is
                half3 light = _MainLightColor.rgb * saturate(_MainLightPosition.y) + SampleSH(half3(0, 1, 0));
                colour += half3(0.028, 0.02, 0.02) * light * lies.y * (0.6 + 0.8 * CalderaNoise(p * 9.0));
                colour = lerp(colour, MixFog(colour, input.placeFog.w), _FogBlend);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
