// flat-coloured leaves, needles and fronds (MapPaintUpkeep moves them here from Lit) that lean in the wind: the higher above
// the plant's foot, the further, in slow gusts with a quick flutter on top. Phase from where the plant stands, so a wood
// does not sway in step. Still until Fx.MapLook turns on _MapWind (open skies only), and in the editor
Shader "CarParty/Map Foliage"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0.3, 0.5, 0.2, 1)
        // a far tree is one draw: its trunk (UV3.x = 1, FarTrees) takes this colour; alpha 0: no trunk in the mesh
        _Trunk ("Trunk of a far tree", Color) = (0, 0, 0, 0)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _Sway ("Sway", Range(0, 2)) = 1
        _Backlight ("Light through the leaves", Range(0, 1)) = 0.3
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Trunk;
            float _Metallic, _Smoothness, _Sway, _Backlight, _Cull;
        CBUFFER_END

        float _MapWind;

        // metres of lean at the top of a 9 m tree in a full gust
        #define FOLIAGE_LEAN 0.35

        float3 FoliageSway(float3 positionWS, float3 positionOS)
        {
            float amount = _MapWind * _Sway;
            if (amount <= 0.0) return positionWS;
            float4x4 m = GetObjectToWorldMatrix();
            float3 pivot = m._m03_m13_m23;
            // height over the plant's foot; a mesh batched into world space has its foot far below, so it leans fully
            float h = max(positionOS.y * length(m._m01_m11_m21), 0.0);
            float bend = pow(saturate(h / 9.0), 1.5) * FOLIAGE_LEAN * amount;
            float t = _Time.y;
            float phase = dot(pivot.xz, float2(0.071, 0.053)) + dot(positionWS.xz, float2(0.02, 0.015));
            float gust = 0.55 + 0.45 * sin(t * 0.9 + phase) * sin(t * 0.37 + phase * 1.3);
            float wave = sin(t * 1.7 + phase * 2.1);
            float2 dir = float2(0.8, 0.6);
            positionWS.xz += dir * bend * (gust + wave * 0.2);
            positionWS.y -= bend * 0.12 * gust;
            float flutter = sin(t * 6.3 + dot(positionWS, float3(1.9, 2.7, 1.3))) * 0.025 * saturate(h / 2.0) * amount;
            positionWS += flutter * float3(0.6, 1.0, 0.4);
            return positionWS;
        }

        #define RACE_DISPLACE(positionWS, positionOS) FoliageSway(positionWS, positionOS)
        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 trunk : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 fogTrunk : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = FoliageSway(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogTrunk = float2(ComputeFogFactor(o.positionCS.z), input.trunk.x * _Trunk.a);
                return o;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.fogCoord = input.fogTrunk.x;
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                half trunk = saturate(input.fogTrunk.y);
                surface.albedo = lerp(_BaseColor.rgb, _Trunk.rgb, trunk);
                surface.metallic = _Metallic;
                surface.smoothness = _Smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                half3 colour = UniversalFragmentPBR(inputData, surface).rgb + RaceRim(n, inputData.viewDirectionWS);
                // sun through the leaves on the side away from it
                Light sun = GetMainLight(inputData.shadowCoord, p, inputData.shadowMask);
                half through = saturate(dot(-n, sun.direction)) * sun.shadowAttenuation;
                colour += _BaseColor.rgb * sun.color * through * _Backlight * (1.0 - trunk);
                colour = MixFog(colour, input.fogTrunk.x);
                return half4(colour, 1);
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
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
