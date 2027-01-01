// The gorgon's head, one mesh that turns: stone or bronze drawn in its own space, so nothing swims over it when she looks round.
// UV0.x how open a point lies (0 deep in a fold). UV0.y above 0: a snake, how far towards its head (it sways); below 0: how much of the eyes' light it gets.
Shader "CarParty/Medusa Stone"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0.7, 0.68, 0.62, 1)
        _Fold ("Colour in the folds", Color) = (0.25, 0.22, 0.2, 1)
        _Patina ("What has settled on it (A how much)", Color) = (0.3, 0.5, 0.42, 0.4)
        _Snakes ("Snakes' colour (A how much)", Color) = (0.3, 0.4, 0.34, 0.5)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.25
        [NoScaleOffset] _DetailMap ("Detail (R tone, G cavity)", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _DetailNormal ("Detail's normal map", 2D) = "bump" {}
        _DetailTile ("Detail tile (m)", Float) = 9
        _Detail ("Detail strength", Range(0, 1)) = 0.6
        _Sway ("Snakes' sway (m)", Float) = 0.5
        [HDR] _GazeColor ("Light of her eyes", Color) = (1.6, 0.35, 3, 1)
        _Gaze ("Eyes alight", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Fold, _Patina, _Snakes, _GazeColor;
            float _Metallic, _Smoothness, _DetailTile, _Detail, _Sway, _Gaze;
        CBUFFER_END

        // slow coils while she looks away, a shiver when her eyes are alight
        float3 Swayed(float3 p, float2 uv)
        {
            float w = saturate(uv.y) * _Sway;
            float t = _Time.y, k = p.x * 0.23 + p.y * 0.17 + p.z * 0.11;
            float3 by = float3(sin(t * 1.15 + k * 3.0), 0.6 * sin(t * 0.9 + k * 4.0 + 1.3), cos(t * 1.3 + k * 2.6));
            by += _Gaze * 0.35 * float3(sin(t * 7.1 + k * 9.0), cos(t * 6.3 + k * 8.0), sin(t * 5.7 + k * 7.0));
            return p + by * w;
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
            TEXTURE2D(_DetailNormal);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float3 uvFog : TEXCOORD4;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionOS = i.positionOS.xyz;
                o.normalOS = i.normalOS;
                o.positionWS = TransformObjectToWorld(Swayed(i.positionOS.xyz, i.uv));
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(i.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half3 Sides(float3 p, float3 w, float tile, out float3 lean)
            {
                float s = 1.0 / tile;
                half3 a = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.zy * s).rgb * w.x + SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xz * s).rgb * w.y
                    + SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xy * s).rgb * w.z;
                half2 x = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailMap, p.zy * s)).xy, y = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailMap, p.xz * s)).xy,
                    z = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailMap, p.xy * s)).xy;
                lean = float3(0, x.y, x.x) * w.x + float3(y.x, 0, y.y) * w.y + float3(z.x, z.y, 0) * w.z;
                return a;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS), own = normalize(i.normalOS);
                float3 w = pow(abs(own), 4.0);
                w /= w.x + w.y + w.z;
                float3 lean, far;
                half3 d = Sides(i.positionOS, w, _DetailTile, lean);
                half3 big = Sides(i.positionOS + 3.7, w, _DetailTile * 4.3, far);
                half open = saturate(i.uvFog.x);
                half snake = saturate(i.uvFog.y * 40.0);

                half3 albedo = lerp(_BaseColor.rgb, _Snakes.rgb, snake * _Snakes.a);
                albedo *= 1.0 + ((d.r - 0.5) * 1.1 + (big.r - 0.5) * 1.3) * _Detail;
                // rain leaves the folds dark and the patina on what looks up and where it runs down
                float streak = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, float2((i.positionOS.x + i.positionOS.z) * 0.16, i.positionOS.y * 0.018)).r;
                half settled = saturate(_Patina.a * (smoothstep(0.1, 0.9, n.y) * 0.9 + (1.0 - open) * 0.9 + smoothstep(0.5, 0.62, streak) * 0.55 + (big.r - 0.5) * 0.8));
                albedo = lerp(albedo, _Patina.rgb * (0.7 + 0.6 * d.r), settled);
                albedo = lerp(_Fold.rgb, albedo, smoothstep(0.05, 0.75, open));

                float3 lit = normalize(n + TransformObjectToWorldDir(lean + far, false) * _Detail * 0.8);
                InputData data = (InputData)0;
                data.positionWS = i.positionWS;
                data.positionCS = i.positionCS;
                data.normalWS = lit;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                data.bakedGI = SampleSH(lit);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = _Metallic * (1.0 - settled);
                surface.smoothness = _Smoothness * (1.0 - 0.6 * settled) * (0.7 + 0.6 * d.b);
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = lerp(0.25, 1.0, open);
                surface.alpha = 1;
                // her eyes light her own face
                half near = saturate(-i.uvFog.y);
                surface.emission = _GazeColor.rgb * (_Gaze * near * near * 0.22 * (0.5 + d.r));
                half3 colour = UniversalFragmentPBR(data, surface).rgb;
                half edge = pow(1.0 - saturate(dot(n, data.viewDirectionWS)), 3.0);
                colour += albedo * SampleSH(n) * edge * 0.8;
                return half4(MixFog(colour, i.uvFog.z), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 Vert(float4 p : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0) : SV_POSITION
            {
                float3 at = TransformObjectToWorld(Swayed(p.xyz, uv)), n = TransformObjectToWorldNormal(normal);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 way = normalize(_LightPosition - at);
                #else
                    float3 way = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(at, n, way)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION, float2 uv : TEXCOORD0) : SV_POSITION { return TransformObjectToHClip(Swayed(p.xyz, uv)); }
            half4 Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            Varyings Vert(float4 p : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(Swayed(p.xyz, uv));
                o.n = TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
