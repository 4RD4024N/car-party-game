// steel boards of the generated maps' bridges (LavaTrackShape's strips and the planks at their sides): riveted plates, each its own shade, scuffed bright along the
// wheels' way, rust creeping in from the gaps, snow left where no wheel goes
// UV0: metres across the bridge and along it, a board every half metre
Shader "CarParty/Lava Deck"
{
    Properties
    {
        [MainColor] _BaseColor ("Steel", Color) = (0.36, 0.38, 0.41, 1)
        _RustColor ("Rust", Color) = (0.3, 0.115, 0.045, 1)
        _Rust ("How rusty", Range(0, 1)) = 0.5
        _SnowColor ("Snow", Color) = (0.86, 0.92, 0.98, 1)
        _Snow ("How much snow", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _RustColor, _SnowColor;
            float _Rust, _Snow;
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
                float2 metres : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 normalFog : TEXCOORD1;
                float2 metres : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalFog = float4(TransformObjectToWorldNormal(input.normalOS), ComputeFogFactor(o.positionCS.z));
                o.metres = input.metres;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS, n = normalize(input.normalFog.xyz), view = GetWorldSpaceNormalizeViewDir(p);
                float2 m = input.metres, span = fwidth(m);
                half level = smoothstep(0.5, 0.8, n.y);
                float board = floor(m.y * 2.0 + 0.001), on = m.y - board * 0.5;
                float2 own = CalderaHash2(CalderaCell(float2(board, 5.0)));
                half fineX = saturate(1.4 - span.x * 6.0), fineY = saturate(1.4 - span.y * 6.0), fine = fineX * fineY;
                // from its edges in, m; the gap is the last twentieth
                float edge = min(on, 0.45 - on);

                half3 albedo = _BaseColor.rgb * lerp(1.0, 0.8 + 0.4 * own.x, level * fineY);
                half worn = CalderaNoise(p.xz * 0.6) * 0.6 + CalderaNoise(p.xz * 2.3 + 11.0) * 0.4;
                albedo *= 0.86 + 0.28 * worn;

                // where the wheels go it is rubbed bright, in fine lines their way
                half wheels = (exp(-pow((abs(m.x) - 1.0) * 1.7, 2.0)) * 0.8 + 0.2) * level;
                half lines = smoothstep(0.6, 0.85, CalderaNoise(float2(m.x * 24.0, m.y * 0.7 + own.y * 3.0))) * fineX;
                albedo += _BaseColor.rgb * lines * wheels * 0.55;

                // rust out of the gaps and off the sides, in patches
                half patchy = CalderaNoise(p.xz * 1.1 + p.y + 31.0) * 0.6 + CalderaNoise(p.xz * 4.7 + 7.0) * 0.4;
                half near = lerp(0.35, exp(-max(edge, 0.0) * 14.0), level * fineY);
                half rust = smoothstep(0.62, 0.82, patchy * 0.75 + near * 0.4 - wheels * 0.16 + (_Rust - 0.5) * 0.5) * 0.85;
                albedo = lerp(albedo, _RustColor.rgb * (0.7 + 0.6 * patchy), rust);

                // rivets in two rows a board: a lit side, a dark one, and a ring of rust
                float2 rivet = float2(frac(m.x / 0.55 + 0.5) - 0.5, 0.0) * 0.55;
                rivet.y = abs(on - 0.225) - 0.165;
                float r = length(rivet);
                half head = (1.0 - smoothstep(0.022, 0.03 + span.x, r)) * fine * level;
                albedo *= 1.0 - 0.45 * (1.0 - smoothstep(0.03, 0.05, r)) * fine * level * (1.0 - head);
                albedo += head * 0.12 * (0.5 + rivet.x * 20.0);

                // snow drifted to the sides and lying in the lee of the ribs
                half drift = CalderaNoise(p.xz * 0.45 + 3.0) * 0.55 + CalderaNoise(p.xz * 1.9 + 50.0) * 0.45;
                half snow = _Snow * level * smoothstep(0.5, 0.62, drift + smoothstep(1.3, 3.2, abs(m.x)) * 0.32 - wheels * 0.3);
                albedo = lerp(albedo, _SnowColor.rgb, snow);

                half smooth = lerp(lerp(0.38 + 0.18 * lines * wheels, 0.1, rust), 0.12, snow), occlusion = lerp(1.0, smoothstep(-0.02, 0.05, edge) * 0.4 + 0.6, level * fineY);
                half3 glow = 0;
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
                surface.metallic = 0.25 * (1.0 - rust) * (1.0 - snow);
                surface.smoothness = smooth;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = occlusion;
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
