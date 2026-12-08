// tyre mark on the ground (SkidStrip's ribbon): uv.x runs along it in tread repeats, uv.y across; vertex colour is the mark's, alpha its darkness and fade
// uv1.x loose: 0 rubber laid on a hard road, 1 a rut pressed into sand, mud or snow; uv1.y smear: 0 the tread printed sharp, 1 dragged into streaks
// lit like the ground it lies on, so a mark in shadow is in shadow; no shine: seen low from behind the car a sheen turns
// black rubber grey
Shader "CarParty/Skid Mark"
{
    Properties
    {
        _Blocks("Tread blocks per repeat", Float) = 16
        _Grain("Broken up by the road's grain", Range(0,1)) = 0.45
        _Rubber("Rubber laid on a hard road: how thick", Range(1,3)) = 1.9
        _Black("Rubber laid on a hard road: how dark", Range(0,1)) = 0.35
        _Rut("Rut depth on loose ground (m)", Float) = 0.012
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Blocks, _Grain, _Rut, _Rubber, _Black;
            CBUFFER_END
            #include "CarSurface.hlsl"

            struct A
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR;
                float2 uv : TEXCOORD0; float2 kind : TEXCOORD1;
            };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; float2 kind : TEXCOORD3; float fog : TEXCOORD4; half4 color : COLOR; half3 sh : TEXCOORD5;
            };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.kind = v.kind;
                o.color = v.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.sh = SampleSHVertex(o.normalWS);
                return o;
            }

            // smooth 1D noise
            float Noise1(float x)
            {
                float i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash1(i), Hash1(i + 1.0), f);
            }

            half4 Frag(V v, bool front : SV_IsFrontFace) : SV_Target
            {
                float loose = saturate(v.kind.x), smear = saturate(v.kind.y);
                float a = v.uv.y * 2.0 - 1.0;   // -1 and 1 at the mark's edges
                float away = abs(a);
                float grainNoise = Noise3(v.positionWS * 26.0);
                float patch = Noise3(v.positionWS * 3.0 + 4.7);

                // four ribs between three grooves, each rib cut into blocks by slanted sipes
                float groove = 1.0 - smoothstep(0.035, 0.075, min(abs(a), min(abs(a - 0.5), abs(a + 0.5))));
                float rib = floor((a + 1.0) * 2.0);
                float along = v.uv.x * _Blocks + rib * 0.37 + away * 1.4;
                float sipe = smoothstep(0.40, 0.47, abs(frac(along) - 0.5));
                // blocks smaller than a pixel become their average
                sipe = lerp(sipe, 0.12, saturate(fwidth(v.uv.x * _Blocks) * 1.5 - 0.3));
                float print = (1.0 - groove) * (1.0 - sipe * 0.9);
                // dragged rubber: streaks the length of the mark, heavier at the shoulders
                float streak = (0.5 + 0.5 * Noise1(v.uv.y * 17.0 + 3.3)) * (0.8 + 0.35 * smoothstep(0.4, 0.85, away)) * (0.75 + 0.25 * patch);
                float cover = lerp(print, streak, smear);

                // ragged feathered edge
                float edge = 1.0 - smoothstep(0.72, 1.0, away + (grainNoise - 0.5) * 0.25);
                // rubber only sticks to the tops of the road's grain; loose ground takes the whole tyre
                float hard = cover * lerp(1.0, smoothstep(0.15, 0.6, grainNoise), _Grain) * _Rubber;
                float soft = 0.65 + 0.35 * cover;
                float alpha = saturate(v.color.a * edge * lerp(hard, soft, loose));

                // a rut: pressed in along the middle, thrown up in a ridge at each edge, the tread's blocks printed in its floor
                float3 n = normalize(v.normalWS) * (front ? 1.0 : -1.0);
                float ridge = smoothstep(0.62, 0.86, away) * (1.0 - smoothstep(0.86, 1.0, away));
                float height = loose * (-_Rut * (1.0 - away * away) + _Rut * 0.5 * ridge - _Rut * 0.3 * print * (1.0 - smear));
                float px = length(fwidth(v.positionWS));
                n = Bump(n, v.positionWS, height * saturate(1.3 - px * 40.0));

                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.fogCoord = v.fog;
                inputData.bakedGI = SampleSHPixel(v.sh, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                // the ridge is drier and paler than the pressed floor; rubber on a road is blacker than the mark's colour
                half3 albedo = v.color.rgb * (1.0 + loose * (0.25 * ridge - 0.15 * (1.0 - away))) * lerp(_Black, 1.0, loose);
                Light sun = GetMainLight(inputData.shadowCoord, v.positionWS, inputData.shadowMask);
                half3 light = inputData.bakedGI + sun.color * (sun.distanceAttenuation * sun.shadowAttenuation * saturate(dot(n, sun.direction)));
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex, v.positionWS, inputData.shadowMask);
                        light += lamp.color * (lamp.distanceAttenuation * lamp.shadowAttenuation * saturate(dot(n, lamp.direction)));
                    LIGHT_LOOP_END
                #endif
                half3 rgb = MixFog(albedo * light, v.fog);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
