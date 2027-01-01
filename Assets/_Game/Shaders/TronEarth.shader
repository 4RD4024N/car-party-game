// the world under the Orbit arena, a ball painted by direction: seas, lands and weather by day, cities by night, the dusk line between them
// and the air standing bright along the limb where the sun comes up
Shader "CarParty/Tron Earth"
{
    Properties
    {
        _Sea ("Sea", Color) = (0.012, 0.05, 0.13, 1)
        _Shelf ("Shallows", Color) = (0.03, 0.17, 0.26, 1)
        _Green ("Green land", Color) = (0.06, 0.12, 0.045, 1)
        _Dry ("Dry land", Color) = (0.3, 0.2, 0.11, 1)
        _Cloud ("Cloud", Color) = (0.85, 0.88, 0.95, 1)
        _Air ("Air", Color) = (0.22, 0.5, 1, 1)
        _Dusk ("Air at dusk", Color) = (1, 0.5, 0.26, 1)
        _City ("City lights", Color) = (1, 0.62, 0.25, 1)
        _Lands ("Continents across", Float) = 3.4
        _Brightness ("Brightness", Float) = 1.2
        [Toggle] _Halo ("The air outside the ball", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Added to", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _HaloShare ("Ball's radius over the halo's", Float) = 0.97
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One [_Dst]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _HALO_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Sea, _Shelf, _Green, _Dry, _Cloud, _Air, _Dusk, _City;
                float _Lands, _Brightness, _HaloShare, _Halo, _Dst, _Cull;
            CBUFFER_END
            #include "Assets/_Game/Resources/Shaders/TronOrbit.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            float Fbm(float3 p, int octaves)
            {
                float v = 0.0, a = 0.5, sum = 0.0;
                for (int i = 0; i < octaves; i++)
                {
                    v += a * OrbitNoise3(p);
                    sum += a;
                    p = p.zxy * 2.07 + 11.3;
                    a *= 0.5;
                }
                return v / sum;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 sun = GetMainLight().direction;
                float day = dot(n, sun);
                float low = exp(-day * day * 26.0);
                half3 air = lerp(_Air.rgb, _Dusk.rgb, saturate(low * 1.1)) * smoothstep(-0.28, 0.12, day);
                // looking along the limb at the sun: the air blazes
                float toward = pow(saturate(dot(-v, sun)), 8.0);
                #if defined(_HALO_ON)
                    // the ball behind hides the middle; the rim of the shell fades to nothing
                    float nv = saturate(dot(-n, v));
                    float inner = sqrt(1.0 - _HaloShare * _HaloShare);
                    float fade = saturate(nv / inner);
                    return half4(air * pow(fade, 3.2) * (0.9 + 4.0 * toward) * _Brightness, 1);
                #else
                    float nv = saturate(dot(n, v));
                    float3 q = n * _Lands + 2.3;
                    float3 warp = float3(OrbitNoise3(q * 1.9 + 5.0), OrbitNoise3(q * 1.9 + 13.0), OrbitNoise3(q * 1.9 + 23.0)) - 0.5;
                    float land = Fbm(q + warp * 0.7, 6);
                    float w = max(fwidth(land), 0.002);
                    float dry = smoothstep(0.52 - w, 0.52 + w, land);
                    float rain = OrbitNoise3(q * 1.3 + 41.0);
                    half3 ground = lerp(_Green.rgb, _Dry.rgb, smoothstep(0.4, 0.66, rain + (land - 0.55) * 1.2)) * (0.65 + 0.7 * OrbitNoise3(q * 21.0));
                    half3 sea = lerp(_Sea.rgb, _Shelf.rgb, smoothstep(0.46, 0.52, land));
                    half3 colour = lerp(sea, ground, dry);
                    float3 c = n * 5.0 + float3(_Time.y * 0.0015, 0, 0);
                    float3 bend = float3(OrbitNoise3(c * 0.8 + 3.1), OrbitNoise3(c * 0.8 + 17.7), OrbitNoise3(c * 0.8 + 29.3)) - 0.5;
                    float cloud = smoothstep(0.5, 0.72, Fbm((c + bend * 2.4) * float3(1.0, 1.7, 1.2), 6));
                    float lit = smoothstep(-0.06, 0.45, day);
                    // the sea gives the sun back
                    float glint = pow(saturate(dot(normalize(sun + v), n)), 90.0) * (1.0 - dry) * (1.0 - cloud);
                    half3 light = lerp(_Dusk.rgb * 0.9, half3(1, 0.97, 0.92), smoothstep(0.02, 0.35, day)) * lit;
                    colour = lerp(colour, _Cloud.rgb, cloud) * light * 1.5 + glint * light * 1.8;
                    float night = smoothstep(0.06, -0.1, day);
                    float towns = pow(OrbitNoise3(q.zxy * 95.0 + 7.0) * OrbitNoise3(q * 41.0) * 1.5, 3.0) * smoothstep(0.5, 0.85, OrbitNoise3(q * 7.0 + 3.0)) * dry;
                    colour += _City.rgb * (towns * 2.5 * night * (1.0 - 0.8 * cloud));
                    colour += half3(0.006, 0.012, 0.028) * night * (0.5 + cloud);
                    float limb = pow(1.0 - nv, 3.0);
                    colour = lerp(colour, air * (0.9 + 3.0 * toward), saturate(limb * 0.95));
                    return half4(colour * _Brightness, 1);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
