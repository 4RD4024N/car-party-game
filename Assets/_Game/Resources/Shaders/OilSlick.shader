// An oil slick lying on the ground (the combat race's oil, the chaos drone's): black and deep in the middle, thin and brown
// at a ragged rim, mirroring the sky and the sun's glint, with the rainbow film oil has where it is thin. The film drifts
// slowly; rings run out from the middle when a car spins on it (_Wave.x). Drawn in the world round _Slick (Fx.OilSlick
// sets both per slick), so any flat mesh will do: the model's blot or a plain disc.
Shader "CarParty/Oil Slick"
{
    Properties
    {
        _Color ("Oil (a: cover)", Color) = (0.02, 0.018, 0.03, 0.94)
        _ThinColor ("Thin rim (a: cover)", Color) = (0.11, 0.075, 0.04, 0.5)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.94
        _Sheen ("Rainbow film", Range(0, 2)) = 0.9
        _Swell ("Surface swell", Range(0, 0.3)) = 0.07
        _Flow ("Drift speed", Float) = 0.05
        _Slick ("Centre (world), radius", Vector) = (0, 0, 0, 4.5)
        _Wave ("Seconds since a spin (below 0: none), seed", Vector) = (-1, 0, 0, 0)
    }
    SubShader
    {
        // before the particles: smoke and spray always draw over it
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            // transparent: the shadow comes from the shadow map, never the screen-space one
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _ThinColor;
                float4 _Slick, _Wave;
                half _Smoothness, _Sheen, _Swell;
                float _Flow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionWS : TEXCOORD0;  // w: fog
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1.0, 0.0)), f.x),
                    lerp(Hash(cell + float2(0.0, 1.0)), Hash(cell + float2(1.0, 1.0)), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 positionWS = i.positionWS.xyz;
                // place on the slick: 0 at its middle, 1 at its radius
                float2 p = (positionWS.xz - _Slick.xz) / max(_Slick.w, 0.01);
                float r = length(p);
                float seed = _Wave.y * 17.0;

                // the film: two layers sliding over each other, each bending the other
                float time = _Time.y * _Flow;
                float2 q = p * 2.2 + seed;
                float2 bend = float2(Noise(q + time), Noise(q + 5.2 - time));
                float film = Noise(q * 1.6 + bend * 1.4);
                float fine = Noise(q * 5.0 - bend * 2.0);

                // ragged rim, deep in the middle
                float rim = 0.82 + 0.16 * Noise(p * 3.0 + seed + 9.1) - 0.05 * fine;
                float body = 1.0 - smoothstep(rim - 0.1, rim, r);
                float depth = saturate((rim - r) / 0.35) * (0.75 + 0.25 * film);

                // a spin sends rings out from the middle, dying as they go
                float height = film * 0.7 + fine * 0.2;
                if (_Wave.x >= 0.0)
                {
                    float front = _Wave.x * 1.6;
                    float off = r - front;
                    height += sin(off * 40.0) * exp(-off * off * 36.0) * exp(-_Wave.x * 3.0) * 1.5;
                }

                // the swell's slope from how the height changes across the screen: tilts the mirror, nothing more
                float3 posDx = ddx(positionWS), posDy = ddy(positionWS);
                float3 slope = posDx * (ddx(height) / max(dot(posDx, posDx), 1e-12)) + posDy * (ddy(height) / max(dot(posDy, posDy), 1e-12));
                slope *= _Slick.w * _Swell;
                slope /= max(1.0, length(slope) * 2.0);
                float3 flat = normalize(i.normalWS);
                float3 n = normalize(flat - slope);
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
                float ndv = saturate(dot(n, view));

                Light sun = GetMainLight();
                half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(positionWS));
                shadow = lerp(shadow, half(1.0), GetMainLightShadowFade(positionWS));

                // oil itself: nearly black, a brown stain where it is thin
                half3 oil = lerp(_ThinColor.rgb, _Color.rgb, depth);
                half3 rgb = oil * (max(SampleSH(n), 0.0) + sun.color * shadow * saturate(dot(n, sun.direction)));

                // the rainbow: colour turns with the film's thickness and the angle it is seen at; strongest where the oil is thin
                float phase = film * 2.4 + fine * 0.5 + (1.0 - ndv) * 1.6 + seed;
                half3 rainbow = 0.5 + 0.5 * cos(6.2832 * (phase + float3(0.0, 0.33, 0.67)));
                half sheen = saturate(_Sheen * (0.3 + 0.7 * (1.0 - depth)));

                // the mirror: sky and surroundings, more at a low angle; the film lifts and colours it
                half fresnel = 0.04 + 0.96 * pow(1.0 - ndv, 5.0);
                fresnel = lerp(fresnel, max(fresnel, half(0.22)), sheen);
                half3 sky = GlossyEnvironmentReflection(reflect(-view, n), positionWS, 1.0 - _Smoothness, half(1.0), GetNormalizedScreenSpaceUV(i.positionCS));
                half3 filmTint = lerp(half3(1.0, 1.0, 1.0), rainbow * 1.5, sheen * 0.8);
                rgb = rgb * (1.0 - fresnel) + sky * fresnel * filmTint;
                // nothing brighter than a bright wall; the sun's glint is added after, it is meant to bloom
                half peak = max(rgb.r, max(rgb.g, rgb.b));
                rgb *= 1.0 / (1.0 + max(peak - 1.0, 0.0) * 0.6);

                float3 halfway = normalize(view + sun.direction);
                half glint = pow(saturate(dot(n, halfway)), 700.0) * 5.0 + pow(saturate(dot(n, halfway)), 60.0) * 0.25;
                rgb += sun.color * shadow * glint * lerp(half3(1.0, 1.0, 1.0), rainbow * 1.4, sheen * 0.5);

                half alpha = body * lerp(_ThinColor.a, _Color.a, depth);
                // a reflection shows even on the thinnest film
                alpha = saturate(alpha + body * (fresnel * 0.5 + glint));
                rgb = MixFog(rgb, i.positionWS.w);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
