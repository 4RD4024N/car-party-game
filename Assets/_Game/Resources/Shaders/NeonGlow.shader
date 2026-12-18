// underglow pool on the ground (Cars.NeonUnderglow). The light comes from the tube rectangle: brightest in a band right under the
// tubes, still lit under the car, falling off exponentially outside it. One pass lights the ground (multiplies what is there, so
// asphalt takes the colour like a lamp would, instead of a flat sticker), a weaker additive pass keeps it visible on dark ground.
Shader "Hidden/CarParty/Neon Glow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.2, 0.6, 1)
        _Fade ("Fade", Float) = 1
        _Size ("Quad size (m)", Vector) = (4, 6.5, 0, 0)
        _Rect ("Tube rectangle half size (m)", Vector) = (0.8, 1.9, 0, 0)
        _Reach ("Falloff outside (m)", Float) = 0.45
        _Light ("Lighting strength", Float) = 2.2
        _Glow ("Additive strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Fade;
            float4 _Size;
            float4 _Rect;
            float _Reach;
            float _Light;
            float _Glow;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            o.uv = input.uv;
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }

        // how much light reaches this point of the ground, 0..~1.5
        float Intensity(float2 uv)
        {
            float2 p = (uv - 0.5) * _Size.xy;
            float2 q = abs(p) - _Rect.xy;
            // signed distance to the tube rectangle, negative under the car
            float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
            float reach = max(_Reach, 0.05);
            float outside = exp(-max(d, 0.0) / reach);
            float inside = lerp(0.6, 1.0, exp(min(d, 0.0) / 0.35));
            float i = d > 0.0 ? outside : inside;
            // hot band right under the tubes
            i += 0.55 * exp(-abs(d) / 0.12);
            // reaches nothing at the quad's border
            float2 edge = _Size.xy * 0.5 - abs(p);
            i *= smoothstep(0.0, reach, min(edge.x, edge.y));
            return i * saturate(_Fade);
        }
        ENDHLSL

        Pass
        {
            Name "NeonLight"
            Tags { "LightMode" = "UniversalForward" }
            // dst * (1 + src): lights the ground with its own albedo
            Blend DstColor One
            ZWrite Off
            // lies on the ground: pulled forward so it wins over it
            Offset -2, -2
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Varyings input) : SV_Target
            {
                half3 colour = _Color.rgb * (Intensity(input.uv) * _Light);
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "NeonGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            Offset -2, -2
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Varyings input) : SV_Target
            {
                half3 colour = _Color.rgb * (Intensity(input.uv) * _Glow);
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
