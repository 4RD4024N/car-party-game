// many plain paints in one draw: the colour of every part is in its corners (TrackGen's CoatBaker), as it was in the material
// it came from. Vertex colour rgb: the paint (sRGB); alpha below a half: smoothness (x2); above: a lamp, its brightness over
// four. Lamps come up as the map's sun gets weak, as the buildings' windows do (WindowRooms.hlsl), so nothing tells them the hour
Shader "CarParty/Map Coat"
{
    Properties
    {
        _GlowDay ("Lamps by day", Range(0, 1)) = 0.12
        _GlowNight ("Lamps at night", Range(0, 4)) = 1
        _Mottle ("Slow shade", Range(0, 0.2)) = 0.05
        _Wear ("Fine shade", Range(0, 0.4)) = 0.12
        _DetailFar ("Fine shade gone by (m)", Float) = 40
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _GlowDay, _GlowNight, _Mottle, _Wear, _DetailFar;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #define RACE_HARD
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
                half4 colour : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 normalFog : TEXCOORD1;
                half4 paint : TEXCOORD2;    // linear
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalFog = float4(TransformObjectToWorldNormal(input.normalOS), ComputeFogFactor(o.positionCS.z));
                o.paint = half4(SRGBToLinear(input.colour.rgb), input.colour.a);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalFog.xyz);
                half lamp = saturate((input.paint.a - 0.502) * 2.008);
                half smoothness = lamp > 0.0 ? 0.5 : input.paint.a * 2.0;
                float fp = RaceFootprint(p);
                float small = RaceKeep(fp, 0.25) * RaceNear(p, _DetailFar);
                half3 albedo = input.paint.rgb;
                float3 an = abs(n);
                float2 face = an.y >= max(an.x, an.z) ? p.xz : an.x > an.z ? p.zy : p.xy;
                albedo *= 1.0 + (MapFbm(p.xz * 0.04 + p.y * 0.06 + 1.7) - 0.5) * 2.0 * _Mottle;
                albedo *= 1.0 + (lerp(0.5, MapNoise(face * 5.0), small) - 0.5) * _Wear;
                half3 colour = RaceLit(p, input.positionCS, 0, n, albedo, 0, smoothness, 1);
                // 0 in daylight, 1 at night: WindowRooms' measure
                half night = 1.0 - smoothstep(0.55, 1.05, dot(_MainLightColor.rgb, float3(0.3, 0.55, 0.15)));
                colour += input.paint.rgb * lamp * 4.0 * lerp(_GlowDay, _GlowNight, night);
                return half4(MixFog(colour, input.normalFog.w), 1);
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
