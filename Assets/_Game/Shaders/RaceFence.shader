// wire mesh of the catch fences: diamonds and heavier cables worked out per pixel, each as wide as it covers of that pixel, so the
// fence is crisp wire near and a faint even veil far off, never a sparkle or a stray saw-tooth. Blended, no texture.
// UV0: metres along and up
Shader "CarParty/Race Fence"
{
    Properties
    {
        _BaseColor ("Wire", Color) = (0.62, 0.65, 0.68, 1)
        _Cell ("Diamond (m)", Range(0.04, 0.4)) = 0.13
        _Wire ("Wire (m)", Range(0.002, 0.03)) = 0.007
        _CableEvery ("Cables every (m), 0 none", Range(0, 2)) = 0.8
        _Cable ("Cable (m)", Range(0.005, 0.05)) = 0.022
        _Veil ("Far strength", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, Zero One

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Cell, _Wire, _CableEvery, _Cable, _Veil;
            CBUFFER_END
            #include "RaceShared.hlsl"

            // share of a pixel that lines `wide` thick, one every whole number of x, cover (x and wide in periods)
            float Lines(float x, float wide)
            {
                float w = max(fwidth(x), 1e-4);
                float d = abs(frac(x) - 0.5);
                float share = saturate((wide * 0.5 - d) / w + 0.5) * min(1.0, wide / w);
                return lerp(share, wide, saturate(w * 1.6 - 0.4));
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float2 m = input.uv.xy;
                float2 d = float2(m.x + m.y, m.x - m.y) / _Cell;
                float wide = _Wire / _Cell * 1.41;
                float a = Lines(d.x, wide), b = Lines(d.y, wide);
                float net = a + b - a * b;
                float cable = _CableEvery > 0.01 ? Lines(m.y / _CableEvery + 0.45, _Cable / _CableEvery) : 0.0;
                float cover = saturate(net + cable - net * cable);
                float3 n = normalize(input.normalWS);
                Light sun = GetMainLight();
                half3 light = SampleSH(half3(0, 1, 0)) + sun.color * (0.25 + 0.4 * abs(dot(n, sun.direction)));
                half3 colour = _BaseColor.rgb * light * lerp(0.8, 1.05, cable);
                colour = MixFog(colour, input.pivotFog.w);
                float away = distance(_WorldSpaceCameraPos, input.positionWS);
                return half4(colour, cover * _BaseColor.a * lerp(1.0, _Veil, saturate(away / 60.0)));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
