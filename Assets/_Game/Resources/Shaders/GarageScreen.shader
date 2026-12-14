// A screen in the menu garage (monitor, tablet, trophy shelf display). _MainTex is the UI page GameUI renders into a
// RenderTexture; without one (_On 0) the screen sits on standby, dark with a faint glow. A soft vignette towards the
// frame, and the room's reflection probe laid over it thinly like glass, stronger at grazing angles.
Shader "CarParty/Garage Screen"
{
    Properties
    {
        _MainTex ("Page", 2D) = "black" {}
        _On ("On", Range(0, 1)) = 0
        _Brightness ("Brightness", Float) = 1
        _Standby ("Standby colour", Color) = (0.035, 0.06, 0.09, 1)
        _Vignette ("Vignette", Range(0, 1)) = 0.3
        _Glass ("Glass reflection", Range(0, 1)) = 0.1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Standby;
                float _On, _Brightness, _Vignette, _Glass;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                half3 page = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb * _Brightness;
                float2 d = uv - 0.5;
                // standby: a dim panel, a touch lighter in the middle
                half3 standby = _Standby.rgb * (1.15 - dot(d, d) * 1.6);
                half3 colour = lerp(standby, page, saturate(_On));

                float edge = dot(d * 2.0, d * 2.0);
                colour *= 1.0 - _Vignette * smoothstep(0.55, 2.0, edge);

                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float facing = saturate(dot(n, v));
                float fresnel = pow(1.0 - facing, 4.0);
                float3 r = reflect(-v, n);
                half3 env = DecodeHDREnvironment(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, r, 1.5), unity_SpecCube0_HDR);
                colour += env * _Glass * (0.35 + fresnel * 2.0);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }
}
