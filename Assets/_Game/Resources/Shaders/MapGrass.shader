// short grass tufts drawn instanced round the camera on grass ground (Fx.MapGrass). The tuft mesh's vertex colour r is
// how far up the blade a vertex is (0 root, 1 tip). Colour is the race tracks' grass, from the world position, so tufts
// match the ground they stand on; they sway with the wind and shrink away towards _GrassFar
Shader "Hidden/CarParty/Map Grass"
{
    Properties
    {
        _GrassLush ("Grass lush", Color) = (0.35, 0.6, 0.15, 1)
        _GrassDry ("Grass dry", Color) = (0.66, 0.64, 0.36, 1)
        _GrassDark ("Grass dark patches", Color) = (0.2, 0.4, 0.1, 1)
        _DryAmount ("Dry drifts", Range(0, 1)) = 0.2
        _GrassFar ("Gone at (m)", Float) = 34
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GrassLush, _GrassDry, _GrassDark;
                float _DryAmount, _GrassFar;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 rootUp : TEXCOORD1;     // xyz root in the world, w up the blade
                float fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                float up = input.color.r;
                float near = 1.0 - smoothstep(_GrassFar * 0.7, _GrassFar, distance(root, _WorldSpaceCameraPos));
                float3 p = TransformObjectToWorld(input.positionOS.xyz * float3(1, near, 1));
                // wind: slow gusts rolling over the field, the tips bending most
                float gust = MapNoise(root.xz * 0.08 + _Time.y * 0.35);
                float sway = (sin(_Time.y * 2.1 + root.x * 0.7 + root.z * 0.5) * 0.5 + gust) * up * up * near;
                p.xz += float2(0.12, 0.07) * sway;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.rootUp = float4(root, up);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 w = input.rootUp.xz;
                float drift = MapFbm(w * (1.0 / 60.0) + 3.7);
                float patchy = MapFbm(w * (1.0 / 11.0) + 11.2);
                float dry = smoothstep(0.42, 0.8, drift * 0.75 + patchy * 0.35) * _DryAmount;
                half3 albedo = lerp(_GrassLush.rgb, _GrassDry.rgb, dry);
                albedo = lerp(albedo, _GrassDark.rgb, smoothstep(0.5, 0.85, patchy) * 0.6 * (1.0 - dry));
                // dark at the root where the tuft shades itself, lighter tips
                albedo *= lerp(0.55, 1.12, input.rootUp.w);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light sun = GetMainLight(shadowCoord);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                // blades lit as a soft field: mostly from above, the sun wrapped round
                half3 n = half3(0, 1, 0);
                half wrap = saturate(dot(n, sun.direction) * 0.6 + 0.4);
                half3 light = sun.color * wrap * sun.shadowAttenuation * ao.directAmbientOcclusion + SampleSH(n) * ao.indirectAmbientOcclusion;
                half3 colour = MixFog(albedo * light, input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
