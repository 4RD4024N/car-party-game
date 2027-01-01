// cloth on a castle's walls and masts (M_KingBanner*): uv.x across it, uv.y from the bar or mast it hangs on to its free end. Woven, its folds worn
// pale, a border and a crown in gold thread; the sun comes through it and the wind lifts its free end
Shader "CarParty/Map Banner"
{
    Properties
    {
        [MainColor] _BaseColor ("Cloth", Color) = (0.63, 0.19, 0.15, 1)
        _Thread ("Thread", Color) = (0.78, 0.6, 0.27, 1)
        _Wind ("Wind (m)", Float) = 0.3
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Thread;
            float _Wind;
        CBUFFER_END

        #include "MapShared.hlsl"

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float4 normalFog : TEXCOORD1;
            float2 uv : TEXCOORD2;
        };

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 n = TransformObjectToWorldNormal(input.normalOS);
            float2 uv = input.uv;
            float at = dot(o.positionWS.xz, float2(0.7, 0.9)), t = _Time.y;
            float wave = sin(t * 2.3 + at - uv.y * 5.0) * 0.6 + sin(t * 3.9 + at * 1.7 - uv.y * 8.0 + uv.x * 2.0) * 0.4;
            o.positionWS += n * wave * uv.y * _Wind;
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalFog = float4(n, ComputeFogFactor(o.positionCS.z));
            o.uv = uv;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            // a crown on its band, in the cloth's own coordinates
            float Crown(float2 p)
            {
                float body = step(abs(p.x), 0.27) * step(0.0, p.y) * step(p.y, 0.09 + 0.09 * abs(frac(p.x / 0.27) * 2.0 - 1.0) + 0.02);
                float band = step(abs(p.x), 0.27) * step(-0.045, p.y) * step(p.y, -0.018);
                return max(body, band);
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 across = cross(normalize(ddx(i.positionWS) + 1e-5), normalize(ddy(i.positionWS) + 1e-5));
                float3 n = normalize(across);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                if (dot(n, view) < 0.0) n = -n;
                float2 uv = i.uv;
                float pixel = max(fwidth(uv.x), fwidth(uv.y));
                half close = saturate(1.3 - pixel * 60.0);
                float worn = MapFbm(uv * float2(5.0, 9.0) + floor(i.positionWS.x * 0.2));
                half3 colour = _BaseColor.rgb * (0.72 + 0.5 * worn);
                float edge = min(uv.x, 1.0 - uv.x);
                half thread = step(0.07, edge) * step(edge, 0.12);
                thread = max(thread, Crown(float2(uv.x - 0.5, 0.42 - uv.y)));
                colour = lerp(colour, _Thread.rgb * (0.75 + 0.4 * worn), thread * 0.9);
                // weave, and the hem gone grey
                float2 weave = abs(frac(uv * float2(60.0, 130.0)) - 0.5);
                colour *= 1.0 - 0.3 * close * smoothstep(0.25, 0.5, max(weave.x, weave.y));
                colour = lerp(colour, half3(0.16, 0.14, 0.12), 0.55 * smoothstep(0.75, 1.0, uv.y + (worn - 0.5) * 0.5));
                float fold = sin(uv.x * 19.0 + worn * 4.0);
                colour *= 0.9 + 0.14 * fold;

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half lit = dot(n, sun.direction);
                half through = saturate(-lit) * 0.45 + saturate(lit) + 0.05;
                half3 light = sun.color * sun.shadowAttenuation * through + SampleSH(n);
                return half4(MixFog(colour * light, i.normalFog.w), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Depth"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "Normals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(Varyings input) : SV_Target { return half4(normalize(input.normalFog.xyz), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
