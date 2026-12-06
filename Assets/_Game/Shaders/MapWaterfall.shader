// falling water of the modelled maps (the forest camp's falls, the pirate cove's): streaks of foam running down the sheet in the world's height, faster the further
// they have fallen; the channel above runs to the lip; the pool under it churns and frays into the water. Drawn after the water's sheet, see-through at its edges.
// The builder gives it the falls' place (PrototypeBuilder.MapFallsMaterial): lip and foot heights, the foot's middle, the way the water leaves the wall, half its width.
Shader "CarParty/Map Waterfall"
{
    Properties
    {
        _WaterColor ("Water", Color) = (0.6, 0.85, 0.95, 1)
        _DeepColor ("Water between the streaks", Color) = (0.3, 0.62, 0.82, 1)
        _FoamColor ("Foam", Color) = (0.96, 0.99, 1, 1)
        [NoScaleOffset] _FoamNoise ("Foam noise", 2D) = "gray" {}
        _Speed ("Fall speed", Float) = 1
        _StreakWidth ("Streak width (m)", Float) = 1.4
        _Foam ("Foam on the sheet", Range(0, 1)) = 0.5
        _Glow ("Own light", Range(0, 1)) = 0.15
        _TopY ("Lip height (world)", Float) = 8
        _BottomY ("Foot height (world)", Float) = 0
        _Centre ("Foot's middle (world x, z)", Vector) = (0, 0, 0, 0)
        _Out ("Way out of the wall (x, z)", Vector) = (0, 1, 0, 0)
        _HalfWidth ("Half width (m)", Float) = 2.5
        _PoolRadius ("Pool radius (m)", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-40" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor, _DeepColor, _FoamColor;
                float4 _Centre, _Out;
                float _Speed, _StreakWidth, _Foam, _Glow, _TopY, _BottomY, _HalfWidth, _PoolRadius;
            CBUFFER_END

            TEXTURE2D(_FoamNoise); SAMPLER(sampler_FoamNoise);
            #include "MapShared.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Noise(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, uv).r;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float time = _Time.y * _Speed;
                float2 outward = normalize(_Out.xy + 1e-5), sideways = float2(-outward.y, outward.x);
                float2 rel = p.xz - _Centre.xy;
                float across = dot(rel, sideways), forth = dot(rel, outward);
                float tall = max(_TopY - _BottomY, 0.5);
                float height = saturate((p.y - _BottomY) / tall); // 0 at the foot, 1 at the lip
                float sheet = 1 - smoothstep(0.55, 0.85, abs(n.y));
                float u = across / _StreakWidth;

                // the sheet: long streaks, their place along the fall the square root of the drop, so they speed up as they fall; the foam map only frays their edges
                float drop = sqrt(max(_TopY - p.y, 0) + 0.6);
                float s1 = MapNoise(float2(u * 2.3, drop * 0.5 - time * 0.85));
                float s2 = MapNoise(float2(u * 5.3 + 3.7, drop * 1.0 - time * 1.6));
                float s3 = MapNoise(float2(u * 0.8 + 7.1, drop * 0.22 - time * 0.35));
                float a2 = Noise(float2(u * 0.7 + 0.37, drop * 0.3 - time * 0.5));
                float falling = s1 * 0.48 + s2 * 0.3 + s3 * 0.22 + (a2 - 0.5) * 0.16;
                float amount = _Foam + (1 - height) * (1 - height) * 0.45 + smoothstep(0.93, 1, height) * 0.2;
                float sheetFoam = smoothstep(0.66 - amount * 0.36, 0.8 - amount * 0.36, falling);
                half3 sheetColour = lerp(_DeepColor.rgb, _WaterColor.rgb, smoothstep(0.3, 0.7, s3 * 0.55 + s1 * 0.45));
                float sheetAlpha = lerp(0.85, 1, sheetFoam) * (1 - smoothstep(_HalfWidth * 0.86, _HalfWidth * 1.04, abs(across) + (a2 - 0.5) * 0.5));

                // level faces: the channel over the lip runs outward; the pool at the foot churns, rings going out, and frays at its rim
                float b1 = Noise(float2(u * 0.4, forth * 0.11 - time * 0.2));
                float b2 = Noise(float2(u * 0.9 + 0.5, forth * 0.23 - time * 0.34));
                float channelFoam = smoothstep(0.58, 0.72, b1 * 0.55 + b2 * 0.5) * 0.8;
                half3 channelColour = lerp(_DeepColor.rgb, _WaterColor.rgb, b1);
                float reach = length(rel) / max(_PoolRadius, 0.5);
                float p1 = Noise(rel * 0.21 + outward * (time * 0.05));
                float p2 = Noise(rel * 0.47 - sideways * (time * 0.07) + 0.3);
                float rings = sin(reach * 11 - time * 2.6 + p1 * 5) * 0.5 + 0.5;
                float poolFoam = smoothstep(0.3, 0.5, p1 * 0.5 + p2 * 0.4 + rings * 0.22 + (1 - reach) * 0.35);
                float poolAlpha = 1 - smoothstep(0.5, 1, reach + (p2 - 0.5) * 0.7 + (rings - 0.5) * 0.12);
                float pool = 1 - smoothstep(0.25, 0.4, height);

                float levelFoam = lerp(channelFoam, poolFoam, pool);
                half3 levelColour = lerp(channelColour, _WaterColor.rgb, pool);
                float levelAlpha = lerp(1, poolAlpha, pool);

                float foam = lerp(levelFoam, sheetFoam, sheet);
                half3 colour = lerp(lerp(levelColour, sheetColour, sheet), _FoamColor.rgb, foam);
                float alpha = lerp(levelAlpha, sheetAlpha, sheet);
                clip(alpha - 0.03);

                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                half3 sunColour = min(sun.color, half3(1.2, 1.16, 1.08));
                half3 light = sunColour * (0.55 + 0.45 * saturate(dot(n, sun.direction))) * lerp(0.6, 1, sun.shadowAttenuation) + SampleSH(n) * 0.4;
                colour *= lerp(light, half3(1, 1, 1), _Glow);
                colour = MixFog(colour, input.fogFactor);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
