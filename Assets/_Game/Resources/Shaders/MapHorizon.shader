// far land round a map (Fx.MapLook): faceted mountains lit by the sun, grass at the foot, banded rock, a light cap of snow
// on the highest peaks, fading into _HorizonFog towards their foot and by the air in front (vertex alpha). No shadows,
// drawn right after the opaque world
Shader "Hidden/CarParty/Map Horizon"
{
    Properties
    {
        _HorizonFog ("Haze at the foot", Color) = (0.8, 0.85, 0.9, 1)
        _FootHeight ("Haze reaches (m above the foot)", Float) = 60
        _Rock ("Rock", Color) = (0.47, 0.47, 0.5, 1)
        _Foot ("Grass at the foot (alpha: amount)", Color) = (0.33, 0.47, 0.28, 1)
        _Snow ("Snow", Color) = (0.95, 0.96, 0.98, 1)
        _SnowLine ("Snow line (share of the highest peak)", Float) = 0.74
        _Ambient ("Sky light", Color) = (0.45, 0.5, 0.58, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+450" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _HorizonFog;
                float _FootHeight;
                float4 _Rock;
                float4 _Foot;
                float4 _Snow;
                float _SnowLine;
                float4 _Ambient;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float share : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.positionOS = input.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.share = input.uv.x;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float levelness = saturate(n.y);
                float2 p = input.positionOS.xz + input.positionOS.y * 0.3;
                // broad patches, not grit: these mountains are hundreds of metres away
                float grain = Noise(p * 0.012) * 0.65 + Noise(p * 0.045) * 0.35;

                // rock in soft strata
                float strata = sin(input.positionOS.y * 0.16 + grain * 5.0) * 0.5 + 0.5;
                half3 col = _Rock.rgb * (0.86 + 0.22 * grain) * (0.94 + 0.1 * strata);

                // forest over the lower half and on the gentler faces, rock above it
                float green = (1.0 - smoothstep(0.42, 0.62, input.share + (grain - 0.5) * 0.3)) * smoothstep(0.25, 0.6, levelness);
                col = lerp(col, _Foot.rgb * (0.88 + 0.24 * grain), green * _Foot.a);

                // snow only near the highest tops, holding on the flatter faces, ragged at its edge
                float line_ = _SnowLine + (grain - 0.5) * 0.16 - (levelness - 0.5) * 0.12;
                float snow = smoothstep(line_, line_ + 0.05, input.share) * smoothstep(0.12, 0.35, levelness);
                col = lerp(col, _Snow.rgb, snow);

                col *= input.color.rgb;

                Light sun = GetMainLight();
                float lambert = saturate(dot(n, sun.direction));
                half3 lit = saturate(col * (_Ambient.rgb + sun.color * lambert * 0.95));

                // the air in front, then the haze the foot stands in
                lit = lerp(lit, _HorizonFog.rgb, input.color.a);
                float foot = 1.0 - saturate(input.positionOS.y / max(_FootHeight, 1.0));
                return half4(lerp(lit, _HorizonFog.rgb, foot * foot), 1);
            }
            ENDHLSL
        }
    }
}
