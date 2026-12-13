// the Korsan Gemisi floor cells (SpleefShipCell): palette planks under URP lighting with weathered deck wood on top: grain in
// each plank, planks cupped a little, tar seams glossy, iron nails, the boards bleached by salt here and dark with sea water
// there, and a darker rim round each cell so the tiles still read. Planks are the model's own (x across, z along, 8 a cell),
// so grain sticks to a cell that shakes and sinks; the salt and wet stains are big and lie on the deck as a whole.
Shader "CarParty/Spleef Ship Deck"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Dry wood smoothness", Range(0, 1)) = 0.22
        _Grain ("Grain", Range(0, 1)) = 0.6
        _Cup ("Plank cupping", Range(0, 0.3)) = 0.1
        _Salt ("Salt bleaching", Range(0, 1)) = 0.4
        _SaltSize ("Salt stain size (m)", Float) = 9
        _Wet ("Wet patches", Range(0, 1)) = 0.6
        _WetSize ("Wet patch size (m)", Float) = 14
        _Edge ("Darker cell rim", Range(0, 1)) = 0.4
        _TarSmoothness ("Tar seam smoothness", Range(0, 1)) = 0.72
        _DetailFar ("Fine detail gone by (m)", Float) = 24
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Smoothness, _Grain, _Cup, _Salt, _SaltSize, _Wet, _WetSize, _Edge, _TarSmoothness, _DetailFar;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "SpleefShared.hlsl"

        // the palette comes back exact (point filtered, no mips): its cells tell the parts apart
        float3 ShipSrgb(float3 c)
        {
            return max(1.055 * pow(max(c, 1e-5), 0.4166667) - 0.055, 0.0);
        }

        float ShipIs(float3 srgb, float3 rgb255)
        {
            float3 d = srgb - rgb255 / 255.0;
            return step(dot(d, d), 4e-4);
        }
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

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float3 raw = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb;
                float3 albedo = raw * _BaseColor.rgb;
                float3 s = ShipSrgb(raw);
                float tar = ShipIs(s, float3(42, 35, 31));
                float nail = ShipIs(s, float3(42, 42, 46));
                float wood = 1.0 - tar - nail;

                // the cell model's own frame: deck top at y 0, planks 1 wide across x from -4, running along z
                float3 o = mul(GetWorldToObjectMatrix(), float4(p, 1.0)).xyz;
                float3 on = normalize(mul((float3x3)GetWorldToObjectMatrix(), n));
                float top = saturate((on.y - 0.7) * 5.0);
                float3 tu = normalize(mul((float3x3)GetObjectToWorldMatrix(), float3(1.0, 0.0, 0.0)));
                float3 tv = normalize(mul((float3x3)GetObjectToWorldMatrix(), float3(0.0, 0.0, 1.0)));
                // how much of each detail a pixel can hold: metres per pixel on the deck, and the distance
                float footprint = max(length(ddx(o)), length(ddy(o)));
                float detail = saturate(1.5 - distance(_WorldSpaceCameraPos, p) / max(_DetailFar, 1.0));
                float fineKeep = detail * saturate(1.0 - footprint * 30.0);     // fibres, ring relief
                float ringKeep = detail * saturate(1.0 - footprint * 8.0);      // growth rings
                float plankKeep = detail * saturate(1.0 - footprint * 3.0);     // cupping, plank to plank tone
                float seamKeep = saturate(1.2 - footprint * 15.0);              // 4 cm tar seams
                float nailKeep = saturate(1.2 - footprint * 25.0);              // 9 cm nail heads
                // far off the planks settle to their average colour, seams and nails to a soft darker line of it
                float3 plankMean = pow(float3(174.0, 127.0, 74.0) / 255.0, 2.2) * _BaseColor.rgb;
                albedo = lerp(albedo, plankMean, wood * 0.65 * (1.0 - plankKeep));
                albedo = lerp(albedo, plankMean * 0.55, tar * (1.0 - seamKeep));
                albedo = lerp(albedo, plankMean, nail * (1.0 - nailKeep));

                // flat-sawn grain: growth rings across the plank, wandering slowly along it; a butt joint mostly changes the
                // palette colour, so the colour seeds the grain too
                float idx = clamp(floor(o.x + 4.0), 0.0, 7.0);
                float across = o.x + 4.0 - idx;
                float key = dot(s, float3(13.1, 71.7, 37.3));
                float seed = MapHash21(float2(idx * 7.13 + key, 3.7));
                float warp = MapNoise(float2(o.z * 0.45 + seed * 31.0, idx * 1.7 + key)) * 1.6 + MapNoise(float2(o.z * 1.9, seed * 13.0)) * 0.3;
                float rings = (across - 0.5) * (4.0 + seed * 4.0) + warp + seed * 9.0;
                float ring = frac(rings);
                float late = smoothstep(0.5, 0.78, ring) * (1.0 - smoothstep(0.86, 1.0, ring));
                float fibreTop = MapNoise(float2(o.z * 1.3 + seed * 5.0, across * 48.0 + idx * 9.0));
                float fibreSide = MapNoise(float2((o.x + o.z) * 1.3, o.y * 40.0));
                float fibre = lerp(0.5, lerp(fibreSide, fibreTop, top), fineKeep);
                float g = _Grain * wood;
                albedo *= (1.0 - 0.2 * late * g * top * ringKeep) * (1.0 + (fibre - 0.5) * 0.18 * g);

                // cupped planks catch the low sun one by one; the soft wood between the rings has worn down
                float bend = top * wood;
                float slopeAcross = (2.0 * _Cup * (across - 0.5) * plankKeep + cos(6.2831853 * rings) * 0.04 * _Grain * fineKeep) * bend;
                float slopeAlong = (fibre - 0.5) * 0.06 * _Grain * bend;
                n = normalize(n - tu * slopeAcross - tv * slopeAlong);

                // salt and sea water, laid over the deck as a whole (big enough that a shaking cell does not drag them)
                float2 w = p.xz;
                float wet = smoothstep(0.58, 0.8, MapFbm(w / max(_WetSize, 0.5) + 17.3)) * _Wet;
                float salt = smoothstep(0.5, 0.78, MapFbm(w / max(_SaltSize, 0.5) + 3.1)) * (1.0 - wet);
                salt = saturate(salt * (0.75 + 0.5 * fibre)) * _Salt * (1.0 - nail);
                float lum = dot(albedo, float3(0.299, 0.587, 0.114));
                float3 bleached = max(lum * 1.25 * float3(1.0, 0.98, 0.93), albedo);
                albedo = lerp(albedo, bleached, salt * (1.0 - 0.5 * tar));
                albedo *= 1.0 - 0.32 * wet * (1.0 - tar);

                // each cell's rim a little darker and worn, so the tiles part from each other
                float rim = smoothstep(3.5, 3.98, max(abs(o.x), abs(o.z)));
                albedo *= 1.0 - _Edge * 0.45 * rim;

                float smoothness = lerp(_Smoothness, 0.68, wet);
                // glossy tar and iron only where they are big enough not to sparkle
                smoothness = lerp(smoothness, lerp(smoothness, _TarSmoothness, seamKeep), tar);
                smoothness = lerp(smoothness, lerp(smoothness, 0.45, nailKeep), nail);
                smoothness *= 1.0 - 0.35 * salt;
                float occlusion = 1.0 - 0.25 * rim;

                half3 colour = SpleefLit(input, n, v, (half3)albedo, (half)(0.7 * nail * nailKeep), (half)saturate(smoothness), (half)occlusion, (half3)0);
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
