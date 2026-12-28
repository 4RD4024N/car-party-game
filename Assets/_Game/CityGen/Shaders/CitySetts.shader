// Small granite setts laid across a street, a paler edging course along both sides and across its ends, and a paler band every few metres.
// Reads the ground builder's channels: UV0 metres across and along, UV2 metres in from the edge. The joints come from Art/MapPaint's paver map.
Shader "CarParty/City Setts"
{
    Properties
    {
        _Granite ("Granite", Color) = (0.36, 0.35, 0.345, 1)
        _GraniteWarm ("Warmer stones", Color) = (0.45, 0.41, 0.375, 1)
        _Edging ("Edging and bands", Color) = (0.58, 0.555, 0.51, 1)
        _Tile ("Map tile (m)", Float) = 1.5
        _Band ("A band every (m)", Float) = 7
        _Tone ("Tone from stone to stone", Range(0, 2)) = 1.1
        _Joint ("Joint depth (m)", Range(0, 0.05)) = 0.016
        _DetailFar ("Joints gone by (m)", Float) = 60
        [NoScaleOffset] _SettMap ("Setts (R tone, G height, B smoothness)", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _SettNormal ("Setts' normal map", 2D) = "bump" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Granite, _GraniteWarm, _Edging;
            float _Tile, _Band, _Tone, _Joint, _DetailFar;
        CBUFFER_END
        TEXTURE2D(_SettMap); SAMPLER(sampler_SettMap);
        TEXTURE2D(_SettNormal);

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "Assets/_Game/Shaders/RaceShared.hlsl"
        #include "Assets/_Game/Shaders/MapDetail.hlsl"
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
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 edge : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionFog : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 road : TEXCOORD2; // across, along, in from the edge
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionFog.xyz = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionFog.xyz);
                o.positionFog.w = ComputeFogFactor(o.positionCS.z);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.road = float3(input.uv, input.edge.x);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionFog.xyz, n = normalize(input.normalWS);
                float2 road = input.road.xy;
                float edge = input.road.z;
                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);

                float2 uv = road / _Tile;
                half3 d = SAMPLE_TEXTURE2D(_SettMap, sampler_SettMap, uv).rgb;
                float cell = floor(road.y / _Band), at = road.y - (cell + 0.5) * _Band;
                float soft = max(fp, 0.02);
                // two courses across; the edging, a wheel's width of paler stone
                float band = 1.0 - smoothstep(0.25 - soft, 0.25 + soft, abs(at));
                float edging = 1.0 - smoothstep(0.42 - soft, 0.42 + soft, edge);
                float pale = max(band * RaceKeep(fp, 1.0), edging);
                float seam = (1.0 - smoothstep(0.015, 0.015 + soft, abs(edge - 0.42))) * RaceKeep(fp, 0.06);

                float warm = smoothstep(0.35, 0.7, MapNoise(road * float2(2.7, 5.3) + 3.0));
                // where the traffic runs the stones are worn a little smoother and darker
                float lane = exp(-pow(abs(road.x) - 1.5, 2.0) / 0.5);
                float3 albedo = lerp(_Granite.rgb, _GraniteWarm.rgb, warm * RaceKeep(fp, 0.5) * 0.7 + (1.0 - RaceKeep(fp, 0.5)) * 0.35);
                albedo = lerp(albedo, _Edging.rgb, pale);
                albedo *= 1.0 + (MapFbm(p.xz * 0.06 + 4.0) - 0.5) * 0.22;
                albedo *= 1.0 - 0.09 * lane * (1.0 - pale);
                albedo *= 1.0 + (d.r - 0.5) * 1.6 * _Tone * near;
                float hollow = saturate(d.g * 1.4);
                albedo *= lerp(1.0, lerp(0.42, 1.0, hollow), lerp(0.45, 1.0, near));
                albedo *= 1.0 - 0.45 * seam;
                float smoothness = lerp(0.16, 0.34, hollow) + 0.08 * lane + (d.b - 0.5) * 0.4;

                // the map's axes in the world, from how the metres run over the screen
                float2 lean = MapDetailLean(SAMPLE_TEXTURE2D(_SettNormal, sampler_SettMap, uv), MapDetailRelief(_Joint, _Tile)) * near;
                float2 mx = ddx(road), my = ddy(road);
                float3 pX = ddx(p), pY = ddy(p);
                float turn = mx.x * my.y - mx.y * my.x;
                if (abs(turn) > 1e-10)
                    n = normalize(n + normalize((pX * my.y - pY * mx.y) / turn + 1e-6) * lean.x + normalize((pY * mx.x - pX * my.x) / turn + 1e-6) * lean.y);

                half3 colour = RaceLit(p, input.positionCS, input.positionFog.w, n, (half3)albedo, 0, (half)smoothness, (half)lerp(1.0, lerp(0.7, 1.0, hollow), near));
                return half4(colour, 1);
            }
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
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
