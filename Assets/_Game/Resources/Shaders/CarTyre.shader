// car tyre (CarVisuals.DressTrim, one copy per wheel): matt rubber, sidewall shoulder band, bead ring and one notch, dust, mud clumps
// tread scrubbed dark and shiny by sliding (_Scrub from CarDirt); drawn in the wheel's own space
// _Axle and _Hub from the tyre's bounds: thin axis, middle, radius
Shader "CarParty/Car Tyre"
{
    Properties
    {
        _BaseColor("Color", Color) = (0.03,0.03,0.03,1)
        _BaseMap("Albedo", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0,1)) = 0.22
        _Dirt("Dirt", Range(0,1)) = 0
        _DirtColor("Dirt colour", Color) = (0.34,0.28,0.21,1)
        _Scrub("Tread scrubbed by sliding", Range(0,1)) = 0
        _Axle("Axle (object space)", Vector) = (1,0,0,0)
        _Hub("Hub (object space; w: radius, 0 unknown)", Vector) = (0,0,0,0)
        [HideInInspector] _Cutoff("Alpha cutoff", Float) = 0.5
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _DirtColor, _Axle, _Hub;
            float _Smoothness, _Cutoff, _Cull, _Dirt, _Scrub;
        CBUFFER_END
        #include "CarSurface.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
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
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; float fog : TEXCOORD3; float3 positionOS : TEXCOORD4; half3 sh : TEXCOORD5;
                float3 normalOS : TEXCOORD6;
            };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.sh = SampleSHVertex(o.normalWS);
                return o;
            }
            half4 Frag(V v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(v.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).rgb * _BaseColor.rgb;
                half smoothness = _Smoothness;

                // wall 1 on sidewalls, 0 on tread; r 0 at hub, 1 at tread
                float wall = 0.5, r = 1.0;
                // metres per object unit
                float unit = 1.0;
                // the notch, 1 on it; needs the hub
                float notch = 0.0;
                if (_Hub.w > 1e-5)
                {
                    float3 axle = normalize(_Axle.xyz);
                    float3 from = v.positionOS - _Hub.xyz;
                    float3 radial = from - axle * dot(from, axle);
                    r = saturate(length(radial) / _Hub.w);
                    wall = smoothstep(0.45, 0.8, abs(dot(normalize(v.normalOS), axle)));
                    unit = 0.33 / _Hub.w;
                    // angle round the axle, in the tyre's own space so it turns with the wheel
                    float3 side = abs(axle.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0);
                    float3 t = normalize(cross(axle, side));
                    float3 b = cross(axle, t);
                    float2 around = float2(dot(radial, t), dot(radial, b));
                    // cosine of the angle from t: about 25 degrees each side
                    float c = around.x / max(length(around), 1e-5);
                    notch = smoothstep(0.88, 0.92, c);
                }
                float tread = 1.0 - wall;
                float3 p = v.positionOS * unit;
                float mid = Noise3(p * 14.0 + 3.1);
                float rw = max(fwidth(r), 1e-4);

                albedo *= 0.94 + 0.12 * mid;
                // sidewall: bold lighter shoulder band near the tread, dark shiny bead ring at the rim, one wide notch to show it turning
                float shoulder = smoothstep(0.86 - rw, 0.86 + rw, r) * (1.0 - smoothstep(0.95 - rw, 0.95 + rw, r));
                float bead = smoothstep(0.62 - rw, 0.62 + rw, r) * (1.0 - smoothstep(0.69 - rw, 0.69 + rw, r));
                float block = notch * smoothstep(0.72 - rw, 0.72 + rw, r) * (1.0 - smoothstep(0.84 - rw, 0.84 + rw, r));
                albedo *= 1.0 + wall * (shoulder * 0.9 + block * 1.6 - bead * 0.45);
                smoothness += wall * (0.06 + bead * 0.12 - shoulder * 0.05 - block * 0.06);
                float height = 0.0;

                float scrub = saturate(_Scrub) * tread * (0.7 + 0.3 * mid);
                albedo *= 1.0 - scrub * 0.3;
                smoothness = lerp(smoothness, 0.5, scrub);

                if (_Dirt > 0.001)
                {
                    float fine = Noise3(p * 70.0 + 8.7);
                    float d = sqrt(_Dirt);
                    float dustWall = d * smoothstep(0.55, 1.0, r) * (0.45 + 0.55 * mid);
                    float dustTread = d * 0.75 * (0.5 + 0.5 * fine) * (1.0 - scrub);
                    float dust = lerp(dustTread, dustWall, wall);
                    float clump = smoothstep(0.62, 0.72, mid + (fine - 0.5) * 0.3 + (_Dirt - 1.0) * 0.5) * wall * smoothstep(0.5, 0.8, r);
                    float cover = saturate(max(dust * 0.85, clump));
                    half3 mud = lerp(DryDirt(_DirtColor.rgb), _DirtColor.rgb * 0.6, clump) * (0.85 + 0.3 * fine);
                    albedo = lerp(albedo, mud, cover);
                    smoothness = lerp(smoothness, lerp(0.06, 0.3, clump), cover);
                    height += clump * (0.002 + 0.003 * fine);
                    // relief only from mud; a clean tyre skips the bump
                    float px = length(fwidth(v.positionWS));
                    n = Bump(n, v.positionWS, height * saturate(1.3 - px * 60.0));
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.fogCoord = v.fog;
                inputData.bakedGI = SampleSHPixel(v.sh, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.smoothness = smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, v.fog);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct DA { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct DV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            DV DNVert(DA v) { DV o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 DNFrag(DV v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
