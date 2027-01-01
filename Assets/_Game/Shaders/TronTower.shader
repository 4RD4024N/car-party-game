// the houses round the light trails' city arenas: windows counted off in world metres, so a plain box is a building. Lit and dark rooms,
// blinds, storey bands, glass that takes the sky, and the street's coloured light climbing the lowest storeys. Far off it settles into an even glow.
Shader "CarParty/Tron Tower"
{
    Properties
    {
        _BaseColor ("Wall", Color) = (0.16, 0.17, 0.2, 1)
        _Glass ("Glass", Color) = (0.05, 0.08, 0.12, 1)
        _Bay ("Bay, storey (m), window share of both", Vector) = (3.4, 3.6, 0.72, 0.6)
        _Lit ("Rooms lit", Range(0, 1)) = 0.4
        _Glow ("Window light", Float) = 1.1
        _Warm ("Warm rooms", Color) = (1, 0.7, 0.4, 1)
        _Cool ("Cool rooms", Color) = (0.6, 0.85, 1, 1)
        [HDR] _Street ("Street light on the wall", Color) = (0.5, 0.15, 0.45, 1)
        _StreetHigh ("It climbs (m)", Float) = 11
        _Foot ("Street lies at (m from the floor)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Glass, _Warm, _Cool, _Street;
            float4 _Bay;
            float _Lit, _Glow, _StreetHigh, _Foot;
        CBUFFER_END
        #define CARPARTY_MAP_DEPTH_PASSES
        #include "Assets/_Game/Shaders/MapShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            float4 _TronMiddle;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 place : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.place = float4(p - _TronMiddle.xyz, ComputeFogFactor(o.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.place.xyz, n = normalize(input.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(p + _TronMiddle.xyz);
                Light sun = GetMainLight();
                half3 light = SampleSH(n) + sun.color * saturate(dot(n, sun.direction));
                half3 colour;
                if (abs(n.y) > 0.5)
                {
                    float grime = MapFbm(p.xz * 0.3);
                    colour = _BaseColor.rgb * (0.35 + 0.35 * grime) * light;
                }
                else
                {
                    float2 side = normalize(float2(n.z, -n.x));
                    float2 at = float2(dot(p.xz, side), p.y - _Foot);
                    float wallId = floor(dot(p.xz, normalize(n.xz)) * 0.37 + 0.5) + n.x * 5.0;
                    float2 q = at / _Bay.xy;
                    float2 cell = floor(q), f = frac(q);
                    float2 pixel = max(fwidth(q), 1e-4);
                    float far = saturate(max(pixel.x, pixel.y) * 1.6 - 0.35);
                    float2 m = abs(f - float2(0.5, 0.54)) - _Bay.zw * 0.5;
                    float2 in2 = saturate(0.5 - m / pixel);
                    float window = lerp(in2.x * in2.y, _Bay.z * _Bay.w, far);
                    float bar = saturate(0.5 - (abs(f.x - 0.5) * _Bay.x - 0.05) / (pixel.x * _Bay.x)) * (1.0 - far);

                    float2 h = MapHash22(cell + wallId * 7.7);
                    float storey = MapHash21(float2(cell.y, wallId + 31.0));
                    // whole storeys work late, others are dark; a room keeps its light, a few switch now and then
                    float change = MapHash21(cell + floor(_Time.y * 0.05 + h.y * 9.0) * 1.7 + wallId);
                    float on = step(1.0 - _Lit * (0.35 + 1.3 * storey), lerp(h.x, change, 0.12));
                    on = lerp(on, _Lit * 0.8, far);
                    half3 tint = lerp(_Warm.rgb, _Cool.rgb, smoothstep(0.45, 0.75, lerp(h.y, 0.5, far) * 0.6 + storey * 0.4));
                    // inside: bright by the ceiling, the back wall, a blind part way down
                    float up = saturate((f.y - 0.54) / _Bay.w + 0.5);
                    float blind = step(1.0 - frac(h.x * 13.0) * 0.55, up) * step(0.5, frac(h.y * 7.0));
                    half3 room = tint * (_Glow * (0.35 + 0.65 * up * up) * (1.0 - 0.55 * blind) * (0.6 + 0.8 * frac(h.x * 31.0)));
                    room *= 1.0 - 0.6 * smoothstep(0.55, 0.45, up) * step(0.4, frac(h.y * 23.0)) * step(abs(f.x - 0.3 - 0.4 * h.x), 0.12);

                    float band = saturate(0.5 - (abs(f.y - 0.06) - 0.05) / pixel.y) * (1.0 - far);
                    half3 wall = _BaseColor.rgb * (0.8 + 0.35 * MapFbm(at * float2(0.6, 0.12))) * (1.0 + 0.35 * band);
                    half fresnel = 0.08 + 0.92 * pow(1.0 - saturate(dot(n, view)), 4.0);
                    half3 sky = SampleSH(reflect(-view, n)) * 1.3;
                    half3 glass = _Glass.rgb * light + sky * fresnel + room * on;
                    half3 street = _Street.rgb * exp(-max(at.y, 0.0) / _StreetHigh);
                    colour = lerp(wall * (light + street * 3.0), glass + street * 0.06, window * (1.0 - bar * 0.8));
                }
                colour = MixFog(colour, input.place.w);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
