// the disco (NumberFloorMode.NumberDiamond) on the palette sheet: _Kind 0 the dance floor far below, 1 the hall's walls, 2 the tiles the cars stand on
// the mirror ball's flecks are thrown from where it hangs, so they run over floor, walls and tiles as one turning field
Shader "CarParty/Disco Hall"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        _Kind ("0 floor, 1 wall, 2 tiles", Float) = 0
        _Ball ("Mirror ball (world)", Vector) = (0, 0, 0, 0)
        _Flecks ("Flecks, strength", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Ball;
            float _Kind, _Flecks;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "SpleefShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SpleefVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half3 Flecks(float3 p, float3 n)
            {
                float3 to = p - _Ball.xyz;
                float far = length(to);
                to /= max(far, 0.1);
                float lat = asin(clamp(to.y, -0.999, 0.999)), row = floor(lat * 15.0);
                float round_ = max(7.0, floor(cos((row + 0.5) / 15.0) * 48.0));
                float lon = (atan2(to.x, to.z) / TWO_PI + 0.5 + _Time.y * 0.012) * round_;
                // each row of mirrors has its own whole number of them: no seam where the angle turns over
                float column = fmod(floor(lon), round_), pick = MapHash21(float2(column, row + 40.0));
                float2 at = float2(frac(lon) - 0.5, frac(lat * 15.0) - 0.5);
                float d = max(abs(at.x), abs(at.y));
                float px = length(fwidth(p)) * 15.0 / max(far, 1.0);
                float on = (1.0 - smoothstep(0.13, 0.22 + px, d)) * step(0.45, pick) * saturate(1.3 - px * 1.5);
                half3 hue = pick < 0.65 ? half3(1.0, 0.45, 0.85) : pick < 0.82 ? half3(0.4, 0.85, 1.0) : half3(1.0, 0.92, 0.75);
                return hue * on * saturate(-dot(n, to) * 1.6) * _Flecks;
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS), v = GetWorldSpaceNormalizeViewDir(p);
                half3 own = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, input.uvFog.xy, 0).rgb;
                half light = dot(own, half3(0.3, 0.59, 0.11)), top = max(own.r, max(own.g, own.b));
                float px = max(length(ddx(p)), length(ddy(p)));
                float close_ = 1.0 - smoothstep(0.02, 0.1, px);
                half3 colour = own, glow = 0.0;
                float smoothness = 0.4;
                float fresnel = pow(1.0 - saturate(dot(n, v)), 4.0);
                if (_Kind < 0.5)
                {
                    // smoked glass over tubes: the colour is a soft light in each pane, strongest in its middle
                    float2 q = (p.xz - input.pivotWS.xz) / 4.0, e = 0.5 - abs(frac(q) - 0.5);
                    float edge = min(e.x, e.y) * 4.0, joint = 1.0 - smoothstep(0.05, 0.09 + px, edge);
                    float beat = 0.75 + 0.25 * sin(_Time.y * 1.6 + MapHash21(floor(q)) * TWO_PI);
                    colour = lerp(half3(0.016, 0.013, 0.035), own, 0.1);
                    glow = own * smoothstep(0.0, 2.0, edge) * 0.17 * beat;
                    colour *= 1.0 - 0.7 * joint;
                    glow *= 1.0 - joint;
                    glow += half3(0.1, 0.05, 0.2) * fresnel * (1.0 - joint);
                    smoothness = 0.72;
                }
                else if (_Kind < 1.5)
                {
                    // lamps and neon stay as they are; the rest is padded cloth between ribs
                    float lamp = smoothstep(0.3, 0.6, top);
                    float3 tu, tv;
                    SpleefTangents(n, tu, tv);
                    float2 q = float2(dot(p, tu) / 3.0, p.y / 3.0), e = 0.5 - abs(frac(q) - 0.5);
                    float pad = saturate(min(e.x, e.y) * 5.0), show = 1.0 - smoothstep(0.4, 1.6, px);
                    colour = own * lerp(1.0, lerp(0.5, 1.25, pad) * lerp(0.9, 1.1, MapHash21(floor(q))), show * (1.0 - lamp));
                    n = SpleefBump(n, p, pad * pad * 0.35 * show * (1.0 - lamp), 1.0);
                    glow = own * lamp * 0.8;
                    // light climbing the wall from the floor
                    glow += half3(0.1, 0.025, 0.16) * exp(-max(p.y - (_Ball.y - 27.0), 0.0) * 0.09) * (1.0 - lamp);
                }
                else
                {
                    // frosted glass with a soft light under it, darker and calmer than plain white paint
                    float pale = smoothstep(0.35, 0.6, light) * smoothstep(0.7, 0.95, n.y);
                    float2 at = p.xz - input.pivotWS.xz;
                    float cell = MapHash21(floor(TransformObjectToWorld(float3(0.0, 0.0, 0.0)).xz * 0.5));
                    half3 tint = lerp(half3(0.2, 0.13, 0.36), half3(0.1, 0.2, 0.36), cell);
                    float frost = lerp(1.0, 0.93 + 0.14 * MapNoise(at * 24.0), close_) * lerp(0.94, 1.06, MapFbm(at * 0.9 + cell * 31.0));
                    colour = lerp(own, tint * frost, pale);
                    glow = pale * tint * 0.35 * saturate(1.15 - dot(at, at) * 0.09);
                    smoothness = lerp(0.35, 0.68, pale);
                    glow += half3(0.12, 0.08, 0.22) * fresnel * pale;
                }
                glow += Flecks(p, n) * (0.35 + colour * 2.0);
                return half4(SpleefLit(input, n, v, colour, 0.0, smoothness, 1.0, glow), 1);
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
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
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
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
