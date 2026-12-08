// A line between two cars (the combat race's tethers; LineRenderers facing the camera, V across the line).
// _Energy 0: a braided steel cable (the grapnel's). U runs in metres (texture mode Tile): round across its width, strands
// wound along it, lit by the day, a line of light down it where the sun catches. Solid, drawn over what is behind it.
// _Energy 1: a hose of light (the boost thief's). U runs 0..1 along it (Stretch): a white wire in a sheath of the line's
// colour, lumps of what it is stealing running down it from the far end to the near, thin at both ends. Adds light.
Shader "CarParty/Fx Tether"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.62, 0.64, 0.68, 1)
        _Energy ("Hose of light", Range(0, 1)) = 0
        _Twists ("Strand turns per metre", Float) = 9
        _Pulses ("Lumps along the hose", Float) = 5
        _Speed ("Lump speed (lengths per second)", Float) = 1.6
        [HideInInspector] _DstBlend ("Dst blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_DstBlend], Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Energy, _Twists, _Pulses, _Speed, _DstBlend;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                half4 lightFog : TEXCOORD2;  // rgb: daylight (never over 1), a: fog
                half3 sun : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = input.uv;
                o.color = input.color;
                half3 sky = max(SampleSH(half3(0.0, 1.0, 0.0)), 0.0);
                half3 sunLight = _MainLightColor.rgb * saturate(_MainLightPosition.y * 2.0 + 0.2);
                half3 light = sky + sunLight;
                half scale = 1.0 / max(1.0, max(light.r, max(light.g, light.b)));
                o.lightFog = half4(light * scale, ComputeFogFactor(p.positionCS.z));
                o.sun = sunLight * scale;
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
                float across = i.uv.y * 2.0 - 1.0;
                float side = abs(across);
                float px = max(fwidth(side), 1e-4);

                if (_Energy > 0.5)
                {
                    float u = i.uv.x;
                    // lumps running from the far end to the near, the hose swelling where one is
                    float lump = pow(0.5 + 0.5 * sin((u * _Pulses + _Time.y * _Speed * _Pulses) * 6.2832), 3.0);
                    float writhe = (Noise(float2(u * 9.0 - _Time.y * 3.0, _Time.y * 1.7)) - 0.5) * 0.5;
                    float d = abs(across + writhe * (1.0 - lump * 0.5));
                    float wide = 0.34 + 0.4 * lump;
                    half sheath = exp(-pow(d / wide, 2.0) * 3.0) * (1.0 - smoothstep(0.75, 1.0, side));
                    half wire = exp(-pow(d / 0.11, 2.0));
                    half ends = saturate(sin(saturate(u) * 3.1416) * 3.0);
                    half3 tint = i.color.rgb * _Color.rgb;
                    half3 rgb = tint * sheath * (0.55 + 1.5 * lump) + half3(1.0, 1.0, 1.0) * wire * (0.6 + 0.8 * lump) * max(tint.r, max(tint.g, tint.b));
                    rgb *= saturate(ComputeFogIntensity(i.lightFog.a));
                    return half4(rgb, ends * i.color.a * _Color.a);
                }

                // the cable: a round bar seen from the side, strands wound round it
                float round01 = sqrt(saturate(1.0 - across * across));
                float turn = asin(clamp(across, -1.0, 1.0)) / 3.1416;
                float strand = 0.5 + 0.5 * sin((i.uv.x * _Twists + turn * 3.0) * 6.2832);
                half groove = lerp(0.42, 1.0, smoothstep(0.08, 0.5, strand));
                half3 steel = _Color.rgb * i.color.rgb;
                half3 rgb = steel * groove * (0.3 + 0.7 * round01) * i.lightFog.rgb;
                // the sun down its length, on the strands' backs
                rgb += i.sun * exp(-pow((across + 0.32) * 4.5, 2.0)) * strand * 0.7;
                rgb = MixFog(rgb, i.lightFog.a);
                half alpha = (1.0 - smoothstep(1.0 - px * 1.5, 1.0, side)) * i.color.a * _Color.a;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
