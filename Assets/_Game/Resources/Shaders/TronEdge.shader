// TRON's deadly edge (four or six straight walls; a map may bring its own): a wall of light, bright where it meets the floor and fading
// up, a grid of thin lines, light running along it and pulses rising; while it closes it turns red, runs faster and flickers.
// Drawn in world metres, so it keeps its look while the walls are scaled in. Added light, two-sided, no depth write.
Shader "CarParty/Tron Edge"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0, 1, 1, 1)
        _Warn ("Closing (0..1, red pulse)", Range(0, 1)) = 0
        _BaseY ("Floor height (world)", Float) = 0
        _Height ("Wall height (m)", Float) = 2
        _Glow ("Glow", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Warn, _BaseY, _Height, _Glow;
            CBUFFER_END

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
                float fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // a thin line every `every` metres, the same width on screen however far
            float Lines(float x, float every, float width)
            {
                float d = abs(frac(x / every + 0.5) - 0.5) * every;
                float w = max(fwidth(x) * width, 1e-4);
                return 1 - smoothstep(0, w, d);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float t = _Time.y;
                float warn = saturate(_Warn);
                half3 tint = lerp(_Color.rgb, half3(1, 0.22, 0.16), warn);

                // the top of the wall: one bright strip
                if (abs(n.y) > 0.5) return half4(MixFogColor(tint * _Glow * 1.5, half3(0, 0, 0), input.fog), 1);

                // metres along the wall and up it
                float along = dot(p.xz, normalize(float2(-n.z, n.x)));
                float h = saturate((p.y - _BaseY) / max(_Height, 0.01));

                // body: strongest low down, gone at the top
                float body = pow(1 - h, 1.6) * 0.32;
                // where it meets the floor, and its top lip
                float seam = exp(-h * 22) * 1.6 + exp(-(1 - h) * 40) * 0.6;
                // grid
                float grid = max(Lines(along, 2, 1.2), Lines(p.y - _BaseY, 0.5, 1.2)) * (0.35 + 0.65 * (1 - h)) * 0.45;
                // light running along it, faster when it closes
                float speed = lerp(5, 14, warn);
                float run = pow(saturate(sin(along * 0.35 - t * speed * 0.35) * 0.5 + 0.5), 10) * (1 - h) * 0.9;
                // pulses rising up the wall
                float rise = frac(h * 1.6 - t * lerp(0.5, 1.4, warn) + floor(along / 2) * 0.13);
                float pulse = smoothstep(0.86, 0.97, rise) * (1 - smoothstep(0.97, 1, rise)) * (1 - h) * 0.7;

                float light = body + seam + grid + run + pulse;
                // closing: a hard flicker on top of the red
                light *= 1 + warn * (0.35 * sin(t * 19) + 0.25 * sin(t * 7.3));
                half3 colour = tint * light * _Glow;
                half alpha = saturate(light);
                // added light: fog takes it away rather than painting the fog colour on
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
