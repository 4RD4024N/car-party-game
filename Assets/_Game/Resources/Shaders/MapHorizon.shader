// far land round a map (Fx.MapLook): flat silhouettes in the air's colour, the vertex colour per ridge, fading into
// _HorizonFog towards their foot so they rise out of the haze. Unlit, no shadows, drawn right after the opaque world
Shader "Hidden/CarParty/Map Horizon"
{
    Properties
    {
        _HorizonFog ("Haze at the foot", Color) = (0.8, 0.85, 0.9, 1)
        _FootHeight ("Haze reaches (m above the foot)", Float) = 60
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

            CBUFFER_START(UnityPerMaterial)
                float4 _HorizonFog;
                float _FootHeight;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float height : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.height = input.positionOS.y;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float foot = 1.0 - saturate(input.height / max(_FootHeight, 1.0));
                return half4(lerp(input.color.rgb, _HorizonFog.rgb, foot * foot), 1);
            }
            ENDHLSL
        }
    }
}
