// far land round a map (Fx.MapLook): faceted mountains lit by the sun, grass at the foot, banded rock, a light cap of snow
// on the highest peaks, fading into _HorizonFog towards their foot and by the air in front (vertex alpha: the further
// rings lighter and a touch bluer), a rim of sunlight on the faces turned edge-on towards the sun. No shadows, drawn right
// after the opaque world. _HorizonFog is the same RenderSettings.fogColor Map Haze lays on top (its colour is set on its
// own material, not a global), and the alpha here is kept light for that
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
                float4 shape : TEXCOORD0;      // x height in the object, y share of the snow reference height, z grain, w sun rim
                float3 normalWS : TEXCOORD1;
            };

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

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = input.color;
                float3 n = normalize(TransformObjectToWorldNormal(input.normalOS));
                o.normalWS = n;
                // broad patches, not grit: these mountains are hundreds of metres away and their faces tens of metres
                // across, so the noise is taken at the corners
                float2 p = input.positionOS.xz + input.positionOS.y * 0.3;
                float grain = Noise(p * 0.012) * 0.65 + Noise(p * 0.045) * 0.35;
                // sun rim: faces seen edge-on catch it where they turn to the sun, or stand against it when looking into it
                // (flat faces, so the corners give the same as every pixel would)
                Light sun = GetMainLight();
                float3 toCam = normalize(_WorldSpaceCameraPos - positionWS);
                float edgeOn = 1.0 - saturate(abs(dot(n, toCam)));
                float intoSun = saturate(dot(-toCam, sun.direction));
                float rim = edgeOn * edgeOn * edgeOn * saturate(dot(n, sun.direction) + 0.6 * intoSun * intoSun);
                o.shape = float4(input.positionOS.y, input.uv.x, grain, rim);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float levelness = saturate(n.y);
                float height = input.shape.x, share = input.shape.y, grain = input.shape.z;

                // rock in soft strata
                float strata = sin(height * 0.16 + grain * 5.0) * 0.5 + 0.5;
                half3 col = _Rock.rgb * (0.86 + 0.22 * grain) * (0.94 + 0.1 * strata);

                // forest over the lower half and on the gentler faces, rock above it
                float green = (1.0 - smoothstep(0.42, 0.62, share + (grain - 0.5) * 0.3)) * smoothstep(0.25, 0.6, levelness);
                col = lerp(col, _Foot.rgb * (0.88 + 0.24 * grain), green * _Foot.a);

                // snow only near the highest tops, holding on the flatter faces, ragged at its edge
                float line_ = _SnowLine + (grain - 0.5) * 0.16 - (levelness - 0.5) * 0.12;
                float snow = smoothstep(line_, line_ + 0.05, share) * smoothstep(0.12, 0.35, levelness);
                col = lerp(col, _Snow.rgb, snow);

                col *= input.color.rgb;

                Light sun = GetMainLight();
                float lambert = saturate(dot(n, sun.direction));
                half3 lit = saturate(col * (_Ambient.rgb + sun.color * lambert * 0.95));
                lit = saturate(lit + sun.color * (col + 0.25) * (input.shape.w * 0.4));

                // the air in front: each ring further out lighter and a touch bluer (aerial perspective), then the haze
                // the foot stands in
                float aerial = input.color.a;
                half3 airFar = saturate(_HorizonFog.rgb * half3(0.93, 0.98, 1.06) + 0.03);
                half3 air = lerp(_HorizonFog.rgb, airFar, saturate(aerial * 3.0));
                lit = lerp(lit, air, saturate(aerial * 1.25));
                float foot = 1.0 - saturate(height / max(_FootHeight, 1.0));
                return half4(lerp(lit, _HorizonFog.rgb, foot * foot), 1);
            }
            ENDHLSL
        }
    }
}
