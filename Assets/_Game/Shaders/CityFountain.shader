// a fountain's water in one draw: the pools' surface with rings running out from where water falls, and the falling sheets and jets.
// uv: a pool's metres from the fountain's middle, or metres round and metres fallen; colour r: falls (1) or lies (0), g: foam, a: how solid.
// Everything is in the mesh's own space, so any number of fountains share one material
Shader "CarParty/City Fountain"
{
    Properties
    {
        _Shallow ("Water", Color) = (0.36, 0.74, 0.82, 1)
        _Deep ("Water between the ripples", Color) = (0.1, 0.44, 0.6, 1)
        _FoamColor ("Foam", Color) = (0.94, 0.98, 1, 1)
        _Sky ("Sky in the surface", Color) = (0.62, 0.82, 0.98, 1)
        _Speed ("Speed", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-45" "IgnoreProjector" = "True" }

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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _FoamColor, _Sky;
                float _Speed;
            CBUFFER_END
            #include "MapShared.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionFog : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 colour : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionFog.xyz = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionFog.xyz);
                o.positionFog.w = ComputeFogFactor(o.positionCS.z);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.colour = input.colour;
                return o;
            }

            // height of a pool's surface: rings out from the middle, broken up by two drifting ripples
            float Surface(float2 q, float time)
            {
                float r = length(q);
                float wander = MapNoise(q * 1.7 + time * 0.35);
                return sin(r * 11.0 - time * 5.5 + wander * 3.0) * 0.4 + MapNoise(q * 4.2 - time * 0.8) + MapNoise(q * 8.5 + float2(time, -time) * 0.9) * 0.5;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(LOD_FADE_CROSSFADE)
                    float dither = InterleavedGradientNoise(input.positionCS.xy, 0);
                    clip(unity_LODFade.x - (unity_LODFade.x >= 0.0 ? dither : -dither));
                #endif
                float3 p = input.positionFog.xyz;
                float3 view = normalize(_WorldSpaceCameraPos - p);
                float time = _Time.y * _Speed;
                // ripples too small to see are not drawn: they would only flicker
                float near = saturate(1.0 - distance(_WorldSpaceCameraPos, p) / 45.0);
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float shade = lerp(0.55, 1.0, sun.shadowAttenuation);

                // lying water
                const float stride = 0.05;
                float h = Surface(input.uv, time);
                float2 lean = float2(Surface(input.uv + float2(stride, 0), time) - h, Surface(input.uv + float2(0, stride), time) - h) * near;
                float3 n = normalize(float3(-lean.x * 0.55, 1.0, -lean.y * 0.55));
                float fresnel = pow(1.0 - saturate(dot(n, view)), 4.0);
                half3 lying = lerp(_Deep.rgb, _Shallow.rgb, saturate(0.35 + h * 0.35));
                float churn = smoothstep(0.52, 0.8, MapNoise(input.uv * 5.5 - time * 0.9) * 0.6 + input.colour.g * 0.75);
                lying = lerp(lying, _FoamColor.rgb, churn * input.colour.g);

                // falling water: streaks that draw out as they gain speed
                float drop = sqrt(max(input.uv.y, 0.0) + 0.12);
                float broad = MapNoise(float2(input.uv.x * 3.1, drop * 1.3 - time * 1.5));
                float fine = MapNoise(float2(input.uv.x * 9.0 + 5.0, drop * 3.0 - time * 3.6));
                float streak = broad * 0.6 + fine * 0.4 + input.colour.g * 0.3;
                float white = smoothstep(0.5, 0.86, streak);
                half3 falling = lerp(_Shallow.rgb, _FoamColor.rgb, 0.15 + 0.75 * white);
                float veil = input.colour.a * lerp(0.08, 0.8, white);

                float falls = step(0.5, input.colour.r);
                half3 colour = lerp(lying, falling, falls);
                half3 light = sun.color * (falls > 0.5 ? 0.75 : 0.35 + 0.65 * saturate(sun.direction.y)) * shade + SampleSH(float3(0, 1, 0));
                colour *= min(light, falls > 0.5 ? 1.15 : 1.4);
                if (falls < 0.5)
                {
                    half3 sky = _Sky.rgb * min(Luminance(SampleSH(float3(0, 1, 0))) * 1.6, 1.0);
                    colour = lerp(colour, sky, fresnel * 0.7);
                    float glint = pow(saturate(dot(n, normalize(view + sun.direction))), 260.0) * near;
                    colour += sun.color * glint * sun.shadowAttenuation * 1.2;
                }
                colour = MixFog(colour, input.positionFog.w);
                return half4(colour, falls > 0.5 ? veil : input.colour.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
