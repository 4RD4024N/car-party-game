// the chocolate squares of the Spleef map Giant Kitchen (GiantKitchenMap), also its loose squares and chips: palette colour with a
// tempered sheen on the tops, a faint wobble from the mould, a few air pits, pale bloom mottling (more on the edges), matte snapped
// sides and a warm glow where light bleeds past the shadow line. The side toward the oven is softer and glossier, more while it heats.
// Patterns sit in the square's own frame and its grid number: they shake, sink and fall with it. _Grid, _MeltZ are set by the map,
// _Heat each frame by SpleefKitchenRig.
Shader "CarParty/Spleef Kitchen Chocolate"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Gloss ("Top smoothness", Range(0, 1)) = 0.62
        _SideGloss ("Side smoothness", Range(0, 1)) = 0.3
        _Bloom ("Bloom", Range(0, 1)) = 0.2
        _BloomScale ("Bloom scale (1/m)", Float) = 0.35
        _Pits ("Air pits", Range(0, 1)) = 0.6
        _Ripple ("Mould wobble", Range(0, 1)) = 0.25
        _Warm ("Warm glow", Range(0, 1)) = 0.22
        _Grid ("Grid (origin x, origin z, cell size)", Vector) = (0, 0, 8, 0)
        _MeltZ ("Oven side edge (world z)", Float) = 100000
        _MeltReach ("Softened reach (m)", Float) = 24
        _Melt ("Softened", Range(0, 1)) = 0.45
        _Heat ("Oven heat", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _Grid;
            float _Gloss, _SideGloss, _Bloom, _BloomScale, _Pits, _Ripple, _Warm, _MeltZ, _MeltReach, _Melt, _Heat;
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // the face's plane in the object's frame (metres) and its two directions in the world
            float2 FacePlane(float3 lp, float3 n, out float3 tu, out float3 tv)
            {
                float3 ax = normalize(GetObjectToWorldMatrix()._m00_m10_m20);
                float3 ay = normalize(GetObjectToWorldMatrix()._m01_m11_m21);
                float3 az = normalize(GetObjectToWorldMatrix()._m02_m12_m22);
                float3 a = abs(float3(dot(n, ax), dot(n, ay), dot(n, az)));
                tu = ax;
                tv = az;
                float2 uv = lp.xz;
                if (a.x >= a.y && a.x >= a.z)
                {
                    tu = ay;
                    uv = lp.yz;
                }
                else if (a.z > a.y)
                {
                    tv = ay;
                    uv = lp.xy;
                }
                return uv;
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;

                float3 tu, tv;
                float2 uv = FacePlane(SpleefLocal(input), n, tu, tv);
                // the square's grid number from its middle: its own mottling, kept while it shakes and falls
                float2 slot = floor((input.pivotWS.xz - _Grid.xy) / max(_Grid.z, 0.01));
                float2 q = uv + MapHash22(slot + 0.37) * 41.0;
                // fine detail fades where one pixel covers more of it than it is wide
                float detail = saturate(1.5 - length(fwidth(uv)) * 4.0);
                float top = smoothstep(0.6, 0.9, n.y);

                // softened toward the oven, more while it heats
                float nearOven = saturate(1.0 - (_MeltZ - input.pivotWS.z) / max(_MeltReach, 0.01));
                float melt = saturate(_Melt + _Heat * 0.6) * nearOven;

                // bloom: pale dusty mottle, heavier on the edges and sides, gone where it softens
                float bloom = smoothstep(0.52, 0.85, MapFbm(q * _BloomScale)) * _Bloom * lerp(1.7, 1.0, top) * (1.0 - melt);
                albedo *= lerp(0.94, 1.06, MapNoise(q * 0.8));
                float grey = dot(albedo, float3(0.3, 0.5, 0.2));
                albedo = lerp(albedo, lerp(albedo, grey.xxx, 0.5) * 1.6 + 0.015, saturate(bloom));
                albedo *= 1.0 - 0.12 * melt;

                // the mould's faint wobble on the tops
                const float e = 0.2;
                float h0 = MapNoise(q * 0.5), hu = MapNoise((q + float2(e, 0.0)) * 0.5), hv = MapNoise((q + float2(0.0, e)) * 0.5);
                n = SpleefBend(n, tu, tv, h0, hu, hv, e, _Ripple * detail * top * (1.0 + melt));

                // a few air pits, small round dents
                float2 cellP = q / 0.8;
                float2 rnd = MapHash22(floor(cellP) + 7.3);
                float2 toPit = frac(cellP) - 0.5 - (rnd - 0.5) * 0.36;
                float radius = lerp(0.12, 0.27, rnd.y);
                float pit = step(rnd.x, 0.13) * (1.0 - smoothstep(radius * 0.7, radius, length(toPit))) * _Pits * detail * top * (1.0 - melt);
                n = normalize(n - (tu * toPit.x + tv * toPit.y) / radius * pit * 1.2);

                float smoothness = lerp(_SideGloss + (MapNoise(q * 3.0) - 0.5) * 0.12, _Gloss, top);
                smoothness = lerp(smoothness - bloom * 0.35 - pit * 0.3, 0.88, melt);
                float occlusion = 1.0 - pit * 0.35;

                // light bleeding past the shadow line and round the rim: milk chocolate's warmth
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float nl = dot(n, sun.direction);
                float wrap = saturate((nl + 0.5) / 1.5);
                float scatter = max(wrap * wrap - saturate(nl), 0.0);
                float rim = pow(1.0 - saturate(dot(n, v)), 4.0) * 0.5;
                float3 emission = albedo * float3(1.0, 0.72, 0.5) * sun.color * (_Warm * (scatter + rim) * lerp(0.4, 1.0, sun.shadowAttenuation));

                half3 colour = SpleefLit(input, n, v, (half3)albedo, 0, (half)saturate(smoothness), (half)occlusion, (half3)emission);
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
    }
    FallBack Off
}
