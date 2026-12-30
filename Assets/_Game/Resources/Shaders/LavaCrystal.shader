// the cavern's crystals (Lava_Cyan, Lava_Magenta): clear stone with light at its root. Faces inside it show through the outer ones and turn over as the camera
// goes by, edges and tips catch the light, and a slow beat goes from one cluster to the next
Shader "CarParty/Lava Crystal"
{
    Properties
    {
        [MainColor] _BaseColor ("Its colour", Color) = (0.16, 0.72, 0.88, 1)
        _Deep ("Its shade", Color) = (0.01, 0.12, 0.3, 1)
        [HDR] _Light ("Its light", Color) = (0.1, 0.75, 1.1, 1)
        _Facet ("Faces inside (m)", Float) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Deep, _Light;
            float _Facet;
        CBUFFER_END

        #define CALDERA_DEPTH_PASSES
        #include "TronCalderaShared.hlsl"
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 normalFog : TEXCOORD1;
                half4 color : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalFog = float4(TransformObjectToWorldNormal(input.normalOS), ComputeFogFactor(o.positionCS.z));
                o.color = input.color;
                return o;
            }

            // which of the stone's inner faces a ray ends on, and how it lies to it: cut by three slanting sets of planes
            half2 Inside(float3 at, float3 way, float size)
            {
                const float3 cuts[3] = { float3(0.86, 0.31, 0.41), float3(-0.45, 0.35, 0.82), float3(0.17, 0.9, -0.4) };
                float nearest = 1e3;
                float2 key = 0;
                half lies = 0;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float d = dot(at, cuts[i]) / size, v = dot(way, cuts[i]);
                    float next = v > 0.0 ? ceil(d) - d : d - floor(d);
                    float far = next / max(abs(v), 0.05);
                    if (far < nearest) { nearest = far; key = float2(floor(d) + i * 37.0, i * 11.0); lies = abs(v); }
                }
                return half2(CalderaHash(key + 100.0), lies * saturate(1.4 - nearest * 0.6));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS, n = normalize(input.normalFog.xyz), view = GetWorldSpaceNormalizeViewDir(p);
                float3 bent = refract(-view, n, 0.66);
                half2 first = Inside(p, bent, _Facet), second = Inside(p + bent * _Facet * 1.7 + 3.0, bent.zxy, _Facet * 1.6);
                float3 span = fwidth(p);
                half close = saturate(1.5 - max(span.x, max(span.y, span.z)) * 3.0 / _Facet);
                half cut = lerp(0.42, first.x * 0.6 + second.x * first.y * 0.6, close);

                half beat = 0.82 + 0.18 * sin(_Time.y * 0.9 + dot(floor(p * 0.125), float3(1.7, 0.6, 2.3)));
                half edge = pow(1.0 - saturate(dot(view, n)), 3.0);
                half3 albedo = lerp(_Deep.rgb, _BaseColor.rgb, 0.15 + 0.75 * cut);
                half3 glow = _Light.rgb * beat * (0.2 + 0.95 * cut * cut + 0.45 * edge);
                // one inner face in a few throws the light straight back
                glow += lerp(_Light.rgb, half3(1, 1, 1), 0.55) * smoothstep(0.86, 0.96, first.x) * smoothstep(0.45, 0.9, first.y) * 0.9 * close;
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = 0.82;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = glow;
                half4 colour = UniversalFragmentPBR(inputData, surface);
                colour.rgb = MixFog(colour.rgb, input.normalFog.w);
                return half4(colour.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex CalderaShadowVert
            #pragma fragment CalderaShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
